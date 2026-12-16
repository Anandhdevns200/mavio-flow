namespace Mavio.Flow.Application;

public sealed record OrganizationSummary(Guid Id, string Name, string Role);

public interface IOrganizationRepository
{
    Task<OrganizationSummary> Create(Guid ownerId, string name, CancellationToken cancellationToken);
    Task<IReadOnlyList<OrganizationSummary>> ListForMember(Guid memberId, CancellationToken cancellationToken);
}
