using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace SmashHouse.Protocol;

public static class MsgType
{
    public const string Hello     = "HELLO";
    public const string Order     = "ORDER";
    public const string Ack       = "ACK";
    public const string Preparing = "PREPARING";
    public const string Ready     = "READY";
    public const string Text      = "MSG";
    public const string Ping      = "PING";
    public const string Pong      = "PONG";
    public const string Shutdown  = "SHUTDOWN";
    public const string Bye       = "BYE";
    public const string Error     = "ERROR";
}

public class NetMessage
{
    public string Type { get; set; } = "";
    public string Sender { get; set; } = "";
    public int OrderNo { get; set; }
    public string Text { get; set; } = "";
    public decimal Total { get; set; }
    public DateTime Time { get; set; } = DateTime.Now;
}

public static class Framing
{
    private const int MaxFrameBytes = 1_000_000;

    public static async Task WriteAsync(NetworkStream stream, NetMessage message, CancellationToken ct)
    {
        byte[] body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
        byte[] frame = new byte[4 + body.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, 4), body.Length);
        Buffer.BlockCopy(body, 0, frame, 4, body.Length);

        await stream.WriteAsync(frame.AsMemory(), ct);
        await stream.FlushAsync(ct);
    }

    public static async Task<NetMessage> ReadAsync(NetworkStream stream, CancellationToken ct)
    {
        byte[] header = new byte[4];
        if (!await ReadExactAsync(stream, header, ct)) return null;

        int length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length <= 0 || length > MaxFrameBytes)
            throw new InvalidDataException("Invalid message length: " + length);

        byte[] body = new byte[length];
        if (!await ReadExactAsync(stream, body, ct)) return null;

        NetMessage message = JsonSerializer.Deserialize<NetMessage>(Encoding.UTF8.GetString(body));
        if (message == null) throw new InvalidDataException("Empty message.");
        return message;
    }

    private static async Task<bool> ReadExactAsync(NetworkStream stream, byte[] buffer, CancellationToken ct)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset), ct);
            if (read == 0) return false;
            offset += read;
        }
        return true;
    }
}
