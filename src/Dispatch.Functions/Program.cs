using Dispatch.Functions.Configuration;
using Dispatch.Functions.Database;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

FunctionsApplicationBuilder builder = FunctionsApplication.CreateBuilder(args);
DispatchSettings settings = DispatchSettings.Read(builder.Configuration);

builder.ConfigureFunctionsWebApplication();
builder.Services.AddDbContext<DispatchDbContext>(options => options.UseSqlServer(settings.SqlConnectionString));
builder.Services.AddScoped<DatabaseConnectionCheck>();

builder.Build().Run();
