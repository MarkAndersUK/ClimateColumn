using System.Drawing;
using System.Windows.Forms;

namespace ClimateColumn.Charts;

/// <summary>
/// A <see cref="TabControl"/> that paints its own tab headers and page border in the chart's
/// palette.
/// </summary>
/// <remarks>
/// A TabControl takes no notice of <c>BackColor</c>: Windows draws the tab strip, the headers and
/// the 3-D border round the page with the visual-styles renderer, which is light whatever the
/// chart is doing. In dark mode that left white tab headers, and a white frame round the chart,
/// on an otherwise dark window. The same failure as the toolbar, for the same reason - see
/// <see cref="ChartToolStripRenderer"/>.
///
/// Owner-drawing the headers alone (<c>DrawMode.OwnerDrawFixed</c>) is not enough: the strip
/// behind them and the page border are still painted by the system. So this takes over all of
/// the control's painting. Layout is untouched - the tab rectangles and the page's display
/// rectangle still come from the base control - so tab sizes, hit-testing and keyboard
/// navigation behave as before.
/// </remarks>
public sealed class ThemedTabControl : TabControl
{
    private ChartTheme _theme = ChartTheme.Light;

    public ThemedTabControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public ChartTheme Theme
    {
        get => _theme;
        set
        {
            _theme = value;
            // Each page shows round the edge of the chart it holds, so it takes the plane
            // colour too. Setting BackColor also turns off the page's visual-style background.
            foreach (TabPage page in TabPages)
            {
                page.BackColor = value.Plane;
                page.ForeColor = value.Ink;
            }
            Invalidate();
        }
    }

    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        if (e.Control is TabPage page)
        {
            page.BackColor = _theme.Plane;
            page.ForeColor = _theme.Ink;
        }
    }

    protected override void OnSelectedIndexChanged(EventArgs e)
    {
        base.OnSelectedIndexChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(_theme.Plane);
        using var border = new Pen(_theme.Grid, 1f);

        // A single hairline round the page, in place of the system's raised 3-D frame.
        var page = DisplayRectangle;
        page.Inflate(1, 1);
        g.DrawRectangle(border, page.X, page.Y, page.Width - 1, page.Height - 1);

        for (int i = 0; i < TabCount; i++)
        {
            var tab = GetTabRect(i);
            bool selected = i == SelectedIndex;

            // The selected tab is lifted onto the surface colour and opens into the page below
            // it; the others sit on the plane with secondary ink, so the current chart is the
            // one that reads first.
            if (selected)
            {
                using var fill = new SolidBrush(_theme.Surface);
                g.FillRectangle(fill, tab);
            }

            g.DrawRectangle(border, tab.X, tab.Y, tab.Width - 1, tab.Height - 1);

            if (selected)
            {
                using var open = new Pen(_theme.Surface, 1f);
                g.DrawLine(open, tab.Left + 1, tab.Bottom - 1, tab.Right - 2, tab.Bottom - 1);
            }

            TextRenderer.DrawText(g, TabPages[i].Text, Font, tab,
                selected ? _theme.Ink : _theme.InkSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        if (Focused && SelectedIndex >= 0)
        {
            var focus = GetTabRect(SelectedIndex);
            focus.Inflate(-3, -3);
            ControlPaint.DrawFocusRectangle(g, focus, _theme.Ink, _theme.Surface);
        }
    }
}
