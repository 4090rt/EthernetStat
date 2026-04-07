using DirectoryStatistic.Http.ModelData;
using EthernetTest.DelegateException;
using EthernetTest.Parsing;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Polly;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace EthernetTest.HttpBlock
{
    public class PingCheckRequest
    {
        private readonly ILogger<PingCheckRequest> _logger;
        private readonly IMemoryCache _memorycache;
        private readonly Parser _parse;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);
        private readonly ExceptionDelegate _exceptionDelegate;
        private readonly TaskCancelExceptionDelegate _TaskexceptionDelegate;
        private readonly HttpReqeustException _HttpexceptionDelegate;

        public PingCheckRequest(ILogger<PingCheckRequest> logger, IMemoryCache memorycache, Parser parse,
            IHttpClientFactory httpClientFactory, SemaphoreSlim semaphore, ExceptionDelegate exceptionDelegate,
            TaskCancelExceptionDelegate taskexceptionDelegate, HttpReqeustException httpexceptionDelegate)
        {
            _logger = logger;
            _memorycache = memorycache;
            _parse = parse;
            _httpClientFactory = httpClientFactory;
            _semaphore = semaphore;
            _exceptionDelegate = exceptionDelegate;
            _TaskexceptionDelegate = taskexceptionDelegate;
            _HttpexceptionDelegate = httpexceptionDelegate;
        }

        public async Task<List<DataPing>> CacheRequest(string host,CancellationToken cancellation = default)
        {
            string cache_key = $"cacheleyping{host}";
            List<DataPing> oldcache = null;
            string stalekey = $"stalekey{cache_key}";
            if(_memorycache.TryGetValue(cache_key, out List<DataPing> cached))
            {
                oldcache = cached;
                return cached;
            }

            await _semaphore.WaitAsync(cancellation);
            try
            {
                if (_memorycache.TryGetValue(cache_key, out List<DataPing> cached2))
                {
                    return cached2;
                }

                var fallback = Policy<List<DataPing>>
                    .Handle<Exception>()
                    .OrResult(r => r == null)
                    .FallbackAsync(
                    fallbackAction: async (outcome, context, ctx) =>
                    {
                        var exception = outcome.Exception;
                        var isEty = outcome.Result == null;

                        if (exception != null)
                        {
                            _logger.LogWarning($"⚠️ Fallback by exception: {exception.Message}");
                        }
                        if (isEty)
                        {
                            _logger.LogWarning($"⚠️ Fallback by empty result");
                        }
                        if (oldcache != null)
                        {
                            _logger.LogInformation("✅ Fallback: возвращаю старые данные из кэша");
                            return oldcache;
                        }
                        if (_memorycache.TryGetValue(stalekey, out List<DataPing> stalecached))
                        {
                            _logger.LogInformation($"✅ Returning stale copy for {stalecached}");
                            return stalecached;
                        }
                        else
                        {
                            _logger.LogWarning("⚠️ Fallback: кэш пуст, возвращаю default");
                            return default;
                        }

                    }, onFallbackAsync: async (outcome, ctx) =>
                    {
                        _logger.LogError($"🆘 Fallback сработал: {outcome.Exception?.Message}");
                        await Task.CompletedTask;
                    });

                var fallbackresult = await fallback.ExecuteAsync( async () =>
                {
                    var result = await Request(host, cancellation).ConfigureAwait(false);

                    if (result != null)
                    {
                        var options = new MemoryCacheEntryOptions()
                        .SetAbsoluteExpiration(TimeSpan.FromMinutes(1))
                        .SetAbsoluteExpiration(TimeSpan.FromMinutes(0.30));

                        _memorycache.Set(cache_key, result, options);

                        var staleoptions = new MemoryCacheEntryOptions()
                        .SetAbsoluteExpiration(TimeSpan.FromMinutes(1));

                        _memorycache.Set(stalekey, result, staleoptions);
                        _logger.LogInformation("✅ Cached fresh data for {CacheCode}", cache_key);
                        return result;
                    }
                    else
                    {
                        _logger.LogInformation("✅ Using cached data for {CacheCode}", cache_key);
                        return default;
                    }
                });
                return fallbackresult;
            }
            catch (Exception ex)
            {
                return await _exceptionDelegate.DelegateRun(_exceptionDelegate.ExceptionMethod<DataPing>, ex);
            }
            finally 
            { 
                _semaphore.Release();
            }
        }

        public async Task<List<DataPing>> Request(string host, CancellationToken cancellation = default)
        {
            try
            {
                var client = _httpClientFactory.CreateClient("client2");

                var options = new HttpRequestMessage(HttpMethod.Get, "https://www.google.com/generate_204")
                {
                    Version = HttpVersion.Version20,
                    VersionPolicy = HttpVersionPolicy.RequestVersionOrHigher
                };

                _logger.LogInformation("Начинаю замер пинга до Google (generate_204)");
                var timer  = System.Diagnostics.Stopwatch.StartNew();
                using HttpResponseMessage responce = await client.SendAsync(options, cancellation).ConfigureAwait(false);
                timer.Stop();
                if (responce.IsSuccessStatusCode) 
                {
                    var ping = timer.ElapsedMilliseconds / 2;

                    if (responce != null)
                    {
                        return new List<DataPing>
                        {
                            new DataPing
                            {
                                Host = host,
                                PingMs = ping,
                                Error = null,
                                Status = "success"
                            }
                        };
                    }
                    else
                    {
                        return new List<DataPing>
                        {
                            new DataPing
                            {
                                Host = host,
                                PingMs = 0,
                                Error = "result is null",
                                Status = "error"
                            }
                        };
                    }
               }
                else 
                {
                    return new List<DataPing>
                    {
                            new DataPing
                            {
                                Host = host,
                                PingMs = 0,
                                Error = "ошибка зпроса" + responce.StatusCode,
                                Status = "error"
                            }
                    };
                }
            }   
            catch (TaskCanceledException ex)
            {
                _logger.LogError(ex, "Операция отменена по таймауту");
                return new List<DataPing>
                        {
                            new DataPing
                            {
                                Host = host,
                                PingMs = 0,
                                Error = "timeout",
                                Status = "error"
                            }
                        };
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Исключение Http");
                return new List<DataPing>
                    {
                        new DataPing
                        {
                        Host = host,
                        PingMs = 0,
                        Status = "error",
                        Error = ex.Message
                        }
                    };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Исключение");
                return new List<DataPing>
                    {
                        new DataPing
                        {
                        Host = host,
                        PingMs = 0,
                        Status = "error",
                        Error = "Непредвиденное исключение исключение" + ex.Message
                        }
                    };
            }
        }
    }
}
