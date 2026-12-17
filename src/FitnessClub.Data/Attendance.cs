using System.Data;
using Dapper;

namespace FitnessClub;

public sealed partial class ClubService
{
    public async Task AddMembership(int id, MembershipInput value)
    {
        RequireAdmin();
        if (value.StartDate == default) throw new InputError("StartDate", "Укажите дату начала.");
        if (value.EndDate.Date < value.StartDate.Date) throw new InputError("EndDate", "Окончание раньше начала.");
        Input.Amount(value.Price, "Price");
        await using var db = await database.OpenAsync();
        int rows = await db.ExecuteAsync("""
            INSERT dbo.subscriptions(client_id,start_date,end_date,price)
            SELECT client_id,@start,@end,@price FROM dbo.clients WHERE client_id=@id
            """, new { id, start = value.StartDate.Date, end = value.EndDate.Date, value.Price });
        if (rows != 1) throw MissingCard();
    }

    public async Task RecordVisit(int id, VisitInput value)
    {
        RequireAdmin();
        if (value.VisitedAt == default) throw new InputError("VisitedAt", "Укажите дату посещения.");
        await using var db = await database.OpenAsync();
        using var transaction = db.BeginTransaction(IsolationLevel.Serializable);
        bool exists = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.clients WHERE client_id=@id", new { id }, transaction) == 1;
        if (!exists) throw MissingCard();
        int? membership = await db.QueryFirstOrDefaultAsync<int?>("""
            SELECT TOP(1) subscription_id FROM dbo.subscriptions
            WHERE client_id=@id AND @date BETWEEN start_date AND end_date
            ORDER BY end_date,subscription_id
            """, new { id, date = value.VisitedAt.Date }, transaction);
        var visitedAt = value.VisitedAt.AddTicks(-(value.VisitedAt.Ticks % TimeSpan.TicksPerSecond));
        decimal? price = membership.HasValue ? null : value.SinglePrice;
        if (!membership.HasValue) Input.Amount(price, "SinglePrice");
        await db.ExecuteAsync("""
            INSERT dbo.visits(client_id,subscription_id,visited_at,single_price)
            VALUES(@id,@membership,@VisitedAt,@price)
            """, new { id, membership, visitedAt, price }, transaction);
        transaction.Commit();
    }

    public async Task<Attendance> Report(DateOnly from, DateOnly to)
    {
        RequireAdmin();
        if (to < from) throw new InputError("EndDate", "Конец периода раньше начала.");
        await using var db = await database.OpenAsync();
        var report = await db.QuerySingleAsync<Attendance>("""
            SELECT COUNT(*) Total,COUNT(DISTINCT client_id) UniqueClients,
                COUNT(subscription_id) Subscribers,COUNT(single_price) Singles
            FROM dbo.visits WHERE CAST(visited_at AS date) BETWEEN @start AND @end
            """, new { start = from.ToDateTime(TimeOnly.MinValue), end = to.ToDateTime(TimeOnly.MinValue) });
        return report;
    }
}

