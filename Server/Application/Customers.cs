namespace Mavio.Flow.Application;

public sealed record CustomerAccount(Guid Id, string Email, string PasswordHash, bool EmailVerified, Guid SessionVersion);
public sealed record CustomerSummary(Guid Id, string Email);

public interface ICustomerRepository
{
    Task<CustomerAccount?> Find(string email, CancellationToken ct);
    Task<bool> HasSession(Guid id, Guid version, CancellationToken ct);
    Task<bool> IssueVerification(string email, string hash, DateTimeOffset expires, CancellationToken ct);
    Task<bool> IssuePasswordReset(string email, string hash, DateTimeOffset expires, CancellationToken ct);
    Task<bool> CompleteAction(string email, string hash, bool reset, string passwordHash, DateTimeOffset now, CancellationToken ct);
}

public interface IInvitationRepository
{
    Task<bool> Issue(Guid ownerId, Guid organizationId, string email, string hash, DateTimeOffset expires, CancellationToken ct);
    Task<OrganizationSummary?> Accept(Guid customerId, string hash, DateTimeOffset now, CancellationToken ct);
}

public interface ICustomerEmail
{
    Task<bool> Send(string to, string subject, string message, CancellationToken ct);
}
