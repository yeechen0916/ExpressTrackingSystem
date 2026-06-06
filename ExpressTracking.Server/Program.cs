using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Net.Sockets;
using ExpressTracking.Data;
using ExpressTracking.Shared;
using Microsoft.EntityFrameworkCore;

// 服务端程序入口：准备数据库、启动 TCP 监听，并等待用户按 Ctrl+C 退出。
var baseDir = AppContext.BaseDirectory;
var dbPath = Path.Combine(baseDir, "Data", "express_tracking.db");

// 创建 SQLite 数据库和 EF Core 配置，后续每个请求都会用这份配置创建 DbContext。
var options = await DatabaseBootstrapper.CreateAndMigrateAsync(dbPath);

await using var server = new TcpTrackingServer("127.0.0.1", 9000, options);
await server.StartAsync();

Console.WriteLine("快递物流跟踪服务器已启动。");
Console.WriteLine("监听地址: 127.0.0.1:9000");
Console.WriteLine("按 Ctrl+C 退出。");

var exit = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
Console.CancelKeyPress += (_, e) =>
{
    // 阻止控制台立即终止进程，先让服务端有机会正常停止监听和释放资源。
    e.Cancel = true;
    exit.TrySetResult(null);
};

await exit.Task;
await server.StopAsync();

// TCP 服务端封装类。它负责监听端口、接收客户端连接、读取 JSON 请求并返回 JSON 响应。
file sealed class TcpTrackingServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly DbContextOptions<TrackingDbContext> _dbOptions;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly CancellationTokenSource _cts = new();
    // 保存正在处理的客户端任务，停止服务时可以等待这些任务结束。
    private readonly List<Task> _clients = [];

    // _clients 会被 AcceptLoop 和 StopAsync 同时访问，因此用信号量保护。
    private readonly SemaphoreSlim _gate = new(1, 1);

    public TcpTrackingServer(string host, int port, DbContextOptions<TrackingDbContext> dbOptions)
    {
        _listener = new TcpListener(System.Net.IPAddress.Parse(host), port);
        _dbOptions = dbOptions;
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };
        _jsonOptions.Converters.Add(new JsonStringEnumConverter());
    }

    public Task StartAsync()
    {
        // TcpListener.Start 后开始监听端口；AcceptLoop 在后台持续接收客户端连接。
        _listener.Start();
        _ = AcceptLoopAsync(_cts.Token);
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        // 通知后台循环停止，并关闭监听器让 AcceptTcpClientAsync 尽快退出。
        _cts.Cancel();
        _listener.Stop();
        Task[] tasks;
        await _gate.WaitAsync();
        try
        {
            tasks = _clients.ToArray();
        }
        finally
        {
            _gate.Release();
        }

        await Task.WhenAll(tasks);
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                // 每接入一个客户端，就创建一个独立任务处理它，避免一个客户端阻塞其他客户端。
                var client = await _listener.AcceptTcpClientAsync(cancellationToken);
                var task = HandleClientAsync(client, cancellationToken);

                await _gate.WaitAsync(cancellationToken);
                try
                {
                    _clients.Add(task);
                    _clients.RemoveAll(x => x.IsCompleted);
                }
                finally
                {
                    _gate.Release();
                }

                // 客户端处理完成后释放 TcpClient。
                _ = task.ContinueWith(_ => client.Dispose(), TaskScheduler.Default);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        await using var stream = client.GetStream();

        // 协议约定：客户端每次发送一行 JSON，服务端每次也返回一行 JSON。
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        using var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };

        while (!cancellationToken.IsCancellationRequested && client.Connected)
        {
            // ReadLineAsync 读到 null 表示客户端断开连接。
            var line = await reader.ReadLineAsync();
            if (line is null)
            {
                break;
            }

            ResponseEnvelope response;
            try
            {
                // 先把 JSON 反序列化成统一请求对象，再交给 ProcessAsync 根据 Action 分发。
                var request = JsonSerializer.Deserialize<RequestEnvelope>(line, _jsonOptions)
                    ?? throw new InvalidOperationException("请求为空。");
                response = await ProcessAsync(request, cancellationToken);
            }
            catch (Exception ex)
            {
                // 所有业务异常统一转换成 ResponseEnvelope，客户端就能用同一种方式显示错误。
                response = new ResponseEnvelope(false, ex.Message, null);
            }

            // 将响应对象序列化成一行 JSON 写回客户端。
            await writer.WriteLineAsync(JsonSerializer.Serialize(response, _jsonOptions));
        }
    }

    private async Task<ResponseEnvelope> ProcessAsync(RequestEnvelope request, CancellationToken cancellationToken)
    {
        // 每次请求创建一个新的 DbContext，避免多个客户端共享同一个上下文导致线程安全问题。
        await using var db = new TrackingDbContext(_dbOptions);
        var repo = new TrackingRepository(db);

        // Action 是客户端和服务端约定的操作名称；不同 Action 调用不同 Repository 方法。
        return request.Action switch
        {
            "CreateShipment" => JsonPayload(await repo.CreateShipmentAsync(
                request.Payload.Deserialize<ShipmentCreateRequest>(_jsonOptions) ?? throw new InvalidOperationException("录入参数无效。"),
                request.Role,
                cancellationToken)),
            "UpdateNode" => JsonPayload(await repo.UpdateNodeAsync(
                request.Payload.Deserialize<ShipmentNodeUpdateRequest>(_jsonOptions) ?? throw new InvalidOperationException("节点参数无效。"),
                request.Role,
                cancellationToken)),
            "QueryShipment" => JsonPayload(await repo.QueryShipmentAsync(
                request.Payload.Deserialize<ShipmentQueryRequest>(_jsonOptions)?.TrackingNumber ?? throw new InvalidOperationException("查询参数无效。"),
                cancellationToken)
                ?? throw new InvalidOperationException("未找到对应运单。")),
            "ListRecords" => JsonPayload(await repo.ListRecordsAsync(
                request.Payload.Deserialize<ShipmentQueryRequest>(_jsonOptions)?.TrackingNumber ?? throw new InvalidOperationException("查询参数无效。"),
                cancellationToken)),
            "Dashboard" => JsonPayload(await repo.GetDashboardAsync(cancellationToken)),
            _ => new ResponseEnvelope(false, $"未知操作: {request.Action}", null)
        };
    }

    private ResponseEnvelope JsonPayload<T>(T payload) => new(true, "OK", JsonSerializer.SerializeToElement(payload, _jsonOptions));

    public async ValueTask DisposeAsync()
    {
        // 释放服务端资源。StopAsync 负责停止监听并等待客户端任务结束。
        await StopAsync();
        _cts.Dispose();
        _gate.Dispose();
    }
}
