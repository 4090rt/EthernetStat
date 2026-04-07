using DirectoryStatistic.Http.ModelData;
using EthernetTest.DelegateException;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EthernetTest.HttpBlock
{
    public class JitterCass
    {
        private readonly ILogger<JitterCass> _logger;
        private readonly PingCheckRequest _pingCheckRequest;
        private readonly ExceptionDelegate _exceptionDelegate;
        private readonly TaskCancelExceptionDelegate _TaskexceptionDelegate;
        private readonly HttpReqeustException _HttpexceptionDelegate;
        private readonly IHttpClientFactory _httpClientFactory;

        public JitterCass(ILogger<JitterCass> logger, PingCheckRequest pingCheckRequest, IHttpClientFactory httpClientFactory, ExceptionDelegate exceptionDelegate,
            TaskCancelExceptionDelegate taskexceptionDelegate, HttpReqeustException httpexceptionDelegate)
        {
            _logger = logger;
            _pingCheckRequest = pingCheckRequest;
            _httpClientFactory = httpClientFactory;
            _exceptionDelegate = exceptionDelegate;
            _TaskexceptionDelegate = taskexceptionDelegate;
            _HttpexceptionDelegate = httpexceptionDelegate;
        }

        public async Task<List<long>> Request(string host, int count, CancellationToken cancellation = default)
        {
            var ResultPingRequests = new List<long>();
            try
            {
                _logger.LogInformation("Начинаю вызов ping запросов для вычисления отклонения");

                int co = 0;
                int countlogger = 0;

                while (co < count)
                {
                    var result = await _pingCheckRequest.CacheRequest(host, cancellation).ConfigureAwait(false);
                    await Task.Delay(100);

                    if (result != null)
                    {
                        foreach (var item in result)
                        {
                            var ping = item.PingMs;

                            if (ping > 0)
                            {
                                ResultPingRequests.Add(ping);
                                _logger.LogInformation($"Успешно добавлено  {countlogger}");
                            }
                            else
                            {
                                _logger.LogWarning("Ping пуст! Количество успешных запросов:" + countlogger);
                                return new List<long>();
                            }
                        }
                    }
                    else
                    {

                        _logger.LogWarning($"Результат запрос {countlogger} пуст!");
                        return new List<long>();
                    }
                    co++;
                    countlogger++;
                }
                return ResultPingRequests;
            }
            catch (TaskCanceledException ex)
            {
                return await _TaskexceptionDelegate.RunDelegate(_TaskexceptionDelegate.ExceptionMethod<long>, ex);
            }
            catch (HttpRequestException ex)
            {
                return await _HttpexceptionDelegate.RunDelegate(_HttpexceptionDelegate.ExceptionMethod<long>, ex);
            }
            catch (Exception ex)
            {
                return await _exceptionDelegate.DelegateRun(_exceptionDelegate.ExceptionMethod<long>, ex);
            }
        }
        public async Task<DataJitter> Jitter(string host, int count, CancellationToken cancellation = default)
        {
            try
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                var result = await Request(host, count, cancellation).ConfigureAwait(false);
                timer.Stop();

                int countS = 0;
                long MaxMs = 0;
                long MinxMs = 0;
                double Average = 0;
                double Jitterres = 0;
                double timerr = timer.ElapsedMilliseconds;

                _logger.LogInformation("Начинаю расчет среднего отклонения занчений пинга между замерами");

                if (result != null && result.Count > 0)
                {
                    countS = count;
                    MaxMs = result.Max();
                    MinxMs = result.Min();
                    Average = result.Average();

                    var difference = new List<long>();

                    for (int i = 1; i < result.Count; i++)
                    {
                        difference.Add(Math.Abs(result[i] - result[i - 1]));
                    }
                    Jitterres = difference.Average();

                    _logger.LogInformation("Расчет сделан успешно");
                    return new DataJitter
                    {
                        Count = count,
                        MaxMs = MaxMs,
                        MinMS = MinxMs,
                        Average = Average,
                        JitterMs = Jitterres,
                        Timer = timerr
                    };
                }
                else 
                {
                    _logger.LogWarning("Список пинга пуст!");
                    throw new InvalidOperationException("Пустой список");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError("Возникло исключение" + ex.Message + ex.StackTrace);
                throw new InvalidOperationException("Исключение при расчете");
            }
        }
    }
}
