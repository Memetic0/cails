namespace Cails.Core.SingleInstance;

internal sealed class ExclusiveFileLock : IAsyncDisposable
{
    private readonly string _lockFilePath;
    private FileStream? _stream;

    public ExclusiveFileLock(string lockFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lockFilePath);
        _lockFilePath = lockFilePath;
    }

    public bool IsHeld => _stream is not null;

    public bool TryAcquire()
    {
        if (_stream is not null)
        {
            return true;
        }

        try
        {
            _stream = new FileStream(
                _lockFilePath,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_stream is not null)
        {
            await _stream.DisposeAsync().ConfigureAwait(false);
            _stream = null;
        }
    }
}
