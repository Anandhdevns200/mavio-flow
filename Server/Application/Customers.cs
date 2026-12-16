namespace Mavio.Flow.Application;

public sealed record CustomerAccount(Guid Id, string Email, string PasswordHash);
public sealed record CustomerSummary(Guid Id, string Email);
public sealed record EmployeeInvitation(Guid OrganizationId, string Email, string Code, DateTimeOffset ExpiresAt);

public interface ICustomerRepository
{
    Task<bool> Add(CustomerAccount account, CancellationToken ct);
    Task<CustomerAccount?> Find(string email, CancellationToken ct);
    Task<bool> Exists(Guid id, CancellationToken ct);
}

public interface IInvitationRepository
{
    Task<bool> Issue(Guid ownerId, Guid organizationId, string email, string hash, DateTimeOffset expires, CancellationToken ct);
    Task<OrganizationSummary?> Accept(Guid customerId, string hash, DateTimeOffset now, CancellationToken ct);
}
