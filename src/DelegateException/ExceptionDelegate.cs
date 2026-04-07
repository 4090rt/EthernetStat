using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace EthernetTest.DelegateException
{
    public delegate Task<List<T>> ExceptionDelegates<T>(Exception ex);
    public class ExceptionDelegate
    {
        private readonly ILogger<ExceptionDelegate> _logger;

        public ExceptionDelegate(ILogger<ExceptionDelegate> logger)
        {
            _logger = logger;
        }

        public async Task<List<T>> DelegateRun<T>(ExceptionDelegates<T> exceptionDelegate, Exception ex)
        {
            return await exceptionDelegate.Invoke(ex);
        }

        public async Task<List<T>> ExceptionMethod<T>(Exception ex)
        {
            _logger.LogInformation("Возникло исключение" + ex.Message + ex.StackTrace);
            return new List<T>();
        }
    }
}
