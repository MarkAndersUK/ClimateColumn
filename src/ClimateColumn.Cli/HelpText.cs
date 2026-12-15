using System.Text;

namespace ClimateColumn.Cli;

/// <summary>
/// The text printed by <c>--help</c>, kept apart from <see cref="Program"/> so the option
/// parsing stays readable.
/// </summary>
/// <remarks>
/// Options are data rather than hand-aligned text: <see cref="Format"/> wraps each
/// description and right-aligns its default at <see cref="Width"/>, so adding an option
/// cannot knock the columns out of line. Every default quoted here is the CLI's own (see
/// <c>Program.BuildOptions</c>); for the cloud deck those differ from the library's.
/// The figures quoted in the notes (297 K, 286.8 K, 4.3 W/m2, 1.9 K, and 287.18 K for
/// <c>--spectral --ch4-ppb 1900</c>) were produced by
/// running the CLI with exactly the arguments the notes name, on the default
/// configuration; re-run them if the model's defaults change.
/// </remarks>
internal static class HelpText
{
    private const int Width = 80;
    private const int FlagIndent = 2;
    private const int TextColumn = 27;

    private sealed record Option(string Flag, string Text, string? Default = null);

    private sealed record Section(string Title, Option[] Options, string? Note = null, string? Tag = null);

    private const string Intro = """
        climatecolumn - 1-D radiative-convective model of a vertical atmospheric column

        The column is divided into segments. Longwave emission from each segment follows the Koenigsberger equation dq = 4 eps' sigma T^4 dV; the surface radiates by Stefan-Boltzmann. The model marches in time until the top-of-atmosphere flux balances, then prints the energy budget and the full flux profile.
        """;

    private const string Usage = """
        USAGE
          climatecolumn [options]

          Options take the form --name value or --name=value. Numbers use a '.' decimal point whatever the system locale. Options not listed here are ignored without a warning, so check the spelling if a setting seems to have no effect.

        QUICK START
          climatecolumn
              Default run: Earth-like column, full convection, about 286.8 K surface.
          climatecolumn --compare-convection --csv profile.csv
              The three convection modes side by side, and the profile saved as CSV.
          climatecolumn --cloud-fraction 0.67 --optical-depth 1.1329
              The calibrated Earth cloud deck. See CLOUDS for why tau changes too.
          climatecolumn --co2-fraction 0.06 --co2-scenario 285,420,570
              Equilibrium at three CO2 levels, with the absorber calibrated so that
              a doubling forces about 4.3 W/m2. See GREENHOUSE GASES.
          climatecolumn --spectral --ch4-ppb 1900
              Present-day methane in the HITRAN band model. Takes a few minutes.
        """;

