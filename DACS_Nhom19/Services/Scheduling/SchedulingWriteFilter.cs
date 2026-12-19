using DACS_Nhom19.Data;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace DACS_Nhom19.Services.Scheduling;

public sealed class SchedulingWriteFilter : IAsyncActionFilter
{
    private readonly ApplicationDbContext _db;
    private readonly ShiftSchedulingService _scheduling;

    private static readonly HashSet<string> ProtectedControllers =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "DangKyCa",
            "PhanCongCa",
            "CaLam",
            "NhanVien"
        };

    public SchedulingWriteFilter(
        ApplicationDbContext db,
        ShiftSchedulingService scheduling)
    {
        _db = db;
        _scheduling = scheduling;
    }

    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        string controllerName =
            context.RouteData.Values["controller"]?.ToString()
            ?? "";

        bool isProtectedWrite =
            HttpMethods.IsPost(context.HttpContext.Request.Method) &&
            ProtectedControllers.Contains(controllerName);

        if (!isProtectedWrite)
        {
            await next();
            return;
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

        // Các thao tác ghi lịch trong ứng dụng phải dùng chung
        // đúng tên tài nguyên khóa này.
        // SQLite acquires its write lock through the serializable transaction.
        // sp_getapplock is specific to SQL Server.
        if (_db.Database.IsSqlServer())
            await _db.Database.ExecuteSqlRawAsync(
            """
            DECLARE @LockResult int;

            EXEC @LockResult = sys.sp_getapplock
                @Resource = N'DACN_Scheduling_Write',
                @LockMode = N'Exclusive',
                @LockOwner = N'Transaction',
                @LockTimeout = 10000;

            IF @LockResult < 0
            BEGIN
                THROW 51001,
                    N'Lịch làm đang được cập nhật. Vui lòng thử lại.',
                    1;
            END;
            """);

        var executed = await next();

        // Nếu action lỗi hoặc dữ liệu form không hợp lệ,
        // transaction sẽ rollback khi được dispose.
        if (executed.Exception != null ||
            executed.Canceled ||
            !context.ModelState.IsValid)
        {
            return;
        }

        // Cập nhật trạng thái đăng ký, rồi xét người đang chờ.
        await _scheduling.SynchronizeAndProcessAsync();

        await transaction.CommitAsync();
    }
}
