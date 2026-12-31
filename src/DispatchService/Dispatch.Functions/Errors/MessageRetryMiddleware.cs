using Dispatch.Domain.Dispatches;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.Errors;

/// <summary>
/// Runs around every function that handles a message, and tries it again after a failure that may pass. Service Bus delivers a
/// failed message ten times too, but all at once, so without the waits in here they would be over in seconds.
/// </summary>
internal sealed class MessageRetryMiddleware(TimeProvider clock, ILogger<MessageRetryMiddleware> logger)
    : IFunctionsWorkerMiddleware
{
    /// <summary>
    /// How often Service Bus delivers a message before it moves it to the dead-letter queue. That is a setting of the queue, in
    /// deploy/servicebus-queues.json, and has to be the same there. The emulator allows no more than 10.
    /// </summary>
    public const int MaxDeliveries = 10;

    // Short, because the company is waiting for its instruction as soon as the failure is over.
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(2);

    // When the first delivery is used up, the instruction is late. Together, ten deliveries last about five minutes.
    private static readonly TimeSpan TimePerDelivery = ReductionRequest.InstructionTimeLimit;

    /// <summary>Runs once per delivery, so the time starts again when Service Bus delivers the message again.</summary>
    public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
    {
        long deliveryStarted = clock.GetTimestamp();

        while (true)
        {
            try
            {
                await next(context);
                return;
            }
            catch (Exception exception) when (!IsStopping(context) && clock.GetElapsedTime(deliveryStarted) < TimePerDelivery)
            {
                logger.LogWarning(
                    "The message for event {EventId} failed with {ErrorType}, and is tried again in {WaitSeconds} seconds",
                    context.GetEventId(),
                    exception.GetType().Name,
                    Wait.TotalSeconds);
            }
            catch (Exception exception) when (!IsStopping(context))
            {
                Report(exception, context);

                // Service Bus has to know. It counts the deliveries, and delivers the message again or puts it aside.
                throw;
            }

            await Task.Delay(Wait, clock, context.CancellationToken);
        }
    }

    private static bool IsStopping(FunctionContext context) => context.CancellationToken.IsCancellationRequested;

    private void Report(Exception exception, FunctionContext context)
    {
        int delivery = context.GetDeliveryCount() ?? MaxDeliveries;

        if (delivery >= MaxDeliveries)
        {
            logger.LogError(
                exception,
                "Gave up the message for event {EventId} after {DeliveryCount} deliveries. It goes to the dead-letter queue, " +
                "where a person has to look at it",
                context.GetEventId(),
                delivery);
        }
        else if (delivery == 1)
        {
            logger.LogError(
                exception,
                "Event {EventId} is late: its message still fails, and an instruction has to arrive within {LimitSeconds} " +
                "seconds. It is tried again for a few more minutes",
                context.GetEventId(),
                TimePerDelivery.TotalSeconds);
        }
        else
        {
            logger.LogWarning(
                exception,
                "The message for event {EventId} still fails in delivery {DeliveryCount} of {MaxDeliveries}",
                context.GetEventId(),
                delivery,
                MaxDeliveries);
        }
    }
}
