using System.Data;
using System.Drawing.Drawing2D;
using System.Globalization;
using Microsoft.Data.SqlClient;

namespace FastFoodPOS;

public partial class ReportsForm : Form
{
    private class DayBar { public DateTime Day; public decimal Total; }
    private class Slice  { public string Name = ""; public decimal Value; }

    private const string PaidOrders =
        @"SELECT o.OrderID, o.OrderDate, SUM((l.UnitPrice + l.ExtrasPrice) * l.Qty) AS Sub
          FROM Orders o
          INNER JOIN OrderLines l ON l.OrderID = o.OrderID
          WHERE o.Status = N'Paid' AND o.OrderDate >= @From AND o.OrderDate < @To
          GROUP BY o.OrderID, o.OrderDate";

    private List<DayBar> days = new List<DayBar>();
    private List<Slice> slices = new List<Slice>();

    public ReportsForm()
    {
        InitializeComponent();

        dgvBest.AutoGenerateColumns = false;
        colBestItem.DataPropertyName = "ItemName";
        colBestQty.DataPropertyName = "Qty";
        colBestRevenue.DataPropertyName = "Revenue";
        colBestRevenue.DefaultCellStyle.Format = "N2";

        Theme.Apply(this);
    }

    private void ReportsForm_Load(object sender, EventArgs e)
    {
        dtpFrom.Value = DateTime.Today.AddDays(-13);
        dtpTo.Value = DateTime.Today;
        Generate();
    }

