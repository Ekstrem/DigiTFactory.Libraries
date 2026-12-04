using System.Net;
using DigiTFactory.Libraries.CrossCutting.Resilience;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DigiTFactory.Libraries.CrossCutting.Tests;

public sealed class ResilientHttpClientExtensionsTests
{
    [Fact]
    public async Task AddResilientHttpClient_TransientFailureThenSuccess_RetriesConfiguredClient()
    {
        Uri? observedRequestUri = null;
        var attempts = 0;
        var handler = new InMemoryHttpMessageHandler((request, _) =>
        {
            observedRequestUri = request.RequestUri;
            attempts++;
            if (attempts == 1)
            {
                return Task.FromException<HttpResponseMessage>(
                    new IOException("Transient HTTP handler failure."));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("pong"),
            });
        });
        var services = new ServiceCollection();
        services.AddResilientHttpClient<ITestClient, TestClient>(
                configureClient: client => client.BaseAddress = new Uri("http://in-memory.test"),
                retryCount: 1,
                timeout: TimeSpan.FromSeconds(1))
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        await using var provider = services.BuildServiceProvider();

        var response = await provider.GetRequiredService<ITestClient>().GetStringAsync("health");

        Assert.Equal("pong", response);
        Assert.Equal(new Uri("http://in-memory.test/health"), observedRequestUri);
        Assert.Equal(2, attempts);
        Assert.Equal(2, handler.CallCount);
    }

    private interface ITestClient
    {
        Task<string> GetStringAsync(string path);
    }

    private sealed class TestClient : ITestClient
    {
        private readonly HttpClient _client;

        public TestClient(HttpClient client) => _client = client;

        public Task<string> GetStringAsync(string path) => _client.GetStringAsync(path);
    }

    private sealed class InMemoryHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _response;
        private int _callCount;

        public InMemoryHttpMessageHandler(
            Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> response)
            => _response = response;

        public int CallCount => Volatile.Read(ref _callCount);

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _callCount);
            return _response(request, cancellationToken);
        }
    }
}
