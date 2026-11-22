using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using WireMock.Net.Testcontainers;
using Xunit;

namespace Kickstarter.TestCommon.Fixtures;

public sealed class DownstreamServiceFixture : IAsyncLifetime
{
    private readonly WireMockContainer _container = new WireMockContainerBuilder()
        .WithPortBinding(80, true)
        .WithAutoRemove(true)
        .WithCleanUp(true)
        .Build();

    private HttpClient HttpClient { get; } = new();
    private bool _stubbed;

    public Uri BaseAddress => new($"http://localhost:{_container.GetMappedPublicPort(80)}");

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        HttpClient.BaseAddress = BaseAddress;
        await WaitForReadyAsync(CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        HttpClient.Dispose();
        await _container.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        if (!_stubbed)
        {
            return;
        }

        using var response = await HttpClient.PostAsync("/__admin/mappings/reset", null, cancellationToken);
        response.EnsureSuccessStatusCode();
        _stubbed = false;
    }

    public Task StubAsync(
        HttpMethod method,
        string path,
        HttpStatusCode responseStatusCode,
        CancellationToken cancellationToken = default
    )
    {
        return StubAsync(method, path, responseStatusCode, null, cancellationToken);
    }

    public async Task StubAsync(
        HttpMethod method,
        string path,
        HttpStatusCode responseStatusCode,
        string? responseBody,
        CancellationToken cancellationToken = default
    )
    {
        var responseModel = new Dictionary<string, object?> { ["statusCode"] = (int)responseStatusCode };

        if (responseBody is not null)
        {
            responseModel["body"] = responseBody;
            responseModel["headers"] = new Dictionary<string, string> { ["Content-Type"] = "application/json" };
            responseModel["useTransformer"] = true;
        }

        var mapping = new { request = new { methods = new[] { method.Method }, path }, response = responseModel };
        using var response = await HttpClient.PostAsJsonAsync("/__admin/mappings", mapping, cancellationToken);
        response.EnsureSuccessStatusCode();
        _stubbed = true;
    }

    private async Task WaitForReadyAsync(CancellationToken cancellationToken)
    {
        var startedAt = Stopwatch.GetTimestamp();
        HttpRequestException? lastException = null;

        while (Stopwatch.GetElapsedTime(startedAt) < TimeSpan.FromSeconds(30))
        {
            try
            {
                using var response = await HttpClient.GetAsync("/__admin/mappings", cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException exception)
            {
                lastException = exception;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        }

        throw new InvalidOperationException("The downstream WireMock container did not become ready.", lastException);
    }
}
