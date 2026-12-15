namespace Mavio.Flow.Application;

public sealed record StaffAccount(Guid Id, string Email, string PasswordHash, string Role, bool Enabled);
public sealed record StaffSummary(Guid Id, string Email, string Role, bool Enabled);

public interface IStaffRepository
{
    Task<StaffAccount?> Find(string normalizedEmail, CancellationToken ct);
    Task<StaffAccount?> Find(Guid id, CancellationToken ct);
    Task<IReadOnlyList<StaffSummary>> List(CancellationToken ct);
    Task Add(StaffAccount account, CancellationToken ct);
    Task<bool> SetEnabled(Guid id, bool enabled, CancellationToken ct);
}
