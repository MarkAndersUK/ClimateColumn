using System.Globalization;
using ClimateColumn.Core;

namespace ClimateColumn.Cli;

public static class Program
{
    public static int Main(string[] rawArgs)
    {
        try
        {
            var args = ArgumentParser.Parse(rawArgs);

            if (args.ContainsKey("help") || args.ContainsKey("h"))
            {
                PrintHelp();
                return 0;
            }

            bool spectral = args.ContainsKey("spectral");
            if (args.ContainsKey("ch4-reference-ppb"))
            {
                throw new ArgumentException(
                    "--ch4-reference-ppb cannot be set: the spectral calibration fixes methane's " +
                    $"reference at {MethaneSweep.Concentrations[0]:F0} ppb.");
            }
            if (!spectral && args.ContainsKey("ch4-ppb"))
            {
                // The grey absorber has no methane in it, so without this the setting would be
                // accepted and do nothing at all.
                throw new ArgumentException(
                    "methane exists only in the HITRAN spectral bands: add --spectral to use --ch4-ppb.");
            }

            var options = spectral ? BuildSpectralOptions(args) : BuildOptions(args);
            var result = ColumnModel.RunToEquilibrium(options);

            Console.WriteLine();
            Console.WriteLine("=== Vertical atmospheric column: radiative-convective equilibrium ===");
            Console.WriteLine("    Longwave emission : Koenigsberger   dq = 4 eps' sigma T^4 dV");
            Console.WriteLine("    Surface emission  : Stefan-Boltzmann  F = eps_s sigma T^4");
            Console.WriteLine();
            Console.WriteLine(Reporting.FormatSummary(result));
            Console.WriteLine(Reporting.FormatProfile(result));

            if (args.TryGetValue("csv", out var csvPath) && !string.IsNullOrWhiteSpace(csvPath))
            {
                File.WriteAllText(csvPath, Reporting.ToCsv(result));
                Console.WriteLine($"Profile written to {csvPath}");
            }

            if (args.ContainsKey("sensitivity"))
            {
                double factor = GetDouble(args, "sensitivity", 2.0);
                RunSensitivity(options, factor, result);
            }

            if (args.ContainsKey("compare-convection"))
            {
                RunConvectionComparison(options);
            }

            if (args.ContainsKey("co2-scenario"))
            {
                RunCo2Scenario(options, args["co2-scenario"]);
            }

            if (args.ContainsKey("grid-convergence"))
            {
                RunGridConvergence(options);
            }

            return result.Converged ? 0 : 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return 1;
        }
    }

    private static void RunSensitivity(ModelOptions baseline, double factor, ModelResult baseResult)
    {
        var perturbed = baseline.Clone();
        perturbed.OpticalDepthScale = baseline.OpticalDepthScale * factor;
        var pr = ColumnModel.RunToEquilibrium(perturbed);

        // Instantaneous forcing: hold the baseline temperatures, change only the dry
        // absorber. Redistributing after the temperatures are copied re-evaluates the
        // water-vapour component at the baseline state, so the vapour is held fixed here
        // and only responds in the equilibrium run - forcing and feedback stay separate.
        var forcedColumn = Column.Build(perturbed);
        for (int i = 0; i < forcedColumn.Count; i++)
            forcedColumn.Segments[i].Temperature = baseResult.Column.Segments[i].Temperature;
        forcedColumn.SurfaceTemperature = baseResult.SurfaceTemperature;
        forcedColumn.DistributeOpticalDepth();
        var forcedRad = RadiationSolver.Solve(forcedColumn);
        double forcing = baseResult.Radiation.OutgoingLongwave - forcedRad.OutgoingLongwave;

        Console.WriteLine($"Sensitivity experiment (optical depth x {factor:F2})");
        Console.WriteLine($"  optical depth       : {baseResult.Column.TotalOpticalDepth():F4} -> {pr.Column.TotalOpticalDepth():F4}");
        Console.WriteLine($"  instantaneous forcing: {forcing,8:F3} W/m2");
        Console.WriteLine($"  surface temperature  : {baseResult.SurfaceTemperature:F3} K -> {pr.SurfaceTemperature:F3} K");
        Console.WriteLine($"  delta T_s            : {pr.SurfaceTemperature - baseResult.SurfaceTemperature,8:F3} K");
        if (Math.Abs(forcing) > 1e-9)
            Console.WriteLine($"  climate sensitivity  : {(pr.SurfaceTemperature - baseResult.SurfaceTemperature) / forcing,8:F4} K per W/m2");
        Console.WriteLine();
    }

