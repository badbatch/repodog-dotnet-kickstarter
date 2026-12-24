using Kickstarter.Application.Users;
using Kickstarter.Infrastructure.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;
using RichardSzalay.MockHttp;
using Xunit;

namespace Kickstarter.IntegrationTests.Setup;

public sealed class IntegrationTestHostBuilder(string dbConnectionString, ITestOutputHelper testOutputHelper)
    : IAsyncDisposable
{
    private readonly List<Action<IConfigurationBuilder>> _configureAppConfigurationList = [];
    private readonly List<Action<IServiceCollection>> _configureServicesList = [];

    private readonly Dictionary<
        Type,
        (Uri BaseUri, MockHttpMessageHandler MockHttpMessageHandler)
    > _httpClientMocksDictionary = [];

    private CustomWebApplicationFactory<ApplicationDbContext>? _factory;

    /// <summary>
    /// Dispose the builder after the test to release the factory and host if they were created.
    /// BaseTest handles this for tests that derive from it.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }

    /// <summary>
    /// Use before starting the host to route outbound typed-client requests through a mock handler.
    /// Provide the base URI expected by the mock.
    /// </summary>
    public IntegrationTestHostBuilder WithClient<TTypedClient>(
        Uri baseUri,
        MockHttpMessageHandler mockHttpMessageHandler
    )
    {
        EnsureFactoryNotCreated();
        _httpClientMocksDictionary[typeof(TTypedClient)] = (baseUri, mockHttpMessageHandler);
        return this;
    }

    internal IntegrationTestHostBuilder WithFakeEmailSender(FakeEmailSender emailSender)
    {
        return WithConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(emailSender);
        });
    }

    /// <summary>
    /// Use before starting the host to add or replace dependency injection registrations for the test.
    /// </summary>
    public IntegrationTestHostBuilder WithConfigureServices(Action<IServiceCollection> configureServices)
    {
        EnsureFactoryNotCreated();
        _configureServicesList.Add(configureServices);
        return this;
    }

    /// <summary>
    /// Use before starting the host to supply test configuration values or override application settings.
    /// </summary>
    public IntegrationTestHostBuilder WithConfigureAppConfiguration(
        Action<IConfigurationBuilder> configureConfiguration
    )
    {
        EnsureFactoryNotCreated();
        _configureAppConfigurationList.Add(configureConfiguration);
        return this;
    }

    /// <summary>
    /// Use to seed or query the test database directly with a context from a fresh scope.
    /// Save changes inside the callback to persist them.
    /// </summary>
    public Task WithDbContextAsync(Func<ApplicationDbContext, Task> action) =>
        WithServicesAsync(services => action(services.GetRequiredService<ApplicationDbContext>()));

    /// <summary>
    /// Use to exercise a host service directly when the callback does not need to return a value.
    /// The builder disposes the scope after the callback completes.
    /// </summary>
    public async Task WithServicesAsync(Func<IServiceProvider, Task> action)
    {
        await using var scope = GetFactory().Services.CreateAsyncScope();
        await action(scope.ServiceProvider);
    }

    /// <summary>
    /// Use to return a result from a host service resolved in a fresh scope.
    /// Materialize the result inside the callback before the scope is disposed.
    /// </summary>
    public async Task<TResult> WithServicesAsync<TResult>(Func<IServiceProvider, Task<TResult>> action)
    {
        var services = GetFactory().Services;
        await using var scope = services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    /// <summary>
    /// Use to create an HTTP client for testing API endpoints after configuring the builder.
    /// The first call starts the host unless a scoped helper has already started it.
    /// </summary>
    public HttpClient Build()
    {
        return GetFactory().CreateClientWithDefaults();
    }

    private CustomWebApplicationFactory<ApplicationDbContext> GetFactory()
    {
        return _factory ??= CreateFactory();
    }

    private CustomWebApplicationFactory<ApplicationDbContext> CreateFactory()
    {
        return new CustomWebApplicationFactory<ApplicationDbContext>(
            dbConnectionString,
            testOutputHelper,
            services =>
            {
                foreach (var typedClient in _httpClientMocksDictionary)
                {
                    services.PostConfigure<HttpClientFactoryOptions>(
                        typedClient.Key.Name,
                        options =>
                        {
                            options.HttpMessageHandlerBuilderActions.Add(builder =>
                                builder.PrimaryHandler = typedClient.Value.MockHttpMessageHandler
                            );

                            options.HttpClientActions.Add(client => client.BaseAddress = typedClient.Value.BaseUri);
                        }
                    );
                }

                foreach (var configureServices in _configureServicesList)
                {
                    configureServices(services);
                }
            },
            configuration =>
            {
                foreach (var configureAppConfiguration in _configureAppConfigurationList)
                {
                    configureAppConfiguration(configuration);
                }
            }
        );
    }

    private void EnsureFactoryNotCreated()
    {
        if (_factory is not null)
        {
            throw new InvalidOperationException(
                "The test host has already been created and can no longer be configured."
            );
        }
    }
}
