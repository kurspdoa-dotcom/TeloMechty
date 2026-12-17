using Dapper;
using Microsoft.AspNetCore.Identity;

namespace FitnessClub;

public sealed partial class ClubService
{
    private static readonly PasswordHasher<string> Hasher = new();

    private sealed record Account(string LoginEmail, string PasswordHash, string Role, int? ClientId);

    public async Task<Session> SignIn(Login login)
    {
        SignOut();
        string email = Input.Email(login.Email);
        await using var db = await database.OpenAsync();
        var account = await db.QuerySingleOrDefaultAsync<Account>("""
            SELECT login_email LoginEmail, password_hash PasswordHash, role Role, client_id ClientId
            FROM dbo.users WHERE login_email=@email
            """, new { email });
        if (account == null || string.IsNullOrEmpty(login.Password) || login.Password.Length > 128 ||
            Hasher.VerifyHashedPassword(email, account.PasswordHash, login.Password) == PasswordVerificationResult.Failed)
            throw new InputError("Password", "Проверьте электронную почту и пароль.");

        return session = new Session(account.Role, account.ClientId);
    }

    public async Task<NewId> Register(Registration request)
    {
        var profile = Input.Profile(request.Profile, true);
        var hash = Hasher.HashPassword(profile.Email!, Input.Password(request.Password));
        await using var db = await database.OpenAsync();
        using var transaction = db.BeginTransaction();
        string? linkCode = string.IsNullOrWhiteSpace(request.LinkCode) ? null : request.LinkCode.Trim();
        int id;
        if (linkCode != null)
        {
            var codeRow = await db.QueryFirstOrDefaultAsync<(int CodeId, int ClientId)>("""
                SELECT TOP(1) code_id CodeId, client_id ClientId
                FROM dbo.link_codes
                WHERE code = @linkCode AND used = 0 AND expires_at > GETDATE()
                ORDER BY code_id DESC
                """, new { linkCode }, transaction);
            if (codeRow == default)
                throw new InputError("LinkCode", "Код привязки недействителен или срок его действия истек.");
            id = codeRow.ClientId;
            bool linked = await db.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.users WHERE client_id=@id", new { id }, transaction) > 0;
            if (linked)
                throw new InputError("LinkCode", "К этой карточке уже привязана учетная запись.");
            var parameters = new DynamicParameters(profile);
            parameters.Add("id", id);
            await db.ExecuteAsync("""
                UPDATE dbo.clients SET last_name=@LastName,first_name=@FirstName,middle_name=@MiddleName,
                    phone=@Phone,email=@Email,birth_date=@BirthDate WHERE client_id=@id
                """, parameters, transaction);
            await db.ExecuteAsync(
                "UPDATE dbo.link_codes SET used=1 WHERE code_id=@CodeId",
                new { codeRow.CodeId }, transaction);
        }
        else
        {
            id = await db.ExecuteScalarAsync<int>(InsertSql, profile, transaction);
        }
        await db.ExecuteAsync("""
            INSERT dbo.users(client_id,login_email,password_hash,role) VALUES(@id,@email,@hash,'client')
            """, new { id, profile.Email, hash }, transaction);
        transaction.Commit();
        return new NewId(id);
    }

    public static async Task<bool> HasAdministrator(ClubDatabase database)
    {
        await using var db = await database.OpenAsync();
        return await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.users WHERE role='admin'") > 0;
    }

    public static async Task CreateAdministrator(ClubDatabase database, string email, string password)
    {
        email = Input.Email(email);
        string hash = Hasher.HashPassword(email, Input.Password(password));
        await using var db = await database.OpenAsync();
        int count = await db.ExecuteAsync("""
            INSERT dbo.users(login_email,password_hash,role)
            SELECT @email,@hash,'admin'
            WHERE NOT EXISTS (SELECT 1 FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE role='admin')
            """, new { email, hash });
        if (count == 0) throw new InputError("", "Администратор уже создан.");
    }
}

