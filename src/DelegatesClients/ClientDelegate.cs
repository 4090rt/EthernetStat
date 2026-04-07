using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Polly;
using System;

using System.Net;


namespace EthernetTest.DelegatesClients
{
    public delegate void ServiceCentre(IServiceCollection service);
    public class ClientDelegate
    {
        public readonly ILogger<ClientDelegate> _logger;

        public void RunDelegateOne(ServiceCentre serviceCentre, IServiceCollection services)
        {
            serviceCentre.Invoke(services);
        }

        public void ServicedOne(IServiceCollection service)
        {
            service.AddLogging(logging =>
            {
                logging.AddConsole();
                logging.SetMinimumLevel(LogLevel.Warning);
            });

            service.AddMemoryCache();
            service.AddHttpClient("Client1", client =>
            {
                client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
                client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("gzip, deflate, br");
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");

                client.DefaultRequestVersion = HttpVersion.Version20;
                client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrHigher;
            }).AddPolicyHandler(Policy.TimeoutAsync<HttpResponseMessage>(
                TimeSpan.FromSeconds(30),
                Polly.Timeout.TimeoutStrategy.Pessimistic,
                onTimeoutAsync: (context, timespan, task) =>
                {
                    Console.WriteLine($"⏰ Request timed out after {timespan}");
                    return Task.CompletedTask;
                })).AddTransientHttpErrorPolicy(Policys => Policys.CircuitBreakerAsync(
                    handledEventsAllowedBeforeBreaking: 5,
                    durationOfBreak: TimeSpan.FromMinutes(1),
                    onBreak: (outcome, timespan) =>
                    {
                        Console.WriteLine($"🔌 Circuit opened for {timespan}");
                    },
                    onHalfOpen: () =>
                    {
                        Console.WriteLine("⚠️ Circuit half-open");
                    },
                    onReset: () =>
                    {
                        Console.WriteLine("✅ Circuit reset");
                    })).AddTransientHttpErrorPolicy(polyc =>
                    polyc.WaitAndRetryAsync(3, retrycount =>
                    TimeSpan.FromSeconds(Math.Pow(2, retrycount)) +
                    TimeSpan.FromMilliseconds(Random.Shared.Next(0, 100)),
                    onRetry: async (outcome, timespan, retrycount, context) =>
                    {
                        Console.WriteLine($"🔄 Retry {retrycount} after {timespan}");
                    })).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler()
                    {
                        EnableMultipleHttp2Connections = true,

                        PooledConnectionLifetime = TimeSpan.FromMinutes(15),
                        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(10),

                        AutomaticDecompression = DecompressionMethods.Brotli | DecompressionMethods.GZip | DecompressionMethods.Deflate,

                        MaxConnectionsPerServer = 10,
                        UseCookies = false,
                        AllowAutoRedirect = false,
                    }); 
        }

        public void ServicedTwo(IServiceCollection service)
        {
            service.AddLogging(logging =>
            {
                logging.AddConsole();
                logging.SetMinimumLevel(LogLevel.Warning);
            });

            service.AddMemoryCache();

            service.AddHttpClient("client2", client =>
            {
                client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
                client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("gzip, deflate, br");

                client.DefaultRequestVersion = HttpVersion.Version20;
                client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrHigher;
            }).AddPolicyHandler(Policy.TimeoutAsync<HttpResponseMessage>(
                TimeSpan.FromSeconds(30),
                Polly.Timeout.TimeoutStrategy.Pessimistic,
                onTimeoutAsync: (context, timerspan, task) =>
                {
                    Console.WriteLine($"⏰ Request timed out after {timerspan}");
                    return Task.CompletedTask;
                })).AddTransientHttpErrorPolicy(polly => polly.CircuitBreakerAsync(
                    handledEventsAllowedBeforeBreaking: 5,
                    durationOfBreak: TimeSpan.FromMinutes(0.30),
                    onHalfOpen: () =>
                    {
                        Console.WriteLine("⚠️ Circuit half-open");
                    },
                    onBreak: (outcome, timespan) =>
                    {
                        Console.WriteLine($"🔌 Circuit opened for {timespan}");
                    },
                    onReset: () =>
                    {
                        Console.WriteLine("✅ Circuit reset");
                    })).AddTransientHttpErrorPolicy(polly => polly.WaitAndRetryAsync(3, retryCount =>
                    TimeSpan.FromSeconds(Math.Pow(2, retryCount)) +
                    TimeSpan.FromMilliseconds(Random.Shared.Next(0,100)),
                    onRetry: (outcome, timespan, retrycount, context) =>
                    {
                        Console.WriteLine($"🔄 Retry {retrycount} after {timespan}");
                    })).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler()
                    { 
                        EnableMultipleHttp2Connections = true,

                        PooledConnectionLifetime = TimeSpan.FromMinutes(15),
                        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(10),


                        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,

                        MaxConnectionsPerServer = 10,
                        UseCookies = false,
                        AllowAutoRedirect = false
                    });
        }
    }
}
