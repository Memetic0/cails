using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cails.Core.SingleInstance.Serialization;
using Cails.Core.SingleInstance.Types;
using Cails.Platform.Abstractions.Hosting.Types;

namespace Cails.Core.SingleInstance;

/// <summary>
/// Coordinates single-instance process locking and zero-TCP-port CLI argument forwarding via an exclusive OS lock file
/// paired with a local Unix domain socket.
/// </summary>
public sealed class SingleInstanceCoordinator : ISingleInstanceCoordinator
{
    private readonly ExclusiveFileLock _fileLock;
    private readonly string _socketPath;
    private Socket? _listenerSocket;
    private CancellationTokenSource? _listenCts;
    private Task? _listenTask;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SingleInstanceCoordinator"/> class.
    /// </summary>
    /// <param name="applicationId">Unique application identifier.</param>
    /// <param name="socketDirectory">Optional directory for lock and socket files (defaults to system temp directory).</param>
    public SingleInstanceCoordinator(string applicationId, string? socketDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationId);

        var dir = string.IsNullOrWhiteSpace(socketDirectory) ? Path.GetTempPath() : socketDirectory;
        Directory.CreateDirectory(dir);

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(applicationId));
        var shortId = Convert.ToHexString(hashBytes.AsSpan(0, 8)).ToLowerInvariant();
        _fileLock = new ExclusiveFileLock(Path.Combine(dir, $"cails-{shortId}.lock"));
        _socketPath = Path.Combine(dir, $"cails-{shortId}.sock");
    }

    /// <inheritdoc />
    public bool IsPrimary => _fileLock.IsHeld;

    /// <inheritdoc />
    public event EventHandler<SecondInstanceEventArgs>? SecondInstanceReceived;

    /// <inheritdoc />
    public async Task<bool> TryAcquireOrForwardAsync(
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(workingDirectory);

        if (_fileLock.TryAcquire())
        {
            StartListening();
            return true;
        }

        var payload = new SingleInstancePayload(arguments.ToArray(), workingDirectory);
        var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(payload, SingleInstanceJsonContext.Default.SingleInstancePayload);
        await UnixSocketFrameChannel.SendFrameAndWaitAckAsync(_socketPath, jsonBytes, ct).ConfigureAwait(false);
        return false;
    }

    private void StartListening()
    {
        TryDeleteFile(_socketPath);

        _listenerSocket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        _listenerSocket.Bind(new UnixDomainSocketEndPoint(_socketPath));
        _listenerSocket.Listen(16);

        _listenCts = new CancellationTokenSource();
        _listenTask = Task.Run(() => AcceptLoopAsync(_listenCts.Token));
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listenerSocket is not null)
        {
            Socket client;
            try
            {
                client = await _listenerSocket.AcceptAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) when (ct.IsCancellationRequested) { break; }
            catch (SocketException) { continue; }

            await HandleClientAsync(client, ct).ConfigureAwait(false);
        }
    }

    private async Task HandleClientAsync(Socket client, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                var frame = await UnixSocketFrameChannel.ReadFrameAsync(client, ct).ConfigureAwait(false);
                if (frame is null)
                {
                    return;
                }

                var payload = JsonSerializer.Deserialize(frame, SingleInstanceJsonContext.Default.SingleInstancePayload);
                if (payload is not null)
                {
                    SecondInstanceReceived?.Invoke(this, new SecondInstanceEventArgs(payload.Arguments, payload.WorkingDirectory));
                }

                await UnixSocketFrameChannel.SendAckAsync(client, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (SocketException) { }
            catch (JsonException) { }
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        var wasPrimary = IsPrimary;

        if (_listenCts is not null)
        {
            await _listenCts.CancelAsync().ConfigureAwait(false);
        }

        _listenerSocket?.Dispose();
        _listenerSocket = null;

        if (_listenTask is not null)
        {
            try { await _listenTask.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            _listenTask = null;
        }

        _listenCts?.Dispose();
        _listenCts = null;

        if (wasPrimary)
        {
            TryDeleteFile(_socketPath);
        }

        await _fileLock.DisposeAsync().ConfigureAwait(false);
    }
}
