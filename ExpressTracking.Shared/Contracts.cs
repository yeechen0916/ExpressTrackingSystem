using System.Text.Json;

namespace ExpressTracking.Shared;

// 操作员角色会同时被客户端用于界面权限控制，也会被服务端用于判断请求来源。
// 当前系统没有接入真实用户表，所以角色来自登录界面的示例账号。
public enum OperatorRole
{
    Admin = 0,
    Logistics = 1,
    User = 2
}

// 快递单的业务状态。EF Core 中配置为 int 存储，避免数据库中保存较长字符串。
public enum ShipmentStatus
{
    Registered = 0,
    InTransit = 1,
    Arrived = 2,
    Delivered = 3,
    Exception = 4
}

// 客户端发给服务端的统一请求外壳。
// Action 表示要执行的业务动作，Role 表示当前登录角色，Payload 保存具体参数对象。
public sealed record RequestEnvelope(string Action, string Role, JsonElement Payload);

// 服务端返回给客户端的统一响应外壳。
// Success=false 时，Message 会直接作为错误提示显示给用户；Payload 只有成功时才有业务数据。
public sealed record ResponseEnvelope(bool Success, string Message, JsonElement? Payload);

// 新建快递单请求，对应客户端“快递录入”页面提交的表单字段。
public sealed record ShipmentCreateRequest(
    string TrackingNumber,
    string SenderName,
    string SenderPhone,
    string ReceiverName,
    string ReceiverPhone,
    string Origin,
    string Destination,
    string Remark);

// 更新物流节点请求，对应客户端“节点更新”页面提交的表单字段。
public sealed record ShipmentNodeUpdateRequest(
    string TrackingNumber,
    string NodeName,
    string Detail,
    string OperatorName);

// 查询类请求只需要运单号，查询快递详情和查询操作记录都复用这个 DTO。
public sealed record ShipmentQueryRequest(string TrackingNumber);

// 返回给客户端表格展示的单条物流节点。
public sealed record TrackingNodeDto(
    int Sequence,
    string NodeName,
    string Detail,
    string OperatorName,
    DateTime NodeTime);

// 返回给客户端表格展示的单条操作记录。
public sealed record TrackingRecordDto(
    int Id,
    string RecordType,
    string Content,
    DateTime CreatedAt);

// 快递详情的完整返回对象，包含主表信息、物流节点列表和操作记录列表。
public sealed record ShipmentSummaryDto(
    int Id,
    string TrackingNumber,
    string SenderName,
    string SenderPhone,
    string ReceiverName,
    string ReceiverPhone,
    string Origin,
    string Destination,
    string CurrentLocation,
    string Remark,
    ShipmentStatus Status,
    DateTime CreatedAt,
    DateTime LastUpdatedAt,
    IReadOnlyList<TrackingNodeDto> Nodes,
    IReadOnlyList<TrackingRecordDto> Records);

// 首页概览统计数据，用于客户端左侧“系统概览”区域。
public sealed record SimpleStatusDto(
    int TotalShipments,
    int InTransitCount,
    int DeliveredCount,
    int ExceptionCount,
    DateTime ServerTime);
