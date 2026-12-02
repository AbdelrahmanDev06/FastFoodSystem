using System.Data;
using Microsoft.Data.SqlClient;

namespace FastFoodPOS;

public class AuditForm : Form
{
    private readonly BindingSource bsAudit = new BindingSource();

    private readonly DataGridView dgvAudit = new DataGridView();
    private readonly GroupBox grpDemo = new GroupBox();
    private readonly Label lblCategory = new Label();
    private readonly ComboBox cmbCategory = new ComboBox();
    private readonly Label lblPercent = new Label();
    private readonly NumericUpDown nudPercent = new NumericUpDown();
    private readonly Button btnCommit = new Button();
    private readonly Button btnRollback = new Button();
    private readonly Label lblHelp = new Label();
    private readonly Panel pnlBottom = new Panel();
    private readonly Button btnRefresh = new Button();
    private readonly Label lblStatus = new Label();

    public AuditForm()
    {
        Text = "Audit log";
        ClientSize = new Size(820, 560);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;
        KeyDown += AuditForm_KeyDown;
        Load += AuditForm_Load;

        dgvAudit.Name = "dgvAudit";
        dgvAudit.Dock = DockStyle.Fill;
        dgvAudit.AutoGenerateColumns = false;
        dgvAudit.AllowUserToAddRows = false;
        dgvAudit.AllowUserToDeleteRows = false;
        dgvAudit.ReadOnly = true;
        dgvAudit.MultiSelect = false;
        dgvAudit.RowHeadersVisible = false;
        dgvAudit.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        dgvAudit.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        dgvAudit.Columns.Add(MakeColumn("ActionDate", "When", 22, "dd/MM/yyyy HH:mm:ss"));
        dgvAudit.Columns.Add(MakeColumn("UserName", "User", 14, null));
        dgvAudit.Columns.Add(MakeColumn("ActionText", "Action", 64, null));
        dgvAudit.DataSource = bsAudit;

        pnlBottom.Dock = DockStyle.Bottom;
        pnlBottom.Height = 48;

        btnRefresh.Name = "btnRefresh";
        btnRefresh.Text = "Refresh";
        btnRefresh.SetBounds(12, 8, 100, 32);
        btnRefresh.Click += btnRefresh_Click;

        lblStatus.Name = "lblStatus";
        lblStatus.AutoSize = true;
        lblStatus.Location = new Point(128, 16);
        lblStatus.Text = "Ready";

        pnlBottom.Controls.Add(btnRefresh);
        pnlBottom.Controls.Add(lblStatus);

        grpDemo.Text = "Transaction demo - change the prices of a category";
        grpDemo.Dock = DockStyle.Top;
        grpDemo.Height = 132;

        lblCategory.Text = "Category";
        lblCategory.AutoSize = true;
        lblCategory.Location = new Point(16, 31);

        cmbCategory.Name = "cmbCategory";
        cmbCategory.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbCategory.DisplayMember = "CategoryName";
        cmbCategory.ValueMember = "CategoryID";
        cmbCategory.SetBounds(86, 27, 170, 23);

        lblPercent.Text = "Change (%)";
        lblPercent.AutoSize = true;
        lblPercent.Location = new Point(280, 31);

        nudPercent.Name = "nudPercent";
        nudPercent.Minimum = -50;
        nudPercent.Maximum = 100;
        nudPercent.Value = 10;
        nudPercent.SetBounds(358, 27, 70, 23);

        btnCommit.Name = "btnCommit";
        btnCommit.Text = "Apply (Commit)";
        btnCommit.SetBounds(450, 24, 140, 30);
        btnCommit.Click += btnCommit_Click;

        btnRollback.Name = "btnRollback";
        btnRollback.Text = "Test rollback";
        btnRollback.SetBounds(600, 24, 140, 30);
        btnRollback.Click += btnRollback_Click;

        lblHelp.Text = "Apply: UPDATE the prices + INSERT an audit row, then Commit().\r\n"
                     + "Test rollback: the same two commands, but the audit INSERT fails on purpose, "
                     + "so Rollback() puts the old prices back.";
        lblHelp.SetBounds(16, 66, 780, 50);

        grpDemo.Controls.Add(lblCategory);
        grpDemo.Controls.Add(cmbCategory);
        grpDemo.Controls.Add(lblPercent);
        grpDemo.Controls.Add(nudPercent);
        grpDemo.Controls.Add(btnCommit);
        grpDemo.Controls.Add(btnRollback);
        grpDemo.Controls.Add(lblHelp);

        Controls.Add(dgvAudit);
        Controls.Add(pnlBottom);
        Controls.Add(grpDemo);

        Theme.Apply(this);
        Theme.StylePrimary(btnCommit);
    }

