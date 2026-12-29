using System.Reflection;
using Dispatch.Api.GetDispatch;
using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Workflows;
using Dispatch.Infrastructure.Database;

namespace Dispatch.UnitTests.Architecture;

/// <summary>
/// Checks the layers of ADR 0006. The compiler only writes down the references that the code really uses, so these tests see
/// every use of another project or package.
/// </summary>
public class LayerTests
{
    private static readonly Assembly Domain = typeof(ReductionDispatch).Assembly;
    private static readonly Assembly Application = typeof(IDispatchStore).Assembly;
    private static readonly Assembly Infrastructure = typeof(DatabaseServices).Assembly;
    private static readonly Assembly Api = typeof(DispatchView).Assembly;
    private static readonly Assembly Functions = typeof(DispatchWorkflow).Assembly;

    [Fact]
    public void Domain_References_AreOnlyDotNetItself()
    {
        // Act
        string[] references = FindReferences(Domain);

        // Assert
        Assert.DoesNotContain(references, reference => !IsDotNet(reference));
    }

    [Fact]
    public void Application_References_AreOnlyTheDomainAndLogging()
    {
        // Act
        string[] references = FindReferences(Application);

        // Assert
        Assert.Equal(
            ["Dispatch.Domain", "Microsoft.Extensions.Logging.Abstractions"],
            references.Where(reference => !IsDotNet(reference)).Order());
    }

    [Fact]
    public void Infrastructure_References_AreNotTheApps()
    {
        // Act
        string[] references = FindReferences(Infrastructure);

        // Assert
        Assert.DoesNotContain("Dispatch.Api", references);
        Assert.DoesNotContain("Dispatch.Functions", references);
    }

    [Fact]
    public void Api_References_AreNotTheWorkflowsTheDatabaseOrTheEngine()
    {
        // Act
        string[] references = FindReferences(Api);

        // Assert
        Assert.DoesNotContain("Dispatch.Functions", references);
        Assert.DoesNotContain(references, IsDatabase);
        Assert.DoesNotContain(references, IsWorkflowEngine);
    }

    [Fact]
    public void Functions_References_AreNotTheApiOrTheDatabase()
    {
        // Act
        string[] references = FindReferences(Functions);

        // Assert
        Assert.DoesNotContain("Dispatch.Api", references);
        Assert.DoesNotContain(references, IsDatabase);
    }

    private static string[] FindReferences(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(reference => reference.Name!).ToArray();

    private static bool IsDotNet(string reference) => reference.StartsWith("System.", StringComparison.Ordinal);

    private static bool IsDatabase(string reference) =>
        reference.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
        || reference.StartsWith("Microsoft.Data.", StringComparison.Ordinal);

    private static bool IsWorkflowEngine(string reference) =>
        reference.StartsWith("Microsoft.DurableTask", StringComparison.Ordinal)
        || reference.StartsWith("DurableTask.", StringComparison.Ordinal);
}
