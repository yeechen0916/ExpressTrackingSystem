using ExpressTracking.Shared;
using Microsoft.EntityFrameworkCore;

namespace ExpressTracking.Data;

// Repository 是数据访问和业务规则的集中位置。
// 服务端收到请求后不会直接操作 DbContext，而是调用这里的方法完成具体业务。
public sealed class TrackingRepository
{
    private readonly TrackingDbContext _db;

    public TrackingRepository(TrackingDbContext db)
    {
        _db = db;
    }

    public async Task<ShipmentSummaryDto> CreateShipmentAsync(ShipmentCreateRequest request, string role, CancellationToken cancellationToken = default)
    {
        // 运单号是业务唯一标识。建单前先检查，避免同一个运单号被重复录入。
        var exists = await _db.Shipments.AnyAsync(x => x.TrackingNumber == request.TrackingNumber, cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException($"运单号 {request.TrackingNumber} 已存在。");
        }

        var now = DateTime.Now;

        // 创建快递主表数据。Trim() 用来去掉用户输入前后的空格。
        var shipment = new Shipment
        {
            TrackingNumber = request.TrackingNumber.Trim(),
            SenderName = request.SenderName.Trim(),
            SenderPhone = request.SenderPhone.Trim(),
            ReceiverName = request.ReceiverName.Trim(),
            ReceiverPhone = request.ReceiverPhone.Trim(),
            Origin = request.Origin.Trim(),
            Destination = request.Destination.Trim(),
            CurrentLocation = request.Origin.Trim(),
            Remark = request.Remark.Trim(),
            Status = ShipmentStatus.Registered,
            CreatedAt = now,
            LastUpdatedAt = now
        };

        // 建单成功后，自动生成第一条物流节点，表示这张运单已经进入系统。
        shipment.Nodes.Add(new ShipmentNode
        {
            Sequence = 1,
            NodeName = "快递录入",
            Detail = $"由 {role} 完成建单",
            OperatorName = role,
            NodeTime = now
        });

        // 同时写入一条操作记录，方便在“物流记录”页面查看历史动作。
        shipment.Records.Add(new TrackingRecord
        {
            RecordType = "Create",
            Content = $"运单 {shipment.TrackingNumber} 已录入，起点 {shipment.Origin}，终点 {shipment.Destination}",
            CreatedAt = now
        });

        _db.Shipments.Add(shipment);
        // SaveChangesAsync 会一次性保存主表、节点表和记录表，EF Core 会自动处理外键。
        await _db.SaveChangesAsync(cancellationToken);
        return await MapShipmentAsync(shipment.TrackingNumber, cancellationToken) ?? throw new InvalidOperationException("创建后读取失败。");
    }

    public async Task<ShipmentSummaryDto> UpdateNodeAsync(ShipmentNodeUpdateRequest request, string role, CancellationToken cancellationToken = default)
    {
        // 更新节点时要把 Nodes 和 Records 一起 Include 进来，因为后面会追加新节点和新记录。
        var shipment = await _db.Shipments
            .Include(x => x.Nodes)
            .Include(x => x.Records)
            .FirstOrDefaultAsync(x => x.TrackingNumber == request.TrackingNumber, cancellationToken)
            ?? throw new InvalidOperationException($"未找到运单 {request.TrackingNumber}。");

        var now = DateTime.Now;
        // Sequence 用来控制物流时间线的展示顺序，新节点排在已有节点之后。
        var sequence = shipment.Nodes.Count == 0 ? 1 : shipment.Nodes.Max(x => x.Sequence) + 1;
        shipment.Nodes.Add(new ShipmentNode
        {
            Sequence = sequence,
            NodeName = request.NodeName.Trim(),
            Detail = request.Detail.Trim(),
            OperatorName = request.OperatorName.Trim().Length == 0 ? role : request.OperatorName.Trim(),
            NodeTime = now
        });

        // 当前地点、最后更新时间和业务状态都随着最新节点一起变化。
        shipment.CurrentLocation = request.NodeName.Trim();
        shipment.LastUpdatedAt = now;
        shipment.Status = ResolveStatus(request.NodeName, request.Detail, shipment.Status);

        // 记录本次节点更新，后续可以在操作记录列表里看到。
        shipment.Records.Add(new TrackingRecord
        {
            RecordType = "NodeUpdate",
            Content = $"{request.NodeName.Trim()} - {request.Detail.Trim()}",
            CreatedAt = now
        });

        await _db.SaveChangesAsync(cancellationToken);
        return await MapShipmentAsync(shipment.TrackingNumber, cancellationToken) ?? throw new InvalidOperationException("更新后读取失败。");
    }

