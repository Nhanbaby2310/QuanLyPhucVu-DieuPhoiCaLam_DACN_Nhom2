using DACS_Nhom19.Data;
using Microsoft.EntityFrameworkCore;

namespace DACS_Nhom19.Services.Dining;

public static class DiningWriteLock
{
    public static async Task AcquireAsync(ApplicationDbContext db)
    {
        if (!db.Database.IsSqlServer()) return;
        // Cùng khóa cho gửi phiếu và đóng bàn; tránh tranh chấp chỉ mục yêu cầu duy nhất.
        string resource = "DACN_Dining_Write";
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource={resource},
                @LockMode=N'Exclusive', @LockOwner=N'Transaction', @LockTimeout=10000;
            IF @result < 0 THROW 51300,N'Bàn đang được cập nhật. Vui lòng thử lại.',1;
            """);
    }
}
