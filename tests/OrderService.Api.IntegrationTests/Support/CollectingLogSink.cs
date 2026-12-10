using System.Collections.Concurrent;
using Serilog.Core;
using Serilog.Events;

namespace OrderService.Api.IntegrationTests.Support;

internal sealed class CollectingLogSink : ILogEventSink
{
    private readonly ConcurrentQueue<LogEvent> _events = new();

    public IReadOnlyCollection<LogEvent> Events => _events;

    public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);
}
