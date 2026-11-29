using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shared.Contracts.Entities;

namespace Shared.Data;

/// <summary>
/// Khởi tạo migration và seed dữ liệu mẫu cho sinh viên và bài tập.
/// </summary>
public static class SeedData
{
    private static readonly DateTimeOffset BaseTime = new(2026, 11, 27, 0, 0, 0, TimeSpan.Zero);

    public static IReadOnlyList<Student> DefaultStudents { get; } =
    [
        new Student
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111101"),
            StudentCode = "SV001",
            FullName = "Nguyễn Văn An",
            Email = "an.nv@student.edu.vn",
            CreatedAt = BaseTime
        },
        new Student
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111102"),
            StudentCode = "SV002",
            FullName = "Trần Thị Bình",
            Email = "binh.tt@student.edu.vn",
            CreatedAt = BaseTime
        },
        new Student
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111103"),
            StudentCode = "SV003",
            FullName = "Lê Hoàng Cường",
            Email = "cuong.lh@student.edu.vn",
            CreatedAt = BaseTime
        }
    ];

    public static IReadOnlyList<Assignment> DefaultAssignments { get; } =
    [
        new Assignment
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222201"),
            Title = "Bài tập 1: Kiến trúc Message Queue với RabbitMQ",
            Description = "Trình bày cơ chế hoạt động của Exchange, Queue, Routing Key và Manual Ack trong RabbitMQ.",
            MaxScore = 10.00m,
            GradingRule = "minLength:80;keywords:exchange,queue,routing key,ack",
            DueDate = BaseTime.AddDays(14),
            CreatedAt = BaseTime
        },
        new Assignment
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222202"),
            Title = "Bài tập 2: Xử lý bất đồng bộ với Worker Service",
            Description = "Giải thích lợi ích của việc tách API tiếp nhận khỏi Worker xử lý nền và cách đảm bảo Idempotency.",
            MaxScore = 10.00m,
            GradingRule = "minLength:100;keywords:worker,async,idempotency,retry",
            DueDate = BaseTime.AddDays(21),
            CreatedAt = BaseTime.AddMinutes(1)
        },
        new Assignment
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222203"),
            Title = "Bài tập 3: Thông báo Realtime bằng SignalR",
            Description = "Thiết kế luồng đẩy thông báo chấm điểm theo từng sinh viên bằng SignalR Group.",
            MaxScore = 10.00m,
            GradingRule = "minLength:60;keywords:signalr,hub,group,realtime",
            DueDate = BaseTime.AddDays(28),
            CreatedAt = BaseTime.AddMinutes(2)
        }
    ];

    public static async Task InitializeDatabaseAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (db.Database.IsRelational())
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        await EnsureSeededAsync(db, cancellationToken);
    }

    public static async Task EnsureSeededAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        var changed = false;

        if (!await db.Students.AnyAsync(cancellationToken))
        {
            await db.Students.AddRangeAsync(DefaultStudents, cancellationToken);
            changed = true;
        }

        if (!await db.Assignments.AnyAsync(cancellationToken))
        {
            await db.Assignments.AddRangeAsync(DefaultAssignments, cancellationToken);
            changed = true;
        }

        if (changed)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
