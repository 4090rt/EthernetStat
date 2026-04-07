using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace EthernetTest.DelegateException
{
    public delegate Task<List<T>> SocketDelegate<T>(SocketException ex);
    public class SocketExceptionDelegate
    {
        private readonly ILogger<SocketExceptionDelegate> _logger;

        public SocketExceptionDelegate(ILogger<SocketExceptionDelegate> logger)
        {
            _logger = logger;
        }

        public async Task<List<T>> RunDelegate<T>(SocketDelegate<T> socketDelegate, SocketException ex)
        {
            return await socketDelegate(ex);
        }

        public async Task<List<T>> ExceptionMethod<T>(SocketException ex)
        {
            _logger.LogError("Возникло исключение сети" + ex.Message + ex.StackTrace);
            return new List<T>();
        }
    }
}