    private void ReportsForm_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F5) btnGenerate.PerformClick();
        else if (e.KeyCode == Keys.Escape) Close();
    }

    private void btnGenerate_Click(object sender, EventArgs e)
    {
        Generate();
    }

    private static void AddRangeParameters(SqlCommand cmd, DateTime from, DateTime end)
    {
        cmd.Parameters.Add("@From", SqlDbType.DateTime).Value = from;
        cmd.Parameters.Add("@To", SqlDbType.DateTime).Value = end;
        Db.AddDecimal(cmd, "@Tax", App.TaxRate, 5, 4);
    }

    private static object Scalar(SqlConnection con, string sql, DateTime from, DateTime end)
    {
        using SqlCommand cmd = new SqlCommand(sql, con);
        AddRangeParameters(cmd, from, end);
        return cmd.ExecuteScalar();
    }

    private bool Generate()
    {
        DateTime from = dtpFrom.Value.Date;
        DateTime to = dtpTo.Value.Date;
        if (from > to)
        {
            MessageBox.Show("The start date must not be after the end date.", App.Title,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            dtpFrom.Focus();
            return false;
        }
        if ((to - from).Days > 30)
        {
            MessageBox.Show("Choose a period of up to 31 days so the chart stays readable.", App.Title,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            dtpFrom.Focus();
            return false;
        }

        DateTime end = to.AddDays(1);
        string totalExpr = "t.Sub + ROUND(t.Sub * @Tax, 2)";

        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            con.Open();

            int orderCount = Convert.ToInt32(Scalar(con, "SELECT COUNT(*) FROM (" + PaidOrders + ") t", from, end));
            decimal revenue = Convert.ToDecimal(Scalar(con, "SELECT ISNULL(SUM(" + totalExpr + "), 0) FROM (" + PaidOrders + ") t", from, end));
            decimal average = Convert.ToDecimal(Scalar(con, "SELECT ISNULL(AVG(" + totalExpr + "), 0) FROM (" + PaidOrders + ") t", from, end));
            object largest = Scalar(con, "SELECT MAX(" + totalExpr + ") FROM (" + PaidOrders + ") t", from, end);

            int itemsSold = Convert.ToInt32(Scalar(con,
                @"SELECT ISNULL(SUM(l.Qty), 0)
                  FROM OrderLines l INNER JOIN Orders o ON o.OrderID = l.OrderID
                  WHERE o.Status = N'Paid' AND o.OrderDate >= @From AND o.OrderDate < @To", from, end));

            int voided = Convert.ToInt32(Scalar(con,
                "SELECT COUNT(*) FROM Orders WHERE Status = N'Voided' AND OrderDate >= @From AND OrderDate < @To", from, end));

            object topCategory = Scalar(con,
                @"SELECT TOP 1 c.CategoryName
                  FROM OrderLines l
                  INNER JOIN Orders o ON o.OrderID = l.OrderID
                  INNER JOIN MenuItems m ON m.ItemID = l.ItemID
                  INNER JOIN Categories c ON c.CategoryID = m.CategoryID
                  WHERE o.Status = N'Paid' AND o.OrderDate >= @From AND o.OrderDate < @To
                  GROUP BY c.CategoryID, c.CategoryName
                  ORDER BY SUM(l.Qty) DESC", from, end);

            lblOrders.Text = Fmt.Int(orderCount);
            lblRevenue.Text = Fmt.Money(revenue);
            lblAverage.Text = Fmt.Money(average);
            lblItemsSold.Text = Fmt.Int(itemsSold);

            string largestText = largest == null || largest is DBNull ? "-" : Fmt.Money(Convert.ToDecimal(largest));
            string topText = topCategory == null || topCategory is DBNull ? "-" : (string)topCategory;
            lblExtra.Text = "Top category: " + topText + "   |   Largest order: " + largestText + "   |   Voided orders: " + voided;

            Dictionary<DateTime, decimal> perDay = new Dictionary<DateTime, decimal>();
            using (SqlCommand cmd = new SqlCommand(
                "SELECT CAST(t.OrderDate AS DATE) AS Day, SUM(" + totalExpr + ") AS Total FROM (" + PaidOrders + ") t GROUP BY CAST(t.OrderDate AS DATE)", con))
            {
                AddRangeParameters(cmd, from, end);
                using SqlDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                    perDay[reader.GetDateTime(0).Date] = reader.GetDecimal(1);
            }

            days = new List<DayBar>();
            for (DateTime d = from; d <= to; d = d.AddDays(1))
            {
                decimal value;
                perDay.TryGetValue(d, out value);
                days.Add(new DayBar { Day = d, Total = value });
            }

            slices = new List<Slice>();
            using (SqlCommand cmd = new SqlCommand(
                @"SELECT c.CategoryName, SUM((l.UnitPrice + l.ExtrasPrice) * l.Qty) * (1 + @Tax) AS Value
                  FROM OrderLines l
                  INNER JOIN Orders o ON o.OrderID = l.OrderID
                  INNER JOIN MenuItems m ON m.ItemID = l.ItemID
                  INNER JOIN Categories c ON c.CategoryID = m.CategoryID
                  WHERE o.Status = N'Paid' AND o.OrderDate >= @From AND o.OrderDate < @To
                  GROUP BY c.CategoryID, c.CategoryName
                  ORDER BY c.CategoryID", con))
            {
                AddRangeParameters(cmd, from, end);
                using SqlDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                    slices.Add(new Slice { Name = reader.GetString(0), Value = reader.GetDecimal(1) });
            }

            DataTable best = new DataTable();
            using (SqlCommand cmd = new SqlCommand(
                @"SELECT TOP 5 m.ItemName, SUM(l.Qty) AS Qty, SUM((l.UnitPrice + l.ExtrasPrice) * l.Qty) AS Revenue
                  FROM OrderLines l
                  INNER JOIN Orders o ON o.OrderID = l.OrderID
                  INNER JOIN MenuItems m ON m.ItemID = l.ItemID
                  WHERE o.Status = N'Paid' AND o.OrderDate >= @From AND o.OrderDate < @To
                  GROUP BY m.ItemID, m.ItemName
                  ORDER BY SUM(l.Qty) DESC, m.ItemName", con))
            {
                AddRangeParameters(cmd, from, end);
                using SqlDataAdapter adapter = new SqlDataAdapter(cmd);
                adapter.Fill(best);
            }
            dgvBest.DataSource = best;
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
            return false;
        }

        pnlBar.Invalidate();
        pnlPie.Invalidate();
        return true;
    }

    private static decimal NiceMax(decimal max)
    {
        if (max <= 0m) return 4m;

        double scale = Math.Pow(10, Math.Floor(Math.Log10((double)max)));
        double fraction = (double)max / scale;
        double[] steps = { 1, 2, 4, 6, 8, 10 };
        foreach (double step in steps)
            if (fraction <= step + 1e-9) return (decimal)(step * scale);
        return (decimal)(10 * scale);
    }

    private void DrawEmpty(Graphics g, Size area)
    {
        using (StringFormat centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString("No sales in this period", Font, Brushes.Gray, new RectangleF(0, 0, area.Width, area.Height), centered);
    }

    private void pnlBar_Paint(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (Font titleFont = new Font(Font, FontStyle.Bold))
            g.DrawString("Daily sales", titleFont, Brushes.Black, 10, 8);

        decimal peak = 0m;
        foreach (DayBar day in days)
            if (day.Total > peak) peak = day.Total;

        if (peak <= 0m)
        {
            DrawEmpty(g, pnlBar.ClientSize);
            return;
        }

        const int left = 48, right = 14, top = 40, bottomPad = 30;
        Rectangle plot = new Rectangle(left, top, pnlBar.ClientSize.Width - left - right, pnlBar.ClientSize.Height - top - bottomPad);
        if (plot.Width < 20 || plot.Height < 20) return;

        decimal scaleMax = NiceMax(peak);
        const int gridLines = 4;

        using (Pen gridPen = new Pen(Theme.Line))
        using (Font small = new Font("Segoe UI", 7f))
        using (StringFormat farRight = new StringFormat { Alignment = StringAlignment.Far })
        using (StringFormat centered = new StringFormat { Alignment = StringAlignment.Center })
        {
            for (int i = 0; i <= gridLines; i++)
            {
                float gy = plot.Bottom - plot.Height * i / (float)gridLines;
                g.DrawLine(gridPen, plot.Left, gy, plot.Right, gy);
                decimal value = scaleMax * i / gridLines;
                g.DrawString(value.ToString("0.##", CultureInfo.InvariantCulture), small, Brushes.Gray,
                             new RectangleF(0, gy - 7, left - 5, 14), farRight);
            }

            int n = days.Count;
            float slot = plot.Width / (float)n;
            float barWidth = Math.Max(3f, slot * 0.68f);
            int labelStep = Math.Max(1, (int)Math.Ceiling(34f / slot));

            for (int i = 0; i < n; i++)
            {
                float h = (float)(days[i].Total / scaleMax) * plot.Height;
                float x = plot.Left + i * slot + (slot - barWidth) / 2f;
                RectangleF bar = new RectangleF(x, plot.Bottom - h, barWidth, h);

                if (h >= 1f)
                {
                    Color color = days[i].Total == peak ? Theme.AccentColor : Theme.BarColor;
                    using (SolidBrush brush = new SolidBrush(color))
                        g.FillRectangle(brush, bar);
                }

                if (i % labelStep == 0)
                    g.DrawString(Fmt.DayMonth(days[i].Day), small, Brushes.Black,
                                 new RectangleF(plot.Left + i * slot - 8, plot.Bottom + 5, slot + 16, 14), centered);

                if (days[i].Total == peak)
                    g.DrawString(Fmt.Whole(days[i].Total), small, Brushes.Black,
                                 new RectangleF(x - 20, bar.Top - 14, barWidth + 40, 14), centered);
            }
        }
    }

    private void pnlPie_Paint(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (Font titleFont = new Font(Font, FontStyle.Bold))
            g.DrawString("Revenue by category", titleFont, Brushes.Black, 10, 8);

        decimal total = 0m;
        foreach (Slice slice in slices) total += slice.Value;

        if (total <= 0m)
        {
            DrawEmpty(g, pnlPie.ClientSize);
            return;
        }

        int diameter = Math.Min(pnlPie.ClientSize.Height - 64, pnlPie.ClientSize.Width / 2 - 10);
        if (diameter < 40) return;
        RectangleF pieArea = new RectangleF(18, 46, diameter, diameter);

        float start = -90f;
        float cx = pieArea.X + pieArea.Width / 2f;
        float cy = pieArea.Y + pieArea.Height / 2f;

        using (Font percentFont = new Font("Segoe UI", 8f, FontStyle.Bold))
        using (Font nameFont = new Font(Font, FontStyle.Bold))
        using (Font small = new Font("Segoe UI", 8f))
        using (Pen edge = new Pen(Color.White, 2f))
        using (StringFormat centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            for (int i = 0; i < slices.Count; i++)
            {
                float sweep = (float)(slices[i].Value / total) * 360f;
                double middle = (start + sweep / 2f) * Math.PI / 180.0;

                using (SolidBrush brush = new SolidBrush(Theme.CategoryColor(slices[i].Name)))
                {
                    g.FillPie(brush, pieArea.X, pieArea.Y, pieArea.Width, pieArea.Height, start, sweep);
                    if (sweep < 359.9f)
                        g.DrawPie(edge, pieArea, start, sweep);
                }

                if (sweep >= 24f)
                {
                    float lx = cx + (float)Math.Cos(middle) * pieArea.Width * 0.32f;
                    float ly = cy + (float)Math.Sin(middle) * pieArea.Height * 0.32f;
                    string percent = (slices[i].Value / total * 100m).ToString("0", CultureInfo.InvariantCulture) + "%";
                    g.DrawString(percent, percentFont, Brushes.White, new RectangleF(lx - 24, ly - 8, 48, 16), centered);
                }
                start += sweep;

                float rowY = 56 + i * 46;
                float legendX = pieArea.Right + 24;
                using (SolidBrush swatch = new SolidBrush(Theme.CategoryColor(slices[i].Name)))
                    g.FillRectangle(swatch, legendX, rowY + 2, 14, 14);
                g.DrawString(slices[i].Name, nameFont, Brushes.Black, legendX + 22, rowY);
                g.DrawString(Fmt.Money(slices[i].Value) + "  (" + (slices[i].Value / total * 100m).ToString("0.#", CultureInfo.InvariantCulture) + "%)",
                             small, Brushes.DimGray, legendX + 22, rowY + 18);
            }
        }
    }
}
