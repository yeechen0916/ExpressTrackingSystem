using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ExpressTracking.Shared;

namespace ExpressTracking.Client;

// 客户端侧 TCP 通信封装类。
// MainForm 不直接操作 TcpClient，而是通过这个类发送业务请求并接收服务端响应。
public sealed class TrackingTcpClient : IAsyncDisposable
{
    private TcpClient? _client;
    private NetworkStream? _stream;
    private StreamReader? _reader;
    private StreamWriter? _writer;
    // 一个 TCP 连接上的读写必须按顺序执行。
    // 如果多个按钮同时发请求，SemaphoreSlim 可以避免请求和响应交叉导致解析错乱。
    private readonly SemaphoreSlim _sync = new(1, 1);
    private readonly JsonSerializerOptions _jsonOptions;

    public TrackingTcpClient()
    {
        // 客户端和服务端都使用同一套 JSON 配置，保证枚举和属性名能正确序列化/反序列化。
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };
        _jsonOptions.Converters.Add(new JsonStringEnumConverter());
    }

    public bool IsConnected => _client?.Connected == true;

    public async Task ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        // 已连接时直接返回，避免重复创建 Socket。
        if (IsConnected)
        {
            return;
        }

        _client = new TcpClient();
        await _client.ConnectAsync(host, port, cancellationToken);
        _stream = _client.GetStream();

        // 使用 UTF-8 文本流，每个请求和响应都以一行 JSON 表示。
        _reader = new StreamReader(_stream, Encoding.UTF8, leaveOpen: true);
        _writer = new StreamWriter(_stream, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };
    }

    public async Task<T> SendAsync<T>(string action, object payload, OperatorRole role, CancellationToken cancellationToken = default)
    {
        // SendAsync 是给业务代码用的泛型方法：它会检查成功状态，并把 Payload 转成指定 DTO。
        var response = await SendRawAsync(action, payload, role, cancellationToken);
        if (!response.Success)
        {
            throw new InvalidOperationException(response.Message);
        }

        if (response.Payload is null)
        {
            throw new InvalidOperationException("服务器未返回数据。");
        }

        return JsonSerializer.Deserialize<T>(response.Payload.Value.GetRawText(), _jsonOptions)
               ?? throw new InvalidOperationException("数据解析失败。");
    }

    public async Task<ResponseEnvelope> SendRawAsync(string action, object payload, OperatorRole role, CancellationToken cancellationToken = default)
    {
        // 发送前先检查连接状态，避免空引用或向已断开的 Socket 写入。
        if (!IsConnected || _writer is null || _reader is null)
        {
            throw new InvalidOperationException("尚未连接到服务器。");
        }

        await _sync.WaitAsync(cancellationToken);
        try
        {
            // 统一包装请求：Action 决定服务端调用哪个业务方法，Payload 保存具体请求参数。
            var envelope = new RequestEnvelope(action, role.ToString(), JsonSerializer.SerializeToElement(payload, _jsonOptions));

            // WriteLineAsync 会在 JSON 末尾写入换行符；服务端用 ReadLineAsync 按行读取。
            await _writer.WriteLineAsync(JsonSerializer.Serialize(envelope, _jsonOptions));
            var line = await _reader.ReadLineAsync(cancellationToken);
            if (line is null)
            {
                throw new IOException("服务器已断开连接。");
            }

            // 服务端返回的也是 ResponseEnvelope，客户端拿到后再由 SendAsync 转成具体 DTO。
            return JsonSerializer.Deserialize<ResponseEnvelope>(line, _jsonOptions)
                   ?? throw new IOException("响应解析失败。");
        }
        finally
        {
            _sync.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        // 释放网络相关对象并清空字段。这里不释放 _sync，因为断开后还可能重新连接复用本对象。
        _writer?.Dispose();
        _reader?.Dispose();
        _stream?.Dispose();
        _client?.Close();
        _writer = null;
        _reader = null;
        _stream = null;
        _client = null;
        await ValueTask.CompletedTask;
    }
}
