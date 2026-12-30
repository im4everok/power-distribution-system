using Microsoft.Azure.Functions.Worker;

namespace Dispatch.UnitTests.Fakes;

/// <summary>Only remembers what a function stores in it. The rest isn't used by the functions under test.</summary>
internal sealed class FakeFunctionContext : FunctionContext
{
    public override IDictionary<object, object> Items { get; set; } = new Dictionary<object, object>();

    public override string InvocationId => throw new NotSupportedException();

    public override string FunctionId => throw new NotSupportedException();

    public override TraceContext TraceContext => throw new NotSupportedException();

    public override BindingContext BindingContext => throw new NotSupportedException();

    public override RetryContext RetryContext => throw new NotSupportedException();

    public override IServiceProvider InstanceServices
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override FunctionDefinition FunctionDefinition => throw new NotSupportedException();

    public override IInvocationFeatures Features => throw new NotSupportedException();
}
