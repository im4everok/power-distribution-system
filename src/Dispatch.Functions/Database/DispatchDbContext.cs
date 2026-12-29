using Dispatch.Domain.Dispatches;
using Microsoft.EntityFrameworkCore;

namespace Dispatch.Functions.Database;

/// <summary>Gives access to the dispatch database.</summary>
public sealed class DispatchDbContext(DbContextOptions<DispatchDbContext> options) : DbContext(options)
{
    private const string EventIdColumn = "EventId";
    private const string HistoryIdColumn = "Id";
    private const int StatusLength = 20;

    /// <summary>All dispatches. Their history is loaded only when asked for.</summary>
    public DbSet<ReductionDispatch> Dispatches => Set<ReductionDispatch>();

    /// <summary>Finds a dispatch with its history, oldest change first.</summary>
    public Task<ReductionDispatch?> FindDispatch(string eventId, CancellationToken cancellationToken) =>
        Dispatches
            .AsNoTracking()
            .Include(dispatch => dispatch.History.OrderBy(change => EF.Property<long>(change, HistoryIdColumn)))
            .SingleOrDefaultAsync(dispatch => dispatch.EventId == eventId, cancellationToken);

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ReductionDispatch>(dispatch =>
        {
            dispatch.HasKey(entity => entity.EventId);
            dispatch.Property(entity => entity.EventId).HasMaxLength(100);
            dispatch.Property(entity => entity.AmountMw).HasPrecision(9, 3);
            dispatch.Property(entity => entity.StartTimeUtc);
            dispatch.Property(entity => entity.EndTimeUtc);
            dispatch.Property(entity => entity.Status).HasConversion<string>().HasMaxLength(StatusLength);
            dispatch.HasMany(entity => entity.History).WithOne().HasForeignKey(EventIdColumn)
                .IsRequired().OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StatusChange>(change =>
        {
            change.ToTable("StatusChanges");
            change.Property<long>(HistoryIdColumn);
            change.HasKey(HistoryIdColumn);
            change.Property<string>(EventIdColumn).HasMaxLength(100);
            change.Property(entity => entity.OldStatus).HasConversion<string>().HasMaxLength(StatusLength);
            change.Property(entity => entity.NewStatus).HasConversion<string>().HasMaxLength(StatusLength);
            change.Property(entity => entity.ChangedAtUtc);
            change.Property(entity => entity.ChangedBy).HasMaxLength(100);
            change.Property(entity => entity.Reason).HasMaxLength(500);
        });
    }
}
