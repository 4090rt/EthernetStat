using DirectoryStatistic.Http.ModelData;
using EthernetTest.DelegateException;
using EthernetTest.HttpBlock;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EthernetTest.ConsoleSend
{
    public class Consoled
    {
        private readonly ILogger<Consoled> _logger;
        private readonly ExceptionDelegate _exceptiondelegate;
        private readonly DNScheck _dnscheck;
        private readonly JitterCass _jitterCass;
        private readonly PingCheckRequest _pingcheckRequest;
        private readonly RequestProvider _requestprovider;
        public Consoled(JitterCass jitterCass, PingCheckRequest pingcheckRequest, RequestProvider requestprovider, ILogger<Consoled> logger,
            DNScheck dnscheck, ExceptionDelegate exceptiondelegate)
        {
            _jitterCass = jitterCass;
            _pingcheckRequest = pingcheckRequest;
            _requestprovider = requestprovider;
            _logger = logger;
            _dnscheck = dnscheck;
            _exceptiondelegate = exceptiondelegate;
        }

        public async Task Cons(CancellationToken cancellationToken = default)
        {
            try
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("=== ИНФОРМАЦИЯ О СЕТИ ===\n");



                Console.WriteLine("=== ИНФОРМАЦИЯ О ПРОВАЙДЕРЕ ===\n");
                var result = await _requestprovider.RequestCache();
                var first = result.FirstOrDefault();

                if (first != null)
                {
                    Console.WriteLine($"IP: {first.IP}");
                    Console.WriteLine($"Город: {first.City}");
                    Console.WriteLine($"Провайдер: {first.Org}");
                    Console.WriteLine($"Регион: {first.Region}");
                    Console.WriteLine($"Страна: {first.Country}");
                    Console.WriteLine($"Почтовый индекс: {first.Postal}");
                }
                else
                {
                    Console.WriteLine($"Не удалось получить данные");
                }

                Console.ForegroundColor = ConsoleColor.Red;



                Console.WriteLine("=== ЗАМЕР ПИНГА И ОТКЛОНЕНИЯ ===\n");
                Console.WriteLine("Замер пинга до Google (5 запросов)...");

                var jitterResult = await _jitterCass.Jitter("https://www.google.com", 5);

                if (jitterResult != null)
                {
                    Console.WriteLine($"\nКоличество замеров: {jitterResult.Count}");
                    Console.WriteLine($"Макс. пинг: {jitterResult.MaxMs} мс");
                    Console.WriteLine($"Мин. пинг: {jitterResult.MinMS} мс");
                    Console.WriteLine($"Средний пинг: {jitterResult.Average:F2} мс");
                    Console.WriteLine($"Jitter (отклонение): {jitterResult.JitterMs:F2} мс");
                    Console.WriteLine($"Общее время замера: {jitterResult.Timer} мс");
                }
                else
                {
                    Console.WriteLine($"Не удалось получить данные");
                }
                Console.ForegroundColor = ConsoleColor.Blue;



                Console.WriteLine("=== ЗАМЕР К ДНС ===\n");

                var dnsresult = await _dnscheck.CacheRequest("google.com", cancellationToken);
                var firstor = dnsresult.FirstOrDefault();
                if (dnsresult != null && firstor.Success)
                {
                    Console.WriteLine($"Хост: {firstor.Host}");
                    Console.WriteLine($"Время разрешения: {firstor.ResolveTime} мс");

                    if (firstor.IPv4 != null && firstor.IPv4.Length > 0)
                    {
                        Console.WriteLine("IPv4:");
                        foreach (var ip in dnsresult)
                        {
                            Console.WriteLine($"  {ip}");
                        }
                    }

                    if (firstor.IPv6 != null && firstor.IPv6.Length > 0)
                    {
                        Console.WriteLine("IPv6:");
                        foreach (var ip in firstor.IPv6)
                        {
                            Console.WriteLine($"  {ip}");
                        }
                    }
                }
                else
                {
                    Console.WriteLine($"Ошибка DNS: {firstor?.Error ?? "неизвестная ошибка"}");
                }

            }
            catch (Exception ex)
            {
                 await _exceptiondelegate.DelegateRun(_exceptiondelegate.ExceptionMethod<DataProviderInfo>, ex);
            }
            Console.ForegroundColor = ConsoleColor.White;
        }
    }
}
