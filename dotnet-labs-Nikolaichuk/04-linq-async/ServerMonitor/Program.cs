using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace ServerMonitor;

class Program
{
    // Довідник серверів (друга колекція для Join). Список серверів беремо з довідника,
    // а не з журналів, тому резервний web-04 без запитів теж потрапляє в статистику
    static readonly List<ServerInfo> Servers = new()
    {
        new ServerInfo("web-01", "EU-Central", 300),
        new ServerInfo("web-02", "EU-West", 250),
        new ServerInfo("web-03", "US-East", 800),
        new ServerInfo("web-04", "EU-Central (резерв)", 300)
    };

    static List<LogEntry> _logs = new();

    static async Task Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        bool isRunning = true;

        while (isRunning)
        {
            PrintMenu();
            int choice = ReadInt("Ваш вибір: ", 0, 9);

            switch (choice)
            {
                case 1: await LoadParallelAsync(); break;
                case 2: await LoadSequentialAsync(); break;
                case 3: ShowServerStats(); break;
                case 4: ShowSlaViolations(); break;
                case 5: ShowErrorsByEndpoint(); break;
                case 6: CheckServer(); break;
                case 7: await SaveReportAsync(); break;
                case 8: ShowTopSlowest(); break;
                case 9: await LoadWithTimeoutAsync(); break;
                case 0: isRunning = false; break;
            }
        }

