using System.Drawing.Drawing2D;

namespace FastFoodPOS;

public partial class AboutForm : Form
{
    public AboutForm()
    {
        InitializeComponent();
        Theme.Apply(this);
    }

    private void pnlLogo_Paint(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float cx = pnlLogo.Width / 2f;
        float cy = pnlLogo.Height / 2f;

        using (Pen ring = new Pen(Theme.AccentColor, 3f))
            g.DrawEllipse(ring, cx - 62f, cy - 62f, 124f, 124f);

        Gfx.DrawBurger(g, new RectangleF(cx - 38f, cy - 31f, 76f, 62f));
    }
}
