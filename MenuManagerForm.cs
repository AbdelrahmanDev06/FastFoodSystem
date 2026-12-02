using System.Data;
using Microsoft.Data.SqlClient;

namespace FastFoodPOS;

public partial class MenuManagerForm : Form
{
    private readonly BindingSource bsItems = new BindingSource();
    private readonly BindingSource bsCategories = new BindingSource();
    private readonly BindingSource bsAddOns = new BindingSource();
    private bool refreshing;

    public MenuManagerForm()
    {
        InitializeComponent();

        dgvItems.AutoGenerateColumns = false;
        colItemName.DataPropertyName = "ItemName";
        colItemPrice.DataPropertyName = "Price";
        colItemCategory.DataPropertyName = "CategoryName";
        colItemAvailable.DataPropertyName = "AvailableText";
        colItemPrice.DefaultCellStyle.Format = "N2";
        dgvItems.DataSource = bsItems;

        dgvCategories.AutoGenerateColumns = false;
        colCategoryName.DataPropertyName = "CategoryName";
        dgvCategories.DataSource = bsCategories;

        dgvAddOns.AutoGenerateColumns = false;
        colAddOnName.DataPropertyName = "AddOnName";
        colAddOnPrice.DataPropertyName = "Price";
        colAddOnPrice.DefaultCellStyle.Format = "N2";
        dgvAddOns.DataSource = bsAddOns;

        cmbFilter.DisplayMember = "CategoryName";
        cmbFilter.ValueMember = "CategoryID";
        cmbItemCategory.DisplayMember = "CategoryName";
        cmbItemCategory.ValueMember = "CategoryID";

        Theme.Apply(this);
    }

    private void MenuManagerForm_Load(object sender, EventArgs e)
    {
        LoadCategoryLists();
        LoadItems(0);
        LoadCategories(0);
        LoadAddOns(0);
    }

