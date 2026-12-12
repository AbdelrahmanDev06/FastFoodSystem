using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using SmashHouse.Protocol;

namespace KitchenServer;

internal sealed class ClientInfo
{
    public int Id;
    public string Name = "(unknown)";
    public string Endpoint = "";
    public DateTime Connected;
    public DateTime LastSeen;
    public int OrdersSent;

    public TcpClient Tcp;
    public NetworkStream Stream;
    public readonly SemaphoreSlim WriteLock = new SemaphoreSlim(1, 1);
}

internal sealed class KitchenTcpServer
{
    private readonly object sync = new object();
    private readonly object logLock = new object();
    private readonly List<ClientInfo> clients = new List<ClientInfo>();

    private TcpListener listener;
    private CancellationTokenSource cts;
    private Task acceptTask;
    private Thread heartbeatThread;
    private int nextId;
    private int ordersReceived;
    private volatile bool running;

    public event Action<string> Log;
    public event Action ClientsChanged;
    public event Action<NetMessage, int> OrderReceived;

    public bool IsRunning => running;
    public int Port { get; private set; }

    public int OrdersReceivedCount
    {
        get { lock (sync) return ordersReceived; }
    }

    public void Start(int port)
    {
        if (running) throw new InvalidOperationException("The server is already running.");

        TcpListener newListener = new TcpListener(IPAddress.Any, port);
        newListener.Start();

        CancellationTokenSource oldCts = cts;
        cts = new CancellationTokenSource();
        oldCts?.Dispose();
        CancellationToken token = cts.Token;

        listener = newListener;
        Port = port;
        running = true;

        acceptTask = Task.Run(() => AcceptLoopAsync(newListener, token));

        heartbeatThread = new Thread(() => HeartbeatLoop(token));
        heartbeatThread.IsBackground = true;
        heartbeatThread.Name = "Kitchen heartbeat";
        heartbeatThread.Start();

        Write("Server started");
        Write("Server listening on port " + port);
    }

    public async Task StopAsync()
    {
        if (!running) return;
        await BroadcastAsync(new NetMessage { Type = MsgType.Shutdown, Sender = "Kitchen", Text = "Kitchen server is shutting down", Time = DateTime.Now });
        Stop();
    }

    public void Stop()
    {
        List<ClientInfo> snapshot;
        lock (sync)
        {
            if (!running) return;
            running = false;
            snapshot = new List<ClientInfo>(clients);
        }

        cts.Cancel();

        try
        {
            listener.Stop();
        }
        catch (SocketException ex)
        {
            Write("Listener stop warning: " + ex.Message);
        }

        foreach (ClientInfo client in snapshot)
            CloseClient(client);

        Write("Server stopped");
    }

