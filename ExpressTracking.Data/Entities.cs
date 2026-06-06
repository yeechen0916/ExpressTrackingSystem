using ExpressTracking.Shared;

namespace ExpressTracking.Data;

// 快递主表实体。一个 Shipment 表示一张快递运单，是整个业务的核心数据。
// 它和 ShipmentNode、TrackingRecord 都是一对多关系：一张运单可以有多个物流节点和多条操作记录。
public sealed class Shipment
{
    // 数据库自增主键，只在系统内部使用；对用户展示和查询时主要使用 TrackingNumber。
    public int Id { get; set; }

    // 运单号，业务上必须唯一。唯一性在 TrackingDbContext 中通过唯一索引保证。
    public string TrackingNumber { get; set; } = string.Empty;

    // 寄件人与收件人信息，用于模拟快递系统的基础业务资料。
    public string SenderName { get; set; } = string.Empty;
    public string SenderPhone { get; set; } = string.Empty;
    public string ReceiverName { get; set; } = string.Empty;
    public string ReceiverPhone { get; set; } = string.Empty;

    // 起点、终点和当前位置。CurrentLocation 会随着物流节点更新而变化。
    public string Origin { get; set; } = string.Empty;
    public string Destination { get; set; } = string.Empty;
    public string CurrentLocation { get; set; } = string.Empty;

    public string Remark { get; set; } = string.Empty;

    // 当前业务状态，例如已录入、运输中、已签收、异常等。
    public ShipmentStatus Status { get; set; }

    // CreatedAt 表示建单时间，LastUpdatedAt 表示最近一次节点更新或状态变化时间。
    public DateTime CreatedAt { get; set; }
    public DateTime LastUpdatedAt { get; set; }

    // EF Core 导航属性：通过这些集合可以从一张运单直接访问它的节点和记录。
    public List<ShipmentNode> Nodes { get; set; } = [];
    public List<TrackingRecord> Records { get; set; } = [];
}

// 物流节点表实体。每添加一次“到达分拨中心、运输中、派送中”等节点，就会产生一条记录。
public sealed class ShipmentNode
{
    public int Id { get; set; }

    // 外键，指向所属快递单 Shipment.Id。
    public int ShipmentId { get; set; }

    // 导航属性，便于 EF Core 在查询时 Include 出所属快递单。
    public Shipment? Shipment { get; set; }

    // 节点顺序，用于按时间线展示物流轨迹。
    public int Sequence { get; set; }

    public string NodeName { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string OperatorName { get; set; } = string.Empty;
    public DateTime NodeTime { get; set; }
}

// 操作记录表实体。它记录系统里发生过的建单、节点更新等动作，偏向审计日志。
public sealed class TrackingRecord
{
    public int Id { get; set; }

    // 外键，指向所属快递单 Shipment.Id。
    public int ShipmentId { get; set; }
    public Shipment? Shipment { get; set; }

    // RecordType 用于区分记录类型，例如 Create、NodeUpdate、Seed。
    public string RecordType { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