    private static readonly Section[] Sections =
    [
        new("COLUMN AND GRID",
        [
            new("--segments N", "Number of segments. Resolution buys profile detail, not accuracy: the flux recurrence is exact across each segment.", "80"),
            new("--top-km X", "Altitude of the column top, km.", "50"),
            new("--isothermal", "Start from an isothermal column instead of the U.S. Standard Atmosphere. Changes the starting point only, not the equilibrium."),
        ]),
        new("SUNLIGHT AND SURFACE",
        [
            new("--solar X", "Solar constant, W/m2.", "1361"),
            new("--albedo X", "All-sky planetary albedo. Already includes the clouds' reflection; ignored once --cloud-fraction is above 0.", "0.30"),
            new("--sw-atm-fraction X", "Share of the absorbed sunlight taken up by the air rather than the surface.", "0.22"),
            new("--surface-emissivity X", "Longwave emissivity of the surface. The rest of the back radiation is reflected.", "0.98"),
        ]),
        new("CLOUDS",
        [
            new("--cloud-fraction X", "Share of the sky under cloud, 0-1. Earth: about 0.67.", "0"),
            new("--cloud-base-km X", "Cloud base altitude, km.", "1.0"),
            new("--cloud-top-km X", "Cloud top altitude, km. The longwave effect is most sensitive to this: a higher, colder top emits less and warms the surface.", "4.5"),
            new("--cloud-emissivity X", "Longwave emissivity of the whole deck, 0-1.", "0.90"),
            new("--clear-sky-albedo X", "Albedo of the cloud-free sky.", "0.155"),
            new("--cloud-albedo X", "Albedo of the cloudy sky.", "0.361"),
        ],
        Note: "The defaults are a deck calibrated against satellite (CERES) cloud forcing, but only together with --optical-depth 1.1329. The default 1.8 was tuned for a cloud-free planet, so the gas already stands in for the clouds' greenhouse effect, and adding a cloud on top counts it twice: --cloud-fraction 0.67 alone gives about 297 K, and with --optical-depth 1.1329 it gives 286.8 K.",
        Tag: "off unless fraction > 0"),
        new("GREENHOUSE GASES (dry absorber)",
        [
            new("--optical-depth X", "Absorber loading, given as the column optical depth it produces at D = 2. Spread in proportion to air density (well mixed).", "1.8"),
            new("--optical-depth-scale X", "Multiplier on the dry absorber, for forcing experiments. Water vapour is not scaled.", "1.0"),
            new("--diffusivity X", "Two-stream diffusivity factor D. 2 is the value the Koenigsberger equation implies; the solver sees D/2 times the optical depth above.", "2.0"),
            new("--pressure-broadening N", "Distribute the absorber as rho (p/p0)^N with the same column total. 1 approximates broadened line wings; larger N puts more of it near the ground.", "0"),
            new("--co2-ppm X", "CO2 concentration, ppm.", "285"),
            new("--co2-reference-ppm X", "Concentration at which --optical-depth applies, ppm.", "285"),
            new("--co2-fraction X", "Share of the dry absorber that is CO2 at the reference concentration. Only this share scales with --co2-ppm.", "1.0"),
            new("--co2-scenario A,B,...", "Also find the equilibrium at each concentration, ppm, and report the forcing, warming and dT/dF of each step."),
            new("--ch4-ppb X", "Methane, ppb. Needs --spectral: the grey absorber has no methane in it, and refuses this option rather than ignore it.", "700"),
            new("--ch4-reference-ppb X", "Not settable. The spectral calibration fixes methane's reference at 700 ppb, so this is refused."),
        ],
        Note: "Concentration runs need calibrating. With --co2-fraction 1, all of the dry absorber is treated as CO2, and a doubling forces about 54 W/m2 instead of the accepted 3.7. Lower --co2-fraction (it leaves the base state alone), or open a spectral window, until a known forcing comes out right; then read the temperature response. With defaults otherwise, --co2-fraction 0.06 gives 4.3 W/m2 and 1.9 K for 285 -> 570 ppm."),
        new("SPECTRAL MODE (HITRAN bands)",
        [
            new("--spectral", "Replace the single grey absorber with 16 bands derived from HITRAN line data for water vapour, CO2, ozone, methane and nitrous oxide, calibrated to the same 286.8 K base state. Needed for --ch4-ppb. Slow: a run takes a few minutes. Reads the line lists from the repository's data folder."),
        ],
        Note: "In this mode the run starts from the spectral calibration's own settings, including 30 segments and ozone heating at 0.3, and other options apply only when given. Any cloud fraction above 0 uses the absorber calibrated for the 0.67 deck. Options that describe the grey absorber are refused: --optical-depth, --optical-depth-scale, --sensitivity, --co2-fraction, --co2-reference-ppm, --window-*, --continuum-*, --k-*, --wv-tau, --pressure-broadening and --diffusivity. Example: --spectral --ch4-ppb 1900 gives 287.18 K, 0.38 K above the 700 ppb base of 286.80 K."),
        new("SPECTRAL WINDOW AND CONTINUUM",
        [
            new("--window-from-um X", "Short edge of a transparent window, um."),
            new("--window-to-um X", "Long edge of the window, um. Earth's water-vapour window is about 8 to 13. Each emitter's share follows from its own Planck function."),
            new("--continuum-tau X", "Water-vapour continuum optical depth inside the window at 288.15 K. Needs --wv-tau above 0.", "0"),
            new("--continuum-foreign X", "Share of the continuum from the pressure-broadened foreign term. The rest is the self term, which closes the window faster as the column warms.", "0.5"),
        ],
        Tag: "off unless both edges set"),
        new("LINE STRUCTURE (correlated-k)",
        [
            new("--k-distribution SHAPE", "grey | lognormal | exponential. How absorption is spread within the band; grey overstates how opaque a real band is.", "grey"),
            new("--k-width X", "Spread of k within the band (lognormal: log standard deviation). 0 is grey; 1.5 is moderate. Setting it alone selects lognormal.", "0"),
            new("--k-points N", "Quadrature points across the band. Each one is another pass of the flux solver.", "16"),
        ]),
        new("WATER VAPOUR",
        [
            new("--wv-tau X", "Water-vapour optical depth at 288.15 K. Follows Clausius-Clapeyron on the near-surface air at every step, so it is a real feedback.", "0"),
            new("--wv-scale-height-km X", "Scale height of the vapour, km.", "2"),
        ]),
        new("OZONE HEATING",
        [
            new("--ozone-fraction X", "Share of the air's solar absorption deposited in a stratospheric Chapman layer. About 0.3 gives a realistic temperature inversion.", "0"),
            new("--ozone-altitude-km X", "Altitude of the heating peak, km.", "25"),
            new("--ozone-width-km X", "Scale height of the layer, km.", "5"),
        ]),
        new("CONVECTION AND SURFACE FLUXES",
        [
            new("--convection MODE", "none: radiative equilibrium only. surface: surface sensible heat only. full: surface heat plus the lapse-rate adjustment.", "full"),
            new("--lapse-rate X", "Critical lapse rate for the adjustment, K/km.", "6.5"),
            new("--wind X", "Surface wind speed, m/s, setting h_c = 5.8 + 4.1 v.", "3.0"),
            new("--moisture X", "Surface moisture availability, 0-1: 0 turns off evaporation, 1 is open water. Off by default because h_c was calibrated with sensible heat standing in for both; turning it on cools the surface substantially.", "0"),
            new("--humidity X", "Near-surface relative humidity, 0-1. Only used when --moisture is above 0.", "0.8"),
        ]),
        new("GEOMETRY",
        [
            new("--spherical", "Spherical shells instead of plane-parallel slabs."),
            new("--variable-gravity", "Gravity falls as 1/r^2, and the standard atmosphere is read on geopotential height."),
            new("--toa-interception", "Intercept sunlight on the top-of-atmosphere disc, with a slant-path calculation for limb rays."),
            new("--planet-radius-km X", "Planet radius for the three options above.", "6371"),
        ],
        Tag: "all off by default"),
        new("TIME STEPPING",
        [
            new("--surface-heat-capacity X", "Surface heat capacity, J/m2/K: about 10 m of water. Sets how long the march takes, not where it ends.", "4.18e7"),
            new("--max-steps N", "Iteration cap. Hitting it gives exit code 2.", "500000"),
        ]),
        new("OUTPUT AND EXPERIMENTS",
        [
            new("--csv PATH", "Also write the full profile to a CSV file, one row per segment and per interface."),
            new("--compare-convection", "Also run all three convection modes and compare surface temperature, OLR and lapse rate."),
            new("--sensitivity [F]", "Also run with the dry optical depth times F, and report the forcing, the warming and dT/dF. F defaults to 2."),
            new("--grid-convergence", "Also re-run on successively finer grids, and report the observed order of convergence and the Richardson-extrapolated surface temperature."),
            new("--help, -h", "Show this message."),
        ],
        Note: "The main run always prints the configuration, the energy budget at equilibrium, the result (surface, emission and near-surface air temperatures, greenhouse warming, height of the convecting layer) and the profile table. In the table, fluxes are interface quantities (ifc rows) and temperatures are segment quantities (seg rows)."),
    ];