    private async Task AcceptLoopAsync(TcpListener tcpListener, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                TcpClient tcp = await tcpListener.AcceptTcpClientAsync(token);
                _ = HandleClientAsync(tcp, token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException ex)
            {
                if (token.IsCancellationRequested) break;
                Write("Network error while accepting a client: " + ex.Message);
            }
        }
    }

    private async Task HandleClientAsync(TcpClient tcp, CancellationToken token)
    {
        ClientInfo client = new ClientInfo
        {
            Id = Interlocked.Increment(ref nextId),
            Tcp = tcp,
            Endpoint = SafeEndpoint(tcp),
            Connected = DateTime.Now,
            LastSeen = DateTime.Now
        };

        string reason = "connection closed";
        try
        {
            tcp.NoDelay = true;
            client.Stream = tcp.GetStream();

            lock (sync) clients.Add(client);
            Write("Client connected: " + client.Endpoint);
            RaiseClientsChanged();

            bool done = false;
            while (!done && !token.IsCancellationRequested)
            {
                NetMessage message = await Framing.ReadAsync(client.Stream, token);
                if (message == null)
                {
                    reason = "remote side disconnected";
                    break;
                }

                lock (sync) client.LastSeen = DateTime.Now;
                done = await ProcessMessageAsync(client, message, token);
                if (done) reason = "client said goodbye";
            }
        }
        catch (OperationCanceledException)
        {
            reason = "server stopping";
        }
        catch (IOException ex)
        {
            reason = "network error: " + ex.Message;
        }
        catch (SocketException ex)
        {
            reason = "socket error: " + ex.Message;
        }
        catch (ObjectDisposedException)
        {
            reason = "connection closed";
        }
        catch (JsonException ex)
        {
            reason = "invalid message received: " + ex.Message;
        }
        catch (InvalidDataException ex)
        {
            reason = "invalid data received: " + ex.Message;
        }
        finally
        {
            lock (sync) clients.Remove(client);
            CloseClient(client);
            Write("Client disconnected: " + NameOf(client) + " [" + client.Endpoint + "] (" + reason + ")");
            RaiseClientsChanged();
        }
    }

    private async Task<bool> ProcessMessageAsync(ClientInfo client, NetMessage message, CancellationToken token)
    {
        switch (message.Type)
        {
            case MsgType.Hello:
                lock (sync) client.Name = string.IsNullOrWhiteSpace(message.Sender) ? "(unknown)" : message.Sender.Trim();
                Write("Hello from " + NameOf(client));
                RaiseClientsChanged();
                await SendAsync(client, Reply(MsgType.Ack, 0, "Connected to the Smash House kitchen"), token);
                return false;

            case MsgType.Order:
                if (message.OrderNo <= 0 || string.IsNullOrWhiteSpace(message.Text))
                {
                    Write("Rejected an invalid order from " + NameOf(client));
                    await SendAsync(client, Reply(MsgType.Error, message.OrderNo, "Invalid order"), token);
                    return false;
                }

                lock (sync)
                {
                    client.OrdersSent++;
                    ordersReceived++;
                }
                Write("Order #" + message.OrderNo + " received from " + NameOf(client));
                OrderReceived?.Invoke(message, client.Id);
                RaiseClientsChanged();
                await SendAsync(client, Reply(MsgType.Ack, message.OrderNo, "Order #" + message.OrderNo + " received by the kitchen"), token);
                return false;

            case MsgType.Text:
                Write("Message from " + NameOf(client) + ": " + message.Text);
                await SendAsync(client, Reply(MsgType.Ack, 0, "Kitchen received your message"), token);
                return false;

            case MsgType.Pong:
                return false;

            case MsgType.Bye:
                return true;

            default:
                Write("Unknown message type '" + message.Type + "' from " + NameOf(client));
                await SendAsync(client, Reply(MsgType.Error, 0, "Unknown message type"), token);
                return false;
        }
    }

    private static NetMessage Reply(string type, int orderNo, string text)
    {
        return new NetMessage { Type = type, Sender = "Kitchen", OrderNo = orderNo, Text = text, Time = DateTime.Now };
    }

    private static async Task SendAsync(ClientInfo client, NetMessage message, CancellationToken ct)
    {
        await client.WriteLock.WaitAsync(ct);
        try
        {
            await Framing.WriteAsync(client.Stream, message, ct);
        }
        finally
        {
            client.WriteLock.Release();
        }
    }

    private async Task<bool> TrySendAsync(ClientInfo client, NetMessage message)
    {
        try
        {
            using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await SendAsync(client, message, timeout.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            Write("Sending to " + NameOf(client) + " timed out");
        }
        catch (IOException ex)
        {
            Write("Send to " + NameOf(client) + " failed: " + ex.Message);
        }
        catch (SocketException ex)
        {
            Write("Send to " + NameOf(client) + " failed: " + ex.Message);
        }
        catch (ObjectDisposedException)
        {
            Write("Send to " + NameOf(client) + " failed: connection closed");
        }
        return false;
    }

    public async Task<int> BroadcastAsync(NetMessage message)
    {
        List<ClientInfo> snapshot;
        lock (sync) snapshot = new List<ClientInfo>(clients);

        bool[] results = await Task.WhenAll(snapshot.Select(c => TrySendAsync(c, message)));
        return results.Count(ok => ok);
    }

    public async Task NotifyOrderStatusAsync(int clientId, string type, int orderNo, string text)
    {
        NetMessage message = Reply(type, orderNo, text);

        ClientInfo target = null;
        lock (sync)
        {
            foreach (ClientInfo c in clients)
            {
                if (c.Id == clientId) { target = c; break; }
            }
        }

        if (target != null && await TrySendAsync(target, message))
        {
            Write(type + " for order #" + orderNo + " sent to " + NameOf(target));
            return;
        }

        int count = await BroadcastAsync(message);
        Write("Cashier of order #" + orderNo + " is not connected - " + type + " broadcast to " + count + " cashier(s)");
    }

    private void HeartbeatLoop(CancellationToken token)
    {
        try
        {
            while (!token.WaitHandle.WaitOne(15000))
            {
                BroadcastAsync(Reply(MsgType.Ping, 0, "ping")).GetAwaiter().GetResult();
                RaiseClientsChanged();
            }
        }
        catch (ObjectDisposedException)
        {
            Write("Heartbeat stopped");
        }
    }

    public List<string> GetClientSummaries()
    {
        List<string> rows = new List<string>();
        lock (sync)
        {
            foreach (ClientInfo c in clients)
                rows.Add(c.Name + "   " + c.Endpoint + "   orders: " + c.OrdersSent + "   seen " + c.LastSeen.ToString("HH:mm:ss"));
        }
        return rows;
    }

    private string NameOf(ClientInfo client)
    {
        lock (sync) return client.Name;
    }

    private static string SafeEndpoint(TcpClient tcp)
    {
        try
        {
            return tcp.Client.RemoteEndPoint?.ToString() ?? "?";
        }
        catch (ObjectDisposedException)
        {
            return "?";
        }
    }

    private void CloseClient(ClientInfo client)
    {
        try
        {
            client.Stream?.Dispose();
            client.Tcp?.Close();
        }
        catch (IOException ex)
        {
            Write("Close warning: " + ex.Message);
        }
        catch (SocketException ex)
        {
            Write("Close warning: " + ex.Message);
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void RaiseClientsChanged()
    {
        ClientsChanged?.Invoke();
    }

    private void Write(string text)
    {
        string line = DateTime.Now.ToString("HH:mm:ss") + "  " + text;
        Log?.Invoke(line);

        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "kitchen-server.log");
            lock (logLock) File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd ") + line + Environment.NewLine);
        }
        catch (IOException ex)
        {
            System.Diagnostics.Debug.WriteLine("Log file error: " + ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            System.Diagnostics.Debug.WriteLine("Log file error: " + ex.Message);
        }
    }
}
