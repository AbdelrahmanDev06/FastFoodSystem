using System.Net.Sockets;
using System.Text.Json;
using SmashHouse.Protocol;

namespace FastFoodPOS;

public sealed class KitchenClient
{
    private readonly object sync = new object();
    private readonly SemaphoreSlim writeLock = new SemaphoreSlim(1, 1);

    private TcpClient tcp;
    private NetworkStream stream;
    private CancellationTokenSource cts;
    private volatile bool connected;
    private volatile bool connecting;

    public event Action<string> Log;
    public event Action<NetMessage> MessageReceived;
    public event Action StateChanged;

    public bool IsConnected => connected;
    public bool IsConnecting => connecting;

    public async Task ConnectAsync(string host, int port, string clientName)
    {
        if (connected || connecting)
            throw new InvalidOperationException("Already connected (or connecting) to the kitchen.");

        connecting = true;
        RaiseStateChanged();

        TcpClient candidate = new TcpClient();
        try
        {
            Write("Connecting to " + host + ":" + port + " ...");

            using (CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
            {
                try
                {
                    await candidate.ConnectAsync(host, port, timeout.Token);
                }
                catch (OperationCanceledException)
                {
                    throw new TimeoutException("The kitchen did not answer within 5 seconds.");
                }
            }

            candidate.NoDelay = true;
            NetworkStream newStream = candidate.GetStream();
            CancellationTokenSource session = new CancellationTokenSource();

            lock (sync)
            {
                tcp = candidate;
                stream = newStream;
                cts = session;
                connected = true;
            }

            Write("Connected to the kitchen at " + host + ":" + port);

            _ = Task.Run(() => ReceiveLoopAsync(newStream, session.Token));

            await SendAsync(new NetMessage { Type = MsgType.Hello, Sender = clientName, Text = "Cashier ready", Time = DateTime.Now });
        }
        catch (Exception ex) when (ex is SocketException || ex is TimeoutException || ex is IOException
                                    || ex is ObjectDisposedException || ex is InvalidOperationException || ex is ArgumentException)
        {
            Write("Connection failed: " + ex.Message);
            Teardown("Connection failed");
            candidate.Dispose();
            throw;
        }
        finally
        {
            connecting = false;
            RaiseStateChanged();
        }
    }

    public async Task SendAsync(NetMessage message)
    {
        NetworkStream s;
        CancellationToken token;
        lock (sync)
        {
            if (!connected) throw new InvalidOperationException("Not connected to the kitchen.");
            s = stream;
            token = cts.Token;
        }

        await writeLock.WaitAsync(token);
        try
        {
            await Framing.WriteAsync(s, message, token);
        }
        catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException)
        {
            Teardown("Send failed: " + ex.Message);
            throw;
        }
        finally
        {
            writeLock.Release();
        }
    }

    public async Task DisconnectAsync()
    {
        if (!connected) return;

        try
        {
            using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await writeLock.WaitAsync(timeout.Token);
            try
            {
                NetworkStream s;
                lock (sync) s = stream;
                if (s != null) await Framing.WriteAsync(s, new NetMessage { Type = MsgType.Bye, Sender = "Cashier", Time = DateTime.Now }, timeout.Token);
            }
            finally
            {
                writeLock.Release();
            }
        }
        catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException || ex is OperationCanceledException)
        {
            Write("Goodbye could not be delivered: " + ex.Message);
        }

        Teardown("Disconnected from the kitchen");
    }

    public void Shutdown()
    {
        Teardown("Disconnected from the kitchen");
    }

    private async Task ReceiveLoopAsync(NetworkStream s, CancellationToken token)
    {
        string reason = "Connection closed";
        try
        {
            while (!token.IsCancellationRequested)
            {
                NetMessage message = await Framing.ReadAsync(s, token);
                if (message == null)
                {
                    reason = "The kitchen closed the connection";
                    break;
                }

                if (message.Type == MsgType.Ping)
                {
                    await SendAsync(new NetMessage { Type = MsgType.Pong, Sender = "Cashier", Time = DateTime.Now });
                    continue;
                }

                if (message.Type == MsgType.Shutdown) reason = "The kitchen server is shutting down";

                MessageReceived?.Invoke(message);
            }
        }
        catch (OperationCanceledException)
        {
            reason = "Disconnected from the kitchen";
        }
        catch (IOException ex)
        {
            reason = "Network error: " + ex.Message;
        }
        catch (SocketException ex)
        {
            reason = "Network error: " + ex.Message;
        }
        catch (ObjectDisposedException)
        {
            reason = "Connection closed";
        }
        catch (InvalidOperationException)
        {
            reason = "Connection closed";
        }
        catch (JsonException ex)
        {
            reason = "Invalid data from the kitchen: " + ex.Message;
        }
        catch (InvalidDataException ex)
        {
            reason = "Invalid data from the kitchen: " + ex.Message;
        }
        finally
        {
            Teardown(reason);
        }
    }

    private void Teardown(string reason)
    {
        bool wasConnected;
        TcpClient oldTcp;
        NetworkStream oldStream;
        CancellationTokenSource oldCts;

        lock (sync)
        {
            wasConnected = connected;
            connected = false;
            oldTcp = tcp;
            oldStream = stream;
            oldCts = cts;
            tcp = null;
            stream = null;
            cts = null;
        }

        try
        {
            oldCts?.Cancel();
            oldStream?.Dispose();
            oldTcp?.Close();
        }
        catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException)
        {
            Write("Close warning: " + ex.Message);
        }

        if (wasConnected)
        {
            Write(reason);
            RaiseStateChanged();
        }
    }

    private void Write(string text) => Log?.Invoke(text);
    private void RaiseStateChanged() => StateChanged?.Invoke();
}
