using Microsoft.Extensions.Configuration;

namespace Dispatch.Infrastructure.Configuration;

/// <summary>Stops an app that can't run, before it does any work.</summary>
public static class RequiredSettings
{
    /// <summary>Checks that none of the settings is missing or blank.</summary>
    /// <exception cref="InvalidOperationException">The message names the missing settings, and shows no values.</exception>
    public static void Check(IConfiguration configuration, IEnumerable<string> names, string exampleFile)
    {
        string[] missingNames = names.Where(name => string.IsNullOrWhiteSpace(configuration[name])).ToArray();

        if (missingNames.Length > 0)
        {
            throw new InvalidOperationException(
                $"Missing required setting(s): {string.Join(", ", missingNames)}. " +
                $"Run ./start.ps1, or fill them in as shown in {exampleFile}.");
        }
    }
}
