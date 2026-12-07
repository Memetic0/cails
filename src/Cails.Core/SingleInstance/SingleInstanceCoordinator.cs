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
/// paired with a local user-scoped Unix domain socket.
/// </summary>
public sealed class SingleInstanceCoordinator : ISingleInstanceCoordinator
{
    private static readonly TimeSpan ClientReadTimeout = TimeSpan.FromSeconds(2);
    private readonly ExclusiveFileLock _fileLock;
    private readonly string _socketPath;
    private readonly string _tokenPath;
    private readonly SemaphoreSlim _clientConcurrency = new(16, 16);
    private string? _authToken;
    private Socket? _listenerSocket;
    private CancellationTokenSource? _listenCts;
    private Task? _listenTask;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="SingleInstanceCoordinator"/> class.</summary>
    public SingleInstanceCoordinator(string applicationId, string? socketDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationId);
        var dir = SingleInstanceSecurityHelper.ResolveAndPrepareDirectory(socketDirectory);
        var shortId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(applicationId)).AsSpan(0, 8)).ToLowerInvariant();
        _fileLock = new ExclusiveFileLock(Path.Combine(dir, $"cails-{shortId}.lock"));
        _socketPath = Path.Combine(dir, $"cails-{shortId}.sock");
        _tokenPath = Path.Combine(dir, $"cails-{shortId}.token");
    }

    internal string SocketPath => _socketPath;
    internal string TokenPath => _tokenPath;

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

        var token = await SingleInstanceSecurityHelper.WaitForTokenAsync(_tokenPath, ct).ConfigureAwait(false);
        var payload = new SingleInstancePayload(arguments.ToArray(), workingDirectory, token);
        var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(payload, SingleInstanceJsonContext.Default.SingleInstancePayload);
        await UnixSocketFrameChannel.SendFrameAndWaitAckAsync(_socketPath, jsonBytes, ct).ConfigureAwait(false);
        return false;
    }

    private void StartListening()
    {
        SingleInstanceSecurityHelper.TryDeleteFile(_socketPath);
        _authToken = SingleInstanceSecurityHelper.CreateAndWriteToken(_tokenPath);
        _listenerSocket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        _listenerSocket.Bind(new UnixDomainSocketEndPoint(_socketPath));
        SingleInstanceSecurityHelper.SetOwnerOnlyFileMode(_socketPath);
        _listenerSocket.Listen(16);
        _listenCts = new CancellationTokenSource();
        _listenTask = Task.Run(() => AcceptLoopAsync(_listenCts.Token));
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listenerSocket is not null)
        {
            Socket client;
            try { client = await _listenerSocket.AcceptAsync(ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) when (ct.IsCancellationRequested) { break; }
            catch (SocketException) { continue; }

            _ = ProcessClientBoundedAsync(client, ct);
        }
    }

    private async Task ProcessClientBoundedAsync(Socket client, CancellationToken ct)
    {
        if (!await _clientConcurrency.WaitAsync(0, ct).ConfigureAwait(false)) { client.Dispose(); return; }
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(ClientReadTimeout);
            await HandleClientAsync(client, timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        finally
        {
            try { _clientConcurrency.Release(); }
            catch (ObjectDisposedException) { }
        }
    }

    private async Task HandleClientAsync(Socket client, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                var frame = await UnixSocketFrameChannel.ReadFrameAsync(client, ct).ConfigureAwait(false);
                if (frame is null) { return; }
                var payload = JsonSerializer.Deserialize(frame, SingleInstanceJsonContext.Default.SingleInstancePayload);
                if (payload is null || !SingleInstanceSecurityHelper.TokensMatch(_authToken, payload.AuthToken)) { return; }
                SecondInstanceReceived?.Invoke(this, new SecondInstanceEventArgs(payload.Arguments, payload.WorkingDirectory));
                await UnixSocketFrameChannel.SendAckAsync(client, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (SocketException) { }
            catch (JsonException) { }
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed) { return; }
        _disposed = true;
        var wasPrimary = IsPrimary;

        if (_listenCts is not null) { await _listenCts.CancelAsync().ConfigureAwait(false); }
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
        _clientConcurrency.Dispose();

        if (wasPrimary)
        {
            SingleInstanceSecurityHelper.TryDeleteFile(_socketPath);
            SingleInstanceSecurityHelper.TryDeleteFile(_tokenPath);
        }

        await _fileLock.DisposeAsync().ConfigureAwait(false);
    }
}
