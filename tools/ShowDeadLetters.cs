// Shows the messages that the local emulator put aside, without taking them out. From the root folder:
//   dotnet run tools/ShowDeadLetters.cs
// Needs the containers of start.ps1.
#:package Azure.Messaging.ServiceBus
#:property PublishAot=false

using Azure.Messaging.ServiceBus;

// The emulator accepts only this key, and it is the same for everyone.
const string EmulatorConnectionString =
    "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;" +
    "UseDevelopmentEmulator=true;";
const string QueueName = "change-load";
const int MaxMessages = 100;

await using var client = new ServiceBusClient(EmulatorConnectionString);
await using ServiceBusReceiver receiver =
    client.CreateReceiver(QueueName, new ServiceBusReceiverOptions { SubQueue = SubQueue.DeadLetter });
IReadOnlyList<ServiceBusReceivedMessage> messages = await receiver.PeekMessagesAsync(MaxMessages);

Console.WriteLine($"{messages.Count} messages in the dead-letter queue of {QueueName} (shows {MaxMessages} at most).");

foreach (ServiceBusReceivedMessage message in messages)
{
    Console.WriteLine();
    Console.WriteLine($"Sent:    {message.EnqueuedTime:u}");
    Console.WriteLine($"Reason:  {message.DeadLetterReason}");
    Console.WriteLine($"Details: {message.DeadLetterErrorDescription}");
    bool hasText = message.GetRawAmqpMessage().Body.TryGetData(out _);
    Console.WriteLine($"Content: {(hasText ? message.Body : "(not sent as bytes)")}");
}
