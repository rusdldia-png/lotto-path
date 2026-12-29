using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class TicketList : ScrollableControl
{
    private const int HeightPerRow = 59;
    private readonly Font ballFont = new Font("Segoe UI", 13f, FontStyle.Bold);
    private static readonly Color[] Palette = {
        Color.FromArgb(255, 205, 95), Color.FromArgb(123, 194, 255), Color.FromArgb(255, 148, 142),
        Color.FromArgb(198, 210, 226), LottoForm.Accent
    };
    public int[][] Rows { get; private set; }
    public TicketList()
    {
        AutoScroll = true;
        Dock = DockStyle.Fill;
        DoubleBuffered = true;
        Margin = Padding.Empty;
        BackColor = LottoForm.Background;
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = "추첨 결과";
        TabStop = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }

    public void SetRows(int[][] rows)
    {
        Rows = rows;
        AutoScrollPosition = Point.Empty;
        AutoScrollMinSize = new Size(0, rows.Length * HeightPerRow - 4);
        AccessibleDescription = AsText();
        Invalidate();
    }

    public string AsText()
    {
        return string.Join(Environment.NewLine, Rows.Select(row => string.Join(" ", row.Select(v => v.ToString("00")))));
    }

    protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }
    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (key == Keys.Up || key == Keys.Down)
        {
            AutoScrollPosition = new Point(0, -AutoScrollPosition.Y + (key == Keys.Up ? -HeightPerRow : HeightPerRow));
            return true;
        }
        return base.ProcessCmdKey(ref msg, key);
    }

    private static void TextAt(Graphics g, string text, Font font, Color color, int x, int y, int width, int height)
    {
        TextRenderer.DrawText(g, text, font, new Rectangle(x, y, width, height), color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Rows == null) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int width = ClientSize.Width;
        int step = Math.Min(78, (width - 206) / 6);
        int left = (width - 6 * step - 102) / 2;
        using (var fill = new SolidBrush(LottoForm.Surface))
        using (var brush = new SolidBrush(Color.White))
        {
            for (int i = 0; i < Rows.Length; i++)
            {
                int y = i * HeightPerRow + AutoScrollPosition.Y;
                if (y + HeightPerRow <= 0 || y >= ClientSize.Height) continue;
                int[] row = Rows[i];
                g.FillRectangle(fill, 0, y, width, 55);
                TextAt(g, (i+1).ToString("00"), LottoForm.Bold, LottoForm.Muted, left - 51, y, 51, 55);
                for (int j = 0; j < 6; j++)
                {
                    int x = left + j * step + (step - 39) / 2;
                    brush.Color = Palette[(row[j] - 1) / 10];
                    g.FillEllipse(brush, x, y + 8, 39, 39);
                    TextAt(g, row[j].ToString(), ballFont, LottoForm.Background, x, y + 8, 39, 39);
                }
                TextAt(g, "합 " + row.Sum(), LottoForm.Body, LottoForm.Ink, left + 6*step, y, 76, 55);
                TextAt(g, "홀수 " + LottoModel.Odds(row), LottoForm.Body, LottoForm.Muted, left + 6*step + 76, y, 75, 55);
            }
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) ballFont.Dispose();
        base.Dispose(disposing);
    }
}