    /// <summary>
    /// Equilibrium at a list of CO2 concentrations, with the forcing of each step measured
    /// instantaneously against the one before it (baseline temperatures held, absorber
    /// changed). Any water vapour is re-evaluated at those held temperatures, so it stays
    /// out of the forcing and appears only in the equilibrium response.
    /// </summary>
    private static void RunCo2Scenario(ModelOptions baseline, string spec)
    {
        var ppm = new List<double>();
        foreach (var part in spec.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!double.TryParse(part.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                throw new ArgumentException($"--co2-scenario expects comma-separated numbers, got '{part}'");
            ppm.Add(v);
        }
        if (ppm.Count < 2) throw new ArgumentException("--co2-scenario needs at least two concentrations.");

        Console.WriteLine("CO2 scenario");
        if (baseline.HasBands)
            Console.WriteLine($"  reference {baseline.Co2ReferenceConcentration:F0} ppm, {baseline.Bands.Count} HITRAN spectral bands " +
                              "(CO2 scaled through each band's share; dry tau not defined)");
        else
            Console.WriteLine($"  reference {baseline.Co2ReferenceConcentration:F0} ppm = tau {baseline.TotalOpticalDepth:F3}, " +
                              $"CO2 share of the dry absorber {baseline.Co2AbsorberFraction:F2}, " +
                              (baseline.HasWindow
                                  ? $"window {baseline.WindowShortWavelength * 1e6:F1}-{baseline.WindowLongWavelength * 1e6:F1} um"
                                  : "no window"));
        Console.WriteLine();
        Console.WriteLine("   CO2 [ppm]   dry tau    T_s [K]   dT [K]   forcing [W/m2]   dT/dF [K/(W/m2)]");

        ModelResult? previous = null;
        double first = 0.0;

        foreach (double c in ppm)
        {
            var o = baseline.Clone();
            o.Co2Concentration = c;
            var r = ColumnModel.RunToEquilibrium(o);
            if (!r.Converged)
                Console.WriteLine($"  WARNING: {c:F0} ppm did not converge; the row below is not an equilibrium.");

            string dt = "-", forcingText = "-", sensitivity = "-";
            if (previous is not null)
            {
                var held = Column.Build(o);
                for (int i = 0; i < held.Count; i++)
                    held.Segments[i].Temperature = previous.Column.Segments[i].Temperature;
                held.SurfaceTemperature = previous.SurfaceTemperature;
                held.DistributeOpticalDepth();
                double forcing = previous.Radiation.OutgoingLongwave -
                                 RadiationSolver.Solve(held).OutgoingLongwave;

                double warming = r.SurfaceTemperature - previous.SurfaceTemperature;
                dt = warming.ToString("F3", CultureInfo.InvariantCulture);
                forcingText = forcing.ToString("F3", CultureInfo.InvariantCulture);
                if (Math.Abs(forcing) > 1e-9)
                    sensitivity = (warming / forcing).ToString("F4", CultureInfo.InvariantCulture);
            }
            else
            {
                first = r.SurfaceTemperature;
            }

            string dryTau = o.HasBands ? "-" : o.EffectiveDryOpticalDepth.ToString("F3", CultureInfo.InvariantCulture);
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "  {0,10:F0} {1,9} {2,10:F3} {3,8} {4,16} {5,18}",
                c, dryTau, r.SurfaceTemperature, dt, forcingText, sensitivity));

            previous = r;
        }

