using Dapper;
using Microsoft.Data.SqlClient;

namespace FitnessClub;

public sealed class ClubDatabase(string connectionString)
{
    public static ClubDatabase ForApplication(string? connectionString)
    {
        const string local = "Server=.;Database=TeloMechty;Integrated Security=True;Encrypt=True;TrustServerCertificate=True";
        return new ClubDatabase(connectionString ?? local);
    }

    static ClubDatabase()
    {
        SqlMapper.AddTypeMap(typeof(DateTime), System.Data.DbType.DateTime2);
        SqlMapper.AddTypeMap(typeof(DateTime?), System.Data.DbType.DateTime2);
    }

    public async Task<SqlConnection> OpenAsync()
    {
        var connection = new SqlConnection(connectionString);
        try { await connection.OpenAsync(); return connection; }
        catch { await connection.DisposeAsync(); throw; }
    }

    public async Task InitializeAsync()
    {
        var settings = new SqlConnectionStringBuilder(connectionString);
        string database = settings.InitialCatalog;
        if (string.IsNullOrWhiteSpace(database)) throw new InvalidOperationException("Укажите имя базы данных.");
        settings.InitialCatalog = "master";
        await using (var master = new SqlConnection(settings.ConnectionString))
        {
            await master.ExecuteAsync("""
                IF DB_ID(@database) IS NULL
                BEGIN
                    DECLARE @sql nvarchar(max) = N'CREATE DATABASE ' + QUOTENAME(@database);
                    EXEC (@sql);
                END
                """, new { database });
        }

        await using var db = await OpenAsync();
        await RunScript(db, "schema.sql");
    }

    private static async Task RunScript(SqlConnection db, string file, object? parameters = null)
    {
        var assembly = typeof(ClubDatabase).Assembly;
        using var stream = assembly.GetManifestResourceStream("FitnessClub.Data.Database." + file)!;
        using var reader = new StreamReader(stream);
        await db.ExecuteAsync(await reader.ReadToEndAsync(), parameters);
    }
}
