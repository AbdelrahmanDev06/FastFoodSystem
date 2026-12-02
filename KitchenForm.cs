using System.Data;
using Microsoft.Data.SqlClient;

namespace FastFoodPOS;

public partial class KitchenForm : Form
{
    private class TicketCard
    {
        public KitchenTicket Ticket;
        public Panel Card;
        public Label Head;
    }

    private readonly List<TicketCard> cards = new List<TicketCard>();
    private readonly System.Windows.Forms.Timer tmrAge = new System.Windows.Forms.Timer();

    public KitchenForm()
    {
        InitializeComponent();
        Theme.Apply(this);

        tmrAge.Interval = 10000;
        tmrAge.Tick += tmrAge_Tick;
    }

    private void KitchenForm_Load(object sender, EventArgs e)
    {
        BuildBoard();
        tmrAge.Start();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        tmrAge.Stop();
        tmrAge.Dispose();
        base.OnFormClosed(e);
    }

    private void KitchenForm_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
    }

    private List<KitchenTicket> LoadTickets()
    {
        List<KitchenTicket> tickets = new List<KitchenTicket>();

        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            using SqlCommand cmd = new SqlCommand(
                "SELECT OrderID, CreatedAt, TicketText FROM KitchenTickets ORDER BY CreatedAt", con);
            con.Open();
            using SqlDataReader reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                tickets.Add(new KitchenTicket
                {
                    OrderNo = reader.GetInt32(0),
                    Created = reader.GetDateTime(1),
                    Lines = reader.GetString(2)
                });
            }
        }
        catch (SqlException ex)
        {
            tmrAge.Stop();
            Db.ShowError(ex);
        }

        return tickets;
    }

    private void BuildBoard()
    {
        cards.Clear();
        while (flpBoard.Controls.Count > 0)
            flpBoard.Controls[0].Dispose();

        foreach (KitchenTicket ticket in LoadTickets())
            AddTicket(ticket);

        UpdateState();
    }

    private void AddTicket(KitchenTicket ticket)
    {
        Panel card = new Panel();
        card.Size = new Size(280, 230);
        card.Margin = new Padding(8);
        card.BorderStyle = BorderStyle.FixedSingle;

        Label head = new Label();
        head.Dock = DockStyle.Top;
        head.Height = 38;
        head.Font = new Font(Font, FontStyle.Bold);
        head.TextAlign = ContentAlignment.MiddleLeft;

        Label body = new Label();
        body.Text = ticket.Lines;
        body.Dock = DockStyle.Fill;
        body.Padding = new Padding(8);

        Button done = new Button();
        done.Text = "Done";
        done.Dock = DockStyle.Bottom;
        done.Height = 40;
        Theme.StylePrimary(done);
        done.Click += Done_Click;

        card.Controls.Add(body);
        card.Controls.Add(done);
        card.Controls.Add(head);
        flpBoard.Controls.Add(card);

        TicketCard tc = new TicketCard { Ticket = ticket, Card = card, Head = head };
        cards.Add(tc);
        UpdateHead(tc);
    }

    private static Color ColorForAge(int minutes)
    {
        if (minutes < 5) return Color.Gainsboro;
        if (minutes < 12) return Color.Gold;
        return Color.Tomato;
    }

    private static string AgeText(int minutes)
    {
        return minutes < 1 ? "just now" : minutes + " min";
    }

    private void UpdateHead(TicketCard tc)
    {
        int minutes = tc.Ticket.AgeMinutes;
        tc.Head.Text = "Order #" + tc.Ticket.OrderNo + "   -   " + AgeText(minutes);
        tc.Head.BackColor = ColorForAge(minutes);
    }

    private void tmrAge_Tick(object sender, EventArgs e)
    {
        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            using SqlCommand cmd = new SqlCommand("SELECT COUNT(*) FROM KitchenTickets", con);
            con.Open();
            int count = (int)cmd.ExecuteScalar();

            if (count != cards.Count)
            {
                BuildBoard();
                return;
            }
        }
        catch (SqlException ex)
        {
            tmrAge.Stop();
            Db.ShowError(ex);
            return;
        }

        foreach (TicketCard tc in cards)
            UpdateHead(tc);
    }

    private void Done_Click(object sender, EventArgs e)
    {
        Control card = ((Button)sender).Parent;
        TicketCard tc = null;
        foreach (TicketCard candidate in cards)
        {
            if (candidate.Card == card)
            {
                tc = candidate;
                break;
            }
        }
        if (tc == null) return;

        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            using SqlCommand cmd = new SqlCommand("DELETE FROM KitchenTickets WHERE OrderID = @OrderID", con);
            cmd.Parameters.Add("@OrderID", SqlDbType.Int).Value = tc.Ticket.OrderNo;
            con.Open();
            cmd.ExecuteNonQuery();
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
            return;
        }

        cards.Remove(tc);
        flpBoard.Controls.Remove(card);
        card.Dispose();
        UpdateState();
    }

    private void btnRestore_Click(object sender, EventArgs e)
    {
        List<int> ids = new List<int>();
        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            using SqlCommand cmd = new SqlCommand(
                "SELECT TOP 5 OrderID FROM Orders WHERE Status = N'Paid' ORDER BY OrderID DESC", con);
            con.Open();
            using SqlDataReader reader = cmd.ExecuteReader();
            while (reader.Read())
                ids.Add(reader.GetInt32(0));
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
            return;
        }

        ids.Reverse();
        int[] ages = { 14, 9, 6, 3, 0 };
        int offset = ages.Length - ids.Count;

        List<Order> orders = new List<Order>();
        foreach (int id in ids)
        {
            Order order = Db.LoadOrder(id);
            if (order != null) orders.Add(order);
        }

        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            con.Open();
            using SqlTransaction transaction = con.BeginTransaction();
            try
            {
                using (SqlCommand clear = new SqlCommand("DELETE FROM KitchenTickets", con, transaction))
                    clear.ExecuteNonQuery();

                string sql = "INSERT INTO KitchenTickets (OrderID, CreatedAt, TicketText) VALUES (@OrderID, @Created, @Text)";
                for (int i = 0; i < orders.Count; i++)
                {
                    using SqlCommand cmd = new SqlCommand(sql, con, transaction);
                    cmd.Parameters.Add("@OrderID", SqlDbType.Int).Value = orders[i].Id;
                    cmd.Parameters.Add("@Created", SqlDbType.DateTime).Value = DateTime.Now.AddMinutes(-ages[offset + i]);
                    cmd.Parameters.Add("@Text", SqlDbType.NVarChar, -1).Value = Db.TicketText(orders[i].Lines);
                    cmd.ExecuteNonQuery();
                }

                Db.WriteAudit(con, transaction, "Kitchen tickets restored (" + orders.Count + ")");
                transaction.Commit();
            }
            catch (SqlException)
            {
                transaction.Rollback();
                throw;
            }
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
            return;
        }

        BuildBoard();
    }

    private void UpdateState()
    {
        int n = flpBoard.Controls.Count;
        lblTitle.Text = n == 1 ? "Kitchen display  -  1 open ticket" : "Kitchen display  -  " + n + " open tickets";
        flpBoard.Visible = n > 0;
        lblEmpty.Visible = n == 0;
    }
}
