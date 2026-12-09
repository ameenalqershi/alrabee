using System.Diagnostics;
using System.Diagnostics.Metrics;
namespace AlRabee.Infrastructure.Operations;

public static class OperationsTelemetry
{
    public const string Name = "AlRabee.Operations";
    public static readonly ActivitySource Activities = new(Name);
    public static readonly Meter Meter = new(Name);
    private static readonly Counter<long> Runs = Meter.CreateCounter<long>("alrabee.worker.runs");
    private static readonly Counter<long> Items = Meter.CreateCounter<long>("alrabee.worker.items");
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("alrabee.worker.duration", "ms");
    public static void Record(string worker, string result, int items, double milliseconds)
    {
        Runs.Add(1, new KeyValuePair<string, object?>("worker", worker), new KeyValuePair<string, object?>("result", result));
        Items.Add(items, new KeyValuePair<string, object?>("worker", worker));
        Duration.Record(milliseconds, new KeyValuePair<string, object?>("worker", worker));
    }
}
