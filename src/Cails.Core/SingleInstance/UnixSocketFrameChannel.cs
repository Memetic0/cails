using System.Buffers.Binary;
using System.Net.Sockets;

namespace Cails.Core.SingleInstance;

internal static class UnixSocketFrameChannel
{
    private const int MaxPayloadBytes = 256 * 1024;
    private static readonly byte[] AckByte = [1];

    public static async Task<byte[]?> ReadFrameAsync(Socket socket, CancellationToken ct)
    {
        var lengthHeader = new byte[4];
        if (!await ReadExactAsync(socket, lengthHeader, ct).ConfigureAwait(false))
        {
            return null;
        }

        var payloadLength = BinaryPrimitives.ReadInt32LittleEndian(lengthHeader);
        if (payloadLength <= 0 || payloadLength > MaxPayloadBytes)
        {
            return null;
        }

        var payload = new byte[payloadLength];
        return await ReadExactAsync(socket, payload, ct).ConfigureAwait(false)
            ? payload
            : null;
    }

    public static ValueTask SendAckAsync(Socket socket, CancellationToken ct)
        => new(socket.SendAsync(AckByte, SocketFlags.None, ct).AsTask());

    public static async Task<bool> SendFrameAndWaitAckAsync(
        string socketPath,
        ReadOnlyMemory<byte> payload,
        CancellationToken ct)
    {
        var frame = new byte[4 + payload.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(0, 4), payload.Length);
        payload.Span.CopyTo(frame.AsSpan(4));

        const int maxAttempts = 20;
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            try
            {
                using var client = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                await client.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), ct).ConfigureAwait(false);
                await client.SendAsync(frame, SocketFlags.None, ct).ConfigureAwait(false);

                var ack = new byte[1];
                var gotAck = await ReadExactAsync(client, ack, ct).ConfigureAwait(false);
                if (gotAck && ack[0] == AckByte[0])
                {
                    return true;
                }

                if (attempt < maxAttempts - 1)
                {
                    await Task.Delay(25, ct).ConfigureAwait(false);
                }
            }
            catch (SocketException) when (attempt < maxAttempts - 1)
            {
                await Task.Delay(25, ct).ConfigureAwait(false);
            }
        }

        return false;
    }

    private static async Task<bool> ReadExactAsync(Socket socket, Memory<byte> buffer, CancellationToken ct)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var bytesRead = await socket.ReceiveAsync(buffer[offset..], SocketFlags.None, ct).ConfigureAwait(false);
            if (bytesRead == 0)
            {
                return false;
            }

            offset += bytesRead;
        }

        return true;
    }
}
