using System.Data;
using Microsoft.Data.SqlClient;

namespace FastFoodPOS;

public partial class HistoryForm : Form
{
    private readonly BindingSource bsOrders = new BindingSource();
    private Font voidFont;
    private bool ready;
    private bool filling;

    public HistoryForm()
    {
        InitializeComponent();

        dgvOrders.AutoGenerateColumns = false;
        colOrderNo.DataPropertyName = "OrderID";
        colDate.DataPropertyName = "OrderDate";
        colSubtotal.DataPropertyName = "Subtotal";
        colTax.DataPropertyName = "Tax";
        colTotal.DataPropertyName = "Total";
        colPayment.DataPropertyName = "Payment";
        colStatus.DataPropertyName = "Status";
        colDate.DefaultCellStyle.Format = "dd/MM/yyyy HH:mm";
        colSubtotal.DefaultCellStyle.Format = "N2";
        colTax.DefaultCellStyle.Format = "N2";
        colTotal.DefaultCellStyle.Format = "N2";
        dgvOrders.CellFormatting += dgvOrders_CellFormatting;

        dgvLines.AutoGenerateColumns = false;
        colLineItem.DataPropertyName = "ItemName";
        colLineExtras.DataPropertyName = "ExtrasText";
        colLineQty.DataPropertyName = "Qty";
        colLinePrice.DataPropertyName = "Price";
        colLineTotal.DataPropertyName = "LineTotal";
        colLineExtras.DefaultCellStyle.NullValue = "";
        colLinePrice.DefaultCellStyle.Format = "N2";
        colLineTotal.DefaultCellStyle.Format = "N2";

        Theme.Apply(this);
        AcceptButton = btnSearch;
    }

    private void HistoryForm_Load(object sender, EventArgs e)
    {
        voidFont = new Font(dgvOrders.Font, FontStyle.Strikeout);

        dtpFrom.Value = DateTime.Today.AddDays(-30);
        dtpTo.Value = DateTime.Today;
        rbAll.Checked = true;

        ready = true;
        LoadOrders(0);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (voidFont != null) voidFont.Dispose();
        base.OnFormClosed(e);
    }

    private void btnSearch_Click(object sender, EventArgs e)
    {
        LoadOrders(0);
    }

    private void Payment_CheckedChanged(object sender, EventArgs e)
    {
        if (!ready || !((RadioButton)sender).Checked) return;
        LoadOrders(0);
    }

