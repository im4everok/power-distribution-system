// Sends a request to the local emulator as a message, as another service would. From the root folder:
//   dotnet run tools/SendChangeLoad.cs evt-1 50
// Needs the containers of start.ps1.
#:package Azure.Messaging.ServiceBus
#:project ../src/Contracts/Dispatch.Contracts/Dispatch.Contracts.csproj
#:property PublishAot=false

using System.Globalization;
using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Dispatch.Contracts;

// The emulator accepts only this key, and it is the same for everyone.
const string EmulatorConnectionString =
    "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;" +
    "UseDevelopmentEmulator=true;";
const string QueueName = "change-load";

if (args.Length != 2 || !decimal.TryParse(args[1], CultureInfo.InvariantCulture, out decimal amountMw))
{
    Console.Error.WriteLine("Usage: dotnet run tools/SendChangeLoad.cs <eventId> <amountMw>");
    return 1;
}

DateTime start = DateTime.UtcNow.Date.AddDays(1).AddHours(17);
var request = new ChangeLoad(args[0], amountMw, start, start.AddHours(2));

await using var client = new ServiceBusClient(EmulatorConnectionString);
await using ServiceBusSender sender = client.CreateSender(QueueName);
await sender.SendMessageAsync(new ServiceBusMessage(JsonSerializer.Serialize(request, JsonSerializerOptions.Web)));

Console.WriteLine($"Sent request {request.EventId} for {request.AmountMw} MW.");
return 0;
