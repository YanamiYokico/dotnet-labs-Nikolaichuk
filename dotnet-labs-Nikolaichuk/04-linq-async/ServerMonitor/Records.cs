namespace ServerMonitor;

// Запис журналу запитів одного сервера. Level: INFO, WARN або ERROR
public record LogEntry(string Server, DateTime Time, string Level, string Endpoint, int ResponseMs);

// Довідник серверів: SlaMs — допустимий час відповіді за угодою про рівень обслуговування
public record ServerInfo(string Name, string Region, int SlaMs);

// Рядок зведеної статистики сервера (виводиться в консоль і зберігається в JSON)
public record ServerStats(string Server, string Region, int SlaMs, int Requests,
                          int Info, int Warn, int Error,
                          double? AvgResponseMs, int? MaxResponseMs);
