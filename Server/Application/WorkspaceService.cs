using Mavio.Flow.Domain;
using Stock = Mavio.Flow.Domain.WorkspaceState;

namespace Mavio.Flow.Application;

public interface IWorkspaceRepository
{
    Task Create(Guid id, Stock state, DateTimeOffset expires, CancellationToken ct);
    Task<Stock?> Read(Guid id, DateTimeOffset now, CancellationToken ct);
    Task<Stock?> Update(Guid id, DateTimeOffset now, Func<Stock, Stock> change, CancellationToken ct);
}

public sealed class WorkspaceService(IWorkspaceRepository repository, TimeProvider time)
{
    public async Task<Stock?> Read(Guid id, CancellationToken ct) => await repository.Read(id, time.GetUtcNow(), ct);

    public async Task<(Guid Id, Stock State)> Start(CancellationToken ct)
    {
        var id = Guid.NewGuid();
        var now = time.GetUtcNow();
        var state = Stock.Seed(now);
        await repository.Create(id, state, now.AddHours(12), ct);
        return (id, state);
    }

    public Task<Stock?> Update(Guid id, string action, Dictionary<string, string> fields, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        return repository.Update(id, now, state =>
        {
            state.Apply(action, fields, now);
            return state;
        }, ct);
    }

    public Task<Stock?> Reset(Guid id, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        return repository.Update(id, now, _ => Stock.Seed(now), ct);
    }
}
