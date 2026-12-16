using System.Text.Json;
using Mavio.Flow.Application;
using Mavio.Flow.Domain;
using Microsoft.EntityFrameworkCore;
using Stock = Mavio.Flow.Domain.WorkspaceState;

namespace Mavio.Flow.Infrastructure;

public sealed class Workspace
{
    public Guid Id { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public long Version { get; set; }
    public string Document { get; set; } = "";
}

public sealed class ProductDb(DbContextOptions<ProductDb> options) : DbContext(options)
{
    public DbSet<StaffAccount> Staff => Set<StaffAccount>();
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        OrganizationStore.Map(model);
        CustomerStore.Map(model);
        var staff = model.Entity<StaffAccount>();
        staff.ToTable("staff");
        staff.HasKey(x => x.Id);
        staff.HasIndex(x => x.Email).IsUnique();
        staff.Property(x => x.Email).HasMaxLength(254);
        var workspace = model.Entity<Workspace>();
        workspace.ToTable("workspaces", table => table.HasCheckConstraint("workspace_version_positive", "\"Version\" >= 0"));
        workspace.HasKey(x => x.Id);
        workspace.HasIndex(x => x.ExpiresAt);
        workspace.Property(x => x.Document).HasColumnType("jsonb").IsRequired();
        workspace.Property(x => x.Version).IsConcurrencyToken();
    }
}

public sealed class WorkspaceStore(ProductDb db) : IWorkspaceRepository
{
    public async Task Create(Guid id, Stock state, DateTimeOffset expires, CancellationToken ct)
    {
        await db.Workspaces.Where(x => x.ExpiresAt < expires.AddHours(-12)).ExecuteDeleteAsync(ct);
        db.Add(new Workspace { Id = id, ExpiresAt = expires, Document = JsonSerializer.Serialize(state) });
        await db.SaveChangesAsync(ct);
    }

    public async Task<Stock?> Read(Guid id, DateTimeOffset now, CancellationToken ct)
    {
        var row = await db.Workspaces.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.ExpiresAt > now, ct);
        return row is null ? null : Parse(row);
    }

    public async Task<Stock?> Update(Guid id, DateTimeOffset now, Func<Stock, Stock> change, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var row = await db.Workspaces.SingleOrDefaultAsync(x => x.Id == id && x.ExpiresAt > now, ct);
            if (row is null) return null;
            var state = change(Parse(row));
            row.Document = JsonSerializer.Serialize(state);
            row.Version++;
            try
            {
                await db.SaveChangesAsync(ct);
                return state;
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
            }
        }
        throw new ProductConflict("The workspace changed concurrently. Please retry.");
    }

    private static Stock Parse(Workspace row) => JsonSerializer.Deserialize<Stock>(row.Document)!;
}
