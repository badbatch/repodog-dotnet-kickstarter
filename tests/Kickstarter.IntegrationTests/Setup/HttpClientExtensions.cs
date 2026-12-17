using System.Net.Http.Json;

namespace Kickstarter.IntegrationTests.Setup;

public static class HttpClientExtensions
{
    extension(HttpClient client)
    {
        public Task<HttpResponseMessage> PutAsJsonWithDefaultsAsync<T>(
            string? requestUri,
            T value,
            CancellationToken cancellationToken = default
        )
        {
            return client.PutAsJsonAsync(requestUri, value, TestJsonOptions.Default, cancellationToken);
        }

        public Task<HttpResponseMessage> PostAsJsonWithDefaultsAsync<T>(
            string? requestUri,
            T value,
            CancellationToken cancellationToken = default
        )
        {
            return client.PostAsJsonAsync(requestUri, value, TestJsonOptions.Default, cancellationToken);
        }
    }
}
