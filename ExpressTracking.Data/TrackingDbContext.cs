using ExpressTracking.Shared;
using Microsoft.EntityFrameworkCore;

namespace ExpressTracking.Data;

// EF Core 的数据库上下文，负责把 C# 实体类映射成 SQLite 数据库表。
// Repository 不直接拼 SQL，而是通过这个 DbContext 做增删改查。
public sealed class TrackingDbContext : DbContext
{
    public TrackingDbContext(DbContextOptions<TrackingDbContext> options)
        : base(options)
    {
    }

    // DbSet 对应数据库中的表，EF Core 会根据实体类和 OnModelCreating 配置创建表结构。
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<ShipmentNode> ShipmentNodes => Set<ShipmentNode>();
    public DbSet<TrackingRecord> TrackingRecords => Set<TrackingRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Shipment>(entity =>
        {
            // 运单号是业务查询入口，设置唯一索引可以防止重复建单。
            entity.HasIndex(x => x.TrackingNumber).IsUnique();

            // 限制字符串长度，既能让表结构更清晰，也能避免用户输入过长内容。
            entity.Property(x => x.TrackingNumber).HasMaxLength(32);
            entity.Property(x => x.SenderName).HasMaxLength(64);
            entity.Property(x => x.SenderPhone).HasMaxLength(32);
            entity.Property(x => x.ReceiverName).HasMaxLength(64);
            entity.Property(x => x.ReceiverPhone).HasMaxLength(32);
            entity.Property(x => x.Origin).HasMaxLength(128);
            entity.Property(x => x.Destination).HasMaxLength(128);
            entity.Property(x => x.CurrentLocation).HasMaxLength(128);
            entity.Property(x => x.Remark).HasMaxLength(256);

            // 枚举状态在数据库中保存为 int，读取时 EF Core 会自动转换回 ShipmentStatus。
            entity.Property(x => x.Status).HasConversion<int>();

            // 一张快递单可以有多条物流节点；删除快递单时节点也一并删除，避免孤立数据。
            entity.HasMany(x => x.Nodes)
                .WithOne(x => x.Shipment)
                .HasForeignKey(x => x.ShipmentId)
                .OnDelete(DeleteBehavior.Cascade);

            // 一张快递单可以有多条操作记录；同样使用级联删除保持数据一致。
            entity.HasMany(x => x.Records)
                .WithOne(x => x.Shipment)
                .HasForeignKey(x => x.ShipmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ShipmentNode>(entity =>
        {
            entity.Property(x => x.NodeName).HasMaxLength(128);
            entity.Property(x => x.Detail).HasMaxLength(256);
            entity.Property(x => x.OperatorName).HasMaxLength(64);
        });

        modelBuilder.Entity<TrackingRecord>(entity =>
        {
            entity.Property(x => x.RecordType).HasMaxLength(64);
            entity.Property(x => x.Content).HasMaxLength(256);
        });
    }
}