    public async Task<ShipmentSummaryDto?> QueryShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        // 查询快递详情时复用统一映射方法，保证返回给客户端的数据结构一致。
        return await MapShipmentAsync(trackingNumber, cancellationToken);
    }

    public async Task<IReadOnlyList<TrackingRecordDto>> ListRecordsAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        // 先通过运单号找到主表 Id，再用 ShipmentId 查询对应的操作记录。
        var shipment = await _db.Shipments
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TrackingNumber == trackingNumber, cancellationToken)
            ?? throw new InvalidOperationException($"未找到运单 {trackingNumber}。");

        return await _db.TrackingRecords
            .Where(x => x.ShipmentId == shipment.Id)
            // 最新记录排在最前面，便于用户看到最近发生的操作。
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new TrackingRecordDto(x.Id, x.RecordType, x.Content, x.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<SimpleStatusDto> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.Now;
        // 首页概览不需要查出所有运单，只做 Count 统计，减少数据库读取量。
        var total = await _db.Shipments.CountAsync(cancellationToken);
        var inTransit = await _db.Shipments.CountAsync(x => x.Status == ShipmentStatus.InTransit || x.Status == ShipmentStatus.Arrived, cancellationToken);
        var delivered = await _db.Shipments.CountAsync(x => x.Status == ShipmentStatus.Delivered, cancellationToken);
        var exception = await _db.Shipments.CountAsync(x => x.Status == ShipmentStatus.Exception, cancellationToken);
        return new SimpleStatusDto(total, inTransit, delivered, exception, now);
    }

    private async Task<ShipmentSummaryDto?> MapShipmentAsync(string trackingNumber, CancellationToken cancellationToken)
    {
        // AsNoTracking 表示只读查询，不需要 EF Core 跟踪实体变化，查询更轻量。
        var shipment = await _db.Shipments
            .Include(x => x.Nodes)
            .Include(x => x.Records)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TrackingNumber == trackingNumber, cancellationToken);

        if (shipment is null)
        {
            return null;
        }

        // 这里把数据库实体转换成 DTO，客户端只拿需要展示的数据，不直接依赖数据库实体类。
        return new ShipmentSummaryDto(
            shipment.Id,
            shipment.TrackingNumber,
            shipment.SenderName,
            shipment.SenderPhone,
            shipment.ReceiverName,
            shipment.ReceiverPhone,
            shipment.Origin,
            shipment.Destination,
            shipment.CurrentLocation,
            shipment.Remark,
            shipment.Status,
            shipment.CreatedAt,
            shipment.LastUpdatedAt,
            shipment.Nodes
                .OrderBy(x => x.Sequence)
                .Select(x => new TrackingNodeDto(x.Sequence, x.NodeName, x.Detail, x.OperatorName, x.NodeTime))
                .ToList(),
            shipment.Records
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => new TrackingRecordDto(x.Id, x.RecordType, x.Content, x.CreatedAt))
                .ToList());
    }

    private static ShipmentStatus ResolveStatus(string nodeName, string detail, ShipmentStatus current)
    {
        // 简单根据节点名称和描述中的关键词推断状态，适合实验项目演示自动状态流转。
        var combined = $"{nodeName} {detail}";
        if (combined.Contains("签收", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("送达", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("已派送", StringComparison.OrdinalIgnoreCase))
        {
            return ShipmentStatus.Delivered;
        }

        if (combined.Contains("异常", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("退回", StringComparison.OrdinalIgnoreCase))
        {
            return ShipmentStatus.Exception;
        }

        if (current == ShipmentStatus.Registered)
        {
            return ShipmentStatus.InTransit;
        }

        return current;
    }
}
