using ExpressTracking.Shared;
using Microsoft.EntityFrameworkCore;

namespace ExpressTracking.Data;

// 数据库启动辅助类。服务端启动时会调用这里，确保 SQLite 文件和表结构已经准备好。
public static class DatabaseBootstrapper
{
    public static async Task<DbContextOptions<TrackingDbContext>> CreateAndMigrateAsync(string databasePath, CancellationToken cancellationToken = default)
    {
        // SQLite 数据库是一个本地文件；先创建目录，避免后面连接数据库时报路径不存在。
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);

        // DbContextOptions 保存数据库连接配置，后续每次处理客户端请求时都会复用这份配置创建 DbContext。
        var options = new DbContextOptionsBuilder<TrackingDbContext>()
            .UseSqlite($"Data Source={databasePath}")
            .Options;

        await using var db = new TrackingDbContext(options);

        // EnsureCreatedAsync 会根据实体模型自动建表，适合课程实验和小型演示项目。
        await db.Database.EnsureCreatedAsync(cancellationToken);

        // 如果数据库是空的，写入一条演示数据，方便第一次运行时直接查询和展示。
        if (!await db.Shipments.AnyAsync(cancellationToken))
        {
            var now = DateTime.Now;
            db.Shipments.Add(new Shipment
            {
                TrackingNumber = "ET202606040001",
                SenderName = "示例发件人",
                SenderPhone = "13800000000",
                ReceiverName = "示例收件人",
                ReceiverPhone = "13900000000",
                Origin = "上海分拨中心",
                Destination = "北京朝阳站",
                CurrentLocation = "上海分拨中心",
                Remark = "系统预置演示数据",
                Status = ShipmentStatus.InTransit,
                CreatedAt = now,
                LastUpdatedAt = now,
                Nodes =
                [
                    new ShipmentNode
                    {
                        Sequence = 1,
                        NodeName = "快递录入",
                        Detail = "示例运单已创建",
                        OperatorName = "System",
                        NodeTime = now.AddHours(-5)
                    },
                    new ShipmentNode
                    {
                        Sequence = 2,
                        NodeName = "干线运输",
                        Detail = "已出发，运输中",
                        OperatorName = "System",
                        NodeTime = now.AddHours(-2)
                    }
                ],
                Records =
                [
                    new TrackingRecord
                    {
                        RecordType = "Seed",
                        Content = "初始化演示数据",
                        CreatedAt = now.AddHours(-5)
                    }
                ]
            });

            await db.SaveChangesAsync(cancellationToken);
        }

        return options;
    }
}
