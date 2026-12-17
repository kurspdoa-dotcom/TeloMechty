using Dapper;

namespace FitnessClub;

public sealed partial class ClubService
{
    internal const string InsertSql = """
        INSERT dbo.clients(last_name,first_name,middle_name,phone,email,birth_date)
        OUTPUT inserted.client_id VALUES(@LastName,@FirstName,@MiddleName,@Phone,@Email,@BirthDate)
        """;

    private const string SelectClients = """
        SELECT c.client_id Id,c.last_name LastName,c.first_name FirstName,c.middle_name MiddleName,
            c.phone Phone,c.email Email,c.birth_date BirthDate,
            CAST(CASE WHEN u.user_id IS NULL THEN 0 ELSE 1 END AS bit) HasAccount,
            CASE WHEN EXISTS (SELECT 1 FROM dbo.subscriptions s WHERE s.client_id=c.client_id
                      AND CAST(GETDATE() AS date) BETWEEN s.start_date AND s.end_date) THEN N'Действует'
                 WHEN EXISTS (SELECT 1 FROM dbo.subscriptions s WHERE s.client_id=c.client_id
                      AND s.start_date>CAST(GETDATE() AS date)) THEN N'Ожидает начала'
                 WHEN EXISTS (SELECT 1 FROM dbo.subscriptions s WHERE s.client_id=c.client_id) THEN N'Истек'
                 ELSE N'Отсутствует' END Status
        FROM dbo.clients c LEFT JOIN dbo.users u ON u.client_id=c.client_id
        """;

    public async Task<List<ClientRow>> ListClients()
    {
        RequireAdmin();
        await using var db = await database.OpenAsync();
        return (await db.QueryAsync<ClientRow>(
            SelectClients + " ORDER BY c.last_name,c.first_name,c.client_id")).ToList();
    }

    public async Task<NewId> Create(Profile input)
    {
        RequireAdmin();
        var profile = Input.Profile(input);
        await using var db = await database.OpenAsync();
        return new NewId(await db.ExecuteScalarAsync<int>(InsertSql, profile));
    }

    public async Task Delete(int id)
    {
        RequireAdmin();
        await using var db = await database.OpenAsync();
        if (await db.ExecuteAsync("DELETE dbo.clients WHERE client_id=@id", new { id }) != 1)
            throw MissingCard();
    }

    public async Task<Card> Read(int id)
    {
        if (session?.Role != "admin" &&
            (session?.Role != "client" || session.ClientId != id))
            throw new InputError("", "Нет доступа к этой карточке.");
        await using var db = await database.OpenAsync();
        using var rows = await db.QueryMultipleAsync(SelectClients + " " + """
             WHERE c.client_id=@id;
            SELECT start_date StartDate,end_date EndDate,price Price FROM dbo.subscriptions
            WHERE client_id=@id ORDER BY start_date DESC,subscription_id DESC;
            SELECT visited_at VisitedAt,subscription_id SubscriptionId,single_price SinglePrice FROM dbo.visits
            WHERE client_id=@id ORDER BY visited_at DESC,visit_id DESC;
            """, new { id });
        var client = await rows.ReadSingleOrDefaultAsync<ClientRow>();
        if (client == null) throw MissingCard();
        return new Card(client, (await rows.ReadAsync<Membership>()).ToList(), (await rows.ReadAsync<Visit>()).ToList());
    }

    public async Task Update(int id, Profile input)
    {
        RequireAdmin();
        var profile = Input.Profile(input);
        await using var db = await database.OpenAsync();
        using var transaction = db.BeginTransaction();
        var parameters = new DynamicParameters(profile);
        parameters.Add("id", id);
        int count = await db.ExecuteAsync("""
            UPDATE dbo.clients SET last_name=@LastName,first_name=@FirstName,middle_name=@MiddleName,
                phone=@Phone,email=@Email,birth_date=@BirthDate WHERE client_id=@id
            """, parameters, transaction);
        if (count == 0) throw MissingCard();
        bool linked = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.users WHERE client_id=@id", new { id }, transaction) != 0;
        if (linked && profile.Email == null) throw new InputError("Email", "Для входа клиента требуется почта.");
        if (linked) await db.ExecuteAsync("UPDATE dbo.users SET login_email=@Email WHERE client_id=@id", parameters, transaction);
        transaction.Commit();
    }

    public async Task<LinkCodeResult> GenerateLinkCode(int id)
    {
        RequireAdmin();
        await using var db = await database.OpenAsync();
        bool exists = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.clients WHERE client_id=@id", new { id }) == 1;
        if (!exists) throw MissingCard();
        bool hasAccount = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.users WHERE client_id=@id", new { id }) > 0;
        if (hasAccount)
            throw new InputError("", "У клиента уже есть учётная запись.");
        string code;
        while (true)
        {
            code = Random.Shared.Next(100000, 1000000).ToString();
            bool inUse = await db.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.link_codes WHERE code=@code AND used=0 AND expires_at > GETDATE()", new { code }) > 0;
            if (!inUse) break;
        }
        await db.ExecuteAsync(
            "UPDATE dbo.link_codes SET used=1 WHERE client_id=@id AND used=0", new { id });
        var expiresAt = await db.QuerySingleAsync<DateTime>("""
            INSERT dbo.link_codes(client_id, code, expires_at)
            OUTPUT inserted.expires_at
            VALUES(@id, @code, DATEADD(hour, 48, GETDATE()))
            """, new { id, code });
        return new LinkCodeResult(code, expiresAt);
    }
}

