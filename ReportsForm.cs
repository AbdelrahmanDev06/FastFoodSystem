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

        BuildOperationBar();
        Theme.Apply(this);
    }

    private async void ReportsForm_Load(object sender, EventArgs e)
    {
        dtpFrom.Value = DateTime.Today.AddDays(-13);
        dtpTo.Value = DateTime.Today;
        await GenerateAsync();
    }

    private void ReportsForm_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F5) btnGenerate.PerformClick();
        else if (e.KeyCode == Keys.Escape) Close();
    }

    private async void btnGenerate_Click(object sender, EventArgs e)
    {
        await GenerateAsync();
    }

    private static void AddRangeParameters(SqlCommand cmd, DateTime from, DateTime end)
    {
        cmd.Parameters.Add("@From", SqlDbType.DateTime).Value = from;
        cmd.Parameters.Add("@To", SqlDbType.DateTime).Value = end;
        Db.AddDecimal(cmd, "@Tax", App.TaxRate, 5, 4);
    }

    private const int DemoDelayMs = 150;

    private CancellationTokenSource cts;
    private bool opActive;
    private ProgressBar prgOperation;
    private Label lblOperation;
    private Button btnCancelOperation;
    private Button btnExport;

    private sealed class ReportData
    {
        public int OrderCount, ItemsSold, Voided;
        public decimal Revenue, Average;
        public object Largest, TopCategory;
        public List<DayBar> Days = new List<DayBar>();
        public List<Slice> Slices = new List<Slice>();
        public DataTable Best = new DataTable();
    }

    private void BuildOperationBar()
    {
        Panel bar = new Panel();
        bar.Name = "pnlOperation";
        bar.Dock = DockStyle.Bottom;
        bar.Height = 44;
        bar.BackColor = Color.White;

        prgOperation = new ProgressBar { Location = new Point(12, 12), Size = new Size(300, 20), Minimum = 0, Maximum = 100 };
        lblOperation = new Label { Text = "Ready", Location = new Point(324, 12), Size = new Size(380, 22), TextAlign = ContentAlignment.MiddleLeft };

        btnCancelOperation = new Button { Text = "Cancel", Location = new Point(716, 6), Size = new Size(100, 32), Enabled = false };
        btnCancelOperation.Click += btnCancelOperation_Click;

        btnExport = new Button { Text = "Export orders (CSV)", Location = new Point(824, 6), Size = new Size(144, 32) };
        btnExport.Click += btnExport_Click;

        bar.Controls.Add(prgOperation);
        bar.Controls.Add(lblOperation);
        bar.Controls.Add(btnCancelOperation);
        bar.Controls.Add(btnExport);
        Controls.Add(bar);

        ClientSize = new Size(ClientSize.Width, ClientSize.Height + bar.Height);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        cts?.Cancel();
        base.OnFormClosing(e);
    }

    private void SetOperation(string text, int value)
    {
        lblOperation.Text = text;
        prgOperation.Value = Math.Clamp(value, 0, 100);
    }

    private void SetBusy(bool busy)
    {
        btnGenerate.Enabled = !busy;
        btnExport.Enabled = !busy;
        dtpFrom.Enabled = dtpTo.Enabled = !busy;
        btnCancelOperation.Enabled = busy;
    }

    private void btnCancelOperation_Click(object sender, EventArgs e)
    {
        if (cts == null) return;
        cts.Cancel();
        lblOperation.Text = "Cancelling...";
        btnCancelOperation.Enabled = false;
    }

    private bool ReadRange(out DateTime from, out DateTime to)
    {
        from = dtpFrom.Value.Date;
        to = dtpTo.Value.Date;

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
        return true;
    }

    private async Task RunOperationAsync(Func<IProgress<int>, CancellationToken, Task<string>> work)
    {
        if (cts != null) return;

        cts = new CancellationTokenSource();
        CancellationToken token = cts.Token;
        opActive = true;
        SetBusy(true);
        SetOperation("In progress... 0%", 0);

        IProgress<int> progress = new Progress<int>(value =>
        {
            if (opActive && !IsDisposed) SetOperation("In progress... " + value + "%", value);
        });

        try
        {
            string done = await work(progress, token);
            opActive = false;
            if (!IsDisposed) SetOperation(done, 100);
        }
        catch (OperationCanceledException)
        {
            opActive = false;
            if (!IsDisposed) SetOperation("Cancelled", 0);
        }
        catch (SqlException) when (token.IsCancellationRequested)
        {
            opActive = false;
            if (!IsDisposed) SetOperation("Cancelled", 0);
        }
        catch (SqlException ex)
        {
            opActive = false;
            if (!IsDisposed)
            {
                SetOperation("Failed", 0);
                Db.ShowError(ex);
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            opActive = false;
            if (!IsDisposed)
            {
                SetOperation("Failed", 0);
                MessageBox.Show("The file could not be written:\r\n" + ex.Message, App.Title,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally
        {
            opActive = false;
            cts.Dispose();
            cts = null;
            if (!IsDisposed) SetBusy(false);
        }
    }

    private async Task GenerateAsync()
    {
        if (cts != null) return;
        if (!ReadRange(out DateTime from, out DateTime to)) return;

        await RunOperationAsync(async (progress, token) =>
        {
            ReportData data = await LoadReportAsync(from, to, progress, token);
            if (IsDisposed) return "Closed";
            ShowReport(data);
            return "Completed";
        });
    }

    private static async Task<object> ScalarAsync(SqlConnection con, string sql, DateTime from, DateTime end, CancellationToken ct)
    {
        using SqlCommand cmd = new SqlCommand(sql, con);
        AddRangeParameters(cmd, from, end);
        return await cmd.ExecuteScalarAsync(ct);
    }

    private async Task<ReportData> LoadReportAsync(DateTime from, DateTime to, IProgress<int> progress, CancellationToken ct)
    {
        DateTime end = to.AddDays(1);
        string totalExpr = "t.Sub + ROUND(t.Sub * @Tax, 2)";
        ReportData d = new ReportData();

        const int steps = 10;
        int step = 0;
        async Task Advance()
        {
            step++;
            progress.Report(step * 100 / steps);
            if (DemoDelayMs > 0) await Task.Delay(DemoDelayMs, ct);
            ct.ThrowIfCancellationRequested();
        }

        using SqlConnection con = new SqlConnection(Db.ConnectionString);
        await con.OpenAsync(ct);

        d.OrderCount = Convert.ToInt32(await ScalarAsync(con, "SELECT COUNT(*) FROM (" + PaidOrders + ") t", from, end, ct));
        await Advance();

        d.Revenue = Convert.ToDecimal(await ScalarAsync(con, "SELECT ISNULL(SUM(" + totalExpr + "), 0) FROM (" + PaidOrders + ") t", from, end, ct));
        await Advance();

        d.Average = Convert.ToDecimal(await ScalarAsync(con, "SELECT ISNULL(AVG(" + totalExpr + "), 0) FROM (" + PaidOrders + ") t", from, end, ct));
        await Advance();

        d.Largest = await ScalarAsync(con, "SELECT MAX(" + totalExpr + ") FROM (" + PaidOrders + ") t", from, end, ct);
        await Advance();

        d.ItemsSold = Convert.ToInt32(await ScalarAsync(con,
            @"SELECT ISNULL(SUM(l.Qty), 0)
              FROM OrderLines l INNER JOIN Orders o ON o.OrderID = l.OrderID
              WHERE o.Status = N'Paid' AND o.OrderDate >= @From AND o.OrderDate < @To", from, end, ct));
        await Advance();

        d.Voided = Convert.ToInt32(await ScalarAsync(con,
            "SELECT COUNT(*) FROM Orders WHERE Status = N'Voided' AND OrderDate >= @From AND OrderDate < @To", from, end, ct));
        await Advance();

        d.TopCategory = await ScalarAsync(con,
            @"SELECT TOP 1 c.CategoryName
              FROM OrderLines l
              INNER JOIN Orders o ON o.OrderID = l.OrderID
              INNER JOIN MenuItems m ON m.ItemID = l.ItemID
              INNER JOIN Categories c ON c.CategoryID = m.CategoryID
              WHERE o.Status = N'Paid' AND o.OrderDate >= @From AND o.OrderDate < @To
              GROUP BY c.CategoryID, c.CategoryName
              ORDER BY SUM(l.Qty) DESC", from, end, ct);
        await Advance();

        Dictionary<DateTime, decimal> perDay = new Dictionary<DateTime, decimal>();
        using (SqlCommand cmd = new SqlCommand(
            "SELECT CAST(t.OrderDate AS DATE) AS Day, SUM(" + totalExpr + ") AS Total FROM (" + PaidOrders + ") t GROUP BY CAST(t.OrderDate AS DATE)", con))
        {
            AddRangeParameters(cmd, from, end);
            using SqlDataReader reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                perDay[reader.GetDateTime(0).Date] = reader.GetDecimal(1);
        }
        for (DateTime day = from; day <= to; day = day.AddDays(1))
        {
            decimal value;
            perDay.TryGetValue(day, out value);
            d.Days.Add(new DayBar { Day = day, Total = value });
        }
        await Advance();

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
            using SqlDataReader reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                d.Slices.Add(new Slice { Name = reader.GetString(0), Value = reader.GetDecimal(1) });
        }
        await Advance();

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
            using SqlDataReader reader = await cmd.ExecuteReaderAsync(ct);
            d.Best.Load(reader);
        }
        await Advance();

        return d;
    }

    private void ShowReport(ReportData d)
    {
        lblOrders.Text = Fmt.Int(d.OrderCount);
        lblRevenue.Text = Fmt.Money(d.Revenue);
        lblAverage.Text = Fmt.Money(d.Average);
        lblItemsSold.Text = Fmt.Int(d.ItemsSold);

        string largestText = d.Largest == null || d.Largest is DBNull ? "-" : Fmt.Money(Convert.ToDecimal(d.Largest));
        string topText = d.TopCategory == null || d.TopCategory is DBNull ? "-" : (string)d.TopCategory;
        lblExtra.Text = "Top category: " + topText + "   |   Largest order: " + largestText + "   |   Voided orders: " + d.Voided;

        days = d.Days;
        slices = d.Slices;
        dgvBest.DataSource = d.Best;

        pnlBar.Invalidate();
        pnlPie.Invalidate();
    }

    private async void btnExport_Click(object sender, EventArgs e)
    {
        if (cts != null) return;
        if (!ReadRange(out DateTime from, out DateTime to)) return;

        using SaveFileDialog dialog = new SaveFileDialog();
        dialog.Filter = "CSV file (*.csv)|*.csv";
        dialog.FileName = "orders_" + from.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "_" + to.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".csv";
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        string path = dialog.FileName;
        await RunOperationAsync((progress, token) => ExportOrdersAsync(path, from, to, progress, token));
    }

    private async Task<string> ExportOrdersAsync(string path, DateTime from, DateTime to, IProgress<int> progress, CancellationToken ct)
    {
        DateTime end = to.AddDays(1);
        DataTable rows = new DataTable();

        using (SqlConnection con = new SqlConnection(Db.ConnectionString))
        {
            await con.OpenAsync(ct);
            using SqlCommand cmd = new SqlCommand(
                @"SELECT o.OrderID, o.OrderDate, o.Payment, o.Status, SUM((l.UnitPrice + l.ExtrasPrice) * l.Qty) AS Sub
                  FROM Orders o INNER JOIN OrderLines l ON l.OrderID = o.OrderID
                  WHERE o.OrderDate >= @From AND o.OrderDate < @To
                  GROUP BY o.OrderID, o.OrderDate, o.Payment, o.Status
                  ORDER BY o.OrderID", con);
            cmd.Parameters.Add("@From", SqlDbType.DateTime).Value = from;
            cmd.Parameters.Add("@To", SqlDbType.DateTime).Value = end;
            using SqlDataReader reader = await cmd.ExecuteReaderAsync(ct);
            rows.Load(reader);
        }

        int written = await Task.Run(() => WriteCsv(path, rows, progress, ct), ct);
        return "Completed - " + written + " orders exported";
    }

    private static int WriteCsv(string path, DataTable rows, IProgress<int> progress, CancellationToken ct)
    {
        string temp = path + ".tmp";
        bool finished = false;

        try
        {
            using (StreamWriter writer = new StreamWriter(temp, false, new System.Text.UTF8Encoding(true)))
            {
                writer.WriteLine("OrderID,Date,Payment,Status,Subtotal,Tax,Total");

                for (int i = 0; i < rows.Rows.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();

                    DataRow row = rows.Rows[i];
                    decimal sub = Convert.ToDecimal(row["Sub"]);
                    decimal tax = Math.Round(sub * App.TaxRate, 2);

                    writer.WriteLine(string.Join(",",
                        row["OrderID"],
                        Fmt.Stamp(Convert.ToDateTime(row["OrderDate"])),
                        row["Payment"],
                        row["Status"],
                        sub.ToString("0.00", CultureInfo.InvariantCulture),
                        tax.ToString("0.00", CultureInfo.InvariantCulture),
                        (sub + tax).ToString("0.00", CultureInfo.InvariantCulture)));

                    if (DemoDelayMs > 0) Thread.Sleep(DemoDelayMs / 10);
                    progress.Report((i + 1) * 100 / rows.Rows.Count);
                }
            }

            ct.ThrowIfCancellationRequested();
            File.Move(temp, path, true);
            finished = true;
            progress.Report(100);
            return rows.Rows.Count;
        }
        finally
        {
            if (!finished && File.Exists(temp)) File.Delete(temp);
        }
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
