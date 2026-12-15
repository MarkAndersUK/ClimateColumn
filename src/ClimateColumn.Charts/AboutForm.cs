using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using ClimateColumn.Core;

namespace ClimateColumn.Charts;

/// <summary>
/// Help > About: what the program is, its version and licence, and the HITRAN credit.
/// </summary>
/// <remarks>
/// The HITRAN line is not decoration. The data is third-party, is not covered by this
/// repository's MIT licence, and carries its own citation requirement - and every chart in this
/// app is drawn from it. So the About box says so, and says whether the data was found, since
/// that is the first thing to check when the charts stay empty.
/// </remarks>
public sealed class AboutForm : Form
{
    private const string RepositoryUrl = "https://github.com/MarkAndersUK/ClimateColumn";

    private readonly bool _dark;

    public AboutForm(ChartTheme theme, bool dark)
    {
        _dark = dark;

        Text = "About ClimateColumn";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(20, 16, 20, 16);
        BackColor = theme.Plane;
        ForeColor = theme.Ink;

        var layout = new TableLayoutPanel
        {
            ColumnCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
        };

        Label Line(string text, Color color, float scale = 1f, FontStyle style = FontStyle.Regular,
                   int below = 6) => new()
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(460, 0),
            ForeColor = color,
            Font = new Font(Font.FontFamily, Font.Size * scale, style),
            Margin = new Padding(0, 0, 0, below),
        };

        string version = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            .Split('+')[0] ?? "unknown";

        string hitran = HitranLineList.DefaultPath() is { } path
            ? "HITRAN line data found in " + Path.GetDirectoryName(path)
            : "HITRAN line data not found - use Download HITRAN data in the Start menu, or run scripts/fetch-hitran.ps1 -Molecule all";

        layout.Controls.Add(Line("ClimateColumn", theme.Ink, 1.6f, FontStyle.Bold, 2));
        layout.Controls.Add(Line("Charts, version " + version, theme.InkSecondary, 1f, FontStyle.Regular, 12));
        layout.Controls.Add(Line(
            "A one-dimensional radiative-convective model of a vertical column of atmosphere. " +
            "Each segment emits by the Koenigsberger equation, the surface by Stefan-Boltzmann, " +
            "and the column marches to equilibrium.", theme.Ink, 1f, FontStyle.Regular, 12));
        layout.Controls.Add(Line("Copyright (c) 2026 Mark Anders. MIT licence.", theme.Ink));
        layout.Controls.Add(Line(
            "Spectral line data from HITRAN, which is not covered by the MIT licence. " +
            "Cite it as Gordon et al., JQSRT 277, 107949 (2022).", theme.InkSecondary));
        layout.Controls.Add(Line(hitran, theme.Muted, 1f, FontStyle.Regular, 10));

        var link = new LinkLabel
        {
            Text = RepositoryUrl,
            AutoSize = true,
            LinkColor = theme.Series[0],
            ActiveLinkColor = theme.Series[0],
            VisitedLinkColor = theme.Series[0],
            Margin = new Padding(0, 0, 0, 16),
        };
        link.LinkClicked += (_, _) => Open(RepositoryUrl);
        layout.Controls.Add(link);

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
        };
        var ok = Button("OK", theme);
        ok.DialogResult = DialogResult.OK;
        var guide = Button("User guide", theme);
        guide.Click += (_, _) => HelpPage.Open(_dark);
        buttons.Controls.Add(ok);
        buttons.Controls.Add(guide);
        layout.Controls.Add(buttons);

        Controls.Add(layout);
        AcceptButton = ok;
        CancelButton = ok;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        TitleBar.SetDark(this, _dark);
    }

    private static Button Button(string text, ChartTheme theme)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            MinimumSize = new Size(88, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = theme.Surface,
            ForeColor = theme.Ink,
            Margin = new Padding(8, 0, 0, 0),
        };
        button.FlatAppearance.BorderColor = theme.Axis;
        return button;
    }

    private static void Open(string url)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // No browser registered; the address is on screen to copy.
        }
    }
}
