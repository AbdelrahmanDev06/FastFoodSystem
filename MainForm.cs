namespace FastFoodPOS;

public partial class MainForm : Form
{
    public bool LoggedOut { get; private set; }

    private readonly ToolStripStatusLabel tslKitchen = new ToolStripStatusLabel();
    private readonly System.Windows.Forms.Timer tmrNote = new System.Windows.Forms.Timer();
    private KitchenLinkForm linkForm;

    public MainForm()
    {
        InitializeComponent();
        Theme.Apply(this);

        tslKitchen.Margin = new Padding(0, 3, 16, 2);
        statusStrip1.Items.Insert(1, tslKitchen);

        tmrNote.Interval = 8000;
        tmrNote.Tick += (s, e) =>
        {
            tmrNote.Stop();
            ShowLinkState();
        };

        KitchenLink.Changed += OnLinkChanged;
        KitchenLink.Notification += OnLinkNotification;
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

    private void OnLinkChanged() => UI(() =>
    {
        if (!tmrNote.Enabled) ShowLinkState();
    });

    private void OnLinkNotification(string text) => UI(() =>
    {
        tslKitchen.Text = "Kitchen: " + text;
        tslKitchen.BackColor = Color.Gold;
        tslKitchen.ForeColor = Color.Black;
        System.Media.SystemSounds.Asterisk.Play();
        tmrNote.Stop();
        tmrNote.Start();
    });

    private void ShowLinkState()
    {
        int queued = KitchenLink.PendingCount;
        tslKitchen.BackColor = SystemColors.Control;

        if (KitchenLink.Client.IsConnected)
        {
            tslKitchen.Text = "Kitchen: connected";
            tslKitchen.ForeColor = Theme.Green;
        }
        else
        {
            tslKitchen.Text = queued > 0 ? "Kitchen: offline (" + queued + " order(s) queued)" : "Kitchen: offline";
            tslKitchen.ForeColor = Color.Firebrick;
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        KitchenLink.Changed -= OnLinkChanged;
        KitchenLink.Notification -= OnLinkNotification;
        tmrNote.Stop();
        tmrNote.Dispose();
        KitchenLink.Client.Shutdown();
        base.OnFormClosed(e);
    }

    private void MainForm_Load(object sender, EventArgs e)
    {
        bool chef = Session.IsChef;
        bool admin = Session.IsAdmin;

        btnNewOrder.Visible = mnuNewOrder.Visible = tsbNewOrder.Visible = !chef;
        btnHistory.Visible = mnuHistory.Visible = !chef;
        btnMenuManager.Visible = mnuMenuManager.Visible = admin;
        btnReports.Visible = mnuReports.Visible = admin;
        btnAudit.Visible = mnuAudit.Visible = admin;
        btnKitchen.Text = mnuKitchen.Text = tsbKitchen.Text = "Kitchen link";
        btnKitchen.Visible = mnuKitchen.Visible = tsbKitchen.Visible = true;

        tslUser.Text = "User: " + Session.UserName + " (" + Session.Role + ")";
        tslClock.Text = DateTime.Now.ToString("ddd d MMM, HH:mm");

        ShowLinkState();
        _ = KitchenLink.AutoConnectAsync();
    }

    private void tmrClock_Tick(object sender, EventArgs e)
    {
        tslClock.Text = DateTime.Now.ToString("ddd d MMM, HH:mm");
    }

    private void ShowScreen(Form screen)
    {
        screen.ShowDialog(this);
        screen.Dispose();
    }

    private void NewOrder_Click(object sender, EventArgs e) => ShowScreen(new OrderForm());
    private void MenuManager_Click(object sender, EventArgs e) => ShowScreen(new MenuManagerForm());
    private void History_Click(object sender, EventArgs e) => ShowScreen(new HistoryForm());
    private void Reports_Click(object sender, EventArgs e) => ShowScreen(new ReportsForm());
    private void Audit_Click(object sender, EventArgs e) => ShowScreen(new AuditForm());
    private void Kitchen_Click(object sender, EventArgs e)
    {
        if (linkForm == null || linkForm.IsDisposed)
        {
            linkForm = new KitchenLinkForm();
            linkForm.Show(this);
        }
        else
        {
            linkForm.Activate();
        }
    }
    private void About_Click(object sender, EventArgs e) => ShowScreen(new AboutForm());

    private void LogOut_Click(object sender, EventArgs e)
    {
        LoggedOut = true;
        Session.Clear();
        Close();
    }

    private void Exit_Click(object sender, EventArgs e)
    {
        Close();
    }

    private void MainForm_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F1)
        {
            About_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Control && e.KeyCode == Keys.N && btnNewOrder.Visible)
        {
            NewOrder_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Control && e.KeyCode == Keys.H && btnHistory.Visible)
        {
            History_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Control && e.KeyCode == Keys.R && btnReports.Visible)
        {
            Reports_Click(sender, e);
            e.Handled = true;
        }
    }
}
