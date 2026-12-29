using Dispatch.Functions.Companies;
using Dispatch.Functions.Configuration;
using Dispatch.Functions.Database;
using Dispatch.Functions.Errors;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

const int databaseTimeoutInSeconds = 5;
const int companyTimeoutInSeconds = 5;
const int maxCompanyAnswerInBytes = 64 * 1024;

FunctionsApplicationBuilder builder = FunctionsApplication.CreateBuilder(args);
DispatchSettings settings = DispatchSettings.Read(builder.Configuration);

builder.ConfigureFunctionsWebApplication();
builder.UseMiddleware<UnexpectedErrorMiddleware>();
builder.Services.AddDbContext<DispatchDbContext>(options => options.UseSqlServer(
    settings.SqlConnectionString, sqlServer => sqlServer.CommandTimeout(databaseTimeoutInSeconds)));
builder.Services.AddScoped<DatabaseConnectionCheck>();
builder.Services.AddHttpClient<CompanyClient>(client =>
{
    client.BaseAddress = settings.CompanyApiUrl;
    client.Timeout = TimeSpan.FromSeconds(companyTimeoutInSeconds);
    client.MaxResponseContentBufferSize = maxCompanyAnswerInBytes;
});
builder.Services.AddSingleton(TimeProvider.System);

builder.Build().Run();
