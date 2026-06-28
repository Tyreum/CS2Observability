using CS2Observability.Models;

namespace CS2Observability.State;

public sealed class EventStore
{
    private readonly object _lock = new();
    private readonly ObservabilityEvent[] _buffer;
    private int _head;
    private int _count;

    public EventStore(int capacity)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _buffer = new ObservabilityEvent[capacity];
    }

    public void Add(ObservabilityEvent observabilityEvent)
    {
        lock (_lock)
        {
            _buffer[_head] = observabilityEvent;
            _head = (_head + 1) % _buffer.Length;
            if (_count < _buffer.Length)
            {
                _count++;
            }
        }
    }

    public IReadOnlyList<ObservabilityEvent> GetRecent(int? limit = null)
    {
        lock (_lock)
        {
            var take = limit is null ? _count : Math.Min(limit.Value, _count);
            var result = new List<ObservabilityEvent>(take);

            for (var i = 0; i < take; i++)
            {
                var index = (_head - 1 - i + _buffer.Length) % _buffer.Length;
                result.Add(_buffer[index]);
            }

            return result;
        }
    }
}
