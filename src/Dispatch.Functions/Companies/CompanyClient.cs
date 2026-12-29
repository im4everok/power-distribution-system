using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dispatch.Domain.Dispatches;

namespace Dispatch.Functions.Companies;

/// <summary>Calls the API of a company. It tries once: only the workflow sends an instruction again.</summary>
public sealed class CompanyClient(HttpClient http)
{
    /// <summary>
    /// Sends the instruction and waits for the answer. When there is no usable answer, the result is Unknown: the company
    /// may have acted all the same. The result also says whether it can help to send the instruction again.
    /// </summary>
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
