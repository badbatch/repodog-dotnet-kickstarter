using System.Collections.Concurrent;
using System.Net;
using Kickstarter.Api.Startup;
using Kickstarter.Application.Behaviors;
using Kickstarter.Application.Features.Health.Queries;
using Kickstarter.Application.Results;
using Kickstarter.IntegrationTests.Setup;
using Kickstarter.TestCommon;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Xunit;

namespace Kickstarter.IntegrationTests;

public sealed class RequestLoggingIntegrationTests(SqlServerFixture fixture, ITestOutputHelper testOutputHelper)
    : BaseTest(fixture, testOutputHelper)
{
    private readonly RequestLogger _logger = new();

    protected override void SetupTestHostBuilder(IntegrationTestHostBuilder builder)
    {
        builder.WithConfigureServices(services =>
        {
            services.AddSingleton<ILogger<RequestLogContextMiddleware>>(_logger);
            services.AddSingleton<ILogger<RequestLoggingBehavior<CheckDatabaseHealthQuery, ApplicationResult<string>>>>(
                _logger
            );
        });
    }

    [Fact]
    public async Task GivenDatabaseHealthEndpoint_WhenRequested_ThenLogControllerAndHandlerInOrder()
    {
        // Act
        using var response = await TestClient.GetAsync("/health/database", TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        _logger
            .Messages.ToArray()
            .ShouldBe([
                "Received GET request for Health.GetDatabase",
                "Starting MediatR handler for CheckDatabaseHealthQuery",
            ]);
    }

    private sealed class RequestLogger
        : ILogger<RequestLogContextMiddleware>,
            ILogger<RequestLoggingBehavior<CheckDatabaseHealthQuery, ApplicationResult<string>>>
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Information;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            if (IsEnabled(logLevel))
            {
                Messages.Enqueue(formatter(state, exception));
            }
        }
    }
}
