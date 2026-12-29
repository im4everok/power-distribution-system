using Dispatch.Application.Abstractions;
using Microsoft.DurableTask.Client;
using Microsoft.DurableTask.Client.AzureManaged;
using Microsoft.Extensions.DependencyInjection;

namespace Dispatch.Infrastructure.Workflows;

/// <summary>Registers the connection to the workflow engine.</summary>
public static class WorkflowServices
{
    extension(IServiceCollection services)
    {
        /// <summary>Makes <see cref="IWorkflowEngine"/> available.</summary>
        public void AddWorkflowEngine(string connectionString)
        {
            services.AddDurableTaskClient(workflows => workflows.UseDurableTaskScheduler(connectionString));
            services.AddSingleton<IWorkflowEngine, WorkflowEngine>();
        }
    }
}
