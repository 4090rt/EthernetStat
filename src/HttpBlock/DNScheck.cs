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
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace EthernetTest.HttpBlock
{
    public class DNScheck
    {
        private readonly ILogger<DNScheck> _logger;
        private readonly IMemoryCache _memorycache;
        private readonly Parser _parse;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);
        private readonly ExceptionDelegate _exceptionDelegate;
        private readonly TaskCancelExceptionDelegate _TaskexceptionDelegate;
        private readonly HttpReqeustException _HttpexceptionDelegate;
        private readonly TimeSpan _timeout = TimeSpan.FromSeconds(3);
        private readonly SocketExceptionDelegate _socketExceptionDelegate;

        public DNScheck(ILogger<DNScheck> logger, IMemoryCache memorycache, Parser parse,
            IHttpClientFactory httpClientFactory, SemaphoreSlim semaphore, ExceptionDelegate exceptionDelegate,
            TaskCancelExceptionDelegate taskexceptionDelegate, HttpReqeustException httpexceptionDelegate, SocketExceptionDelegate socketExceptionDelegate)
        {
            _logger = logger;
            _memorycache = memorycache;
            _parse = parse;
            _httpClientFactory = httpClientFactory;
            _semaphore = semaphore;
            _exceptionDelegate = exceptionDelegate;
            _TaskexceptionDelegate = taskexceptionDelegate;
            _HttpexceptionDelegate = httpexceptionDelegate;
            _socketExceptionDelegate = socketExceptionDelegate;
        }

        public async Task<List<DataResult>> CacheRequest(string host, CancellationToken cancellation)
        {
            string cache_key = "cache_keyProvide";
            List<DataResult> oldcache = null;
            string stalecache = $"stale{cache_key}";

            if (_memorycache.TryGetValue(cache_key, out List<DataResult> cached))
            {
                string log = $"📦 Данные из кэша для {cached}";
                oldcache = cached;
                return cached;
            }

            await _semaphore.WaitAsync(cancellation);

            try
            {
                if (_memorycache.TryGetValue(cache_key, out List<DataResult> cached2))
                {
                    return cached2;
                }

                var fallback = Policy<List<DataResult>>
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
                        if (_memorycache.TryGetValue(stalecache, out List<DataResult> stalecached))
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
                    var result = await Requests(host,cancellation);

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
                return await _exceptionDelegate.DelegateRun(_exceptionDelegate.ExceptionMethod<DataResult>, ex);
            }
            finally
            {
                _semaphore.Release();
            }
        }

        public async Task<List<DataResult>> Requests(string host,CancellationToken cancellation)
        {
            try
            {
                var ctx = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                ctx.CancelAfter(_timeout);

                var timer = System.Diagnostics.Stopwatch.StartNew();
                var result = await Dns.GetHostAddressesAsync(host, ctx.Token).ConfigureAwait(false);
                timer.Stop();
                if (result != null && result.Length > 0)
                {
                    var ipv4 = result.Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToArray();
                    var ipv6 = result.Where(a => a.AddressFamily == AddressFamily.InterNetworkV6).ToArray();

                    return new List<DataResult>
                    {
                        new DataResult
                        {
                            Host = host,
                            Addresses = result,
                            IPv4 = ipv4.Select(a => a.ToString()).ToArray(),
                            IPv6 = ipv6.Select(a => a.ToString()).ToArray(),
                            ResolveTime = timer.ElapsedMilliseconds,
                            Success = true,
                            Error = null
                        }
                    };
                }
                else
                {
                    _logger.LogError("результат null");
                    return new List<DataResult>
                    {
                        new DataResult
                        {
                            Host = host,
                            Addresses = null,
                            IPv4 = Array.Empty<string>(),
                            IPv6 = Array.Empty<string>(),
                            ResolveTime = 0,
                            Success = false,
                            Error = "null result"
                        }
                    };
                }
            }
            catch (TaskCanceledException ex)
            {
              return  await _TaskexceptionDelegate.RunDelegate(_TaskexceptionDelegate.ExceptionMethod<DataResult>, ex);
            }
            catch (SocketException ex)
            {
                return await _socketExceptionDelegate.RunDelegate(_socketExceptionDelegate.ExceptionMethod<DataResult>, ex);
            }
            catch (Exception ex)
            {
               return await _exceptionDelegate.DelegateRun(_exceptionDelegate.ExceptionMethod<DataResult>, ex);
            }
        }
    }
}
