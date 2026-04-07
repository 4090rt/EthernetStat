# EthernetTest

Консольное приложение на .NET 8 для диагностики сети и получения информации о провайдере.

## Описание

Приложение выполняет следующие задачи:

- **Информация о провайдере** — получает данные о текущем IP-адресе, городе, регионе, стране и провайдере через API `ipinfo.io`
- **Замер пинга и джиттера** — измеряет задержку до серверов Google (generate_204), рассчитывает минимальный, максимальный и средний пинг, а также отклонение (jitter)
- **DNS разрешение** — выполняет разрешение DNS для указанного хоста, с поддержкой IPv4 и IPv6

## Технологии

- **.NET 8** — платформа
- **Microsoft.Extensions.DependencyInjection** — внедрение зависимостей
- **Microsoft.Extensions.Http** — типизированные HttpClient
- **Microsoft.Extensions.Caching.Memory** — кеширование в памяти
- **Polly** — политики устойчивости (Retry, Circuit Breaker, Timeout, Fallback)
- **System.Text.Json** — парсинг JSON
- **ILogger** — логирование

## Архитектура проекта

```
EthernetTest/
├── Program.cs                        # Точка входа, настройка DI
├── ConsoleSend/
│   └── Consoled.cs                   # Основной сценарий: вывод информации о сети
├── HttpBlock/
│   ├── RequestProvider.cs            # Запрос данных о провайдере (ipinfo.io)
│   ├── PingCheckRequest.cs           # Замер пинга до Google
│   ├── JitterCass.cs                 # Расчет джиттера (отклонения пинга)
│   └── DNScheck.cs                   # DNS разрешение хостов
├── Parsing/
│   └── Parser.cs                     # Парсинг JSON-ответов
├── DelegatesClients/
│   └── ClientDelegate.cs             # Делегаты и настройка HttpClient (Circuit Breaker, Retry)
├── DelegateException/
│   ├── ExceptionDelegate.cs          # Базовая обработка исключений через делегаты
│   ├── HttpReqeustException.cs       # Обработка HttpRequestException
│   ├── TaskCancelExceptionDelegate.cs# Обработка TaskCanceledException
│   ├── SocketExceptionDelegate.cs    # Обработка SocketException
│   ├── JsonExceptionDelegate.cs      # Обработка JsonException
│   └── ModelData/
│       ├── DataProviderInfo.cs       # Модель данных провайдера
│       ├── DataPing.cs               # Модель данных пинга
│       ├── DataJitter.cs             # Модель данных джиттера
│       └── DataResult.cs             # Модель данных DNS
└── Dockerfile                        # Контейнеризация
```

## Ключевые особенности

### Политики Polly

- **Retry** — экспоненциальный повторный запрос с джиттером (1с, 3с, 5с)
- **Circuit Breaker** — разрыв цепи после 5 неудачных попыток, восстановление через 1 минуту
- **Timeout** — таймаут запроса 30 секунд (пессимистичная стратегия)
- **Fallback** — возврат кешированных данных при сбое

### Кеширование

- Данные кешируются в памяти с настраиваемым временем жизни
- Реализован механизм stale-кэша для fallback-сценариев
- SemaphoreSlim для предотвращения конкурентных запросов к одному ресурсу

### HTTP-клиент

- HTTP/2 с поддержкой множественных соединений
- Автоматическая декомпрессия (Brotli, GZip, Deflate)
- Пул соединений с настраиваемым временем жизни

## Сборка и запуск

### Требования

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Docker](https://www.docker.com/) (опционально)

### Локальный запуск

```bash
dotnet restore
dotnet build
dotnet run
```

### Запуск в Docker

```bash
docker build -t ethernet-test .
docker run --rm ethernet-test
```

## Пример вывода

```
=== ИНФОРМАЦИЯ О СЕТИ ===

=== ИНФОРМАЦИЯ О ПРОВАЙДЕРЕ ===
IP: 123.45.67.89
Город: Moscow
Провайдер: Rostelecom
Регион: Moscow
Страна: RU
Почтовый индекс: 101000

=== ЗАМЕР ПИНГА И ОТКЛОНЕНИЯ ===
Замер пинга до Google (5 запросов)...
Количество замеров: 5
Макс. пинг: 45 мс
Мин. пинг: 12 мс
Средний пинг: 23.40 мс
Jitter (отклонение): 8.20 мс
Общее время замера: 234 мс

=== ЗАМЕР К ДНС ===
Хост: google.com
Время разрешения: 15 мс
IPv4:
  142.250.74.46
IPv6:
  2a00:1450:4001:81d::200e
```

## Структура решения

| Проект | Описание |
|--------|----------|
| `EthernetTest` | Основное консольное приложение |

## Лицензия

MIT
