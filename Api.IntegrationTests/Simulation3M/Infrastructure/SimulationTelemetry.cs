using System.Collections.Concurrent;

namespace Api.IntegrationTests.Simulation3M.Infrastructure;

public sealed record SimulationDefect(
    string Phase,
    string Severity,          // Critical, High, Medium, Low
    string Operation,
    int HttpStatusCode,
    string Message,
    string? Details);

public sealed class LatencyStats
{
    private readonly ConcurrentBag<double> _samplesMs = new();

    public void Record(double elapsedMs) => _samplesMs.Add(elapsedMs);

    public int Count => _samplesMs.Count;

    public (double AvgMs, double P50Ms, double P95Ms, double P99Ms, double MaxMs) Compute()
    {
        var arr = _samplesMs.ToArray();
        if (arr.Length == 0) return (0, 0, 0, 0, 0);
        Array.Sort(arr);

        double Percentile(double p)
        {
            int idx = Math.Clamp((int)Math.Ceiling(p * arr.Length) - 1, 0, arr.Length - 1);
            return Math.Round(arr[idx], 2);
        }

        return (
            AvgMs: Math.Round(arr.Average(), 2),
            P50Ms: Percentile(0.50),
            P95Ms: Percentile(0.95),
            P99Ms: Percentile(0.99),
            MaxMs: Math.Round(arr[^1], 2)
        );
    }
}

public sealed class SimulationRegistry
{
    public const int MasterSeed = 20260101;
    public DateTime SimulationStart { get; } = new(2027, 1, 1, 8, 0, 0);
    // تتبع كل الكيانات المنشأة ببادئة SIM3M_ لعدم خلطها مع البيانات الأصلية
    public ConcurrentBag<int> CreatedRoleIds { get; } = new();
    public ConcurrentBag<int> CreatedUserIds { get; } = new();
    public ConcurrentBag<int> CreatedCategoryIds { get; } = new();
    public ConcurrentBag<int> CreatedProductIds { get; } = new();
    public ConcurrentBag<int> CreatedSupplierIds { get; } = new();
    public ConcurrentBag<int> CreatedCustomerIds { get; } = new();
    public ConcurrentBag<int> CreatedRegisterIds { get; } = new();
    public ConcurrentBag<int> CreatedLocationIds { get; } = new();
    public ConcurrentBag<int> CreatedAccountIds { get; } = new();
    public ConcurrentBag<int> CreatedPromotionIds { get; } = new();

    public ConcurrentBag<SimulationDefect> Defects { get; } = new();
    public ConcurrentDictionary<string, LatencyStats> Latencies { get; } = new();
    public ConcurrentDictionary<string, int> Counters { get; } = new();

    public void Increment(string counterName, int by = 1) =>
        Counters.AddOrUpdate(counterName, by, (_, old) => old + by);

    public void RecordLatency(string opName, double elapsedMs) =>
        Latencies.GetOrAdd(opName, _ => new LatencyStats()).Record(elapsedMs);

    public void RecordDefect(string phase, string severity, string operation, int statusCode, string message, string? details = null) =>
        Defects.Add(new SimulationDefect(phase, severity, operation, statusCode, message, details));

    public static class SimPhoneGenerator
    {
        private static long _counter = DateTime.UtcNow.Ticks / 10_000 % 7_500_000;

        public static string NextPhone()
        {
            long num = 1_000_000 + Interlocked.Increment(ref _counter) % 8_999_999;
            return $"77{num:D7}";
        }
    }
}