        Console.WriteLine();
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "  total change {0:F0} -> {1:F0} ppm : {2:+0.000;-0.000} K",
            ppm[0], ppm[^1], previous!.SurfaceTemperature - first));
        Console.WriteLine();
    }

    private static void RunConvectionComparison(ModelOptions baseline)
    {
        Console.WriteLine("Convection comparison");
        Console.WriteLine("  mode           T_surface [K]   OLR [W/m2]   lapse 0-10km [K/km]");
        foreach (var mode in new[] { ConvectionMode.None, ConvectionMode.SurfaceOnly, ConvectionMode.Full })
        {
            var o = baseline.Clone();
            o.Convection = mode;
            var r = ColumnModel.RunToEquilibrium(o);

            double lapse = EstimateLapseRate(r.Column, 10_000.0) * 1000.0;
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "  {0,-12} {1,12:F3} {2,12:F3} {3,21:F3}",
                mode, r.SurfaceTemperature, r.Radiation.OutgoingLongwave, lapse));
        }
        Console.WriteLine();
    }

    private static void RunGridConvergence(ModelOptions baseline)
    {
        var start = baseline.Clone();
        start.SegmentCount = Math.Max(10, baseline.SegmentCount / 8);
        var study = GridConvergence.Study(start, 4);

        Console.WriteLine("Grid convergence");
        Console.WriteLine("  segments   dz [m]   T_surface [K]   change [K]");
        for (int i = 0; i < study.Levels.Count; i++)
        {
            var level = study.Levels[i];
            string change = i == 0 ? "-" : study.Differences[i - 1].ToString("F3", CultureInfo.InvariantCulture);
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "  {0,8} {1,8:F1} {2,15:F3} {3,12}",
                level.SegmentCount, baseline.TopAltitude / level.SegmentCount,
                level.SurfaceTemperature, change));
        }
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "  observed order of convergence : {0:F3}  (noisy once the spread is small)",
            study.ObservedOrder));
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "  Richardson limit (dz -> 0)    : {0:F3} K", study.ExtrapolatedSurfaceTemperature));
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "  residual error on finest grid : {0:F3} K", study.FinestGridError));
        Console.WriteLine();
    }

    private static double EstimateLapseRate(Column column, double depth)
    {
        Segment? top = null;
        foreach (var s in column.Segments)
        {
            if (s.MidAltitude <= depth) top = s;
        }
        if (top is null || top.MidAltitude < 1.0) return double.NaN;
        return (column.SurfaceTemperature - top.Temperature) / top.MidAltitude;
    }

    private static ModelOptions BuildOptions(Dictionary<string, string> args)
    {
        var o = new ModelOptions
        {
            SegmentCount = (int)GetDouble(args, "segments", 80),
            TopAltitude = GetDouble(args, "top-km", 50.0) * 1000.0,
            SolarConstant = GetDouble(args, "solar", PhysicalConstants.SolarConstant),
            Albedo = GetDouble(args, "albedo", 0.30),
            CloudFraction = GetDouble(args, "cloud-fraction", 0.0),
            CloudBaseAltitude = GetDouble(args, "cloud-base-km", 1.0) * 1000.0,
            CloudTopAltitude = GetDouble(args, "cloud-top-km", 4.5) * 1000.0,
            CloudLongwaveEmissivity = GetDouble(args, "cloud-emissivity", 0.90),
            ClearSkyAlbedo = GetDouble(args, "clear-sky-albedo", 0.155),
            CloudAlbedo = GetDouble(args, "cloud-albedo", 0.361),
            AtmosphericShortwaveFraction = GetDouble(args, "sw-atm-fraction", 0.22),
            SurfaceEmissivity = GetDouble(args, "surface-emissivity", 0.98),
            TotalOpticalDepth = GetDouble(args, "optical-depth", 1.8),
            OpticalDepthScale = GetDouble(args, "optical-depth-scale", 1.0),
            Diffusivity = GetDouble(args, "diffusivity", PhysicalConstants.KoenigsbergerDiffusivity),
            Co2Concentration = GetDouble(args, "co2-ppm", 285.0),
            Co2ReferenceConcentration = GetDouble(args, "co2-reference-ppm", 285.0),
            Co2AbsorberFraction = GetDouble(args, "co2-fraction", 1.0),
            WindowShortWavelength = GetMicrons(args, "window-from-um", 0.0),
            WindowLongWavelength = GetMicrons(args, "window-to-um", 0.0),
            WindowContinuumOpticalDepth = GetDouble(args, "continuum-tau", 0.0),
            ContinuumForeignFraction = GetDouble(args, "continuum-foreign", 0.5),
            KDistributionWidth = GetDouble(args, "k-width", 0.0),
            KDistributionPoints = (int)GetDouble(args, "k-points", 16),
            PressureBroadeningExponent = GetDouble(args, "pressure-broadening", 0.0),
            OzoneFraction = GetDouble(args, "ozone-fraction", 0.0),
            OzoneLayerAltitude = GetDouble(args, "ozone-altitude-km", 25.0) * 1000.0,
            OzoneLayerWidth = GetDouble(args, "ozone-width-km", 5.0) * 1000.0,
            WaterVapourOpticalDepth = GetDouble(args, "wv-tau", 0.0),
            WaterVapourScaleHeight = GetDouble(args, "wv-scale-height-km", 2.0) * 1000.0,
            WindSpeed = GetDouble(args, "wind", 3.0),
            SurfaceMoistureAvailability = GetDouble(args, "moisture", 0.0),
            NearSurfaceRelativeHumidity = GetDouble(args, "humidity", 0.8),
            CriticalLapseRate = GetDouble(args, "lapse-rate", 6.5) / 1000.0,
            SurfaceHeatCapacity = GetDouble(args, "surface-heat-capacity", 4.18e7),
            MaxSteps = (int)GetDouble(args, "max-steps", 500_000)
        };

        if (args.TryGetValue("convection", out var conv))
        {
            o.Convection = conv.ToLowerInvariant() switch
            {
                "none" => ConvectionMode.None,
                "surface" or "surfaceonly" or "surface-only" => ConvectionMode.SurfaceOnly,
                "full" or "adjust" => ConvectionMode.Full,
                _ => throw new ArgumentException($"unknown convection mode '{conv}'")
            };
        }

        if (args.TryGetValue("k-distribution", out var kd))
        {
            o.KDistributionShape = kd.ToLowerInvariant() switch
            {
                "grey" or "gray" or "none" => KDistributionShape.Grey,
                "lognormal" => KDistributionShape.Lognormal,
                "exponential" or "goody" => KDistributionShape.Exponential,
                _ => throw new ArgumentException($"unknown k-distribution '{kd}'")
            };
        }
        else if (o.KDistributionWidth > 0)
        {
            // A width on its own is a clear request for line structure; lognormal is the shape
            // that collapses back onto grey as the width goes to zero.
            o.KDistributionShape = KDistributionShape.Lognormal;
        }

        if (args.ContainsKey("isothermal")) o.InitialiseFromStandardAtmosphere = false;
        if (args.ContainsKey("spherical")) o.SphericalGeometry = true;
        if (args.ContainsKey("variable-gravity")) o.VariableGravity = true;
        if (args.ContainsKey("toa-interception")) o.TopOfAtmosphereInterception = true;
        if (args.ContainsKey("planet-radius-km"))
            o.PlanetRadius = GetDouble(args, "planet-radius-km", 6371.0) * 1000.0;

        return o;
    }

    /// <summary>
    /// Options that describe the single grey absorber, or that the spectral calibration fixes.
    /// In <c>--spectral</c> mode each is refused rather than ignored: the band set is a complete
    /// description of the absorber, so a grey-model setting would have no effect and a silent
    /// no-op is the failure the CLI is trying not to have.
    /// </summary>
    private static readonly (string Key, string Why)[] GreyOnlyOptions =
    [
        ("optical-depth", "the bands carry their own optical depths"),
        ("optical-depth-scale", "the band solver does not apply it"),
        ("sensitivity", "it works by --optical-depth-scale, which the bands do not use"),
        ("co2-fraction", "each band records its own CO2 share from the line data"),
        ("co2-reference-ppm", "the band calibration is fixed at its own reference"),
        ("window-from-um", "the bands cover the spectrum themselves"),
        ("window-to-um", "the bands cover the spectrum themselves"),
        ("continuum-tau", "the bands carry their own continuum"),
        ("continuum-foreign", "the bands carry their own continuum"),
        ("k-distribution", "each band's k-distribution comes from the line data"),
        ("k-width", "each band's k-distribution comes from the line data"),
        ("k-points", "each band's k-distribution comes from the line data"),
        ("wv-tau", "the water vapour is in the bands"),
        ("pressure-broadening", "the band calibration assumes 0"),
        ("diffusivity", "the band calibration assumes D = 2"),
    ];

    /// <summary>
    /// Settings that mean the same thing in both modes. In <c>--spectral</c> mode each is
    /// applied only when given on the command line; otherwise the spectral configuration's own
    /// value stands, since that is what its calibration was done with (30 segments and ozone
    /// heating at 0.3, for instance, where the grey CLI defaults are 80 and 0).
    /// </summary>
    private static readonly (string Key, Action<ModelOptions, ModelOptions> Copy)[] SharedOptions =
    [
        ("segments", (to, from) => to.SegmentCount = from.SegmentCount),
        ("top-km", (to, from) => to.TopAltitude = from.TopAltitude),
        ("solar", (to, from) => to.SolarConstant = from.SolarConstant),
        ("albedo", (to, from) => to.Albedo = from.Albedo),
        ("cloud-base-km", (to, from) => to.CloudBaseAltitude = from.CloudBaseAltitude),
        ("cloud-top-km", (to, from) => to.CloudTopAltitude = from.CloudTopAltitude),
        ("cloud-emissivity", (to, from) => to.CloudLongwaveEmissivity = from.CloudLongwaveEmissivity),
        ("clear-sky-albedo", (to, from) => to.ClearSkyAlbedo = from.ClearSkyAlbedo),
        ("cloud-albedo", (to, from) => to.CloudAlbedo = from.CloudAlbedo),
        ("sw-atm-fraction", (to, from) => to.AtmosphericShortwaveFraction = from.AtmosphericShortwaveFraction),
        ("surface-emissivity", (to, from) => to.SurfaceEmissivity = from.SurfaceEmissivity),
        ("ozone-fraction", (to, from) => to.OzoneFraction = from.OzoneFraction),
        ("ozone-altitude-km", (to, from) => to.OzoneLayerAltitude = from.OzoneLayerAltitude),
        ("ozone-width-km", (to, from) => to.OzoneLayerWidth = from.OzoneLayerWidth),
        ("wv-scale-height-km", (to, from) => to.WaterVapourScaleHeight = from.WaterVapourScaleHeight),
        ("convection", (to, from) => to.Convection = from.Convection),
        ("wind", (to, from) => to.WindSpeed = from.WindSpeed),
        ("moisture", (to, from) => to.SurfaceMoistureAvailability = from.SurfaceMoistureAvailability),
        ("humidity", (to, from) => to.NearSurfaceRelativeHumidity = from.NearSurfaceRelativeHumidity),
        ("lapse-rate", (to, from) => to.CriticalLapseRate = from.CriticalLapseRate),
        ("surface-heat-capacity", (to, from) => to.SurfaceHeatCapacity = from.SurfaceHeatCapacity),
        ("max-steps", (to, from) => to.MaxSteps = from.MaxSteps),
        ("isothermal", (to, from) => to.InitialiseFromStandardAtmosphere = from.InitialiseFromStandardAtmosphere),
        ("spherical", (to, from) => to.SphericalGeometry = from.SphericalGeometry),
        ("variable-gravity", (to, from) => to.VariableGravity = from.VariableGravity),
        ("toa-interception", (to, from) => to.TopOfAtmosphereInterception = from.TopOfAtmosphereInterception),
        ("planet-radius-km", (to, from) => to.PlanetRadius = from.PlanetRadius),
    ];

    /// <summary>
    /// The HITRAN spectral-band configuration (<see cref="Co2Sweep.SpectralConfiguration"/>):
    /// 16 bands derived from six molecules' line lists, calibrated to the same 286.8 K base state
    /// as the grey default. This is the only configuration in which methane exists, so it is what
    /// makes <c>--ch4-ppb</c> do anything.
    /// </summary>
    /// <remarks>
    /// Methane is re-derived into the bands at the requested amount rather than dialled through
    /// each band's recorded share, because that is the mode its calibration
    /// (<see cref="Co2Sweep.CalibratedMethaneShare"/>) was solved in, and the one that gives the
    /// observed sqrt(M) forcing law. CO2 is dialled through the band shares, as the CO2 sweeps do.
    /// </remarks>
    private static ModelOptions BuildSpectralOptions(Dictionary<string, string> args)
    {
        foreach (var (key, why) in GreyOnlyOptions)
        {
            if (args.ContainsKey(key))
                throw new ArgumentException($"--{key} cannot be used with --spectral: {why}.");
        }

        // Parsed through the grey builder so every number is validated the same way in both modes.
        var parsed = BuildOptions(args);

        double methaneReference = MethaneSweep.Concentrations[0];
        double methanePpb = GetDouble(args, "ch4-ppb", methaneReference);
        if (methanePpb < 0) throw new ArgumentException("--ch4-ppb must be >= 0.");

        var configure = Co2Sweep.SpectralConfiguration(
            cloudFraction: parsed.CloudFraction,
            methaneRatio: methanePpb / methaneReference)
            ?? throw new ArgumentException(
                "--spectral needs the HITRAN line lists, and they were not found. They are looked " +
                "for in data\\ beside ClimateColumn.sln, then in data\\ beside this program. " +
                "Use Download HITRAN data in the Start menu, or run scripts/fetch-hitran.ps1 -Molecule all.");

        var o = configure(parsed.Co2Concentration);

        // Reported, not applied: the methane is already in the derived bands, whose methane share
        // is cleared whenever the amount differs from the reference, so this ratio scales nothing.
        o.MethaneConcentration = methanePpb;
        o.MethaneReferenceConcentration = methaneReference;

        foreach (var (key, copy) in SharedOptions)
        {
            if (args.ContainsKey(key)) copy(o, parsed);
        }

        return o;
    }

    /// <summary>
    /// Reads a wavelength given in microns and returns metres. Rejects the old
    /// <c>--window</c> spelling explicitly, since silently reinterpreting a fraction as a
    /// wavelength would produce a plausible-looking wrong answer.
    /// </summary>
    private static double GetMicrons(Dictionary<string, string> args, string key, double fallback)
    {
        if (args.ContainsKey("window"))
        {
            throw new ArgumentException(
                "--window took a bare fraction of the spectrum, which is not well defined on " +
                "its own: the share of emission inside a fixed wavelength interval depends on " +
                "the emitter's temperature. Name the interval instead, e.g. " +
                "--window-from-um 8 --window-to-um 13 for Earth's water-vapour window.");
        }

        return GetDouble(args, key, fallback) * 1e-6;
    }

    private static double GetDouble(Dictionary<string, string> args, string key, double fallback)
    {
        if (!args.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw)) return fallback;
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            throw new ArgumentException($"--{key} expects a number, got '{raw}'");
        return value;
    }

    private static void PrintHelp() => Console.Write(HelpText.Full + Environment.NewLine);
}

internal static class ArgumentParser
{
    public static Dictionary<string, string> Parse(string[] args)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (!a.StartsWith('-')) continue;

            string key = a.TrimStart('-');
            string value = "";

            int eq = key.IndexOf('=');
            if (eq >= 0)
            {
                value = key[(eq + 1)..];
                key = key[..eq];
            }
            else if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                value = args[++i];
            }

            result[key] = value;
        }
        return result;
    }
}
