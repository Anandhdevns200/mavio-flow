using System.Text.Json;
using Mavio.Flow.Application;
using Mavio.Flow.Domain;
using Microsoft.EntityFrameworkCore;

namespace Mavio.Flow.Infrastructure;

internal sealed class Organization
{
    public Guid Id { get; init; }
    public required string Name { get; init; }
    public required string WorkspaceDocument { get; init; }
    public long WorkspaceVersion { get; init; }
}

internal sealed class OrganizationMembership
{
    public Guid OrganizationId { get; init; }
    public Guid MemberId { get; init; }
    public required string Role { get; init; }
    public required Organization Organization { get; init; }
}

public sealed class OrganizationStore(ProductDb db) : IOrganizationRepository
{
    public async Task<OrganizationSummary> Create(Guid ownerId, string name, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(ownerId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        if (name.Length > 120)
            throw new ArgumentException("An organization name can contain up to 120 characters.", nameof(name));

        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = name,
            WorkspaceDocument = JsonSerializer.Serialize(new WorkspaceState())
        };
        var membership = new OrganizationMembership
        {
            OrganizationId = organization.Id,
            Organization = organization,
            MemberId = ownerId,
            Role = "Owner"
        };
        db.Add(membership);
        await db.SaveChangesAsync(cancellationToken);
        return new OrganizationSummary(organization.Id, organization.Name, membership.Role);
    }

    public async Task<IReadOnlyList<OrganizationSummary>> ListForMember(Guid memberId, CancellationToken cancellationToken) =>
        await db.Set<OrganizationMembership>().AsNoTracking()
            .Where(membership => membership.MemberId == memberId)
            .OrderBy(membership => membership.Organization.Name)
            .ThenBy(membership => membership.OrganizationId)
            .Select(membership => new OrganizationSummary(membership.OrganizationId, membership.Organization.Name, membership.Role))
            .ToListAsync(cancellationToken);

    internal static void Map(ModelBuilder model)
    {
        var organizations = model.Entity<Organization>();
        organizations.ToTable("organizations");
        organizations.HasKey(organization => organization.Id);
        organizations.Property(organization => organization.Name).HasMaxLength(120);
        organizations.Property(organization => organization.WorkspaceDocument).HasColumnType("jsonb");
        organizations.Property(organization => organization.WorkspaceVersion).IsConcurrencyToken();

        var memberships = model.Entity<OrganizationMembership>();
        memberships.ToTable("organization_memberships");
        memberships.HasKey(membership => new { membership.OrganizationId, membership.MemberId });
        memberships.HasIndex(membership => membership.MemberId);
        memberships.HasOne<CustomerAccount>().WithMany()
            .HasForeignKey(membership => membership.MemberId).OnDelete(DeleteBehavior.Restrict);
        memberships.Property(membership => membership.Role).HasMaxLength(32);
        memberships.HasOne(membership => membership.Organization).WithMany()
            .HasForeignKey(membership => membership.OrganizationId).OnDelete(DeleteBehavior.Cascade);
    }
}
