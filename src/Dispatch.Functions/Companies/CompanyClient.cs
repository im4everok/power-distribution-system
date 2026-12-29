using System.Net.Http.Json;
using System.Text.Json;
using Dispatch.Domain.Dispatches;

namespace Dispatch.Functions.Companies;

/// <summary>Calls the API of a company. It tries once: only the workflow sends an instruction again.</summary>
public sealed class CompanyClient(HttpClient http)
{
    /// <summary>
    /// Sends the instruction and waits for the answer. When there is no usable answer, the result is Unknown: the company
    /// may have acted all the same.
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
                return CompanyAnswer.Unknown($"The company answered with HTTP status {(int)response.StatusCode}");
            }

            byte[] content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            CompanyAnswerBody? answer = JsonSerializer.Deserialize<CompanyAnswerBody>(content, JsonSerializerOptions.Web);
            return answer?.ToAnswer(instruction) ?? CompanyAnswer.Unknown("The answer is empty");
        }
        catch (HttpRequestException exception)
        {
            return CompanyAnswer.Unknown($"The call to the company failed: {exception.HttpRequestError}");
        }
        catch (JsonException)
        {
            return CompanyAnswer.Unknown("The answer can't be read");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return CompanyAnswer.Unknown($"No answer within {http.Timeout.TotalSeconds:0} seconds");
        }
    }
}
