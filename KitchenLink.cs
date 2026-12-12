using System.Net.Sockets;
using SmashHouse.Protocol;

namespace FastFoodPOS;

public static class KitchenLink
{
    private static readonly object sync = new object();
    private static readonly SemaphoreSlim flushLock = new SemaphoreSlim(1, 1);
    private static readonly List<NetMessage> pending = new List<NetMessage>();
    private static readonly List<string> history = new List<string>();
    private static int sentCount;

    public static readonly KitchenClient Client = new KitchenClient();

    public static string Host { get; private set; } = "127.0.0.1";
    public static int Port { get; private set; } = 5050;

    public static event Action Changed;
    public static event Action<string> HistoryAdded;
    public static event Action<string> Notification;

    static KitchenLink()
    {
        Client.Log += Record;
        Client.StateChanged += () => Changed?.Invoke();
        Client.MessageReceived += OnMessage;
    }

    public static int PendingCount
    {
        get { lock (sync) return pending.Count; }
    }

    public static int SentCount
    {
        get { lock (sync) return sentCount; }
    }

    public static List<string> GetHistory()
    {
        lock (sync) return new List<string>(history);
    }

    private static void Record(string text)
    {
        string line = DateTime.Now.ToString("HH:mm:ss") + "  " + text;
        lock (sync)
        {
            history.Add(line);
            if (history.Count > 500) history.RemoveAt(0);
        }
        HistoryAdded?.Invoke(line);
    }

    private static string ClientName()
    {
        string user = Session.UserName == "" ? "cashier" : Session.UserName;
        return user + "@" + Environment.MachineName;
    }

    private static void OnMessage(NetMessage message)
    {
        switch (message.Type)
        {
            case MsgType.Ack:
                Record("Kitchen: " + message.Text);
                break;
            case MsgType.Preparing:
                Record("Order #" + message.OrderNo + " is being prepared");
                Notification?.Invoke("Order #" + message.OrderNo + " is being prepared");
                break;
            case MsgType.Ready:
                Record("Order #" + message.OrderNo + " is READY");
                Notification?.Invoke("Order #" + message.OrderNo + " is READY - please serve it");
                break;
            case MsgType.Text:
                Record("Kitchen says: " + message.Text);
                Notification?.Invoke("Kitchen: " + message.Text);
                break;
            case MsgType.Shutdown:
                Record("Kitchen: " + message.Text);
                break;
            case MsgType.Error:
                Record("Kitchen rejected a request: " + message.Text);
                break;
            default:
                Record("Unknown message from the kitchen: " + message.Type);
                break;
        }
    }

    public static async Task ConnectAsync(string host, int port)
    {
        await Client.ConnectAsync(host, port, ClientName());
        Host = host;
        Port = port;
        await FlushPendingAsync();
    }

    public static async Task AutoConnectAsync()
    {
        if (Client.IsConnected || Client.IsConnecting) return;

        try
        {
            await ConnectAsync(Host, Port);
        }
        catch (Exception ex) when (ex is SocketException || ex is TimeoutException || ex is IOException
                                    || ex is InvalidOperationException || ex is ArgumentException)
        {
            Record("Kitchen is not reachable yet (" + ex.Message + "). Orders will be queued.");
        }
    }

    public static Task DisconnectAsync() => Client.DisconnectAsync();

    public static async Task<bool> SendOrderAsync(Order order)
    {
        NetMessage message = new NetMessage
        {
            Type = MsgType.Order,
            Sender = ClientName(),
            OrderNo = order.Id,
            Text = Db.TicketText(order.Lines),
            Total = order.Total,
            Time = DateTime.Now
        };

        if (Client.IsConnected)
        {
            try
            {
                await Client.SendAsync(message);
                lock (sync) sentCount++;
                Record("Order #" + order.Id + " sent to the kitchen");
                Changed?.Invoke();
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException
                                        || ex is InvalidOperationException || ex is OperationCanceledException)
            {
                Record("Could not send order #" + order.Id + ": " + ex.Message);
            }
        }

        lock (sync) pending.Add(message);
        Record("Order #" + order.Id + " queued - the kitchen is not connected");
        Changed?.Invoke();
        return false;
    }

    public static async Task SendTextAsync(string text)
    {
        await Client.SendAsync(new NetMessage { Type = MsgType.Text, Sender = ClientName(), Text = text, Time = DateTime.Now });
        Record("You: " + text);
    }

    private static async Task FlushPendingAsync()
    {
        await flushLock.WaitAsync();
        try
        {
            while (true)
            {
                NetMessage next;
                lock (sync)
                {
                    if (pending.Count == 0) return;
                    next = pending[0];
                }

                try
                {
                    await Client.SendAsync(next);
                }
                catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException
                                            || ex is InvalidOperationException || ex is OperationCanceledException)
                {
                    Record("Queued orders could not be sent yet: " + ex.Message);
                    return;
                }

                lock (sync)
                {
                    pending.Remove(next);
                    sentCount++;
                }
                Record("Queued order #" + next.OrderNo + " sent to the kitchen");
                Changed?.Invoke();
            }
        }
        finally
        {
            flushLock.Release();
        }
    }
}
