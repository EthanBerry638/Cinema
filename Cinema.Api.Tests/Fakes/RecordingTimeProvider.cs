namespace Cinema.Api.Tests.Fakes;

public sealed class RecordingTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    private readonly List<TimeSpan> _delays = [];

    public IReadOnlyList<TimeSpan> Delays => _delays;

    public override DateTimeOffset GetUtcNow() => utcNow;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime != Timeout.InfiniteTimeSpan)
        {
            _delays.Add(dueTime);
            callback(state);
        }

        return NoOpTimer.Instance;
    }

    private sealed class NoOpTimer : ITimer
    {
        public static readonly NoOpTimer Instance = new();

        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
