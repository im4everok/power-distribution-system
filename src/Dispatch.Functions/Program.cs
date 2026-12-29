using Dispatch.Functions.Companies;
using Dispatch.Functions.Configuration;
using Dispatch.Functions.Errors;
using Dispatch.Infrastructure.Database;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

const int companyTimeoutInSeconds = 5;
const int maxCompanyAnswerInBytes = 64 * 1024;

FunctionsApplicationBuilder builder = FunctionsApplication.CreateBuilder(args);
DispatchSettings settings = DispatchSettings.Read(builder.Configuration);

builder.UseMiddleware<UnexpectedErrorMiddleware>();
builder.Services.AddDispatchDatabase(settings.SqlConnectionString);
builder.Services.AddHttpClient<CompanyClient>(client =>
{
    client.BaseAddress = settings.CompanyApiUrl;
    client.Timeout = TimeSpan.FromSeconds(companyTimeoutInSeconds);
    client.MaxResponseContentBufferSize = maxCompanyAnswerInBytes;
});
builder.Services.AddSingleton(TimeProvider.System);

builder.Build().Run();
