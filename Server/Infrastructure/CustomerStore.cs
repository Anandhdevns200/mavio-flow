using Mavio.Flow.Application;
using Microsoft.EntityFrameworkCore;

namespace Mavio.Flow.Infrastructure;

public sealed class CustomerStore(ProductDb db) : ICustomerRepository, IInvitationRepository
{
    public Task<CustomerAccount?> Find(string email, CancellationToken ct) =>
        db.Set<CustomerAccount>().AsNoTracking().SingleOrDefaultAsync(account => account.Email == email, ct);

    public Task<bool> HasSession(Guid id, Guid version, CancellationToken ct) =>
        db.Set<CustomerAccount>().AnyAsync(account =>
            account.Id == id && account.EmailVerified && account.SessionVersion == version, ct);

    public async Task<bool> IssueVerification(string email, string hash, DateTimeOffset expires, CancellationToken ct) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO customers ("Id", "Email", "PasswordHash", "ActionHash", "ActionExpiresAt")
            VALUES ({Guid.NewGuid()}, {email}, '', {hash}, {expires})
            ON CONFLICT ("Email") DO UPDATE SET "ActionHash" = EXCLUDED."ActionHash",
                "ActionExpiresAt" = EXCLUDED."ActionExpiresAt"
            WHERE NOT customers."EmailVerified"
            """, ct) == 1;

    public async Task<bool> IssuePasswordReset(string email, string hash, DateTimeOffset expires, CancellationToken ct) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE customers SET "ActionHash" = {hash}, "ActionExpiresAt" = {expires}
            WHERE "Email" = {email} AND "EmailVerified"
            """, ct) == 1;

    public async Task<bool> CompleteAction(string email, string hash, bool reset, string passwordHash, DateTimeOffset now, CancellationToken ct) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE customers SET "EmailVerified" = true, "PasswordHash" = {passwordHash},
                "SessionVersion" = {Guid.NewGuid()}, "ActionHash" = NULL, "ActionExpiresAt" = NULL
            WHERE "Email" = {email} AND "EmailVerified" = {reset}
                AND "ActionHash" = {hash} AND "ActionExpiresAt" > {now}
            """, ct) == 1;

    public async Task<bool> Issue(Guid ownerId, Guid organizationId, string email, string hash, DateTimeOffset expires, CancellationToken ct) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO employee_invitations ("TokenHash", "OrganizationId", "Email", "ExpiresAt")
            SELECT {hash}, "OrganizationId", {email}, {expires}
            FROM organization_memberships
            WHERE "OrganizationId" = {organizationId} AND "MemberId" = {ownerId} AND "Role" = 'Owner'
            """, ct) == 1;

    public async Task<OrganizationSummary?> Accept(Guid customerId, string hash, DateTimeOffset now, CancellationToken ct)
    {
        // Consuming the code and adding membership are part of the same statement.
        var organizations = await db.Database.SqlQuery<OrganizationSummary>($"""
            WITH invitation AS (
                DELETE FROM employee_invitations AS invitation
                USING customers AS customer
                WHERE invitation."TokenHash" = {hash} AND invitation."ExpiresAt" > {now}
                  AND customer."Id" = {customerId} AND customer."Email" = invitation."Email" AND customer."EmailVerified"
                RETURNING invitation."OrganizationId"
            ), membership AS (
                INSERT INTO organization_memberships ("OrganizationId", "MemberId", "Role")
                SELECT "OrganizationId", {customerId}, 'Employee' FROM invitation
                ON CONFLICT ("OrganizationId", "MemberId")
                DO UPDATE SET "Role" = organization_memberships."Role"
                RETURNING "OrganizationId", "Role"
            )
            SELECT organization."Id", organization."Name", membership."Role"
            FROM membership JOIN organizations AS organization ON organization."Id" = membership."OrganizationId"
            """).ToListAsync(ct);
        return organizations.SingleOrDefault();
    }

    internal static void Map(ModelBuilder model)
    {
        var customers = model.Entity<CustomerAccount>();
        customers.ToTable("customers");
        customers.HasKey(account => account.Id);
        customers.HasIndex(account => account.Email).IsUnique();
        customers.Property(account => account.Email).HasMaxLength(254);
    }
}
