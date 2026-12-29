using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.Abstractions;

/// <summary>Keeps the dispatches.</summary>
public interface IDispatchStore
{
    /// <summary>
    /// Saves a new dispatch, together with its first history entry. Returns <see langword="false"/> when it was already saved.
    /// </summary>
    Task<bool> Add(ReductionDispatch dispatch, CancellationToken cancellationToken);

    /// <summary>Finds a dispatch to read, with its instructions and all history, oldest change first.</summary>
    Task<ReductionDispatch?> Find(string eventId, CancellationToken cancellationToken);

    /// <summary>
    /// Loads a dispatch with its instructions, to change it and then call <see cref="SaveChanges"/>. The old history isn't
    /// loaded; new entries are added to it.
    /// </summary>
    Task<ReductionDispatch> LoadForChange(string eventId, CancellationToken cancellationToken);

    /// <summary>
    /// Saves all changes to the loaded dispatch, or none of them, so an instruction and its dispatch can't contradict each other.
    /// </summary>
    Task SaveChanges(CancellationToken cancellationToken);
}
