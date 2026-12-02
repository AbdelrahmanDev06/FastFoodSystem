using System.Data;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace FastFoodPOS;

public static class Db
{
    public const string ConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=SmashHouseDB;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=30;";

    private const string ServerConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=master;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=30;";

    public static bool Initialize()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Database", "SmashHouse.sql");

        try
        {
            string script = File.ReadAllText(path);
            string[] batches = Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

            using SqlConnection con = new SqlConnection(ServerConnectionString);
            con.Open();

            foreach (string batch in batches)
            {
                if (batch.Trim().Length == 0) continue;
                using SqlCommand cmd = new SqlCommand(batch, con);
                cmd.ExecuteNonQuery();
            }
            return true;
        }
        catch (SqlException ex)
        {
            MessageBox.Show("The database could not be created or opened.\r\n"
                          + "Make sure SQL Server LocalDB is installed (it comes with Visual Studio).\r\n\r\n"
                          + ex.Message, App.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
        catch (IOException ex)
        {
            MessageBox.Show("The database script could not be read:\r\n" + path + "\r\n\r\n" + ex.Message,
                App.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    public static void ShowError(SqlException ex, string constraintMessage = null)
    {
        string text;

        switch (ex.Number)
        {
            case 2627:
            case 2601:
                text = "A record with the same unique value (ID or name) already exists.";
                break;
            case 547:
                text = constraintMessage ?? "The operation breaks a database rule (a linked record or an allowed range).";
                break;
            case 515:
                text = "A required value is missing, so the database rejected the record.";
                break;
            case 8152:
                text = "One of the values is too long for its column.";
                break;
            case 245:
            case 8114:
            case 241:
                text = "One of the values has an invalid format for its column.";
                break;
            case 207:
            case 208:
                text = "A table or column the program needs was not found in the database.\r\n" + ex.Message;
                break;
            case 4060:
            case 18456:
                text = "The program could not open the database.\r\n" + ex.Message;
                break;
            case 1205:
                text = "The database was busy (deadlock). Please try again.";
                break;
            case -2:
                text = "The database did not answer in time. Please try again.";
                break;
            case -1:
            case 2:
            case 53:
            case 233:
            case 10060:
                text = "Cannot connect to SQL Server LocalDB. Check that it is installed and running.";
                break;
            default:
                text = ex.Message;
                break;
        }

        MessageBox.Show("Database error:\r\n" + text, "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    public static SqlParameter AddDecimal(SqlCommand cmd, string name, decimal value, byte precision = 10, byte scale = 2)
    {
        SqlParameter p = cmd.Parameters.Add(name, SqlDbType.Decimal);
        p.Precision = precision;
        p.Scale = scale;
        p.Value = value;
        return p;
    }

    public static void WriteAudit(SqlConnection con, SqlTransaction transaction, string text)
    {
        string sql = "INSERT INTO AuditLog (ActionText, UserName) VALUES (@Text, @User)";

        using SqlCommand cmd = new SqlCommand(sql, con, transaction);
        cmd.Parameters.Add("@Text", SqlDbType.NVarChar, 200).Value = text;
        cmd.Parameters.Add("@User", SqlDbType.NVarChar, 50).Value =
            Session.UserName == "" ? (object)DBNull.Value : Session.UserName;
        cmd.ExecuteNonQuery();
    }

    public static DataTable CategoryTable(bool withAll)
    {
        DataTable table = new DataTable();

        try
        {
            using SqlDataAdapter adapter = new SqlDataAdapter(
                "SELECT CategoryID, CategoryName FROM Categories ORDER BY CategoryID", ConnectionString);
            adapter.Fill(table);
        }
        catch (SqlException ex)
        {
            ShowError(ex);
            return table;
        }

        if (withAll)
        {
            DataRow all = table.NewRow();
            all["CategoryID"] = 0;
            all["CategoryName"] = "All";
            table.Rows.InsertAt(all, 0);
        }
        return table;
    }

    public static Order LoadOrder(int orderId)
    {
        try
        {
            using SqlConnection con = new SqlConnection(ConnectionString);
            con.Open();

            Order order = null;
            using (SqlCommand head = new SqlCommand(
                "SELECT OrderID, OrderDate, Payment, Status FROM Orders WHERE OrderID = @ID", con))
            {
                head.Parameters.Add("@ID", SqlDbType.Int).Value = orderId;
                using SqlDataReader reader = head.ExecuteReader();
                if (reader.Read())
                {
                    order = new Order
                    {
                        Id = reader.GetInt32(0),
                        Date = reader.GetDateTime(1),
                        Payment = reader.GetString(2),
                        Status = reader.GetString(3)
                    };
                }
            }
            if (order == null) return null;

            string linesSql = @"SELECT l.ItemID, m.ItemName, l.Qty, l.UnitPrice, l.ExtrasText, l.ExtrasPrice
                                FROM OrderLines l
                                INNER JOIN MenuItems m ON m.ItemID = l.ItemID
                                WHERE l.OrderID = @ID
                                ORDER BY l.LineID";
            using (SqlCommand cmd = new SqlCommand(linesSql, con))
            {
                cmd.Parameters.Add("@ID", SqlDbType.Int).Value = orderId;
                using SqlDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    OrderLine line = new OrderLine
                    {
                        ItemId = reader.GetInt32(0),
                        Item = reader.GetString(1),
                        Qty = reader.GetInt32(2),
                        BasePrice = reader.GetDecimal(3),
                        ExtraPrice = reader.GetDecimal(5)
                    };

                    if (!reader.IsDBNull(4))
                        line.Extras.Add(reader.GetString(4));

                    order.Lines.Add(line);
                }
            }
            return order;
        }
        catch (SqlException ex)
        {
            ShowError(ex);
            return null;
        }
    }

    public static string TicketText(List<OrderLine> lines)
    {
        List<string> rows = new List<string>();
        foreach (OrderLine line in lines)
        {
            rows.Add(line.Qty + " x " + line.Item);
            foreach (string extra in line.Extras)
                rows.Add("   + " + extra);
        }
        return string.Join("\r\n", rows);
    }
}
