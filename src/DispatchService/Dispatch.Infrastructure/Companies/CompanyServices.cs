using Dispatch.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Dispatch.Infrastructure.Companies;

/// <summary>Registers the connection to the companies.</summary>
public static class CompanyServices
{
    private const int TimeoutInSeconds = 5;
    private const int MaxAnswerInBytes = 64 * 1024;

    extension(IServiceCollection services)
    {
        /// <summary>Makes <see cref="ICompanyClient"/> available.</summary>
        public void AddCompanyClient(Uri companyApiUrl) =>
            services.AddHttpClient<ICompanyClient, CompanyClient>(client =>
            {
                client.BaseAddress = companyApiUrl;
                client.Timeout = TimeSpan.FromSeconds(TimeoutInSeconds);
                client.MaxResponseContentBufferSize = MaxAnswerInBytes;
            });
    }
}
