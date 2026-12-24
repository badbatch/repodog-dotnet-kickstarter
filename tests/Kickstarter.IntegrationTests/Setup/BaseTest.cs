using System.Net.Http.Json;
using Kickstarter.Infrastructure.Data;
using Kickstarter.TestCommon;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Kickstarter.IntegrationTests.Setup;

public abstract class BaseTest<TClient>(
    SqlServerFixture sqlServerFixture,
    ITestOutputHelper testOutputHelper,
    Func<HttpClient, TClient> createClient
) : BaseTest(sqlServerFixture, testOutputHelper)
    where TClient : class
{
    private TClient? _apiClient;

    /// <summary>Use the typed client for API operations it supports.</summary>
    protected TClient ApiClient => _apiClient ??= createClient(TestClient);
}

public abstract class BaseTest(SqlServerFixture sqlServerFixture, ITestOutputHelper testOutputHelper)
    : IClassFixture<SqlServerFixture>,
        IAsyncLifetime
{
    private bool _isTestHostBuilderSetup;

    private HttpClient? _testClient;

    /// <summary>Use this clock to set or advance the time observed by the test host.</summary>
    protected FakeTimeProvider Clock { get; } = new();

    private IntegrationTestHostBuilder IntegrationTestHostBuilder { get; } =
        new(CreateTestDatabaseConnectionString(sqlServerFixture), testOutputHelper);

    /// <summary>Use the raw HTTP client when testing headers, response details, or routes the typed client does not cover.</summary>
    protected HttpClient TestClient
    {
        get
        {
            EnsureTestHostBuilderSetup();
            return _testClient ??= IntegrationTestHostBuilder.Build();
        }
    }

    /// <summary>
    /// Override for asynchronous setup shared by every test in the derived class.
    /// xUnit calls this before each test. Use <see cref="SetupTestHostBuilder"/> to configure the test host.
    /// </summary>
    public virtual ValueTask InitializeAsync()
    {
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// xUnit calls this after each test to dispose the HTTP client and test host.
    /// Override when the derived class owns additional resources, and ensure the override calls the base method.
    /// </summary>
    public virtual async ValueTask DisposeAsync()
    {
        _testClient?.Dispose();
        await IntegrationTestHostBuilder.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Use during Arrange to seed or adjust database state directly in a fresh scope.
    /// Call SaveChangesAsync inside the callback to persist changes.
    /// </summary>
    protected async Task SetupDbContextAsync(Func<ApplicationDbContext, Task> action)
    {
        EnsureTestHostBuilderSetup();
        await IntegrationTestHostBuilder.WithDbContextAsync(action);
    }

    /// <summary>Use during Assert to query persisted state in a fresh scope when the API response alone cannot verify it.</summary>
    protected async Task InspectDbContextAsync(Func<ApplicationDbContext, Task> action)
    {
        EnsureTestHostBuilderSetup();
        await IntegrationTestHostBuilder.WithDbContextAsync(action);
    }

    /// <summary>
    /// Use when a test needs to resolve or exercise a host service directly.
    /// Keep scoped services inside the callback because the scope is disposed when it finishes.
    /// </summary>
    protected Task WithServicesAsync(Func<IServiceProvider, Task> action)
    {
        EnsureTestHostBuilderSetup();
        return IntegrationTestHostBuilder.WithServicesAsync(action);
    }

    /// <summary>
    /// Use to exercise a MediatR request through the application's handler pipeline in a fresh scope.
    /// Use an HTTP client when testing routing, model binding, or authorization.
    /// </summary>
    protected Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request)
    {
        EnsureTestHostBuilderSetup();

        return IntegrationTestHostBuilder.WithServicesAsync(serviceProvider =>
            serviceProvider.GetRequiredService<IMediator>().Send(request, TestContext.Current.CancellationToken)
        );
    }

    /// <summary>Use to deserialize an expected JSON response body with the shared test options. Check the HTTP status separately.</summary>
    protected static async Task<T> ReadFromJsonAsync<T>(HttpResponseMessage response)
    {
        return await response.Content.ReadFromJsonAsync<T>(
                TestJsonOptions.Default,
                TestContext.Current.CancellationToken
            ) ?? throw new InvalidOperationException($"Response body could not be deserialized to '{typeof(T).Name}'.");
    }

    /// <summary>Override to configure host settings, replace services, or register downstream mocks before the host starts.</summary>
    protected virtual void SetupTestHostBuilder(IntegrationTestHostBuilder builder) { }

    private void EnsureTestHostBuilderSetup()
    {
        if (_isTestHostBuilderSetup)
        {
            return;
        }

        IntegrationTestHostBuilder.WithConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });

        SetupTestHostBuilder(IntegrationTestHostBuilder);
        _isTestHostBuilderSetup = true;
    }

    private static string CreateTestDatabaseConnectionString(SqlServerFixture sqlServerFixture)
    {
        var connectionString = new SqlConnectionStringBuilder(sqlServerFixture.DbContainer.GetConnectionString())
        {
            InitialCatalog = $"KickstarterIntegration_{Guid.NewGuid():N}",
        };

        return connectionString.ConnectionString;
    }
}
