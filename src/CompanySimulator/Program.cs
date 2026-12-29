using System.Text.Json.Serialization;
using CompanySimulator;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<Company>();
builder.Services.ConfigureHttpJsonOptions(
    options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

WebApplication app = builder.Build();

// What a real company would offer.
app.MapPost("/instructions", async (Instruction instruction, Company company, CancellationToken cancellationToken) =>
{
    company.Receive(instruction);

    switch (company.Behaviour)
    {
        case Behaviour.Fail:
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

        case Behaviour.StaySilent:
            // Ends when the caller hangs up.
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return Results.Empty;

        default:
            return Results.Ok(company.Handle(instruction));
    }
});

// For demos and tests: choose the behaviour, and see what the company received and did.
app.MapPut("/behaviour/{behaviour}", (Behaviour behaviour, Company company) =>
{
    company.Behaviour = behaviour;
    return Results.NoContent();
});
app.MapGet("/instructions", (Company company) => company.CreateReport());

app.Run();
