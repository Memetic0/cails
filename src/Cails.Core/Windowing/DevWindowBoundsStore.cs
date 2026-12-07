using System.Text.Json;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Core.Windowing;

/// <summary>
/// Zero-reflection JSON persistence helper storing main window bounds across <c>cails dev</c> host restarts,
/// supporting off-UI-thread leading+trailing throttled writes so rapid resize events never stall the UI loop.
/// </summary>
public static class DevWindowBoundsStore
{
    private static readonly Lock PendingLock = new();
    private static string? _pendingPath;
    private static WindowBounds _pendingBounds;
    private static bool _hasPending;
    private static bool _workerActive;

    /// <summary>Attempts to load valid persisted <see cref="WindowBounds"/> from <paramref name="filePath"/>.</summary>
    public static bool TryLoad(string? filePath, out WindowBounds bounds)
    {
        bounds = default;
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) { return false; }

        try
        {
            var data = File.ReadAllBytes(filePath);
            var reader = new Utf8JsonReader(data);
            int? x = null, y = null, width = null, height = null;

            while (reader.Read())
            {
                if (reader.TokenType != JsonTokenType.PropertyName) { continue; }
                var prop = reader.GetString();
                if (!reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out var val)) { continue; }

                if (string.Equals(prop, "x", StringComparison.OrdinalIgnoreCase)) { x = val; }
                else if (string.Equals(prop, "y", StringComparison.OrdinalIgnoreCase)) { y = val; }
                else if (string.Equals(prop, "width", StringComparison.OrdinalIgnoreCase)) { width = val; }
                else if (string.Equals(prop, "height", StringComparison.OrdinalIgnoreCase)) { height = val; }
            }

            if (x is null || y is null || width is null || height is null || width.Value <= 0 || height.Value <= 0) { return false; }
            bounds = new WindowBounds(x.Value, y.Value, width.Value, height.Value);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    /// <summary>Schedules an off-UI-thread atomic write of <paramref name="bounds"/> with 250 ms burst coalescing.</summary>
    public static void ScheduleSave(string? filePath, WindowBounds bounds)
    {
        if (string.IsNullOrWhiteSpace(filePath) || bounds.Width <= 0 || bounds.Height <= 0) { return; }

        bool startWorker;
        lock (PendingLock)
        {
            _pendingPath = filePath;
            _pendingBounds = bounds;
            _hasPending = true;
            startWorker = !_workerActive;
            if (startWorker) { _workerActive = true; }
        }

        if (startWorker)
        {
            _ = Task.Run(ProcessPendingLoopAsync);
        }
    }

    /// <summary>Flushes any queued background bounds write synchronously (typically called during graceful shutdown).</summary>
    public static void Flush()
    {
        string? path;
        WindowBounds bounds;
        lock (PendingLock)
        {
            if (!_hasPending) { return; }
            path = _pendingPath;
            bounds = _pendingBounds;
            _hasPending = false;
        }

        Save(path, bounds);
    }

    /// <summary>Atomically persists <paramref name="bounds"/> to <paramref name="filePath"/>.</summary>
    public static void Save(string? filePath, WindowBounds bounds)
    {
        if (string.IsNullOrWhiteSpace(filePath) || bounds.Width <= 0 || bounds.Height <= 0) { return; }

        try
        {
            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(dir)) { Directory.CreateDirectory(dir); }

            var tempPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new Utf8JsonWriter(stream))
            {
                writer.WriteStartObject();
                writer.WriteNumber("x", bounds.X);
                writer.WriteNumber("y", bounds.Y);
                writer.WriteNumber("width", bounds.Width);
                writer.WriteNumber("height", bounds.Height);
                writer.WriteEndObject();
            }

            File.Move(tempPath, filePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort dev convenience persistence; never crash app lifecycle on transient I/O or ACL issues.
        }
    }

    private static async Task ProcessPendingLoopAsync()
    {
        while (true)
        {
            string? path;
            WindowBounds bounds;
            lock (PendingLock)
            {
                if (!_hasPending)
                {
                    _workerActive = false;
                    return;
                }

                path = _pendingPath;
                bounds = _pendingBounds;
                _hasPending = false;
            }

            Save(path, bounds);
            await Task.Delay(250).ConfigureAwait(false);
        }
    }
}
