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
    Behaviour behaviour = company.Receive(instruction);

    switch (behaviour)
    {
        case Behaviour.Fail:
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

        case Behaviour.ReduceSilently:
            company.Handle(instruction, behaviour);
            goto case Behaviour.StaySilent;

        case Behaviour.StaySilent:
            // Ends when the caller hangs up.
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return Results.Empty;

        default:
            return Results.Ok(company.Handle(instruction, behaviour));
    }
});

// For demos and tests: choose the behaviour, and see what the company received and did.
app.MapPut("/behaviour/{behaviour}", (Behaviour behaviour, int? times, Company company) =>
{
    if (times < 1)
    {
        return Results.BadRequest("'times' must be at least 1.");
    }

    company.Behave(behaviour, times);
    return Results.NoContent();
});
app.MapGet("/instructions", (Company company) => company.CreateReport());

app.Run();
