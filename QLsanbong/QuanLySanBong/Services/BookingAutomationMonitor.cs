namespace QuanLySanBong.Services;

public sealed record BookingAutomationActivity(DateTime At, string Kind, string Description, bool Succeeded = true);

public sealed record BookingAutomationSnapshot(
    DateTime StartedAt,
    DateTime? LastCycleAt,
    bool IsRunning,
    string? LastError,
    IReadOnlyList<BookingAutomationActivity> Activities);

/// <summary>In-memory status and recent activity for the background booking automation.</summary>
public sealed class BookingAutomationMonitor
{
    private readonly object _gate = new();
    private readonly Queue<BookingAutomationActivity> _activities = new();
    private DateTime? _lastCycleAt;
    private bool _isRunning;
    private string? _lastError;

    public DateTime StartedAt { get; } = DateTime.Now;

    public void BeginCycle()
    {
        lock (_gate)
        {
            _isRunning = true;
            _lastError = null;
        }
    }

    public void CompleteCycle()
    {
        lock (_gate)
        {
            _isRunning = false;
            _lastCycleAt = DateTime.Now;
        }
    }

    public void FailCycle(string message)
    {
        lock (_gate)
        {
            _isRunning = false;
            _lastCycleAt = DateTime.Now;
            _lastError = message;
        }
        Record("Lỗi tác vụ", message, succeeded: false);
    }

    public void Record(string kind, string description, bool succeeded = true)
    {
        lock (_gate)
        {
            _activities.Enqueue(new BookingAutomationActivity(DateTime.Now, kind, description, succeeded));
            while (_activities.Count > 50)
                _activities.Dequeue();
        }
    }

    public BookingAutomationSnapshot GetSnapshot()
    {
        lock (_gate)
            return new BookingAutomationSnapshot(StartedAt, _lastCycleAt, _isRunning, _lastError,
                _activities.Reverse().ToArray());
    }
}