        Console.WriteLine("Роботу завершено.");
    }

    static void PrintMenu()
    {
        Console.WriteLine("\n=== Моніторинг вебсерверів ===");
        Console.WriteLine("0. Вихід");
        Console.WriteLine("1. Завантажити журнали (паралельно, Task.WhenAll)");
        Console.WriteLine("2. Завантажити журнали (послідовно)");
        Console.WriteLine("3. Статистика серверів");
        Console.WriteLine("4. Порушення SLA");
        Console.WriteLine("5. Помилки за endpoint");
        Console.WriteLine("6. Перевірка сервера на відповідність SLA");
        Console.WriteLine("7. Зберегти статистику в JSON");
        Console.WriteLine("8. Топ-5 найповільніших запитів");
        Console.WriteLine("9. Паралельне завантаження з тайм-аутом 1,5 с");
    }

    // === Асинхронне завантаження ===

    static async Task LoadParallelAsync()
    {
        Stopwatch sw = Stopwatch.StartNew();
        // Усі запити стартують одразу, WhenAll чекає найдовшого з них
        List<Task<List<LogEntry>>> tasks = Servers
            .Select(s => LogSource.LoadLogsAsync(s.Name, LogSource.Delays[s.Name]))
            .ToList();
        List<LogEntry>[] results = await Task.WhenAll(tasks);
        sw.Stop();

        _logs = results.SelectMany(list => list).ToList();
        Console.WriteLine($"Паралельно: завантажено {_logs.Count} записів з {Servers.Count} серверів "
                          + $"за {sw.Elapsed.TotalSeconds:F2} с.");
    }

    static async Task LoadSequentialAsync()
    {
        Stopwatch sw = Stopwatch.StartNew();
        List<LogEntry> all = new();
        // Кожен await чекає завершення попереднього запиту: затримки додаються
        foreach (ServerInfo server in Servers)
        {
            List<LogEntry> part = await LogSource.LoadLogsAsync(server.Name,
                                                                LogSource.Delays[server.Name]);
            Console.WriteLine($"  {server.Name}: {part.Count} записів "
                              + $"({sw.Elapsed.TotalSeconds:F2} с від початку)");
            all.AddRange(part);
        }
        sw.Stop();

        _logs = all;
        Console.WriteLine($"Послідовно: завантажено {_logs.Count} записів з {Servers.Count} серверів "
                          + $"за {sw.Elapsed.TotalSeconds:F2} с.");
    }

    static async Task LoadWithTimeoutAsync()
    {
        using CancellationTokenSource cts = new(TimeSpan.FromSeconds(1.5));
        Stopwatch sw = Stopwatch.StartNew();
        try
        {
            List<LogEntry>[] results = await Task.WhenAll(Servers.Select(s =>
                LogSource.LoadLogsAsync(s.Name, LogSource.Delays[s.Name], cts.Token)));
            _logs = results.SelectMany(list => list).ToList();
            Console.WriteLine($"Завантажено {_logs.Count} записів за {sw.Elapsed.TotalSeconds:F2} с.");
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine($"Тайм-аут: сервери не відповіли за 1,5 с "
                              + $"(скасовано через {sw.Elapsed.TotalSeconds:F2} с). "
                              + "Попередні дані залишено без змін.");
        }
    }

    // === Запити LINQ ===

    // Статистика серверів: синтаксис запиту з join ... into (GroupJoin) і GroupBy за рівнем
    static List<ServerStats> BuildServerStats() =>
        (from server in Servers
         join log in _logs on server.Name equals log.Server into serverLogs
         let levels = serverLogs.GroupBy(l => l.Level)
                                .ToDictionary(g => g.Key, g => g.Count())
         orderby server.Name
         select new ServerStats(
             server.Name, server.Region, server.SlaMs, serverLogs.Count(),
             levels.GetValueOrDefault("INFO"), levels.GetValueOrDefault("WARN"),
             levels.GetValueOrDefault("ERROR"),
             // Average і Max на порожній послідовності викидають виняток — перевіряємо Any
             serverLogs.Any() ? Math.Round(serverLogs.Average(l => l.ResponseMs), 1) : null,
             serverLogs.Any() ? serverLogs.Max(l => l.ResponseMs) : null))
        .ToList();

    static void ShowServerStats()
    {
        if (!HasLogs()) return;

        Console.WriteLine($"{"Сервер",-8} {"Регіон",-20} {"SLA",5} {"Запитів",8} {"INFO",5} {"WARN",5} "
                          + $"{"ERROR",6} {"Сер., мс",9} {"Макс., мс",10}");
        foreach (ServerStats s in BuildServerStats())
        {
            string times = s.Requests == 0
                ? $"{"немає запитів",20}"
                : $"{s.AvgResponseMs,9:F1} {s.MaxResponseMs,10}";
            Console.WriteLine($"{s.Server,-8} {s.Region,-20} {s.SlaMs,5} {s.Requests,8} {s.Info,5} "
                              + $"{s.Warn,5} {s.Error,6} {times}");
        }
    }

    // Порушення SLA: Join журналів з довідником, проєкція в анонімний тип,
    // сортування за сервером, потім за часом від нових до старих
    static void ShowSlaViolations()
    {
        if (!HasLogs()) return;

        var violations = _logs
            .Join(Servers, log => log.Server, server => server.Name,
                  (log, server) => new { log.Server, log.Time, log.Endpoint, log.Level,
                                         log.ResponseMs, server.SlaMs })
            .Where(x => x.ResponseMs > x.SlaMs)
            .OrderBy(x => x.Server)
            .ThenByDescending(x => x.Time)
            .ToList();

        Console.WriteLine($"Порушень SLA: {violations.Count}");
        foreach (var v in violations)
        {
            Console.WriteLine($"{v.Server,-8} {v.Time:HH:mm} {v.Level,-6} {v.Endpoint,-15} "
                              + $"{v.ResponseMs,5} мс > {v.SlaMs} мс (+{v.ResponseMs - v.SlaMs})");
        }
    }

    static void ShowErrorsByEndpoint()
    {
        if (!HasLogs()) return;

        string endpoint = ReadText("Endpoint (напр. /api/orders): ");
        List<LogEntry> errors = _logs
            .Where(l => l.Level == "ERROR"
                        && string.Equals(l.Endpoint, endpoint, StringComparison.OrdinalIgnoreCase))
            .OrderBy(l => l.Time)
            .ToList();

        if (errors.Count == 0)
        {
            Console.WriteLine($"Помилок для {endpoint} немає.");
            return;
        }

        errors.ForEach(e => Console.WriteLine($"{e.Time:HH:mm} {e.Server,-8} {e.Endpoint,-15} "
                                              + $"{e.ResponseMs,5} мс"));
    }

    static void CheckServer()
    {
        if (!HasLogs()) return;

        string name = ReadText("Назва сервера (web-01 ... web-04): ");
        ServerInfo? server = Servers.FirstOrDefault(
            s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
        if (server is null)
        {
            Console.WriteLine($"Сервера {name} немає в довіднику.");
            return;
        }

        List<LogEntry> serverLogs = _logs.Where(l => l.Server == server.Name).ToList();

        // All на порожній послідовності повертає true, тому порожній журнал перевіряємо окремо
        if (!serverLogs.Any())
        {
            Console.WriteLine($"{server.Name}: немає даних для перевірки.");
        }
        else if (serverLogs.All(l => l.ResponseMs <= server.SlaMs))
        {
            Console.WriteLine($"{server.Name}: усі {serverLogs.Count} запитів у межах SLA "
                              + $"({server.SlaMs} мс).");
        }
        else
        {
            int over = serverLogs.Count(l => l.ResponseMs > server.SlaMs);
            Console.WriteLine($"{server.Name}: SLA порушено, {over} з {serverLogs.Count} запитів "
                              + $"довші за {server.SlaMs} мс.");
        }
    }

    static void ShowTopSlowest()
    {
        if (!HasLogs()) return;

        _logs.OrderByDescending(l => l.ResponseMs)
             .Take(5)
             .Select((l, i) => $"{i + 1}. {l.Server,-8} {l.Endpoint,-15} {l.Level,-6} "
                               + $"{l.ResponseMs,5} мс")
             .ToList()
             .ForEach(Console.WriteLine);
    }

    // === Збереження звіту ===

    static async Task SaveReportAsync()
    {
        if (!HasLogs()) return;

        Console.Write("Файл звіту (Enter — report.json): ");
        string? input = Console.ReadLine();
        string path = string.IsNullOrWhiteSpace(input) ? "report.json" : input.Trim();

        var report = new
        {
            GeneratedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            TotalRequests = _logs.Count,
            Servers = BuildServerStats()
        };
        JsonSerializerOptions options = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)   // кирилиця без \u-кодів
        };

        try
        {
            string json = JsonSerializer.Serialize(report, options);
            await File.WriteAllTextAsync(path, json);
            Console.WriteLine($"Звіт збережено: {Path.GetFullPath(path)}");
        }
        catch (IOException ex)
        {
            Console.WriteLine($"Помилка запису файлу: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            Console.WriteLine($"Немає доступу до файлу: {ex.Message}");
        }
    }

    // === Допоміжні методи ===

    static bool HasLogs()
    {
        if (_logs.Count > 0) return true;
        Console.WriteLine("Спочатку завантажте журнали (пункт 1 або 2).");
        return false;
    }

    static string ReadText(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();

            if (!string.IsNullOrWhiteSpace(input))
            {
                return input.Trim();
            }

            Console.WriteLine("Значення не може бути порожнім.");
        }
    }

    static int ReadInt(string prompt, int min = int.MinValue, int max = int.MaxValue)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();

            if (int.TryParse(input, out int value) && value >= min && value <= max)
            {
                return value;
            }

            Console.WriteLine($"Помилка: введіть ціле число від {min} до {max}.");
        }
    }
}
