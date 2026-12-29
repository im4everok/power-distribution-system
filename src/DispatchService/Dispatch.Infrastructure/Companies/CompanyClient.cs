using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dispatch.Application.Abstractions;
using Dispatch.Application.SendInstruction;
using Dispatch.Domain.Dispatches;

namespace Dispatch.Infrastructure.Companies;

/// <summary>Calls the API of a company. It tries once: only the workflow sends an instruction again.</summary>
internal sealed class CompanyClient(HttpClient http) : ICompanyClient
{
    /// <inheritdoc/>
    public async Task<CompanyAnswer> Send(InstructionToSend instruction, CancellationToken cancellationToken)
    {
        var body = new
        {
            instruction.InstructionId,
            instruction.AmountMw,
            instruction.StartTimeUtc,
            instruction.EndTimeUtc,
        };

        try
        {
            using HttpResponseMessage response = await http.PostAsJsonAsync("instructions", body, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return ExplainErrorStatus(response.StatusCode);
            }

            byte[] content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            CompanyAnswerBody? answer = JsonSerializer.Deserialize<CompanyAnswerBody>(content, JsonSerializerOptions.Web);
            return answer?.ToAnswer(instruction) ?? CompanyAnswer.Unknown("The answer is empty");
        }
        catch (HttpRequestException exception)
            when (exception.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            return CompanyAnswer.Unknown("The answer is too large");
        }
        catch (HttpRequestException exception)
        {
            return CompanyAnswer.UnknownForNow($"The call to the company failed: {exception.HttpRequestError}");
        }
        catch (JsonException)
        {
            return CompanyAnswer.Unknown("The answer can't be read");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return CompanyAnswer.UnknownForNow($"No answer within {http.Timeout.TotalSeconds:0} seconds");
        }
    }

    private static CompanyAnswer ExplainErrorStatus(HttpStatusCode statusCode)
    {
        string reason = $"The company answered with HTTP status {(int)statusCode}";

        // Any other error is about the instruction itself, which stays the same when it is sent again.
        bool isTemporary = statusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests
            or >= HttpStatusCode.InternalServerError;

        return isTemporary ? CompanyAnswer.UnknownForNow(reason) : CompanyAnswer.Unknown(reason);
    }
}
