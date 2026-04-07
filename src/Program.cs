using EthernetTest.ConsoleSend;
using EthernetTest.DelegateException;
using EthernetTest.HttpBlock;
using EthernetTest.Parsing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polly;
using System.Net.Http;

class Program
{
    private readonly ILogger<Program> _logger;
    private readonly Consoled _consoled;

    public Program(ILogger<Program> logger, Consoled consoled)
    {
        _logger = logger;
        _consoled = consoled;
    }

    static async Task Main(string[] args)
    {
        try
        {
            var services = new ServiceCollection();

            // Логирование
            services.AddLogging(configure =>
            {
                configure.AddConsole();
                configure.SetMinimumLevel(LogLevel.Warning);
            });

            // HttpClient с Polly retry policy
            var retryPolicy = Policy
                .HandleResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode)
                .Or<HttpRequestException>()
                .WaitAndRetryAsync(new[]
                {
                    TimeSpan.FromSeconds(1),
                    TimeSpan.FromSeconds(3),
                    TimeSpan.FromSeconds(5)
                });

            services.AddHttpClient<RequestProvider>()
                .AddPolicyHandler(retryPolicy);

            services.AddHttpClient<PingCheckRequest>()
                .AddPolicyHandler(retryPolicy);

            services.AddMemoryCache();

            // HttpClient
            services.AddHttpClient("Client1", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(10);
            }).AddPolicyHandler(retryPolicy);

            services.AddHttpClient("client2", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(10);
            }).AddPolicyHandler(retryPolicy);

            // Регистрация сервисов
            services.AddSingleton<Consoled>();
            services.AddSingleton<JitterCass>();
            services.AddSingleton<DNScheck>();
            services.AddSingleton<PingCheckRequest>();
            services.AddSingleton<RequestProvider>();
            services.AddSingleton<Parser>();
            services.AddSingleton<ExceptionDelegate>();
            services.AddSingleton<HttpReqeustException>();
            services.AddSingleton<TaskCancelExceptionDelegate>();
            services.AddSingleton<SocketExceptionDelegate>();
            services.AddSingleton<JsonExceptionDelegate>();
            services.AddSingleton<SemaphoreSlim>(new SemaphoreSlim(1, 1));

            var serviceProvider = services.BuildServiceProvider();

            var program = new Program(
                serviceProvider.GetRequiredService<ILogger<Program>>(),
                serviceProvider.GetRequiredService<Consoled>()
            );

            await program.RunAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Критическая ошибка: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
        }
    }

    public async Task RunAsync()
    {
        _logger.LogInformation("Запуск программы...");
        await _consoled.Cons();
        _logger.LogInformation("Программа завершена.");
    }
}