using Application.Interfaces.Services;

namespace Api.IntegrationTests.Simulation3M.Infrastructure;

public sealed class SimulatedDateTimeProvider : IDateTimeProvider
{
    private readonly object _lock = new();
    private DateTime _currentLocalTime;

    public SimulatedDateTimeProvider(DateTime? initialLocalTime = null)
    {
        // التاريخ المرجعي الثابت لبداية المحاكاة: 1 يناير 2026 الساعة 08:00 صباحاً بتوقيت اليمن
        _currentLocalTime = DateTime.SpecifyKind(
            initialLocalTime ?? new DateTime(2026, 1, 1, 8, 0, 0),
            DateTimeKind.Unspecified);
    }

    public DateTime Now
    {
        get { lock (_lock) return _currentLocalTime; }
    }

    public DateTime Today
    {
        get { lock (_lock) return _currentLocalTime.Date; }
    }

    public DateTime UtcNow
    {
        get { lock (_lock) return DateTime.SpecifyKind(_currentLocalTime.AddHours(-3), DateTimeKind.Utc); }
    }

    public void SetLocalTime(DateTime localTime)
    {
        lock (_lock)
            _currentLocalTime = DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified);
    }

    public void Advance(TimeSpan delta)
    {
        lock (_lock)
            _currentLocalTime = DateTime.SpecifyKind(_currentLocalTime.Add(delta), DateTimeKind.Unspecified);
    }

    public void AdvanceDays(int days, int hour = 8, int minute = 0)
    {
        lock (_lock)
        {
            var nextDate = _currentLocalTime.Date.AddDays(days);
            _currentLocalTime = DateTime.SpecifyKind(
                new DateTime(nextDate.Year, nextDate.Month, nextDate.Day, hour, minute, 0),
                DateTimeKind.Unspecified);
        }
    }
}