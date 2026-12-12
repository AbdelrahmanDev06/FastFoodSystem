using System.Net;
using System.Net.Sockets;
using SmashHouse.Protocol;

namespace KitchenServer;

public class KitchenForm : Form
{
    private sealed class Ticket
    {
        public NetMessage Msg;
        public int ClientId;
        public DateTime Received;
        public bool Cooking;
        public Panel Card;
        public Label Head;
        public Button ActionButton;
    }

    private static readonly Color Red = Color.FromArgb(214, 58, 38);
    private static readonly Color DarkRed = Color.FromArgb(168, 36, 42);
    private static readonly Color Green = Color.FromArgb(91, 140, 58);
    private static readonly Color Page = Color.FromArgb(240, 239, 236);
    private static readonly Color Line = Color.FromArgb(221, 221, 217);

    private readonly KitchenTcpServer server = new KitchenTcpServer();
    private readonly List<Ticket> tickets = new List<Ticket>();
    private readonly System.Windows.Forms.Timer tmrAge = new System.Windows.Forms.Timer();

    private TextBox txtPort;
    private Button btnStart;
    private Button btnStop;
    private Label lblStatus;
    private Label lblAddress;
    private FlowLayoutPanel flpBoard;
    private Label lblEmpty;
    private ListBox lstClients;
    private GroupBox grpClients;
    private TextBox txtBroadcast;
    private Button btnBroadcast;
    private ListBox lstLog;

    public KitchenForm()
    {
        BuildUi();

        server.Log += text => UI(() => AppendLog(text));
        server.ClientsChanged += () => UI(RefreshClients);
        server.OrderReceived += (message, clientId) => UI(() => AddTicket(message, clientId));

        tmrAge.Interval = 10000;
        tmrAge.Tick += tmrAge_Tick;
    }

    private static Button MakeButton(string text, int width, Color back, Color fore)
    {
        Button b = new Button();
        b.Text = text;
        b.Size = new Size(width, 34);
        b.FlatStyle = FlatStyle.Flat;
        b.UseVisualStyleBackColor = false;
        b.BackColor = back;
        b.ForeColor = fore;
        b.Cursor = Cursors.Hand;
        b.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        b.FlatAppearance.BorderColor = back == Color.White ? Line : back;
        return b;
    }

