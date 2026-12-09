using System.Diagnostics;
using AlRabee.Infrastructure.Operations;
using OpenTelemetry;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;
namespace AlRabee.IntegrationTests;

public sealed class OperationsTelemetryTests
{
    [Fact]
    public void OpenTelemetry_sdk_collects_only_explicit_worker_signals()
    {
        var spans = new SpanExporter();
        using var tracing = Sdk.CreateTracerProviderBuilder().AddSource(OperationsTelemetry.Name).AddProcessor(new SimpleActivityExportProcessor(spans)).Build();
        var metrics = new MetricExporter();
        using var meter = Sdk.CreateMeterProviderBuilder().AddMeter(OperationsTelemetry.Name).AddReader(new BaseExportingMetricReader(metrics)).Build();
        using (var activity = OperationsTelemetry.Activities.StartActivity("worker.test"))
        {
            Assert.NotNull(activity);
            OperationsTelemetry.Record("job-expiration", "success", 1, 5);
        }
        Assert.True(tracing.ForceFlush());
        Assert.True(meter.ForceFlush());
        Assert.Contains(spans.Names, x => x == "worker.test");
        Assert.Contains("alrabee.worker.runs", metrics.Names);
        Assert.Contains("alrabee.worker.duration", metrics.Names);
    }
    private sealed class SpanExporter : BaseExporter<Activity>
    {
        public List<string> Names { get; } = [];
        public override ExportResult Export(in Batch<Activity> batch)
        { foreach (var a in batch) Names.Add(a.DisplayName); return ExportResult.Success; }
    }
    private sealed class MetricExporter : BaseExporter<Metric>
    {
        public List<string> Names { get; } = [];
        public override ExportResult Export(in Batch<Metric> batch)
        { foreach (var m in batch) Names.Add(m.Name); return ExportResult.Success; }
    }
}
