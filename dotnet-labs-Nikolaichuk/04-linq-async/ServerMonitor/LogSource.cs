namespace ServerMonitor;

// Імітація віддалених серверів: кожен віддає свій журнал запитів із власною затримкою
public static class LogSource
{
    // Затримка відповіді кожного сервера, мс
    public static readonly Dictionary<string, int> Delays = new()
    {
        ["web-01"] = 2000,
        ["web-02"] = 1500,
        ["web-03"] = 1200,
        ["web-04"] = 1000
    };

    public static async Task<List<LogEntry>> LoadLogsAsync(string server, int delayMs,
        CancellationToken token = default)
    {
        await Task.Delay(delayMs, token);   // «мережевий запит» без блокування потоку
        DateTime now = DateTime.Now;

        // Записи: (хвилин тому, рівень, endpoint, час відповіді, мс)
        (int Minutes, string Level, string Endpoint, int Ms)[] rows = server switch
        {
            "web-01" => new[]
            {
                (58, "INFO", "/api/products", 120), (52, "INFO", "/api/orders", 210),
                (47, "WARN", "/api/orders", 340), (41, "INFO", "/api/login", 95),
                (35, "ERROR", "/api/orders", 820), (28, "INFO", "/api/products", 140),
                (21, "WARN", "/api/login", 310), (14, "INFO", "/api/products", 160),
                (6, "ERROR", "/api/payments", 1250)
            },
            "web-02" => new[]
            {
                (55, "INFO", "/api/login", 80), (49, "INFO", "/api/products", 110),
                (43, "ERROR", "/api/login", 600), (37, "INFO", "/api/orders", 190),
                (30, "WARN", "/api/products", 260), (22, "INFO", "/api/orders", 230),
                (15, "INFO", "/api/login", 70), (8, "ERROR", "/api/orders", 950)
            },
            "web-03" => new[]
            {
                (57, "INFO", "/api/products", 150), (50, "INFO", "/api/orders", 280),
                (44, "INFO", "/api/login", 130), (38, "WARN", "/api/orders", 390),
                (31, "INFO", "/api/products", 170), (24, "ERROR", "/api/products", 700),
                (17, "INFO", "/api/orders", 260), (10, "INFO", "/api/login", 120)
            },
            _ => Array.Empty<(int, string, string, int)>()   // web-04: резервний, журнал порожній
        };

        return rows.Select(r => new LogEntry(server, now.AddMinutes(-r.Minutes), r.Level,
                                             r.Endpoint, r.Ms))
                   .ToList();
    }
}