    private void txtOrderId_KeyPress(object sender, KeyPressEventArgs e)
    {
        if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar))
            e.Handled = true;
    }

    private void LoadOrders(int keepId)
    {
        if (dtpFrom.Value.Date > dtpTo.Value.Date)
        {
            MessageBox.Show("The start date must not be after the end date.", App.Title,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            dtpFrom.Focus();
            return;
        }

        string payment = rbCash.Checked ? "Cash" : rbCard.Checked ? "Card" : null;

        int id;
        bool byId = int.TryParse(txtOrderId.Text.Trim(), out id);

        string sql = @"SELECT t.OrderID, t.OrderDate, t.Payment, t.Status, t.Subtotal,
                              ROUND(t.Subtotal * @TaxRate, 2) AS Tax,
                              t.Subtotal + ROUND(t.Subtotal * @TaxRate, 2) AS Total
                       FROM (SELECT o.OrderID, o.OrderDate, o.Payment, o.Status,
                                    ISNULL(SUM((l.UnitPrice + l.ExtrasPrice) * l.Qty), 0) AS Subtotal
                             FROM Orders o
                             LEFT JOIN OrderLines l ON l.OrderID = o.OrderID
                             WHERE o.OrderDate >= @From AND o.OrderDate < @To
                               AND (@Payment IS NULL OR o.Payment = @Payment)
                               AND (@OrderID IS NULL OR o.OrderID = @OrderID)
                             GROUP BY o.OrderID, o.OrderDate, o.Payment, o.Status) t
                       ORDER BY t.OrderID DESC";

        DataTable table = new DataTable();
        try
        {
            using SqlDataAdapter adapter = new SqlDataAdapter(sql, Db.ConnectionString);
            SqlCommand cmd = adapter.SelectCommand;
            cmd.Parameters.Add("@From", SqlDbType.DateTime).Value = dtpFrom.Value.Date;
            cmd.Parameters.Add("@To", SqlDbType.DateTime).Value = dtpTo.Value.Date.AddDays(1);
            cmd.Parameters.Add("@Payment", SqlDbType.NVarChar, 10).Value = payment == null ? (object)DBNull.Value : payment;
            cmd.Parameters.Add("@OrderID", SqlDbType.Int).Value = byId ? (object)id : DBNull.Value;
            Db.AddDecimal(cmd, "@TaxRate", App.TaxRate, 5, 4);
            adapter.Fill(table);
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
            return;
        }

        filling = true;
        bsOrders.DataSource = table;
        dgvOrders.DataSource = bsOrders;
        dgvOrders.ClearSelection();

        int position = keepId > 0 ? bsOrders.Find("OrderID", keepId) : 0;
        if (position < 0) position = 0;
        if (dgvOrders.Rows.Count > 0)
        {
            dgvOrders.Rows[position].Selected = true;
            dgvOrders.CurrentCell = dgvOrders.Rows[position].Cells[0];
        }
        filling = false;

        ShowLines();

        int paidCount = 0;
        decimal revenue = 0m;
        foreach (DataRow row in table.Rows)
        {
            if ((string)row["Status"] == "Voided") continue;
            paidCount++;
            revenue += (decimal)row["Total"];
        }

        if (table.Rows.Count == 0)
            lblSummary.Text = "No orders match the filter";
        else
            lblSummary.Text = paidCount + (paidCount == 1 ? " paid order" : " paid orders")
                              + "   |   Revenue " + Fmt.Money(revenue);
    }

    private void dgvOrders_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0) return;

        DataRowView row = dgvOrders.Rows[e.RowIndex].DataBoundItem as DataRowView;
        if (row != null && (string)row["Status"] == "Voided")
        {
            e.CellStyle.ForeColor = Color.Gray;
            e.CellStyle.Font = voidFont;
        }
    }

    private DataRowView SelectedRow()
    {
        if (dgvOrders.SelectedRows.Count == 0) return null;
        return dgvOrders.SelectedRows[0].DataBoundItem as DataRowView;
    }

    private void dgvOrders_SelectionChanged(object sender, EventArgs e)
    {
        if (!ready || filling) return;
        ShowLines();
    }

    private void ShowLines()
    {
        DataRowView selected = SelectedRow();
        int orderId = selected == null ? 0 : (int)selected["OrderID"];

        DataTable lines = new DataTable();
        if (orderId > 0)
        {
            string sql = @"SELECT m.ItemName, l.ExtrasText, l.Qty,
                                  l.UnitPrice + l.ExtrasPrice AS Price,
                                  (l.UnitPrice + l.ExtrasPrice) * l.Qty AS LineTotal
                           FROM OrderLines l
                           INNER JOIN MenuItems m ON m.ItemID = l.ItemID
                           WHERE l.OrderID = @OrderID
                           ORDER BY l.LineID";
            try
            {
                using SqlDataAdapter adapter = new SqlDataAdapter(sql, Db.ConnectionString);
                adapter.SelectCommand.Parameters.Add("@OrderID", SqlDbType.Int).Value = orderId;
                adapter.Fill(lines);
            }
            catch (SqlException ex)
            {
                Db.ShowError(ex);
            }
        }
        dgvLines.DataSource = lines;

        bool has = orderId > 0;
        btnReprint.Enabled = has;
        btnVoid.Enabled = has;
        btnDelete.Enabled = has && Session.IsAdmin;
        grpLines.Text = has ? "Items in order #" + orderId : "Items in the selected order";
    }

    private void btnReprint_Click(object sender, EventArgs e)
    {
        DataRowView selected = SelectedRow();
        if (selected == null) return;

        Order order = Db.LoadOrder((int)selected["OrderID"]);
        if (order == null) return;

        using (ReceiptForm receipt = new ReceiptForm(order))
            receipt.ShowDialog(this);
    }

    private void btnVoid_Click(object sender, EventArgs e)
    {
        DataRowView selected = SelectedRow();
        if (selected == null) return;

        int orderId = (int)selected["OrderID"];
        bool isVoided = (string)selected["Status"] == "Voided";

        if (!isVoided)
        {
            DialogResult answer = MessageBox.Show("Void order #" + orderId + "? It will no longer count as revenue.",
                App.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
        }

        string newStatus = isVoided ? "Paid" : "Voided";

        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            con.Open();
            using SqlTransaction transaction = con.BeginTransaction();
            try
            {
                using (SqlCommand cmd = new SqlCommand("UPDATE Orders SET Status = @Status WHERE OrderID = @ID", con, transaction))
                {
                    cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 10).Value = newStatus;
                    cmd.Parameters.Add("@ID", SqlDbType.Int).Value = orderId;
                    int rows = cmd.ExecuteNonQuery();
                    if (rows == 0)
                        throw new InvalidOperationException("Order #" + orderId + " no longer exists.");
                }

                Db.WriteAudit(con, transaction, "Order #" + orderId + " set to " + newStatus);
                transaction.Commit();
            }
            catch (Exception)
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
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, App.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        LoadOrders(orderId);
    }

    private void btnDelete_Click(object sender, EventArgs e)
    {
        DataRowView selected = SelectedRow();
        if (selected == null) return;

        int orderId = (int)selected["OrderID"];

        DialogResult answer = MessageBox.Show("Delete order #" + orderId + " permanently?", App.Title,
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer != DialogResult.Yes) return;

        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            con.Open();
            using SqlTransaction transaction = con.BeginTransaction();
            try
            {
                using (SqlCommand cmd = new SqlCommand("DELETE FROM Orders WHERE OrderID = @ID", con, transaction))
                {
                    cmd.Parameters.Add("@ID", SqlDbType.Int).Value = orderId;
                    int rows = cmd.ExecuteNonQuery();
                    if (rows == 0)
                        throw new InvalidOperationException("Order #" + orderId + " no longer exists.");
                }

                Db.WriteAudit(con, transaction, "Order #" + orderId + " deleted");
                transaction.Commit();
            }
            catch (Exception)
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
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, App.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        LoadOrders(0);
    }

    private void HistoryForm_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
    }
}
