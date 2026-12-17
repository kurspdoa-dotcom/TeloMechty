namespace FitnessClub;

public record Profile(string LastName, string FirstName, string? MiddleName, string Phone, string? Email, DateTime? BirthDate);
public record Registration(Profile Profile, string Password, string? LinkCode = null);
public record Login(string Email, string Password);
public record Session(string Role, int? ClientId);
public record MembershipInput(DateTime StartDate, DateTime EndDate, decimal Price);
public record VisitInput(DateTime VisitedAt, decimal? SinglePrice);
public record NewId(int Id);
public record LinkCodeResult(string Code, DateTime ExpiresAt);

public class ClientRow
{
    public int Id { get; set; }
    public string LastName { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string? MiddleName { get; set; }
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public DateTime? BirthDate { get; set; }
    public string Status { get; set; } = "";
    public bool HasAccount { get; set; }
    public string FullName => string.Join(" ", new[] { LastName, FirstName, MiddleName }.Where(s => !string.IsNullOrWhiteSpace(s)));
}

public record Membership(DateTime StartDate, DateTime EndDate, decimal Price);
public record Visit(DateTime VisitedAt, int? SubscriptionId, decimal? SinglePrice)
{
    public string Kind => SubscriptionId.HasValue ? "По абонементу" : "Разовое";
}
public record Card(ClientRow Client, List<Membership> Memberships, List<Visit> Visits);
public record Attendance(int Total, int UniqueClients, int Subscribers, int Singles);

