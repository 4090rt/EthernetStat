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
    public class RequestProvider
    {
        private readonly ILogger<RequestProvider> _logger;
        private readonly IMemoryCache _memorycache;
        private readonly Parser _parse;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);
        private readonly ExceptionDelegate _exceptionDelegate;
        private readonly TaskCancelExceptionDelegate _TaskexceptionDelegate;
        private readonly HttpReqeustException _HttpexceptionDelegate;

        public RequestProvider(ILogger<RequestProvider> logger, IMemoryCache memorycache, Parser parse,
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

        public async Task<List<DataProviderInfo>> RequestCache(CancellationToken cancellation = default)
        {
            string cache_key = "cache_keyProvide";
            List<DataProviderInfo> oldcache = null;
            string stalecache = $"stale{cache_key}";

            if (_memorycache.TryGetValue(cache_key, out List<DataProviderInfo> cached))
            {
                string log = $"📦 Данные из кэша для {cached}";
                oldcache = cached;
                return cached;
            }

            await _semaphore.WaitAsync(cancellation);

            try
            {
                if (_memorycache.TryGetValue(cache_key, out List<DataProviderInfo> cached2))
                {
                    return cached2;
                }

                var fallback = Policy<List<DataProviderInfo>>
                    .Handle<Exception>()
                    .OrResult(r => r == null)
                    .FallbackAsync(
                    fallbackAction: async (outcome, context, ctx) =>
                    {
                        var Exceptions = outcome.Exception;
                        var Isempty = outcome.Result == null;

                        if (Exceptions != null)
                        {
                            _logger.LogWarning($"⚠️ Fallback by exception: {Exceptions.Message}");
                        }
                        if (Isempty)
                        {
                            _logger.LogWarning($"⚠️ Fallback by empty result");
                        }
                        if (oldcache != null)
                        {
                            _logger.LogInformation("✅ Fallback: возвращаю старые данные из кэша");
                            return oldcache;
                        }
                        if (_memorycache.TryGetValue(stalecache, out List<DataProviderInfo> stalecached))
                        {
                            _logger.LogInformation($"✅ Returning stale copy for {stalecached}");
                            return stalecached;
                        }
                        else
                        {
                            _logger.LogWarning("⚠️ Fallback: кэш пуст, возвращаю default");
                            return default;
                        }
                    },
                     onFallbackAsync: async (outcome, ctx) =>
                     {
                         _logger.LogError($"🆘 Fallback сработал: {outcome.Exception?.Message}");
                         await Task.CompletedTask;
                     });

                var resultfallbeck = await fallback.ExecuteAsync(async () =>
                {
                    var result = await Request(cancellation);

                    if (result != null && result.Count > 0)
                    {
                        var options = new MemoryCacheEntryOptions()
                        .SetAbsoluteExpiration(TimeSpan.FromMinutes(5))
                        .SetSlidingExpiration(TimeSpan.FromMinutes(2));

                        _memorycache.Set(cache_key, result, options);

                        var staleoptions = new MemoryCacheEntryOptions()
                        .SetAbsoluteExpiration(TimeSpan.FromMinutes(5));

                        _logger.LogInformation("✅ Cached fresh data for {CacheCode}", cache_key);
                        _memorycache.Set(stalecache, result, staleoptions);
                        return result;
                    }
                    else
                    {
                        _logger.LogInformation("✅ Using cached data for {CacheCode}", cache_key);
                        return default;
                    }
                });
                return resultfallbeck;
            }
            catch (Exception ex)
            {
                return await _exceptionDelegate.DelegateRun(_exceptionDelegate.ExceptionMethod<DataProviderInfo>, ex);
            }
            finally
            {
                _semaphore.Release();
            }
        }

        public async Task<List<DataProviderInfo>> Request(CancellationToken cancellation = default)
        {
            try
            {
                var client = _httpClientFactory.CreateClient("Client1");

                var options = new HttpRequestMessage(HttpMethod.Get, "https://ipinfo.io/json")
                {
                    Version = HttpVersion.Version20,
                    VersionPolicy = HttpVersionPolicy.RequestVersionOrHigher
                };

                var timer = System.Diagnostics.Stopwatch.StartNew();

                using HttpResponseMessage request = await client.SendAsync(options, cancellation).ConfigureAwait(false);
                timer.Stop();
                if (request.IsSuccessStatusCode)
                {
                    using var read = await request.Content.ReadAsStreamAsync().ConfigureAwait(false);

                    var parse = await _parse.Parsing(read).ConfigureAwait(false);

                    if (parse != null)
                    {
                        _logger.LogInformation("Успешно");
                        return parse;
                    }
                    else
                    {
                        _logger.LogWarning("Результат парсинга пуст");
                        return new List<DataProviderInfo>();
                    }
                }
                else
                {
                    _logger.LogError($"Возникла ошибка запрос. Статус код" + request.StatusCode);
                    return new List<DataProviderInfo>();
                }
            }
            catch (TaskCanceledException ex)
            {
                return await _TaskexceptionDelegate.RunDelegate(_TaskexceptionDelegate.ExceptionMethod<DataProviderInfo>, ex);
            }
            catch (HttpRequestException ex)
            {
                return await _HttpexceptionDelegate.RunDelegate(_HttpexceptionDelegate.ExceptionMethod<DataProviderInfo>, ex);
            }
            catch (Exception ex)
            {
                return await _exceptionDelegate.DelegateRun(_exceptionDelegate.ExceptionMethod<DataProviderInfo>, ex);
            }
        }
    }
}
