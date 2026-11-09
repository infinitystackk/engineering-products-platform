using System.Text;

namespace EngineeringProducts.DataOps.Worker;

public static class DataOpsMetrics
{
    private static long _succeeded;
    private static long _failed;
    private static long _cancelled;
    private static long _retries;
    private static long _rowsRead;
    private static long _rowsWritten;
    private static long _active;
    private static long _queueDepth;
    private static long _queueAgeSeconds;

    public static void Started() => Interlocked.Increment(ref _active);
    public static void Finished() => Interlocked.Decrement(ref _active);
    public static void Completed(long rowsRead, long rowsWritten)
    {
        Interlocked.Increment(ref _succeeded);
        Interlocked.Add(ref _rowsRead, rowsRead);
        Interlocked.Add(ref _rowsWritten, rowsWritten);
    }
    public static void Failed() => Interlocked.Increment(ref _failed);
    public static void Cancelled() => Interlocked.Increment(ref _cancelled);
    public static void RetryScheduled() => Interlocked.Increment(ref _retries);
    public static void SetQueue(long depth, long ageSeconds)
    {
        Interlocked.Exchange(ref _queueDepth, depth);
        Interlocked.Exchange(ref _queueAgeSeconds, ageSeconds);
    }

    public static string Render()
    {
        var output = new StringBuilder();
        output.AppendLine("# HELP dataops_pipeline_runs_total DataOps pipeline runs by terminal status.");
        output.AppendLine("# TYPE dataops_pipeline_runs_total counter");
        output.AppendLine($"dataops_pipeline_runs_total{{status=\"succeeded\"}} {Interlocked.Read(ref _succeeded)}");
        output.AppendLine($"dataops_pipeline_runs_total{{status=\"failed\"}} {Interlocked.Read(ref _failed)}");
        output.AppendLine($"dataops_pipeline_runs_total{{status=\"cancelled\"}} {Interlocked.Read(ref _cancelled)}");
        output.AppendLine("# HELP dataops_pipeline_retries_total Transient connector retry attempts.");
        output.AppendLine("# TYPE dataops_pipeline_retries_total counter");
        output.AppendLine($"dataops_pipeline_retries_total {Interlocked.Read(ref _retries)}");
        output.AppendLine("# HELP dataops_rows_read_total Rows read from source connectors.");
        output.AppendLine("# TYPE dataops_rows_read_total counter");
        output.AppendLine($"dataops_rows_read_total {Interlocked.Read(ref _rowsRead)}");
        output.AppendLine("# HELP dataops_rows_written_total Rows committed to destination connectors.");
        output.AppendLine("# TYPE dataops_rows_written_total counter");
        output.AppendLine($"dataops_rows_written_total {Interlocked.Read(ref _rowsWritten)}");
        output.AppendLine("# HELP dataops_worker_active_runs Number of runs currently executing in this worker.");
        output.AppendLine("# TYPE dataops_worker_active_runs gauge");
        output.AppendLine($"dataops_worker_active_runs {Interlocked.Read(ref _active)}");
        output.AppendLine("# HELP dataops_pipeline_queue_depth Number of queued pipeline runs.");
        output.AppendLine("# TYPE dataops_pipeline_queue_depth gauge");
        output.AppendLine($"dataops_pipeline_queue_depth {Interlocked.Read(ref _queueDepth)}");
        output.AppendLine("# HELP dataops_pipeline_queue_oldest_age_seconds Age of the oldest queued run.");
        output.AppendLine("# TYPE dataops_pipeline_queue_oldest_age_seconds gauge");
        output.AppendLine($"dataops_pipeline_queue_oldest_age_seconds {Interlocked.Read(ref _queueAgeSeconds)}");
        return output.ToString();
    }
}
