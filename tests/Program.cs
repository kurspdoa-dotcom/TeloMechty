using System.Diagnostics;
using Dapper;
using Microsoft.Data.SqlClient;
using FitnessClub;

static void Check(bool success)
{
    if (!success) throw new Exception("Unexpected result");
}
static async Task Denied(Func<Task> action, int sql = 0)
{
    try { await action(); }
    catch (InputError) when (sql == 0) { return; }
    catch (SqlException e) when (e.Number == sql || sql == 2627 && e.Number == 2601) { return; }
    throw new Exception("Expected rejection");
}

string name = "FitnessClubTest_" + Guid.NewGuid().ToString("N");
var options = new SqlConnectionStringBuilder
{
    DataSource = args.FirstOrDefault() ?? ".", IntegratedSecurity = true,
    TrustServerCertificate = true, InitialCatalog = "master", Pooling = false
};
await using var master = new SqlConnection(options.ConnectionString);
await master.OpenAsync();
options.InitialCatalog = name;
var db = new ClubDatabase(options.ConnectionString);
var admin = new ClubService(db);
var guest = new ClubService(db);
var client = new ClubService(db);
string password = Guid.NewGuid().ToString("N");
const string email = "admin@example.test";
try
{
    await db.InitializeAsync();
    await ClubService.CreateAdministrator(db, email, password);
    await db.InitializeAsync();
    Check(await ClubService.HasAdministrator(db));
    await Denied(() => ClubService.CreateAdministrator(db, "other@example.test", password));
    await admin.SignIn(new(email, password));
    await Denied(() => guest.ListClients());
    var profile = new Profile("Тестовая", "Анна", null, "+79001234567", null, new(2000,1,1));
    int id = (await admin.Create(profile)).Id;
    var day = new DateTime(2026,11,1);
    var first = DateOnly.FromDateTime(day);
    await admin.RecordVisit(id, new(day.AddHours(8.5), 500m));
    Check(await admin.Report(first,first) == new Attendance(1,1,0,1));
    await admin.AddMembership(id, new(day.AddDays(1),day.AddDays(2),2500m));
    await admin.RecordVisit(id, new(day.AddDays(1), null));
    await admin.RecordVisit(id, new(day.AddDays(3).AddMilliseconds(-1),null));
    Check(await admin.Report(first.AddDays(1),first.AddDays(2)) == new Attendance(2,1,2,0));
    await Denied(() => admin.RecordVisit(id, new(day.AddDays(3),null)));
    var card = await admin.Read(id);
    Check(card.Visits.Count == 3 && card.Memberships.Count == 1 &&
        card.Visits.Max(v => v.VisitedAt) == day.AddDays(3).AddSeconds(-1));
    await Denied(() => admin.Delete(id),547);
    var other = profile with { LastName = "Другая", Email = "anna@example.test" };
    int second = (await guest.Register(new(other,password))).Id;
    Check(second != id);
    await Denied(() => guest.Register(new(other,password)),2627);
    Check((await admin.ListClients()).Count == 2);
    await client.SignIn(new(other.Email,password));
    Check((await client.Read(second)).Client.Id == second);
    await Denied(() => client.Read(id));
    await Denied(() => client.ListClients());
    await Denied(() => client.Delete(second));
    await Denied(() => client.Report(first, first));
    await Denied(() => client.RecordVisit(second, new(day, 100m)));
    client.SignOut();
    await Denied(() => client.Read(second));
    await admin.Update(second,other with { LastName = "Обновленная" });
    Check((await admin.ListClients()).Single(c => c.Id == second).LastName == "Обновленная");
    await admin.Delete(second);
    var link = await admin.GenerateLinkCode(id);
    await Denied(() => guest.Register(new(other,password,"000000")));
    Check((await guest.Register(new(other,password,link.Code))).Id == id);
    await client.SignIn(new(other.Email,password));
    Check((await client.Read(id)).Visits.Count == 3);
    await Denied(() => guest.Register(new(other,password,link.Code)));
    Console.WriteLine("OK roles, transactions, visits, report, registration, link");
    if (args.Contains("--desktop"))
    {
        var tests = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../.."));
        var exe = Path.GetFullPath(Path.Combine(tests,"../src/FitnessClub.Client/bin/Debug/net10.0-windows/FitnessClub.Client.exe"));
        var info = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false, RedirectStandardInput = true,
            ArgumentList = { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(tests,"DesktopSmoke.ps1"), exe, options.ConnectionString, email }
        };
        using var child = Process.Start(info)!;
        child.StandardInput.WriteLine(password);
        child.StandardInput.Close();
        await child.WaitForExitAsync();
        Check(child.ExitCode == 0);
        var row = (await admin.ListClients()).Single(c => c.Phone.EndsWith("0000088"));
        Check((await admin.Read(row.Id)).Visits.Single().SinglePrice == 350.50m);
        Console.WriteLine("OK WPF 350.50");
    }
}
finally
{
    await master.ExecuteAsync($"DROP DATABASE IF EXISTS [{name}]");
}