    private const string ExitCodes = """
        EXIT CODES
          0  converged to equilibrium
          1  error, such as a malformed number or an unknown mode
          2  ran but did not converge within --max-steps
        """;

    public static string Full { get; } = Format();

    private static string Format()
    {
        var sb = new StringBuilder();
        AppendProse(sb, Intro);
        sb.AppendLine();
        AppendProse(sb, Usage);
        foreach (var section in Sections)
        {
            sb.AppendLine();
            sb.AppendLine(section.Tag is null
                ? section.Title
                : section.Title + new string(' ', Width - section.Title.Length - section.Tag.Length - 2) + "(" + section.Tag + ")");
            foreach (var option in section.Options) AppendOption(sb, option);
            if (section.Note is not null)
            {
                sb.AppendLine();
                foreach (var line in Wrap(section.Note, Width - FlagIndent)) sb.Append(' ', FlagIndent).AppendLine(line);
            }
        }
        sb.AppendLine();
        AppendProse(sb, ExitCodes);
        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Copies a block of free text, re-wrapping any line longer than <see cref="Width"/> at
    /// that line's own indent. Short lines (headings, examples) pass through untouched.
    /// </summary>
    private static void AppendProse(StringBuilder sb, string text)
    {
        foreach (var raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length <= Width) { sb.AppendLine(line); continue; }
            int indent = line.Length - line.TrimStart().Length;
            foreach (var piece in Wrap(line.Trim(), Width - indent)) sb.Append(' ', indent).AppendLine(piece);
        }
    }

    /// <summary>
    /// One option: flag at <see cref="FlagIndent"/>, description wrapped from
    /// <see cref="TextColumn"/>, default in brackets ending exactly at <see cref="Width"/>.
    /// The default shares the last description line when it fits, else takes its own line.
    /// </summary>
    private static void AppendOption(StringBuilder sb, Option option)
    {
        string flag = new string(' ', FlagIndent) + option.Flag;
        string? dflt = option.Default is null ? null : "(" + option.Default + ")";
        var lines = Wrap(option.Text, Width - TextColumn);

        bool flagFits = flag.Length < TextColumn - 1;
        if (!flagFits) sb.AppendLine(flag);

        for (int i = 0; i < lines.Count; i++)
        {
            string lead = i == 0 && flagFits ? flag.PadRight(TextColumn) : new string(' ', TextColumn);
            string text = lead + lines[i];
            bool last = i == lines.Count - 1;
            if (last && dflt is not null && text.Length + 1 + dflt.Length <= Width)
            {
                text = text.PadRight(Width - dflt.Length) + dflt;
                dflt = null;
            }
            sb.AppendLine(text);
        }
        if (dflt is not null) sb.AppendLine(dflt.PadLeft(Width));
    }

    private static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        var current = new StringBuilder();
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.Length > 0 && current.Length + 1 + word.Length > width)
            {
                lines.Add(current.ToString());
                current.Clear();
            }
            if (current.Length > 0) current.Append(' ');
            current.Append(word);
        }
        if (current.Length > 0) lines.Add(current.ToString());
        return lines;
    }
}