    private static DataGridViewTextBoxColumn MakeColumn(string field, string header, float weight, string format)
    {
        DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
        column.DataPropertyName = field;
        column.HeaderText = header;
        column.FillWeight = weight;
        if (format != null) column.DefaultCellStyle.Format = format;
        return column;
    }

    private void AuditForm_Load(object sender, EventArgs e)
    {
        cmbCategory.DataSource = Db.CategoryTable(false);
        LoadAudit();
    }

    private void AuditForm_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
    }

    private void btnRefresh_Click(object sender, EventArgs e)
    {
        LoadAudit();
    }

    private void LoadAudit()
    {
        DataTable table = new DataTable();
        try
        {
            using SqlDataAdapter adapter = new SqlDataAdapter(
                "SELECT TOP 200 LogID, ActionDate, UserName, ActionText FROM AuditLog ORDER BY LogID DESC",
                Db.ConnectionString);
            adapter.Fill(table);
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
            return;
        }

        bsAudit.DataSource = table;
        lblStatus.Text = table.Rows.Count + " audit row(s) loaded (newest first).";
    }

    private void btnCommit_Click(object sender, EventArgs e)
    {
        RunPriceChange(false);
    }

    private void btnRollback_Click(object sender, EventArgs e)
    {
        RunPriceChange(true);
    }

    private static decimal PriceSum(SqlConnection con, SqlTransaction transaction, int categoryId)
    {
        using SqlCommand cmd = new SqlCommand(
            "SELECT ISNULL(SUM(Price), 0) FROM MenuItems WHERE CategoryID = @CategoryID", con, transaction);
        cmd.Parameters.Add("@CategoryID", SqlDbType.Int).Value = categoryId;
        return Convert.ToDecimal(cmd.ExecuteScalar());
    }

    private void RunPriceChange(bool forceFailure)
    {
        int categoryId = (cmbCategory.SelectedValue is int) ? (int)cmbCategory.SelectedValue : 0;
        if (categoryId == 0)
        {
            MessageBox.Show("Choose a category.", App.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        decimal percent = nudPercent.Value;
        if (percent == 0m)
        {
            MessageBox.Show("Enter a percentage other than zero.", App.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            nudPercent.Focus();
            return;
        }

        string categoryName = cmbCategory.Text;
        bool committed = false;
        SqlException failure = null;
        decimal before, inside = 0m, after;

        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            con.Open();

            before = PriceSum(con, null, categoryId);

            using SqlTransaction transaction = con.BeginTransaction();
            try
            {
                int changed;
                string updateSql = @"UPDATE MenuItems
                                     SET Price = ROUND(Price * (1 + @Percent / 100.0), 2)
                                     WHERE CategoryID = @CategoryID";
                using (SqlCommand update = new SqlCommand(updateSql, con, transaction))
                {
                    Db.AddDecimal(update, "@Percent", percent, 5, 2);
                    update.Parameters.Add("@CategoryID", SqlDbType.Int).Value = categoryId;
                    changed = update.ExecuteNonQuery();
                }
                inside = PriceSum(con, transaction, categoryId);

                string text = forceFailure
                    ? null
                    : "Prices of " + categoryName + " changed by " + percent.ToString("0.##") + "% (" + changed + " items)";

                using (SqlCommand log = new SqlCommand(
                    "INSERT INTO AuditLog (ActionText, UserName) VALUES (@Text, @User)", con, transaction))
                {
                    log.Parameters.Add("@Text", SqlDbType.NVarChar, 200).Value = text == null ? (object)DBNull.Value : text;
                    log.Parameters.Add("@User", SqlDbType.NVarChar, 50).Value = Session.UserName;
                    log.ExecuteNonQuery();
                }

                transaction.Commit();
                committed = true;
            }
            catch (SqlException ex)
            {
                transaction.Rollback();
                failure = ex;
            }

            after = PriceSum(con, null, categoryId);
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
            return;
        }

        if (committed)
        {
            MessageBox.Show("Commit() done - both commands were saved.\r\n\r\n"
                          + "Total price of " + categoryName + ":\r\n"
                          + "   before: " + Fmt.Money(before) + "\r\n"
                          + "   after:  " + Fmt.Money(after),
                "Transaction committed", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        else
        {
            MessageBox.Show("The second command failed:\r\n" + failure.Message + "\r\n\r\n"
                          + "Rollback() undid the first command too.\r\n\r\n"
                          + "Total price of " + categoryName + ":\r\n"
                          + "   before: " + Fmt.Money(before) + "\r\n"
                          + "   inside the transaction: " + Fmt.Money(inside) + "\r\n"
                          + "   after the rollback: " + Fmt.Money(after) + "  (same as before)",
                "Transaction rolled back", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        LoadAudit();
    }
}
