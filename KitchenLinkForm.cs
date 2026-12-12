using System.Net.Sockets;

namespace FastFoodPOS;

public class KitchenLinkForm : Form
{
    private TextBox txtHost;
    private TextBox txtPort;
    private Button btnConnect;
    private Button btnDisconnect;
    private Label lblState;
    private Label lblQueue;
    private TextBox txtMessage;
    private Button btnSend;
    private ListBox lstLog;

    public KitchenLinkForm()
    {
        BuildUi();
        Theme.Apply(this);
        Theme.StylePrimary(btnConnect);
        Theme.StylePrimary(btnSend);

        KitchenLink.Changed += OnLinkChanged;
        KitchenLink.HistoryAdded += OnHistoryAdded;
    }

    private void BuildUi()
    {
        Text = "Kitchen link";
        ClientSize = new Size(720, 520);
        MinimumSize = new Size(640, 420);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9.5f);
        KeyPreview = true;

        GroupBox grpConnection = new GroupBox();
        grpConnection.Text = "Connection to the kitchen server";
        grpConnection.Dock = DockStyle.Top;
        grpConnection.Height = 96;

        Label lblHost = new Label { Text = "Server address", AutoSize = true, Location = new Point(14, 30) };
        txtHost = new TextBox { Text = KitchenLink.Host, Location = new Point(14, 52), Width = 170 };
        Label lblPort = new Label { Text = "Port", AutoSize = true, Location = new Point(198, 30) };
        txtPort = new TextBox { Text = KitchenLink.Port.ToString(), Location = new Point(198, 52), Width = 70, MaxLength = 5 };

        btnConnect = new Button { Text = "Connect", Location = new Point(284, 46), Size = new Size(100, 34) };
        btnConnect.Click += btnConnect_Click;
        btnDisconnect = new Button { Text = "Disconnect", Location = new Point(392, 46), Size = new Size(110, 34) };
        btnDisconnect.Click += btnDisconnect_Click;

        lblState = new Label { AutoSize = true, Location = new Point(520, 36), Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
        lblQueue = new Label { AutoSize = true, Location = new Point(520, 60), ForeColor = Color.Gray };

        grpConnection.Controls.AddRange(new Control[] { lblHost, txtHost, lblPort, txtPort, btnConnect, btnDisconnect, lblState, lblQueue });

        GroupBox grpSend = new GroupBox();
        grpSend.Text = "Send a message to the kitchen";
        grpSend.Dock = DockStyle.Top;
        grpSend.Height = 74;

        txtMessage = new TextBox { Location = new Point(14, 30), Width = 480, MaxLength = 200 };
        btnSend = new Button { Text = "Send", Location = new Point(504, 26), Size = new Size(100, 34) };
        btnSend.Click += btnSend_Click;
        txtMessage.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) { btnSend.PerformClick(); e.SuppressKeyPress = true; }
        };
        grpSend.Controls.Add(txtMessage);
        grpSend.Controls.Add(btnSend);

        GroupBox grpLog = new GroupBox();
        grpLog.Text = "Communication history";
        grpLog.Dock = DockStyle.Fill;
        lstLog = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true, IntegralHeight = false };
        grpLog.Controls.Add(lstLog);

        Controls.Add(grpLog);
        Controls.Add(grpSend);
        Controls.Add(grpConnection);

        Load += KitchenLinkForm_Load;
        FormClosed += KitchenLinkForm_FormClosed;
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape) Close();
        };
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

    private void OnLinkChanged() => UI(UpdateState);
    private void OnHistoryAdded(string line) => UI(() => AppendLine(line));

    private void KitchenLinkForm_Load(object sender, EventArgs e)
    {
        foreach (string line in KitchenLink.GetHistory()) AppendLine(line);
        UpdateState();
    }

    private void KitchenLinkForm_FormClosed(object sender, FormClosedEventArgs e)
    {
        KitchenLink.Changed -= OnLinkChanged;
        KitchenLink.HistoryAdded -= OnHistoryAdded;
    }

    private async void btnConnect_Click(object sender, EventArgs e)
    {
        string host = txtHost.Text.Trim();
        if (host == "")
        {
            MessageBox.Show("Enter the server address (for example 127.0.0.1).", App.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtHost.Focus();
            return;
        }
        if (!int.TryParse(txtPort.Text.Trim(), out int port) || port < 1 || port > 65535)
        {
            MessageBox.Show("The port must be a number between 1 and 65535.", App.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtPort.Focus();
            txtPort.SelectAll();
            return;
        }
        if (KitchenLink.Client.IsConnected || KitchenLink.Client.IsConnecting)
        {
            MessageBox.Show("You are already connected to the kitchen.", App.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            await KitchenLink.ConnectAsync(host, port);
        }
        catch (SocketException ex)
        {
            MessageBox.Show("Cannot reach the kitchen at " + host + ":" + port + ".\r\n"
                          + "Check that the Kitchen Server is running, and that the address and the port are correct.\r\n\r\n" + ex.Message,
                App.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (TimeoutException ex)
        {
            MessageBox.Show(ex.Message + "\r\nCheck the address and make sure the Kitchen Server is running.",
                App.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is ArgumentException)
        {
            MessageBox.Show("The connection failed:\r\n" + ex.Message, App.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed) UpdateState();
        }
    }

    private async void btnDisconnect_Click(object sender, EventArgs e)
    {
        if (!KitchenLink.Client.IsConnected)
        {
            MessageBox.Show("You are not connected.", App.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        btnDisconnect.Enabled = false;
        try
        {
            await KitchenLink.DisconnectAsync();
        }
        finally
        {
            if (!IsDisposed) UpdateState();
        }
    }

    private async void btnSend_Click(object sender, EventArgs e)
    {
        string text = txtMessage.Text.Trim();
        if (!KitchenLink.Client.IsConnected)
        {
            MessageBox.Show("Connect to the kitchen first.", App.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (text == "")
        {
            MessageBox.Show("Type a message first.", App.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtMessage.Focus();
            return;
        }

        btnSend.Enabled = false;
        try
        {
            await KitchenLink.SendTextAsync(text);
            txtMessage.Clear();
        }
        catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException
                                    || ex is InvalidOperationException || ex is OperationCanceledException)
        {
            MessageBox.Show("The message could not be sent:\r\n" + ex.Message, App.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed)
            {
                UpdateState();
                txtMessage.Focus();
            }
        }
    }

    private void UpdateState()
    {
        bool connected = KitchenLink.Client.IsConnected;
        bool connecting = KitchenLink.Client.IsConnecting;

        btnConnect.Enabled = !connected && !connecting;
        btnDisconnect.Enabled = connected;
        txtHost.Enabled = txtPort.Enabled = !connected && !connecting;
        txtMessage.Enabled = btnSend.Enabled = connected;

        if (connecting)
        {
            lblState.Text = "Connecting...";
            lblState.ForeColor = Theme.Gold;
        }
        else if (connected)
        {
            lblState.Text = "Connected";
            lblState.ForeColor = Theme.Green;
        }
        else
        {
            lblState.Text = "Disconnected";
            lblState.ForeColor = Color.Firebrick;
        }

        int queued = KitchenLink.PendingCount;
        lblQueue.Text = "Queued orders: " + queued + "   Sent: " + KitchenLink.SentCount;
    }

    private void AppendLine(string line)
    {
        lstLog.Items.Add(line);
        while (lstLog.Items.Count > 500) lstLog.Items.RemoveAt(0);
        lstLog.TopIndex = lstLog.Items.Count - 1;
    }
}