    private void MenuManagerForm_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
    }

    private void Warn(string text)
    {
        MessageBox.Show(text, App.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private bool Confirm(string text)
    {
        return MessageBox.Show(text, App.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
    }

    private void PriceBox_KeyPress(object sender, KeyPressEventArgs e)
    {
        TextBox box = (TextBox)sender;
        if (char.IsControl(e.KeyChar) || char.IsDigit(e.KeyChar)) return;
        if (e.KeyChar == '.' && !box.Text.Contains('.')) return;
        e.Handled = true;
    }

    private static int ComboId(ComboBox box)
    {
        return (box.SelectedValue is int) ? (int)box.SelectedValue : 0;
    }

    private static DataRowView SelectedRow(DataGridView grid)
    {
        if (grid.SelectedRows.Count == 0) return null;
        return grid.SelectedRows[0].DataBoundItem as DataRowView;
    }

    private static void SelectById(DataGridView grid, BindingSource source, string keyColumn, int id)
    {
        grid.ClearSelection();
        if (grid.Rows.Count == 0) return;

        int position = id > 0 ? source.Find(keyColumn, id) : 0;
        if (position < 0) position = 0;

        grid.Rows[position].Selected = true;
        grid.CurrentCell = grid.Rows[position].Cells[0];
    }

    private int RunNonQuery(string sql, Action<SqlCommand> addParameters, string constraintMessage = null)
    {
        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            using SqlCommand cmd = new SqlCommand(sql, con);
            addParameters(cmd);
            con.Open();
            return cmd.ExecuteNonQuery();
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex, constraintMessage);
            return -1;
        }
    }

    private int RunInsert(string sql, Action<SqlCommand> addParameters)
    {
        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            using SqlCommand cmd = new SqlCommand(sql, con);
            addParameters(cmd);
            con.Open();
            return (int)cmd.ExecuteScalar();
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
            return 0;
        }
    }

    private void LoadCategoryLists()
    {
        int filterId = ComboId(cmbFilter);
        int itemCategoryId = ComboId(cmbItemCategory);

        refreshing = true;
        cmbFilter.DataSource = Db.CategoryTable(true);
        cmbItemCategory.DataSource = Db.CategoryTable(false);

        if (filterId > 0) cmbFilter.SelectedValue = filterId;
        if (cmbFilter.SelectedIndex < 0 && cmbFilter.Items.Count > 0) cmbFilter.SelectedIndex = 0;

        if (itemCategoryId > 0) cmbItemCategory.SelectedValue = itemCategoryId;
        if (cmbItemCategory.SelectedIndex < 0 && cmbItemCategory.Items.Count > 0) cmbItemCategory.SelectedIndex = 0;
        refreshing = false;
    }

    private void LoadItems(int selectId)
    {
        string sql = @"SELECT m.ItemID, m.ItemName, m.Price, m.CategoryID, c.CategoryName, m.Available,
                              CASE WHEN m.Available = 1 THEN N'Yes' ELSE N'No' END AS AvailableText
                       FROM MenuItems m
                       INNER JOIN Categories c ON c.CategoryID = m.CategoryID
                       WHERE (@CategoryID = 0 OR m.CategoryID = @CategoryID)
                         AND m.ItemName LIKE @Search
                       ORDER BY c.CategoryName, m.ItemName";

        DataTable table = new DataTable();
        try
        {
            using SqlDataAdapter adapter = new SqlDataAdapter(sql, Db.ConnectionString);
            adapter.SelectCommand.Parameters.Add("@CategoryID", SqlDbType.Int).Value = ComboId(cmbFilter);
            adapter.SelectCommand.Parameters.Add("@Search", SqlDbType.NVarChar, 120).Value = "%" + txtSearchItems.Text.Trim() + "%";
            adapter.Fill(table);
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
            return;
        }

        refreshing = true;
        bsItems.DataSource = table;
        SelectById(dgvItems, bsItems, "ItemID", selectId);
        refreshing = false;

        ShowItem(SelectedRow(dgvItems));
    }

    private void ShowItem(DataRowView item)
    {
        if (item == null)
        {
            txtItemName.Clear();
            txtItemPrice.Clear();
            chkAvailable.Checked = true;
            if (cmbItemCategory.Items.Count > 0) cmbItemCategory.SelectedIndex = 0;
            return;
        }

        txtItemName.Text = (string)item["ItemName"];
        txtItemPrice.Text = ((decimal)item["Price"]).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        cmbItemCategory.SelectedValue = (int)item["CategoryID"];
        chkAvailable.Checked = (bool)item["Available"];
    }

    private void cmbFilter_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (refreshing) return;
        DataRowView current = SelectedRow(dgvItems);
        LoadItems(current == null ? 0 : (int)current["ItemID"]);
    }

    private void txtSearchItems_TextChanged(object sender, EventArgs e)
    {
        DataRowView current = SelectedRow(dgvItems);
        LoadItems(current == null ? 0 : (int)current["ItemID"]);
    }

    private void dgvItems_SelectionChanged(object sender, EventArgs e)
    {
        if (refreshing) return;
        ShowItem(SelectedRow(dgvItems));
    }

    private bool ReadItemInput(out string name, out decimal price, out int categoryId)
    {
        name = "";
        price = 0m;
        categoryId = 0;

        string typedName = txtItemName.Text.Trim();
        if (typedName.Length == 0)
        {
            Warn("Enter the item name.");
            txtItemName.Focus();
            return false;
        }
        if (typedName.Length > 100)
        {
            Warn("The item name can have at most 100 characters.");
            txtItemName.Focus();
            return false;
        }

        decimal typedPrice;
        if (!Fmt.TryMoney(txtItemPrice.Text, out typedPrice) || typedPrice <= 0m || typedPrice > 99999999m)
        {
            Warn("Enter a price greater than zero, for example 45.50.");
            txtItemPrice.Focus();
            return false;
        }

        int chosenCategory = ComboId(cmbItemCategory);
        if (chosenCategory == 0)
        {
            Warn("Choose a category.");
            cmbItemCategory.Focus();
            return false;
        }

        name = typedName;
        price = Math.Round(typedPrice, 2);
        categoryId = chosenCategory;
        return true;
    }

    private void btnItemAdd_Click(object sender, EventArgs e)
    {
        string name;
        decimal price;
        int categoryId;
        if (!ReadItemInput(out name, out price, out categoryId)) return;
        bool available = chkAvailable.Checked;

        string sql = @"INSERT INTO MenuItems (ItemName, Price, CategoryID, Available)
                       OUTPUT INSERTED.ItemID
                       VALUES (@Name, @Price, @CategoryID, @Available)";

        int newId = RunInsert(sql, cmd =>
        {
            cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 100).Value = name;
            Db.AddDecimal(cmd, "@Price", price);
            cmd.Parameters.Add("@CategoryID", SqlDbType.Int).Value = categoryId;
            cmd.Parameters.Add("@Available", SqlDbType.Bit).Value = available;
        });
        if (newId == 0) return;

        LoadItems(newId);
    }

    private void btnItemUpdate_Click(object sender, EventArgs e)
    {
        DataRowView current = SelectedRow(dgvItems);
        if (current == null)
        {
            Warn("Select an item in the list first.");
            return;
        }

        string name;
        decimal price;
        int categoryId;
        if (!ReadItemInput(out name, out price, out categoryId)) return;
        bool available = chkAvailable.Checked;
        int itemId = (int)current["ItemID"];

        string sql = @"UPDATE MenuItems
                       SET ItemName = @Name, Price = @Price, CategoryID = @CategoryID, Available = @Available
                       WHERE ItemID = @ID";

        int rows = RunNonQuery(sql, cmd =>
        {
            cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 100).Value = name;
            Db.AddDecimal(cmd, "@Price", price);
            cmd.Parameters.Add("@CategoryID", SqlDbType.Int).Value = categoryId;
            cmd.Parameters.Add("@Available", SqlDbType.Bit).Value = available;
            cmd.Parameters.Add("@ID", SqlDbType.Int).Value = itemId;
        });
        if (rows < 0) return;
        if (rows == 0) Warn("This item no longer exists in the database.");

        LoadItems(itemId);
    }

    private void btnItemDelete_Click(object sender, EventArgs e)
    {
        DataRowView current = SelectedRow(dgvItems);
        if (current == null)
        {
            Warn("Select an item in the list first.");
            return;
        }
        if (!Confirm("Delete \"" + (string)current["ItemName"] + "\" from the menu?")) return;

        int itemId = (int)current["ItemID"];
        int rows = RunNonQuery("DELETE FROM MenuItems WHERE ItemID = @ID",
            cmd => cmd.Parameters.Add("@ID", SqlDbType.Int).Value = itemId,
            "This item was sold in earlier orders, so it cannot be deleted.\r\nUntick \"Available\" to hide it from the order screen instead.");
        if (rows < 0) return;

        LoadItems(0);
    }

    private void btnItemClear_Click(object sender, EventArgs e)
    {
        dgvItems.ClearSelection();
        ShowItem(null);
        txtItemName.Focus();
    }

    private void LoadCategories(int selectId)
    {
        DataTable table = new DataTable();
        try
        {
            using SqlDataAdapter adapter = new SqlDataAdapter(
                "SELECT CategoryID, CategoryName FROM Categories ORDER BY CategoryName", Db.ConnectionString);
            adapter.Fill(table);
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
            return;
        }

        refreshing = true;
        bsCategories.DataSource = table;
        SelectById(dgvCategories, bsCategories, "CategoryID", selectId);
        refreshing = false;

        DataRowView current = SelectedRow(dgvCategories);
        txtCategoryName.Text = current == null ? "" : (string)current["CategoryName"];
    }

    private void dgvCategories_SelectionChanged(object sender, EventArgs e)
    {
        if (refreshing) return;
        DataRowView current = SelectedRow(dgvCategories);
        txtCategoryName.Text = current == null ? "" : (string)current["CategoryName"];
    }

    private bool ReadCategoryName(out string name)
    {
        name = txtCategoryName.Text.Trim();
        if (name.Length == 0)
        {
            Warn("Enter the category name.");
            txtCategoryName.Focus();
            return false;
        }
        if (name.Length > 50)
        {
            Warn("The category name can have at most 50 characters.");
            txtCategoryName.Focus();
            return false;
        }
        return true;
    }

    private void CategoriesChanged(int selectId)
    {
        DataRowView item = SelectedRow(dgvItems);
        LoadCategoryLists();
        LoadItems(item == null ? 0 : (int)item["ItemID"]);
        LoadCategories(selectId);
    }

    private void btnCategoryAdd_Click(object sender, EventArgs e)
    {
        string name;
        if (!ReadCategoryName(out name)) return;

        int newId = RunInsert("INSERT INTO Categories (CategoryName) OUTPUT INSERTED.CategoryID VALUES (@Name)",
            cmd => cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 50).Value = name);
        if (newId == 0) return;

        CategoriesChanged(newId);
    }

    private void btnCategoryRename_Click(object sender, EventArgs e)
    {
        DataRowView current = SelectedRow(dgvCategories);
        if (current == null)
        {
            Warn("Select a category in the list first.");
            return;
        }

        string name;
        if (!ReadCategoryName(out name)) return;
        int categoryId = (int)current["CategoryID"];

        int rows = RunNonQuery("UPDATE Categories SET CategoryName = @Name WHERE CategoryID = @ID", cmd =>
        {
            cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 50).Value = name;
            cmd.Parameters.Add("@ID", SqlDbType.Int).Value = categoryId;
        });
        if (rows < 0) return;
        if (rows == 0) Warn("This category no longer exists in the database.");

        CategoriesChanged(categoryId);
    }

    private void btnCategoryDelete_Click(object sender, EventArgs e)
    {
        DataRowView current = SelectedRow(dgvCategories);
        if (current == null)
        {
            Warn("Select a category in the list first.");
            return;
        }

        string name = (string)current["CategoryName"];
        if (!Confirm("Delete the category \"" + name + "\"?")) return;

        int categoryId = (int)current["CategoryID"];
        int rows = RunNonQuery("DELETE FROM Categories WHERE CategoryID = @ID",
            cmd => cmd.Parameters.Add("@ID", SqlDbType.Int).Value = categoryId,
            "\"" + name + "\" still has menu items. Move or delete those items first.");
        if (rows < 0) return;

        CategoriesChanged(0);
    }

    private void LoadAddOns(int selectId)
    {
        DataTable table = new DataTable();
        try
        {
            using SqlDataAdapter adapter = new SqlDataAdapter(
                "SELECT AddOnID, AddOnName, Price FROM AddOns ORDER BY AddOnName", Db.ConnectionString);
            adapter.Fill(table);
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
            return;
        }

        refreshing = true;
        bsAddOns.DataSource = table;
        SelectById(dgvAddOns, bsAddOns, "AddOnID", selectId);
        refreshing = false;

        ShowAddOn(SelectedRow(dgvAddOns));
    }

    private void ShowAddOn(DataRowView addOn)
    {
        if (addOn == null)
        {
            txtAddOnName.Clear();
            txtAddOnPrice.Clear();
            return;
        }
        txtAddOnName.Text = (string)addOn["AddOnName"];
        txtAddOnPrice.Text = ((decimal)addOn["Price"]).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    }

    private void dgvAddOns_SelectionChanged(object sender, EventArgs e)
    {
        if (refreshing) return;
        ShowAddOn(SelectedRow(dgvAddOns));
    }

    private bool ReadAddOnInput(out string name, out decimal price)
    {
        name = "";
        price = 0m;

        string typedName = txtAddOnName.Text.Trim();
        if (typedName.Length == 0)
        {
            Warn("Enter the add-on name.");
            txtAddOnName.Focus();
            return false;
        }
        if (typedName.Length > 50)
        {
            Warn("The add-on name can have at most 50 characters.");
            txtAddOnName.Focus();
            return false;
        }

        decimal typedPrice;
        if (!Fmt.TryMoney(txtAddOnPrice.Text, out typedPrice) || typedPrice <= 0m || typedPrice > 99999999m)
        {
            Warn("Enter a price greater than zero, for example 12.00.");
            txtAddOnPrice.Focus();
            return false;
        }

        name = typedName;
        price = Math.Round(typedPrice, 2);
        return true;
    }

    private void btnAddOnAdd_Click(object sender, EventArgs e)
    {
        string name;
        decimal price;
        if (!ReadAddOnInput(out name, out price)) return;

        int newId = RunInsert("INSERT INTO AddOns (AddOnName, Price) OUTPUT INSERTED.AddOnID VALUES (@Name, @Price)", cmd =>
        {
            cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 50).Value = name;
            Db.AddDecimal(cmd, "@Price", price);
        });
        if (newId == 0) return;

        LoadAddOns(newId);
    }

    private void btnAddOnUpdate_Click(object sender, EventArgs e)
    {
        DataRowView current = SelectedRow(dgvAddOns);
        if (current == null)
        {
            Warn("Select an add-on in the list first.");
            return;
        }

        string name;
        decimal price;
        if (!ReadAddOnInput(out name, out price)) return;
        int addOnId = (int)current["AddOnID"];

        int rows = RunNonQuery("UPDATE AddOns SET AddOnName = @Name, Price = @Price WHERE AddOnID = @ID", cmd =>
        {
            cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 50).Value = name;
            Db.AddDecimal(cmd, "@Price", price);
            cmd.Parameters.Add("@ID", SqlDbType.Int).Value = addOnId;
        });
        if (rows < 0) return;
        if (rows == 0) Warn("This add-on no longer exists in the database.");

        LoadAddOns(addOnId);
    }

    private void btnAddOnDelete_Click(object sender, EventArgs e)
    {
        DataRowView current = SelectedRow(dgvAddOns);
        if (current == null)
        {
            Warn("Select an add-on in the list first.");
            return;
        }
        if (!Confirm("Delete the add-on \"" + (string)current["AddOnName"] + "\"?")) return;

        int addOnId = (int)current["AddOnID"];
        int rows = RunNonQuery("DELETE FROM AddOns WHERE AddOnID = @ID",
            cmd => cmd.Parameters.Add("@ID", SqlDbType.Int).Value = addOnId);
        if (rows < 0) return;

        LoadAddOns(0);
    }
}
