using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebApp.Data;
using WebApp.Models;

namespace WebApp.Services;

internal static class VenueSchedule
{
    public static IQueryable<VenueSlot> Overlapping(
        IQueryable<VenueSlot> slots, DateTime startTime, DateTime endTime) =>
        slots.Where(slot => slot.StartTime < endTime && slot.EndTime > startTime);

    public static async Task<ServiceResult> WriteAsync(ApplicationDbContext context, Func<Task<ServiceResult>> write)
    {
        // 同一資料庫的排程寫入共用交易鎖，查詢衝突後才寫入，避免平行請求同時通過檢查。
        await using var transaction = await context.Database.BeginTransactionAsync();
        try
        {
            await context.Database.ExecuteSqlRawAsync("""
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock @Resource = N'NKUST.VenueSchedule',
                    @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
                IF @result < 0 THROW 51020, N'無法取得場地排程交易鎖。', 1;
                """);
        }
        catch (SqlException error) when (error.Number == 51020)
        {
            return new ServiceResult(false, "目前有其他場地或帳號操作正在處理，請稍後再試。");
        }

        var result = await write();
        if (result.Success) await transaction.CommitAsync();
        return result;
    }
}
