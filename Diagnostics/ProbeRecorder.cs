using System.Text;
using System.Text.Json;

namespace KeyboundTab.Diagnostics;

internal sealed class ProbeRecorder : IDisposable
{
    private const long MaxBytes = 16 * 1024 * 1024;
    private readonly string path;
    private string? lastState;
    private StreamWriter? writer;
    private long bytes;
    private Task pendingWrite = Task.CompletedTask;
    private readonly Lock writeLock = new();
    private bool disposed;

    public ProbeRecorder(string directory)
    {
        Directory.CreateDirectory(directory);
        this.path = Path.Combine(directory, "keybound-probe.jsonl");
    }

    public string PathName => this.path;

    public void Record(ProbeReport report, bool force = false)
    {
        // Only the managed snapshot leaves the game thread. Keep at most one
        // automatic write in flight, even if the disk stalls.
        lock (this.writeLock)
        {
            if (this.disposed || (!force && !this.pendingWrite.IsCompleted))
                return;
            var time = DateTimeOffset.Now;
            this.FinishWrite();
            if (force)
                this.Write(time, report, true);
            else
                this.pendingWrite = Task.Run(() => this.Write(time, report, false));
        }
    }

    private void FinishWrite()
    {
        var pending = this.pendingWrite;
        this.pendingWrite = Task.CompletedTask;
        pending.GetAwaiter().GetResult();
    }

    private void Write(DateTimeOffset time, ProbeReport report, bool force)
    {
        var state = JsonSerializer.Serialize(report);
        if (!force && state == this.lastState)
            return;
        var line = JsonSerializer.Serialize(new { Time = time, Report = report });
        var length = Encoding.UTF8.GetByteCount(line) + 2;
        this.writer ??= this.Open();
        if (this.bytes + length > MaxBytes)
        {
            this.writer.Dispose();
            this.writer = null;
            File.Move(this.path, this.path + ".previous", true);
            this.writer = this.Open();
        }
        this.writer.WriteLine(line);
        this.writer.Flush();
        this.bytes += length;
        this.lastState = state;
    }

    public void Dispose()
    {
        lock (this.writeLock)
        {
            this.disposed = true;
            try
            {
                this.FinishWrite();
            }
            finally
            {
                this.writer?.Dispose();
                this.writer = null;
            }
        }
    }

    private StreamWriter Open()
    {
        this.bytes = File.Exists(this.path) ? new FileInfo(this.path).Length : 0;
        return new StreamWriter(new FileStream(this.path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false));
    }
}
