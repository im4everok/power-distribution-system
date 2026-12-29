using System.Linq.Expressions;
using Dispatch.Domain.Dispatches;
using Microsoft.EntityFrameworkCore;

namespace Dispatch.Infrastructure.Database;

/// <summary>Gives access to the dispatch database.</summary>
public sealed class DispatchDbContext(DbContextOptions<DispatchDbContext> options) : DbContext(options)
{
    private const string EventIdColumn = "EventId";
    private const string InstructionIdColumn = "InstructionId";
    private const string HistoryIdColumn = "Id";
    private const int StatusLength = 20;
    private const int NameLength = 100;

    /// <summary>All dispatches. Their instructions and history are loaded only when asked for.</summary>
    public DbSet<ReductionDispatch> Dispatches => Set<ReductionDispatch>();

    /// <summary>Finds a dispatch with its instructions and all history, oldest change first.</summary>
    public Task<ReductionDispatch?> FindDispatch(string eventId, CancellationToken cancellationToken) =>
        Dispatches
            .AsNoTracking()
            .AsSingleQuery()
            .Include(dispatch => dispatch.History.OrderBy(change => EF.Property<long>(change, HistoryIdColumn)))
            .Include(dispatch => dispatch.Instructions)
            .ThenInclude(instruction => instruction.History.OrderBy(change => EF.Property<long>(change, HistoryIdColumn)))
            .SingleOrDefaultAsync(dispatch => dispatch.EventId == eventId, cancellationToken);

    /// <summary>
    /// Loads a dispatch with its instructions, to change it and save it again. The old history isn't loaded; new entries are
    /// added to it.
    /// </summary>
    public Task<ReductionDispatch> LoadForChange(string eventId, CancellationToken cancellationToken) =>
        Dispatches
            .Include(dispatch => dispatch.Instructions)
            .SingleAsync(dispatch => dispatch.EventId == eventId, cancellationToken);

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // The status is a concurrency token: when two runs of the same step change it at once, the second one can't save.
        modelBuilder.Entity<ReductionDispatch>(dispatch =>
        {
            dispatch.HasKey(entity => entity.EventId);
            dispatch.Property(entity => entity.EventId).HasMaxLength(NameLength);
            dispatch.Property(entity => entity.AmountMw).HasPrecision(9, 3);
            dispatch.Property(entity => entity.StartTimeUtc);
            dispatch.Property(entity => entity.EndTimeUtc);
            dispatch.Property(entity => entity.Status)
                .HasConversion<string>().HasMaxLength(StatusLength).IsConcurrencyToken();
            dispatch.HasMany(entity => entity.Instructions).WithOne().HasForeignKey(EventIdColumn)
                .IsRequired().OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CompanyInstruction>(instruction =>
        {
            instruction.ToTable("Instructions");
            instruction.HasKey(entity => entity.InstructionId);
            instruction.Property(entity => entity.InstructionId).ValueGeneratedNever();
            instruction.Property<string>(EventIdColumn).HasMaxLength(NameLength);
            instruction.Property(entity => entity.Company).HasMaxLength(NameLength);
            instruction.Property(entity => entity.AmountMw).HasPrecision(9, 3);
            instruction.Property(entity => entity.ConfirmedMw).HasPrecision(9, 3);
            instruction.Property(entity => entity.Status)
                .HasConversion<string>().HasMaxLength(StatusLength).IsConcurrencyToken();
        });

        ConfigureHistory<ReductionDispatch, DispatchStatus>(
            modelBuilder, "StatusChanges", EventIdColumn, dispatch => dispatch.History);
        ConfigureHistory<CompanyInstruction, InstructionStatus>(
            modelBuilder, "InstructionStatusChanges", InstructionIdColumn, instruction => instruction.History);
    }

    private static void ConfigureHistory<TOwner, TStatus>(
        ModelBuilder modelBuilder,
        string tableName,
        string ownerIdColumn,
        Expression<Func<TOwner, IEnumerable<StatusChange<TStatus>>?>> history)
        where TOwner : class
        where TStatus : struct, Enum
    {
        modelBuilder.Entity<TOwner>().HasMany(history).WithOne().HasForeignKey(ownerIdColumn)
            .IsRequired().OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<StatusChange<TStatus>>(change =>
        {
            change.ToTable(tableName);
            change.Property<long>(HistoryIdColumn);
            change.HasKey(HistoryIdColumn);
            change.Property(entity => entity.OldStatus).HasConversion<string>().HasMaxLength(StatusLength);
            change.Property(entity => entity.NewStatus).HasConversion<string>().HasMaxLength(StatusLength);
            change.Property(entity => entity.ChangedAtUtc);
            change.Property(entity => entity.ChangedBy).HasMaxLength(NameLength);
            change.Property(entity => entity.Reason).HasMaxLength(500);
        });
    }
}
