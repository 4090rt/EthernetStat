using DirectoryStatistic.Http.ModelData;
using EthernetTest.DelegateException;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace EthernetTest.Parsing
{
    public class Parser
    {
        private readonly ILogger<Parser> _logger;
        private readonly ExceptionDelegate _exceptionDelegate;

        public Parser(ILogger<Parser> logger, ExceptionDelegate exceptionDelegate)
        { 
            _logger = logger;
            _exceptionDelegate = exceptionDelegate;
        }

        public async Task<List<DataProviderInfo>> Parsing(Stream stream)
        {
            try
            {
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                };

                var result = await JsonSerializer.DeserializeAsync<DataProviderInfo>(stream, options);

                if (result != null)
                {
                    _logger.LogInformation("Успешно распаршено!");
                    return new List<DataProviderInfo> { result };
                }
                else
                {
                    _logger.LogInformation("объект парсинга не найден");
                    return new List<DataProviderInfo>();
                }
            }
            catch (Exception ex)
            {
               return  await _exceptionDelegate.DelegateRun(_exceptionDelegate.ExceptionMethod<DataProviderInfo>, ex);
            }
        }
    }
}
