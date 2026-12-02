using System.Data;
using Microsoft.Data.SqlClient;

namespace FastFoodPOS;

public partial class OrderForm : Form
{
    private readonly List<OrderLine> cart = new List<OrderLine>();
    private readonly List<AddOn> addOns = new List<AddOn>();

    private bool loading;
    private bool rebuilding;
    private bool loadingExtras;
    private string statusNote = "";

    public OrderForm()
    {
        InitializeComponent();
        Theme.Apply(this);
    }

    private void OrderForm_Load(object sender, EventArgs e)
    {
        loading = true;
        cmbCategory.DisplayMember = "CategoryName";
        cmbCategory.ValueMember = "CategoryID";
        cmbCategory.DataSource = Db.CategoryTable(true);
        loading = false;

        LoadAddOns();
        BuildExtraBoxes();
        RefreshMenu();
        RefreshCart(null);

        SetNote("Tap a menu item to add it to the order.   Ctrl+F = search   Ctrl+Enter = checkout");
        txtSearch.Focus();
    }

    private void LoadAddOns()
    {
        addOns.Clear();

        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            using SqlCommand cmd = new SqlCommand("SELECT AddOnID, AddOnName, Price FROM AddOns ORDER BY AddOnID", con);
            con.Open();
            using SqlDataReader reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                addOns.Add(new AddOn { Id = reader.GetInt32(0), Name = reader.GetString(1), Price = reader.GetDecimal(2) });
            }
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
        }
    }

    private void BuildExtraBoxes()
    {
        flpExtras.Controls.Clear();
        foreach (AddOn addOn in addOns)
        {
            CheckBox box = new CheckBox();
            box.Text = addOn.Name + " (+" + Fmt.Money(addOn.Price) + ")";
            box.Tag = addOn;
            box.AutoSize = true;
            box.Margin = new Padding(0, 0, 24, 8);
            box.CheckedChanged += Extra_CheckedChanged;
            flpExtras.Controls.Add(box);
        }
    }

    private void RefreshMenu()
    {
        int categoryId = (cmbCategory.SelectedValue is int) ? (int)cmbCategory.SelectedValue : 0;
        string search = txtSearch.Text.Trim();

        string sql = @"SELECT m.ItemID, m.ItemName, m.Price, c.CategoryName
                       FROM MenuItems m
                       INNER JOIN Categories c ON c.CategoryID = m.CategoryID
                       WHERE m.Available = 1
                         AND (@CategoryID = 0 OR m.CategoryID = @CategoryID)
                         AND m.ItemName LIKE @Search
                       ORDER BY c.CategoryID, m.ItemName";

        List<MenuItemInfo> found = new List<MenuItemInfo>();
        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            using SqlCommand cmd = new SqlCommand(sql, con);
            cmd.Parameters.Add("@CategoryID", SqlDbType.Int).Value = categoryId;
            cmd.Parameters.Add("@Search", SqlDbType.NVarChar, 120).Value = "%" + search + "%";

            con.Open();
            using SqlDataReader reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                found.Add(new MenuItemInfo
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Price = reader.GetDecimal(2),
                    Category = reader.GetString(3)
                });
            }
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
        }

        flpMenu.SuspendLayout();
        while (flpMenu.Controls.Count > 0)
            flpMenu.Controls[0].Dispose();

        foreach (MenuItemInfo item in found)
        {
            MenuTile tile = new MenuTile(item);
            tile.Click += Tile_Click;
            tile.MouseEnter += Tile_MouseEnter;
            tile.MouseLeave += Tile_MouseLeave;
            flpMenu.Controls.Add(tile);
        }

        if (found.Count == 0)
        {
            Label none = new Label();
            none.Text = "No menu items match.";
            none.AutoSize = true;
            none.ForeColor = Color.Gray;
            none.Margin = new Padding(12);
            flpMenu.Controls.Add(none);
        }

        flpMenu.ResumeLayout();
    }

    private void cmbCategory_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (loading) return;
        RefreshMenu();
    }

    private void txtSearch_TextChanged(object sender, EventArgs e)
    {
        RefreshMenu();
    }

    private void Tile_Click(object sender, EventArgs e)
    {
        MenuTile tile = (MenuTile)sender;
        AddToCart(tile.Item);
    }

    private void Tile_MouseEnter(object sender, EventArgs e)
    {
        MenuTile tile = (MenuTile)sender;
        lblNote.Text = tile.Item.Name + "  -  " + Fmt.Money(tile.Item.Price) + "  (" + tile.Item.Category + ")   click to add";
    }

    private void Tile_MouseLeave(object sender, EventArgs e)
    {
        lblNote.Text = statusNote;
    }

    private void AddToCart(MenuItemInfo item)
    {
        OrderLine line = null;
        foreach (OrderLine existing in cart)
        {
            if (existing.ItemId == item.Id && existing.Extras.Count == 0)
            {
                line = existing;
                break;
            }
        }

        if (line == null)
        {
            line = new OrderLine { ItemId = item.Id, Item = item.Name, BasePrice = item.Price, Qty = 0 };
            cart.Add(line);
        }

        if (line.Qty >= 99)
        {
            SetNote("The maximum quantity per line is 99.");
            return;
        }

        line.Qty++;
        RefreshCart(line);
    }

    private OrderLine SelectedLine()
    {
        if (dgvCart.SelectedRows.Count == 0) return null;
        return dgvCart.SelectedRows[0].Tag as OrderLine;
    }

    private void RefreshCart(OrderLine select)
    {
        rebuilding = true;
        dgvCart.Rows.Clear();
        foreach (OrderLine line in cart)
        {
            int r = dgvCart.Rows.Add(line.Item, line.ExtrasText, Fmt.Int(line.Qty), Fmt.Money(line.UnitPrice), Fmt.Money(line.Total));
            dgvCart.Rows[r].Tag = line;
        }

        dgvCart.ClearSelection();
        if (select != null)
        {
            foreach (DataGridViewRow row in dgvCart.Rows)
            {
                if (ReferenceEquals(row.Tag, select))
                {
                    row.Selected = true;
                    dgvCart.CurrentCell = row.Cells[0];
                    break;
                }
            }
        }
        rebuilding = false;

        UpdateExtrasPanel();
        UpdateTotals();
    }

    private void dgvCart_SelectionChanged(object sender, EventArgs e)
    {
        if (rebuilding) return;
        UpdateExtrasPanel();
    }

    private void dgvCart_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Delete)
        {
            btnRemove.PerformClick();
            e.Handled = true;
        }
    }

    private decimal CartSubtotal()
    {
        decimal subtotal = 0m;
        foreach (OrderLine line in cart) subtotal += line.Total;
        return subtotal;
    }

    private void UpdateTotals()
    {
        decimal subtotal = CartSubtotal();
        decimal tax = Math.Round(subtotal * App.TaxRate, 2);

        lblSubtotal.Text = Fmt.Money(subtotal);
        lblTax.Text = Fmt.Money(tax);
        lblTotal.Text = Fmt.Money(subtotal + tax);

        btnExtras.Enabled = btnRemove.Enabled = btnClear.Enabled = cart.Count > 0;
    }

    private void UpdateExtrasPanel()
    {
        OrderLine line = SelectedLine();

        loadingExtras = true;
        grpExtras.Enabled = line != null;
        foreach (Control control in flpExtras.Controls)
        {
            CheckBox box = control as CheckBox;
            if (box == null) continue;
            box.Checked = line != null && line.Extras.Contains(((AddOn)box.Tag).Name);
        }
        numQty.Value = line != null ? line.Qty : 1;
        loadingExtras = false;
    }

    private void Extra_CheckedChanged(object sender, EventArgs e)
    {
        if (loadingExtras) return;
        OrderLine line = SelectedLine();
        if (line == null) return;

        List<AddOn> chosen = new List<AddOn>();
        foreach (Control control in flpExtras.Controls)
        {
            CheckBox box = control as CheckBox;
            if (box != null && box.Checked) chosen.Add((AddOn)box.Tag);
        }

        line.SetExtras(chosen);
        RefreshCart(line);
    }

    private void numQty_ValueChanged(object sender, EventArgs e)
    {
        if (loadingExtras) return;
        OrderLine line = SelectedLine();
        if (line == null) return;

        line.Qty = (int)numQty.Value;
        RefreshCart(line);
    }

    private void btnExtras_Click(object sender, EventArgs e)
    {
        if (SelectedLine() == null)
        {
            MessageBox.Show("Select a line in the order first, then tick its extras.", App.Title,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (flpExtras.Controls.Count > 0) flpExtras.Controls[0].Focus();
        SetNote("Tick the extras for the selected line in the panel below the menu.");
    }

    private void btnRemove_Click(object sender, EventArgs e)
    {
        OrderLine line = SelectedLine();
        if (line == null)
        {
            SetNote("Select a line in the order to remove it.");
            return;
        }

        int index = cart.IndexOf(line);
        cart.Remove(line);
        OrderLine next = cart.Count == 0 ? null : cart[Math.Min(index, cart.Count - 1)];
        RefreshCart(next);
        SetNote("Line removed.");
    }

    private void btnClear_Click(object sender, EventArgs e)
    {
        if (cart.Count == 0) return;

        DialogResult answer = MessageBox.Show("Remove every line from the current order?", App.Title,
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;

        cart.Clear();
        RefreshCart(null);
        SetNote("Order cleared.");
    }

    private void btnCheckout_Click(object sender, EventArgs e)
    {
        if (cart.Count == 0)
        {
            MessageBox.Show("The order is empty. Tap a menu item first.", App.Title,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string payment = rbCard.Checked ? "Card" : "Cash";
        decimal subtotal = CartSubtotal();
        decimal total = subtotal + Math.Round(subtotal * App.TaxRate, 2);

        DialogResult answer = MessageBox.Show("Take " + payment.ToLower() + " payment of " + Fmt.Money(total) + "?",
            "Checkout", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;

        int orderId = SaveOrder(payment, total);
        if (orderId == 0) return;

        cart.Clear();
        RefreshCart(null);
        rbCash.Checked = true;
        SetNote("Order #" + orderId + " saved and sent to the kitchen.");

        Order order = Db.LoadOrder(orderId);
        if (order == null) return;

        using (ReceiptForm receipt = new ReceiptForm(order))
            receipt.ShowDialog(this);
    }

    private int SaveOrder(string payment, decimal total)
    {
        DateTime now = DateTime.Now;

        using SqlConnection con = new SqlConnection(Db.ConnectionString);

        try
        {
            con.Open();
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
            return 0;
        }

        using SqlTransaction transaction = con.BeginTransaction();
        try
        {
            int orderId;
            string orderSql = @"INSERT INTO Orders (OrderDate, Payment, Status)
                                OUTPUT INSERTED.OrderID
                                VALUES (@Date, @Payment, N'Paid')";
            using (SqlCommand cmd = new SqlCommand(orderSql, con, transaction))
            {
                cmd.Parameters.Add("@Date", SqlDbType.DateTime).Value = now;
                cmd.Parameters.Add("@Payment", SqlDbType.NVarChar, 10).Value = payment;
                orderId = (int)cmd.ExecuteScalar();
            }

            string lineSql = @"INSERT INTO OrderLines (OrderID, ItemID, Qty, UnitPrice, ExtrasText, ExtrasPrice)
                               VALUES (@OrderID, @ItemID, @Qty, @UnitPrice, @ExtrasText, @ExtrasPrice)";
            foreach (OrderLine line in cart)
            {
                using SqlCommand cmd = new SqlCommand(lineSql, con, transaction);
                cmd.Parameters.Add("@OrderID", SqlDbType.Int).Value = orderId;
                cmd.Parameters.Add("@ItemID", SqlDbType.Int).Value = line.ItemId;
                cmd.Parameters.Add("@Qty", SqlDbType.Int).Value = line.Qty;
                Db.AddDecimal(cmd, "@UnitPrice", line.BasePrice);
                cmd.Parameters.Add("@ExtrasText", SqlDbType.NVarChar, 200).Value =
                    line.Extras.Count == 0 ? (object)DBNull.Value : line.ExtrasText;
                Db.AddDecimal(cmd, "@ExtrasPrice", line.ExtraPrice);

                int rows = cmd.ExecuteNonQuery();
                if (rows != 1)
                    throw new InvalidOperationException("An order line was not saved.");
            }

            string ticketSql = "INSERT INTO KitchenTickets (OrderID, CreatedAt, TicketText) VALUES (@OrderID, @Created, @Text)";
            using (SqlCommand cmd = new SqlCommand(ticketSql, con, transaction))
            {
                cmd.Parameters.Add("@OrderID", SqlDbType.Int).Value = orderId;
                cmd.Parameters.Add("@Created", SqlDbType.DateTime).Value = now;
                cmd.Parameters.Add("@Text", SqlDbType.NVarChar, -1).Value = Db.TicketText(cart);
                cmd.ExecuteNonQuery();
            }

            Db.WriteAudit(con, transaction, "Order #" + orderId + " placed (" + payment + ", " + Fmt.Money(total) + ")");

            transaction.Commit();
            return orderId;
        }
        catch (SqlException ex)
        {
            transaction.Rollback();
            Db.ShowError(ex, "An item in this order is no longer on the menu. Remove it and try again.");
            return 0;
        }
        catch (InvalidOperationException ex)
        {
            transaction.Rollback();
            MessageBox.Show("The order was not saved.\r\n" + ex.Message, App.Title,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 0;
        }
    }

    private void OrderForm_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.F)
        {
            txtSearch.Focus();
            txtSearch.SelectAll();
            e.SuppressKeyPress = true;
        }
        else if (e.Control && e.KeyCode == Keys.Enter)
        {
            btnCheckout.PerformClick();
            e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.Escape && !cmbCategory.DroppedDown)
        {
            Close();
        }
    }

    private void OrderForm_FormClosing(object sender, FormClosingEventArgs e)
    {
        if (cart.Count == 0 || e.CloseReason != CloseReason.UserClosing) return;

        DialogResult answer = MessageBox.Show("Close without checking out? The current order will be discarded.",
            App.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer != DialogResult.Yes) e.Cancel = true;
    }

    private void SetNote(string text)
    {
        statusNote = text;
        lblNote.Text = text;
    }
}
