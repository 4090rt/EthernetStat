using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace EthernetTest.DelegateException
{
    public delegate Task<List<T>> DelegateHttpException<T>(HttpRequestException ex);
    public class HttpReqeustException
    {
        private readonly ILogger<HttpReqeustException> _logger;

        public HttpReqeustException(ILogger<HttpReqeustException> logger)
        {
            _logger = logger;
        }

        public async Task<List<T>> RunDelegate<T>(DelegateHttpException<T> delegateHttpException, HttpRequestException ex)
        {
            return await delegateHttpException.Invoke(ex);
        }

        public async Task<List<T>> ExceptionMethod<T>(HttpRequestException ex)
        {
            _logger.LogError(ex, "Возникло исключение во время запроса" + ex.Message + ex.StackTrace);
            return new List<T>();
        }
    }
}
