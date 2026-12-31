using Microsoft.Azure.Functions.Worker;

namespace Dispatch.UnitTests.Fakes;

/// <summary>
/// Remembers what a function stores in it, and knows how often its message was delivered. The rest isn't used by the code
/// under test.
/// </summary>
internal sealed class FakeFunctionContext(int? deliveryCount = null, CancellationToken cancellationToken = default)
    : FunctionContext
{
    public override IDictionary<object, object> Items { get; set; } = new Dictionary<object, object>();

    public override BindingContext BindingContext { get; } = new FakeBindingContext(deliveryCount);

    public override CancellationToken CancellationToken { get; } = cancellationToken;

    public override string InvocationId => throw new NotSupportedException();

    public override string FunctionId => throw new NotSupportedException();

    public override TraceContext TraceContext => throw new NotSupportedException();

    public override RetryContext RetryContext => throw new NotSupportedException();

    public override IServiceProvider InstanceServices
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override FunctionDefinition FunctionDefinition => throw new NotSupportedException();

    public override IInvocationFeatures Features => throw new NotSupportedException();

    private sealed class FakeBindingContext(int? deliveryCount) : BindingContext
    {
        // The Functions host sends numbers as text.
        public override IReadOnlyDictionary<string, object?> BindingData { get; } = deliveryCount is null
            ? new Dictionary<string, object?>()
            : new Dictionary<string, object?> { ["DeliveryCount"] = $"{deliveryCount}" };
    }
}
