using System.Text.Json;

namespace Dispatch.Api.Http;

/// <summary>Reads what a caller sends.</summary>
internal static class HttpRequestExtensions
{
    extension(HttpRequest request)
    {
        /// <summary>Reads the body as JSON. Returns the answer for the caller instead when that isn't possible.</summary>
        public async Task<(TBody? Body, IResult? Problem)> ReadJson<TBody>(CancellationToken cancellationToken)
            where TBody : class
        {
            try
            {
                return (
                    await JsonSerializer.DeserializeAsync<TBody>(request.Body, JsonSerializerOptions.Web, cancellationToken),
                    null);
            }
            catch (JsonException exception)
            {
                return (
                    null,
                    Results.Problem(
                        $"The body isn't valid JSON, or has a value of the wrong type at {exception.Path ?? "$"}.",
                        statusCode: StatusCodes.Status400BadRequest));
            }
        }
    }
}