    private void BuildUi()
    {
        Text = "Smash House - Kitchen Server";
        ClientSize = new Size(1200, 700);
        MinimumSize = new Size(1000, 560);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Page;
        Font = new Font("Segoe UI", 9.5f);
        KeyPreview = true;

        flpBoard = new FlowLayoutPanel();
        flpBoard.Dock = DockStyle.Fill;
        flpBoard.AutoScroll = true;
        flpBoard.Padding = new Padding(12);

        lblEmpty = new Label();
        lblEmpty.Dock = DockStyle.Fill;
        lblEmpty.TextAlign = ContentAlignment.MiddleCenter;
        lblEmpty.ForeColor = Color.Gray;
        lblEmpty.Font = new Font("Segoe UI", 12f);
        lblEmpty.Text = "No open tickets.\r\nStart the server - new orders from the cashiers appear here.";

        Panel pnlRight = new Panel();
        pnlRight.Dock = DockStyle.Right;
        pnlRight.Width = 370;
        pnlRight.Padding = new Padding(8);

        GroupBox grpLog = new GroupBox();
        grpLog.Text = "Server log";
        grpLog.Dock = DockStyle.Fill;
        grpLog.BackColor = Color.White;
        lstLog = new ListBox();
        lstLog.Dock = DockStyle.Fill;
        lstLog.HorizontalScrollbar = true;
        lstLog.IntegralHeight = false;
        grpLog.Controls.Add(lstLog);

        GroupBox grpBroadcast = new GroupBox();
        grpBroadcast.Text = "Broadcast a message to all cashiers";
        grpBroadcast.Dock = DockStyle.Top;
        grpBroadcast.Height = 112;
        grpBroadcast.BackColor = Color.White;
        txtBroadcast = new TextBox();
        txtBroadcast.Location = new Point(10, 26);
        txtBroadcast.Width = 330;
        txtBroadcast.MaxLength = 200;
        btnBroadcast = MakeButton("Broadcast", 330, Color.White, Color.Black);
        btnBroadcast.Location = new Point(10, 62);
        btnBroadcast.Click += btnBroadcast_Click;
        txtBroadcast.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) { btnBroadcast.PerformClick(); e.SuppressKeyPress = true; }
        };
        grpBroadcast.Controls.Add(txtBroadcast);
        grpBroadcast.Controls.Add(btnBroadcast);

        grpClients = new GroupBox();
        grpClients.Text = "Connected cashiers (0)";
        grpClients.Dock = DockStyle.Top;
        grpClients.Height = 190;
        grpClients.BackColor = Color.White;
        lstClients = new ListBox();
        lstClients.Dock = DockStyle.Fill;
        lstClients.HorizontalScrollbar = true;
        lstClients.IntegralHeight = false;
        grpClients.Controls.Add(lstClients);

        pnlRight.Controls.Add(grpLog);
        pnlRight.Controls.Add(grpBroadcast);
        pnlRight.Controls.Add(grpClients);

        FlowLayoutPanel pnlTop = new FlowLayoutPanel();
        pnlTop.Dock = DockStyle.Top;
        pnlTop.Height = 62;
        pnlTop.BackColor = Color.White;
        pnlTop.Padding = new Padding(10, 12, 10, 8);
        pnlTop.WrapContents = false;

        Label lblPort = new Label();
        lblPort.Text = "Port";
        lblPort.AutoSize = true;
        lblPort.Margin = new Padding(0, 8, 6, 0);

        txtPort = new TextBox();
        txtPort.Text = "5050";
        txtPort.Width = 70;
        txtPort.MaxLength = 5;
        txtPort.Margin = new Padding(0, 5, 14, 0);

        btnStart = MakeButton("Start server", 120, Red, Color.White);
        btnStart.Margin = new Padding(0, 0, 8, 0);
        btnStart.Click += btnStart_Click;

        btnStop = MakeButton("Stop server", 120, Color.White, DarkRed);
        btnStop.Margin = new Padding(0, 0, 18, 0);
        btnStop.Click += btnStop_Click;

        lblStatus = new Label();
        lblStatus.AutoSize = true;
        lblStatus.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        lblStatus.Margin = new Padding(0, 7, 24, 0);

        lblAddress = new Label();
        lblAddress.AutoSize = true;
        lblAddress.ForeColor = Color.Gray;
        lblAddress.Margin = new Padding(0, 8, 0, 0);

        pnlTop.Controls.Add(lblPort);
        pnlTop.Controls.Add(txtPort);
        pnlTop.Controls.Add(btnStart);
        pnlTop.Controls.Add(btnStop);
        pnlTop.Controls.Add(lblStatus);
        pnlTop.Controls.Add(lblAddress);

        Controls.Add(flpBoard);
        Controls.Add(lblEmpty);
        Controls.Add(pnlRight);
        Controls.Add(pnlTop);

        Load += KitchenForm_Load;
        FormClosing += KitchenForm_FormClosing;
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.F5) { RefreshClients(); }
        };

        UpdateState();
        UpdateBoardState();
    }

    private void UI(Action action)
    {
        if (IsDisposed || Disposing) return;

        try
        {
            if (InvokeRequired) BeginInvoke(action);
            else action();
        }
        catch (ObjectDisposedException ex)
        {
            System.Diagnostics.Debug.WriteLine("UI update skipped (form closed): " + ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            System.Diagnostics.Debug.WriteLine("UI update skipped (no window handle): " + ex.Message);
        }
    }

    private async void KitchenForm_Load(object sender, EventArgs e)
    {
        tmrAge.Start();
        btnStart.PerformClick();

        try
        {
            IPAddress[] all = await Dns.GetHostAddressesAsync(Dns.GetHostName());
            List<string> v4 = new List<string>();
            foreach (IPAddress ip in all)
                if (ip.AddressFamily == AddressFamily.InterNetwork) v4.Add(ip.ToString());

            lblAddress.Text = v4.Count == 0
                ? "Local address: 127.0.0.1"
                : "This PC: " + string.Join(", ", v4) + "   (cashiers on other PCs connect to one of these)";
        }
        catch (SocketException ex)
        {
            lblAddress.Text = "Local address: 127.0.0.1 (" + ex.Message + ")";
        }
    }

    private void KitchenForm_FormClosing(object sender, FormClosingEventArgs e)
    {
        tmrAge.Stop();
        tmrAge.Dispose();
        server.Stop();
    }

    private void btnStart_Click(object sender, EventArgs e)
    {
        if (server.IsRunning)
        {
            MessageBox.Show("The server is already running.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string text = txtPort.Text.Trim();
        if (text == "")
        {
            MessageBox.Show("Enter a port number.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtPort.Focus();
            return;
        }
        if (!int.TryParse(text, out int port) || port < 1 || port > 65535)
        {
            MessageBox.Show("The port must be a number between 1 and 65535.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtPort.Focus();
            txtPort.SelectAll();
            return;
        }

        try
        {
            server.Start(port);
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AddressAlreadyInUse)
        {
            AppendLog(DateTime.Now.ToString("HH:mm:ss") + "  Start failed: port " + port + " is already in use");
            MessageBox.Show("Port " + port + " is already in use by another program.\r\nChoose a different port.",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (SocketException ex)
        {
            AppendLog(DateTime.Now.ToString("HH:mm:ss") + "  Network error: " + ex.Message);
            MessageBox.Show("The server could not start:\r\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        UpdateState();
        RefreshClients();
    }

    private async void btnStop_Click(object sender, EventArgs e)
    {
        if (!server.IsRunning) return;

        btnStop.Enabled = false;
        try
        {
            await server.StopAsync();
        }
        catch (SocketException ex)
        {
            AppendLog(DateTime.Now.ToString("HH:mm:ss") + "  Network error while stopping: " + ex.Message);
        }
        finally
        {
            if (!IsDisposed)
            {
                UpdateState();
                RefreshClients();
            }
        }
    }

    private async void btnBroadcast_Click(object sender, EventArgs e)
    {
        string text = txtBroadcast.Text.Trim();
        if (!server.IsRunning)
        {
            MessageBox.Show("Start the server first.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (text == "")
        {
            MessageBox.Show("Type a message to broadcast.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtBroadcast.Focus();
            return;
        }

        btnBroadcast.Enabled = false;
        try
        {
            int count = await server.BroadcastAsync(new NetMessage { Type = MsgType.Text, Sender = "Kitchen", Text = text, Time = DateTime.Now });
            AppendLog(DateTime.Now.ToString("HH:mm:ss") + "  Message sent to " + count + " cashier(s): " + text);
            if (count == 0)
                MessageBox.Show("No cashier is connected, so nobody received the message.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            else
                txtBroadcast.Clear();
        }
        finally
        {
            if (!IsDisposed) btnBroadcast.Enabled = server.IsRunning;
        }
    }

    private void AddTicket(NetMessage message, int clientId)
    {
        foreach (Ticket existing in tickets)
        {
            if (existing.Msg.OrderNo == message.OrderNo)
            {
                AppendLog(DateTime.Now.ToString("HH:mm:ss") + "  Duplicate order #" + message.OrderNo + " ignored");
                return;
            }
        }

        Panel card = new Panel();
        card.Size = new Size(280, 250);
        card.Margin = new Padding(8);
        card.BorderStyle = BorderStyle.FixedSingle;
        card.BackColor = Color.White;

        Label head = new Label();
        head.Dock = DockStyle.Top;
        head.Height = 40;
        head.Font = new Font(Font, FontStyle.Bold);
        head.TextAlign = ContentAlignment.MiddleLeft;
        head.Padding = new Padding(8, 0, 0, 0);

        Label body = new Label();
        body.Text = message.Text;
        body.Dock = DockStyle.Fill;
        body.Padding = new Padding(10, 8, 8, 8);
        body.Font = new Font("Consolas", 10f);

        Ticket ticket = new Ticket { Msg = message, ClientId = clientId, Received = DateTime.Now, Card = card, Head = head };

        Button action = MakeButton("Start cooking", 100, Red, Color.White);
        action.Dock = DockStyle.Bottom;
        action.Height = 42;
        action.Tag = ticket;
        action.Click += Action_Click;
        ticket.ActionButton = action;

        card.Controls.Add(body);
        card.Controls.Add(action);
        card.Controls.Add(head);
        flpBoard.Controls.Add(card);

        tickets.Add(ticket);
        UpdateHead(ticket);
        UpdateBoardState();

        System.Media.SystemSounds.Exclamation.Play();
    }

    private async void Action_Click(object sender, EventArgs e)
    {
        Button button = (Button)sender;
        Ticket ticket = (Ticket)button.Tag;

        button.Enabled = false;
        try
        {
            if (!ticket.Cooking)
            {
                ticket.Cooking = true;
                button.Text = "Mark READY";
                button.BackColor = Green;
                button.FlatAppearance.BorderColor = Green;
                await server.NotifyOrderStatusAsync(ticket.ClientId, MsgType.Preparing, ticket.Msg.OrderNo, "Order #" + ticket.Msg.OrderNo + " is being prepared");
            }
            else
            {
                await server.NotifyOrderStatusAsync(ticket.ClientId, MsgType.Ready, ticket.Msg.OrderNo, "Order #" + ticket.Msg.OrderNo + " is READY");
                RemoveTicket(ticket);
            }
        }
        finally
        {
            if (!button.IsDisposed) button.Enabled = true;
        }
    }

    private void RemoveTicket(Ticket ticket)
    {
        tickets.Remove(ticket);
        flpBoard.Controls.Remove(ticket.Card);
        ticket.Card.Dispose();
        UpdateBoardState();
    }

    private static Color ColorForAge(int minutes)
    {
        if (minutes < 5) return Color.Gainsboro;
        if (minutes < 12) return Color.Gold;
        return Color.Tomato;
    }

    private void UpdateHead(Ticket ticket)
    {
        int minutes = (int)(DateTime.Now - ticket.Received).TotalMinutes;
        if (minutes < 0) minutes = 0;

        string age = minutes < 1 ? "just now" : minutes + " min";
        string state = ticket.Cooking ? "COOKING" : "NEW";
        ticket.Head.Text = "Order #" + ticket.Msg.OrderNo + "  -  " + age + "  -  " + state;
        ticket.Head.BackColor = ColorForAge(minutes);
    }

    private void tmrAge_Tick(object sender, EventArgs e)
    {
        foreach (Ticket ticket in tickets) UpdateHead(ticket);
    }

    private void UpdateBoardState()
    {
        int n = tickets.Count;
        flpBoard.Visible = n > 0;
        lblEmpty.Visible = n == 0;
        Text = "Smash House - Kitchen Server  (" + n + (n == 1 ? " open ticket)" : " open tickets)");
    }

    private void UpdateState()
    {
        bool running = server.IsRunning;

        btnStart.Enabled = !running;
        btnStop.Enabled = running;
        txtPort.Enabled = !running;
        btnBroadcast.Enabled = running;
        txtBroadcast.Enabled = running;

        lblStatus.Text = running ? "Listening on port " + server.Port : "Server stopped";
        lblStatus.ForeColor = running ? Green : DarkRed;
    }

    private void RefreshClients()
    {
        List<string> rows = server.GetClientSummaries();

        lstClients.BeginUpdate();
        lstClients.Items.Clear();
        foreach (string row in rows) lstClients.Items.Add(row);
        lstClients.EndUpdate();

        grpClients.Text = "Connected cashiers (" + rows.Count + ")";
        UpdateState();
    }

    private void AppendLog(string line)
    {
        lstLog.Items.Add(line);
        while (lstLog.Items.Count > 500) lstLog.Items.RemoveAt(0);
        lstLog.TopIndex = lstLog.Items.Count - 1;
    }
}
