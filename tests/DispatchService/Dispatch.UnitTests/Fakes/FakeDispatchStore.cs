using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;

namespace Dispatch.UnitTests.Fakes;

/// <summary>Keeps one dispatch in memory, and counts how often it was saved.</summary>
internal sealed class FakeDispatchStore(ReductionDispatch? saved = null) : IDispatchStore
{
    /// <summary>The dispatch that was saved, if there is one.</summary>
    public ReductionDispatch? Saved { get; private set; } = saved;

    /// <summary>How often a change to the dispatch was saved.</summary>
    public int SavedChanges { get; private set; }

    public Task<bool> Add(ReductionDispatch dispatch, CancellationToken cancellationToken)
    {
        bool isNew = Saved is null;
        Saved ??= dispatch;
        return Task.FromResult(isNew);
    }

    public Task<ReductionDispatch?> Find(string eventId, CancellationToken cancellationToken) =>
        Task.FromResult(Saved?.EventId == eventId ? Saved : null);

    public Task<ReductionDispatch> LoadForChange(string eventId, CancellationToken cancellationToken) =>
        Task.FromResult(Saved?.EventId == eventId ? Saved : throw new InvalidOperationException($"{eventId} isn't saved."));

    public Task SaveChanges(CancellationToken cancellationToken)
    {
        SavedChanges++;
        return Task.CompletedTask;
    }
}
