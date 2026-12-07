using System.Collections.Concurrent;
using System.Security.Cryptography;
using Cails.Assets.Blobs.Types;
using Cails.Assets.Providers.Types;

namespace Cails.Assets.Blobs;

/// <summary>
/// Thread-safe in-memory <see cref="IBlobStore"/> with 128-bit cryptographic tokens, memory budget enforcement,
/// TTL expiration via <see cref="TimeProvider"/>, and optional single-use eviction.
/// </summary>
public sealed class BlobStore : IBlobStore, IDisposable
{
    private readonly BlobStoreOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, StoredBlobEntry> _entries = new(StringComparer.Ordinal);
    private readonly Lock _budgetLock = new();
    private readonly ITimer? _cleanupTimer;
    private long _currentTotalBytes;
    private int _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="BlobStore"/> class.
    /// </summary>
    /// <param name="options">Optional blob store configuration.</param>
    /// <param name="timeProvider">Optional <see cref="TimeProvider"/> for deterministic TTL testing.</param>
    public BlobStore(BlobStoreOptions? options = null, TimeProvider? timeProvider = null)
    {
        _options = options ?? new BlobStoreOptions();
        _timeProvider = timeProvider ?? TimeProvider.System;
        if (_options.CleanupInterval > TimeSpan.Zero)
        {
            _cleanupTimer = _timeProvider.CreateTimer(
                static state => ((BlobStore)state!).PurgeExpired(),
                this,
                _options.CleanupInterval,
                _options.CleanupInterval);
        }
    }

    /// <inheritdoc />
    public long CurrentTotalBytes => Interlocked.Read(ref _currentTotalBytes);

    /// <inheritdoc />
    public string RoutePrefix => _options.RoutePrefix;

    /// <inheritdoc />
    public BlobTicketPayload Register(
        ReadOnlyMemory<byte> data,
        string contentType = "application/octet-stream",
        bool consumeOnce = true,
        TimeSpan? ttl = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        PurgeExpired();

        var now = _timeProvider.GetUtcNow();
        var expiresAt = now + (ttl ?? _options.DefaultTtl);
        Span<byte> randomBytes = stackalloc byte[16];
        RandomNumberGenerator.Fill(randomBytes);
        var token = Convert.ToHexString(randomBytes).ToLowerInvariant();

        lock (_budgetLock)
        {
            if (CurrentTotalBytes + data.Length > _options.MaxTotalBytes)
            {
                throw new InvalidOperationException(
                    $"BlobStore memory budget exceeded: attempting to store {data.Length} bytes with {CurrentTotalBytes}/{_options.MaxTotalBytes} bytes in use.");
            }

            _entries[token] = new StoredBlobEntry(data, contentType, consumeOnce, expiresAt);
            Interlocked.Add(ref _currentTotalBytes, data.Length);
        }

        var prefix = _options.RoutePrefix.EndsWith('/') ? _options.RoutePrefix : _options.RoutePrefix + "/";
        return new BlobTicketPayload(token, prefix + token, data.Length, contentType, expiresAt);
    }

    /// <inheritdoc />
    public bool TryPeek(string token, out AssetEntry? entry)
    {
        if (string.IsNullOrWhiteSpace(token) || !_entries.TryGetValue(token, out var stored))
        {
            entry = null;
            return false;
        }

        if (_timeProvider.GetUtcNow() >= stored.ExpiresAt)
        {
            RemoveAndAccount(token);
            entry = null;
            return false;
        }

        entry = new AssetEntry(stored.Data, stored.ContentType);
        return true;
    }

    /// <inheritdoc />
    public bool TryTake(string token, out AssetEntry? entry)
    {
        if (string.IsNullOrWhiteSpace(token) || !_entries.TryGetValue(token, out var stored))
        {
            entry = null;
            return false;
        }

        if (_timeProvider.GetUtcNow() >= stored.ExpiresAt)
        {
            RemoveAndAccount(token);
            entry = null;
            return false;
        }

        if (stored.ConsumeOnce)
        {
            if (!_entries.TryRemove(token, out var removed))
            {
                entry = null;
                return false;
            }

            Interlocked.Add(ref _currentTotalBytes, -removed.Data.Length);
            entry = new AssetEntry(removed.Data, removed.ContentType);
            return true;
        }

        entry = new AssetEntry(stored.Data, stored.ContentType);
        return true;
    }

    /// <inheritdoc />
    public int PurgeExpired()
    {
        var now = _timeProvider.GetUtcNow();
        var purged = 0;
        foreach (var (token, blob) in _entries)
        {
            if (now >= blob.ExpiresAt && RemoveAndAccount(token))
            {
                purged++;
            }
        }

        return purged;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _cleanupTimer?.Dispose();
        }
    }

    private bool RemoveAndAccount(string token)
    {
        if (_entries.TryRemove(token, out var removed))
        {
            Interlocked.Add(ref _currentTotalBytes, -removed.Data.Length);
            return true;
        }

        return false;
    }
}
