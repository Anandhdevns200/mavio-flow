using Mavio.Flow.Application;
using Mavio.Flow.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Mavio.Flow.Infrastructure;

public sealed class StaffStore(ProductDb db) : IStaffRepository
{
    public Task<StaffAccount?> Find(string email, CancellationToken ct) =>
        db.Staff.AsNoTracking().SingleOrDefaultAsync(x => x.Email == email, ct);
    public Task<StaffAccount?> Find(Guid id, CancellationToken ct) =>
        db.Staff.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
    public async Task<IReadOnlyList<StaffSummary>> List(CancellationToken ct) =>
        await db.Staff.AsNoTracking().OrderBy(x => x.Email).Select(x => new StaffSummary(x.Id, x.Email, x.Role, x.Enabled)).ToListAsync(ct);

    public async Task Add(StaffAccount account, CancellationToken ct)
    {
        db.Staff.Add(account);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ProductConflict("A staff account already uses this email.");
        }
    }

    public async Task<bool> SetEnabled(Guid id, bool enabled, CancellationToken ct) =>
        await db.Staff.Where(x => x.Id == id).ExecuteUpdateAsync(set => set.SetProperty(x => x.Enabled, enabled), ct) == 1;
}
