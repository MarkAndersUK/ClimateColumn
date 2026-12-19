# ClimateColumn user guide

How to build and run the two programs: `climatecolumn`, the command-line model, and
`climatecolumn-charts`, the Windows charts app. It also covers how to read what they print,
and what to do when something goes wrong.

The physics behind the numbers is in the [README](../README.md) and in the
[model description](model-description.html). This guide is about using the programs.

- [1. What you get](#1-what-you-get)
- [2. Building and installing](#2-building-and-installing)
- [3. The command-line model](#3-the-command-line-model)
- [4. Reading the output](#4-reading-the-output)
- [5. Options in detail](#5-options-in-detail)
- [6. Spectral mode and methane](#6-spectral-mode-and-methane)
- [7. Experiments](#7-experiments)
- [8. The CSV file](#8-the-csv-file)
- [9. The charts app](#9-the-charts-app)
- [10. Recipes](#10-recipes)
- [11. Troubleshooting](#11-troubleshooting)

---

## 1. What you get

ClimateColumn is a one-dimensional radiative-convective model. It treats the atmosphere as a
single vertical column, divided into segments from the ground to 50 km. Sunlight heats the
surface and the air. Each segment emits and absorbs longwave radiation, and convection moves heat
upward wherever the column would otherwise be unstable. The model steps forward in time until
the energy leaving the top of the atmosphere balances the sunlight coming in. It then reports
that equilibrium.

| Program | What it is for | Platform |
|---|---|---|
| `climatecolumn` | One run, or one experiment, from the command line. Prints the energy budget and the full profile; can write a CSV. | Windows, Linux, macOS |
| `climatecolumn-charts` | Interactive charts: the CO₂ response, CO₂ and methane together, the methane law, and the absorption bands, each next to the vertical temperature profile. | Windows only |

There are two ways to describe the atmosphere's absorption:

- **The grey model** is the default. One absorber stands in for every greenhouse gas. It is
  fast, taking well under a second, and every physical setting can be changed.
- **The spectral model**, chosen with `--spectral`, uses 16 bands derived from HITRAN line data
  for water vapour, CO₂, ozone, methane and nitrous oxide. Use it for methane, and for forcing
  that comes from real spectroscopy. A run takes a few minutes, and it needs the HITRAN data
  (see [2.4](#24-hitran-data)).

Both are calibrated to the same present-day base state: a surface temperature of about
**286.8 K** (13.65 °C).

---

## 2. Building and installing

### 2.1 Requirements

- The .NET 8 SDK. Later SDKs work too, as long as they can build for .NET 8.
- Windows, for the charts app. The command-line model also builds on Linux and macOS.
- No packages for the model itself. `ClimateColumn.Core` and `ClimateColumn.Cli` have no
  package dependencies, so they build with no network access at all. Only the test project
  needs packages; see `scripts/README.md`.

### 2.2 Build and run from source

From the repository folder:

```powershell
dotnet build ClimateColumn.sln -c Release
```

```powershell
dotnet run --project src/ClimateColumn.Cli -c Release -- --help
```

Everything after `--` goes to the model rather than to `dotnet`. To open the charts app:

```powershell
dotnet run --project src/ClimateColumn.Charts -c Release
```

### 2.3 Standalone programs

Neither program needs .NET installed once it is published this way.

**Command-line model, compiled to native code (Native AOT).** The result is a single exe of
about 2.3 MB:

```powershell
dotnet publish src/ClimateColumn.Cli -c Release -r win-x64 -p:PublishAot=true
```

The exe is written to `src/ClimateColumn.Cli/bin/Release/net8.0/win-x64/publish/`. On Windows,
Native AOT needs the Visual Studio C++ build tools. If publishing fails because it can't find the
linker (`link.exe` or `vswhere.exe`), put the Visual Studio Installer folder on `PATH` first:

```powershell
$env:PATH = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer;$env:PATH"
```

**Charts app, precompiled (ReadyToRun).** WinForms doesn't support Native AOT, so the charts app
is published as a self-contained single file with its code compiled ahead of time instead. That
gives one exe of about 76 MB:

```powershell
dotnet publish src/ClimateColumn.Charts -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o artifacts/charts-native
```

> **The charts exe needs to find the HITRAN data.** It looks first in `data\` beside
> `ClimateColumn.sln`, walking up from its own folder, and then in a `data\` folder beside
> itself. So keep a published exe inside the repository, for example in `artifacts\` (which git
> ignores), or give it its own `data\` folder. The installer in 2.5 does the latter. The same
> applies to `climatecolumn --spectral`. The grey model needs no data: the CLI exe can go
> anywhere.

### 2.4 HITRAN data

The spectral model and the charts app use HITRAN line lists. They aren't committed to the
repository, because they're third-party data with their own citation requirement. Fetch them
once:

```powershell
pwsh scripts/fetch-hitran.ps1 -Molecule all
```

No API key is needed. The files go into `data/`, which git ignores. If you publish results that
use them, cite HITRAN: Gordon et al., *JQSRT* **277**, 107949 (2022).

Without the data, the grey model and most of the tests still work. `--spectral` stops with an
error, and the charts app shows "No HITRAN data".

### 2.5 The installer

`installer\build-installer.ps1` builds a Windows setup program,
`artifacts\installer\ClimateColumn-<version>-setup.exe`, with both programs compiled to machine
code. Neither needs .NET installed. It needs Inno Setup 6 (`winget install JRSoftware.InnoSetup`)
and, for the Native AOT step, the Visual Studio C++ build tools. It bundles the HITRAN line
lists from `data\`, so fetch them first ([2.4](#24-hitran-data)); the script stops if any is
missing.

```powershell
.\installer\build-installer.ps1 -Version 1.0.0
```

The script publishes both programs and checks that the native CLI reproduces the documented
equilibrium before it packages anything.

**What setup does:**

- Installs for the current user by default, with no administrator prompt, into
  `%LOCALAPPDATA%\Programs\ClimateColumn`. Its first page offers an all-users install instead.
- Installs `climatecolumn.exe` (Native AOT) and `climatecolumn-charts.exe` (self-contained
  ReadyToRun).
- **Installs the HITRAN line data**, the six lists the programs read (about 5 MB), into
  `data\` beside the programs. Setup needs no internet. The **Download HITRAN data** shortcut
  refreshes them from hitran.org. HITRAN is third-party data with its own terms and citation
  requirement, so check hitran.org's terms before distributing the installer publicly.
- Adds Start menu shortcuts: **ClimateColumn Charts**, **ClimateColumn command line** (a
  terminal in the install folder, showing `--help`), **Download HITRAN data**, and the
  uninstaller.
- Optionally adds the install folder to PATH, so `climatecolumn` runs from any terminal, and a
  desktop shortcut.

**Uninstalling**, from Settings ▸ Apps or the Start menu, removes the programs, the line
data, the shortcuts and the PATH entry.

For a scripted install, setup takes Inno Setup's usual switches, for example:

```powershell
.\ClimateColumn-1.0.0-setup.exe /VERYSILENT /CURRENTUSER /TASKS="addtopath"
```

### 2.6 The MSIX package

`installer\build-msix.ps1` packages the same two programs and the same six line lists as an
MSIX, `artifacts\msix\ClimateColumn-<version>-x64.msix`. MSIX is Windows' modern package
format, the one the Microsoft Store uses. It needs the Windows SDK for `makeappx` and
`signtool`, as well as the tools the setup.exe build needs.

```powershell
.\installer\build-msix.ps1 -Version 1.0.0
```

**Signing.** Windows installs an MSIX only if it's signed by a certificate the PC trusts, and
only if the package's publisher matches that certificate's subject. By default the script signs
with a code-signing certificate in your certificate store whose subject is `CN=Mark Anders`.
Pass `-Publisher` or `-CertificateThumbprint` to use another. A self-signed certificate works
only on PCs that trust it. For anyone else's PC, sign with a certificate from a public
authority, or build with `-Unsigned` and submit the package to the Microsoft Store, which signs
it.

**Installing it:** double-click the .msix, or run `Add-AppxPackage` on it. Then:

- **ClimateColumn Charts** is in the Start menu.
- `climatecolumn` and `climatecolumn-charts` run from any terminal, through app execution
  aliases. There's no PATH entry to add.
- The line lists are installed with the programs. Unlike setup.exe, the package has no
  **Download HITRAN data** shortcut: the package folder is read-only, so new data means a new
  package.

**Uninstalling**, from Settings ▸ Apps or with `Remove-AppxPackage`, removes everything,
aliases included.

**Which to use:** setup.exe installs on any PC, with no certificate involved. The MSIX installs
and uninstalls more cleanly, and is what the Store takes, but needs a trusted signature.

---

## 3. The command-line model

### 3.1 Usage

```
climatecolumn [options]
```

- Options take the form `--name value` or `--name=value`.
- Numbers always use `.` as the decimal point, whatever your system's language settings.
- **Options the program doesn't recognise are ignored without a warning.** If a setting seems
  to have no effect, check its spelling first.
- `climatecolumn --help` prints a compact version of section 5.

### 3.2 Quick start

| Command | What it does |
|---|---|
| `climatecolumn` | Default run: Earth-like column with full convection. About 286.8 K at the surface. |
| `climatecolumn --compare-convection --csv profile.csv` | The three convection modes side by side, and the profile saved as CSV. |
| `climatecolumn --cloud-fraction 0.67 --optical-depth 1.1329` | The calibrated Earth cloud deck. See [Clouds](#clouds) for why the optical depth changes too. |
| `climatecolumn --co2-fraction 0.06 --co2-scenario 285,420,570` | Equilibrium at three CO₂ levels, with a doubling calibrated to force about 4.3 W/m². |
| `climatecolumn --spectral --ch4-ppb 1900` | Present-day methane in the spectral model. Takes a few minutes. |

### 3.3 Exit codes

| Code | Meaning |
|---|---|
| 0 | Converged to equilibrium. |
| 1 | Error: a malformed number, an unknown mode, an option that can't be used in this mode, or missing HITRAN data. The message says which. |
| 2 | Ran, but didn't converge within `--max-steps`. |

Scripts can rely on these. CI does: it checks the default run's numbers on every push.

---

## 4. Reading the output

A default run prints five blocks. The numbers below are from the default configuration.

**Configuration** repeats the settings that were actually used: segment count and thickness,
convection mode, diffusivity factor, absorber loading, solar constant and albedo, surface
emissivity, and wind speed with the heat-transfer coefficient it implies. Check this block
first when a run gives a surprising answer.

**Energy budget at equilibrium**

| Line | Default | Meaning |
|---|---|---|
| absorbed solar | 238.175 W/m² | Sunlight absorbed by the planet, split into the surface's and the air's shares. |
| outgoing longwave (TOA) | 238.175 W/m² | Infrared leaving the top. At equilibrium it equals absorbed solar. |
| surface emission | 375.953 W/m² | εσT⁴ from the ground. |
| upward longwave at surface | 380.566 W/m² | Emission plus the reflected part of the back radiation. |
| surface downward longwave | 230.638 W/m² | Back radiation from the air. |
| surface sensible heat | 35.849 W/m² | Heat carried from ground to air by contact and wind. |
| TOA / surface imbalance | ~10⁻⁶ W/m² | How closely the run balanced. Anything this small is converged. |

**Result**

| Line | Default | Meaning |
|---|---|---|
| emission temperature | 254.578 K | The temperature a blackbody would need to emit the outgoing longwave. |
| surface temperature | **286.797 K** | The headline number. |
| near-surface air | 284.816 K | The lowest segment's air. It is cooler than the ground, and the gap drives the sensible heat flux. |
| greenhouse warming | 32.218 K | Surface temperature minus emission temperature. |
| convecting layer top | 4.31 km | How high convection reaches. Above it, radiation alone sets the temperature. "none" means the radiative profile was stable everywhere. |
| greenhouse flux | 137.778 W/m² | Surface emission minus outgoing longwave. |
| steps / simulated time | 7486 / 7.3 yr | How long the march to equilibrium took. Simulated time depends on `--surface-heat-capacity`; the equilibrium doesn't. |
| converged | True | False means the run hit `--max-steps` (exit code 2). |

**The profile table** has one row per segment (`seg`) and per interface (`ifc`), from the top
(`TOA`) down to the ground (`SURFACE`):

- **Temperatures** belong to segments, so `T` and `eps'` appear only on `seg` rows.
- **Fluxes** belong to the boundaries between segments, so `F_up`, `F_down` and `F_net` appear
  only on `ifc` rows. Each value sits at the altitude it actually belongs to.
- `dtau` is the segment's optical thickness, and `4e'sT^4dz` its Koenigsberger emission.
- `LW` is the longwave heating rate alone, in K/day. `net` adds absorbed sunlight, and the
  sensible heat in the lowest segment. **A non-zero `net` marks a segment that convection is
  balancing.** In the default run, those are the six lowest segments.

---

## 5. Options in detail

Defaults are the command-line model's own. Where a value is "(none)", the feature is off until
you set it.

### Column and grid

| Option | Default | What it does |
|---|---|---|
| `--segments N` | 80 | Number of segments. More segments give a more detailed profile, not a more accurate one: the flux calculation is exact across each segment. |
| `--top-km X` | 50 | Altitude of the column top, km. |
| `--isothermal` | off | Start from a column at one temperature instead of the U.S. Standard Atmosphere. Changes where the run starts, not where it ends. |

### Sunlight and surface

| Option | Default | What it does |
|---|---|---|
| `--solar X` | 1361 | Solar constant, W/m². |
| `--albedo X` | 0.30 | Planetary albedo for the whole sky. It already includes the clouds' reflection, so it's ignored once `--cloud-fraction` is above 0. |
| `--sw-atm-fraction X` | 0.22 | Share of absorbed sunlight taken up by the air rather than the ground. |
| `--surface-emissivity X` | 0.98 | Longwave emissivity of the surface. The rest of the back radiation is reflected. |

### Clouds

Clouds are off unless `--cloud-fraction` is above 0.

| Option | Default | What it does |
|---|---|---|
| `--cloud-fraction X` | 0 | Share of the sky under cloud, 0–1. Earth's is about 0.67. |
| `--cloud-base-km X` | 1.0 | Cloud base altitude, km. |
| `--cloud-top-km X` | 4.5 | Cloud top altitude, km. The longwave effect is most sensitive to this: a higher, colder top emits less and warms the surface. |
| `--cloud-emissivity X` | 0.90 | Longwave emissivity of the whole deck, 0–1. |
| `--clear-sky-albedo X` | 0.155 | Albedo of the cloud-free part of the sky. |
| `--cloud-albedo X` | 0.361 | Albedo of the cloudy part. |

> **Clouds need a matching absorber.** The default optical depth of 1.8 was tuned for a planet
> with no clouds, so the gas already stands in for the clouds' greenhouse effect. Adding a cloud
> deck on top counts it twice. `--cloud-fraction 0.67` alone gives about 297 K; together with
> `--optical-depth 1.1329` it gives 286.8 K. The deck defaults were calibrated against
> satellite (CERES) cloud forcing.

### Greenhouse gases (grey model)

| Option | Default | What it does |
|---|---|---|
| `--optical-depth X` | 1.8 | Absorber loading, given as the column optical depth it produces at D = 2. Spread in proportion to air density. |
| `--optical-depth-scale X` | 1.0 | Multiplier on the dry absorber, for forcing experiments. Water vapour isn't scaled. |
| `--diffusivity X` | 2.0 | Two-stream diffusivity factor D. 2 is the value the Koenigsberger equation implies. |
| `--pressure-broadening N` | 0 | Distribute the absorber as ρ(p/p₀)ᴺ, keeping the column total. Higher N puts more of it near the ground. |
| `--co2-ppm X` | 285 | CO₂ concentration, ppm. |
| `--co2-reference-ppm X` | 285 | Concentration at which `--optical-depth` applies. |
| `--co2-fraction X` | 1.0 | Share of the dry absorber that is CO₂ at the reference concentration. Only this share changes with `--co2-ppm`. |
| `--co2-scenario A,B,…` | (none) | Also find the equilibrium at each concentration, and report forcing, warming and dT/dF for each step. |
| `--ch4-ppb X` | 700 | Methane, ppb. **Needs `--spectral`**; see section 6. |
| `--ch4-reference-ppb X` | — | Can't be set. The spectral calibration fixes methane's reference at 700 ppb. |

> **CO₂ runs need calibrating.** With `--co2-fraction 1`, the whole absorber is treated as CO₂,
> and doubling it forces about 54 W/m² instead of the accepted 3.7. Lower `--co2-fraction`,
> which leaves the base state alone, until a known forcing comes out right. Then read the
> temperature response. `--co2-fraction 0.06` gives 4.3 W/m² and 1.9 K for 285 → 570 ppm.

### Spectral window and continuum

Off unless both window edges are set.

| Option | Default | What it does |
|---|---|---|
| `--window-from-um X` | (none) | Short edge of a transparent window, µm. |
| `--window-to-um X` | (none) | Long edge, µm. Earth's water-vapour window is about 8–13 µm. |
| `--continuum-tau X` | 0 | Water-vapour continuum optical depth inside the window at 288.15 K. Needs `--wv-tau` above 0. |
| `--continuum-foreign X` | 0.5 | Share of the continuum from the foreign (pressure-broadened) term. The rest is the self term, which closes the window faster as the column warms. |

### Line structure (correlated-k)

| Option | Default | What it does |
|---|---|---|
| `--k-distribution SHAPE` | grey | `grey`, `lognormal` or `exponential`: how absorption is spread within the band. Grey overstates how opaque a real band is. |
| `--k-width X` | 0 | Spread of k within the band. 0 is grey; 1.5 is moderate. Setting it alone selects lognormal. |
| `--k-points N` | 16 | Quadrature points across the band. Each one is another pass of the flux solver, so more points run slower. |

### Water vapour

| Option | Default | What it does |
|---|---|---|
| `--wv-tau X` | 0 | Water-vapour optical depth at 288.15 K. It follows Clausius–Clapeyron on the near-surface air at every step, so it is a real feedback. |
| `--wv-scale-height-km X` | 2 | Scale height of the vapour, km. |

### Ozone heating

| Option | Default | What it does |
|---|---|---|
| `--ozone-fraction X` | 0 | Share of the air's solar absorption deposited in a stratospheric layer. About 0.3 gives a realistic temperature inversion. |
| `--ozone-altitude-km X` | 25 | Altitude of the heating peak, km. |
| `--ozone-width-km X` | 5 | Scale height of the layer, km. |

### Convection and surface fluxes

| Option | Default | What it does |
|---|---|---|
| `--convection MODE` | full | `none`: radiation only. `surface`: surface sensible heat only. `full`: surface heat plus the lapse-rate adjustment. |
| `--lapse-rate X` | 6.5 | Critical lapse rate for the adjustment, K/km. |
| `--wind X` | 3.0 | Surface wind speed, m/s. Sets the heat-transfer coefficient h_c = 5.8 + 4.1v. |
| `--moisture X` | 0 | Surface moisture, 0–1: 0 turns evaporation off, 1 is open water. Off by default because the calibration lets sensible heat stand in for both; turning it on cools the surface a lot. |
| `--humidity X` | 0.8 | Near-surface relative humidity, 0–1. Only used when `--moisture` is above 0. |

### Geometry

All off by default.

| Option | Default | What it does |
|---|---|---|
| `--spherical` | off | Spherical shells instead of flat slabs. |
| `--variable-gravity` | off | Gravity falls as 1/r², and the standard atmosphere is read on geopotential height. |
| `--toa-interception` | off | Intercept sunlight on the disc at the top of the atmosphere, with a slant path for rays near the edge. |
| `--planet-radius-km X` | 6371 | Planet radius for the three options above. |

### Time stepping

| Option | Default | What it does |
|---|---|---|
| `--surface-heat-capacity X` | 4.18e7 | Surface heat capacity, J/m²/K, about 10 m of water. Sets how long the march takes, not where it ends. |
| `--max-steps N` | 500000 | Iteration cap. Hitting it gives exit code 2. |

### Output and experiments

| Option | What it does |
|---|---|
| `--csv PATH` | Also write the full profile to a CSV file; see section 8. |
| `--compare-convection` | Also run all three convection modes and compare them. |
| `--sensitivity [F]` | Also run with the dry optical depth multiplied by F (default 2), and report forcing, warming and dT/dF. |
| `--grid-convergence` | Also re-run on a sequence of grids, halving the segment thickness each time, and report the order of convergence and the extrapolated surface temperature. |
| `--help`, `-h` | Print the built-in help. |

---

## 6. Spectral mode and methane

`--spectral` replaces the single grey absorber with 16 bands derived from HITRAN line data,
calibrated to the same 286.8 K base state. It's the only mode that has methane in it, so
`--ch4-ppb` works only with `--spectral`.

```powershell
climatecolumn --spectral --ch4-ppb 1900
```

That gives **287.18 K**: 0.38 K above the 700 ppb base of 286.80 K.

**What changes in this mode:**

- The run starts from the spectral calibration's own settings, not from the grey defaults. That
  means 30 segments and ozone heating at 0.3, among others. Other options apply only when you
  give them.
- Any cloud fraction above 0 switches to the absorber calibrated for the 0.67 deck. The cloudy
  and clear calibrations share the same base state.
- `--co2-ppm` and `--co2-scenario` scale CO₂ through each band's own CO₂ share. The scenario
  table shows `-` for dry τ, because the bands don't have one.
- The summary leaves out the grey model's absorber loading and column optical depth. Water
  vapour is shown as a multiple of its amount at 288.15 K.

**Options refused in spectral mode**, because they describe the grey absorber and would do
nothing: `--optical-depth`, `--optical-depth-scale`, `--sensitivity`, `--co2-fraction`,
`--co2-reference-ppm`, `--window-from-um`, `--window-to-um`, `--continuum-tau`,
`--continuum-foreign`, `--k-distribution`, `--k-width`, `--k-points`, `--wv-tau`,
`--pressure-broadening` and `--diffusivity`. Each one stops the run with exit code 1 and the
reason. It doesn't quietly do nothing.

**Speed.** A spectral run takes a few minutes rather than a fraction of a second. Each step
solves 16 bands, each with its own quadrature.

Checked results:

| Command | Result |
|---|---|
| `--spectral` | 286.804 K |
| `--spectral --ch4-ppb 1900` | 287.180 K |
| `--spectral --co2-scenario 285,570` | forcing 3.650 W/m², warming 2.598 K |
| `--spectral --cloud-fraction 0.67` | 286.801 K |

---

## 7. Experiments

**Compare convection modes.** `--compare-convection` runs `none`, `surface` and `full`, and
prints each one's surface temperature, outgoing longwave and lapse rate. Defaults give 290.97 K,
289.78 K and 286.80 K. Pure radiative equilibrium is warmest at the ground but leaves a large,
unstable jump between the ground and the air above it. Convection removes it.

**CO₂ scenarios.** `--co2-scenario 285,420,570` finds the equilibrium at each concentration and
reports the forcing, warming and dT/dF for each step. In the grey model, calibrate first with
`--co2-fraction` (section 5). In the spectral model, the calibration is already built in.

**Climate sensitivity.** `--sensitivity 2` doubles the dry optical depth and reports the forcing
and the warming. The ratio of the two is the model's sensitivity in K per W/m². This option
belongs to the grey model only.

**Grid convergence.** `--grid-convergence` re-runs on a sequence of grids, halving the segment
thickness each time, and reports how quickly the
surface temperature converges, with a Richardson-extrapolated value. Use it to check that a
change of `--segments` isn't moving your answer.

---

## 8. The CSV file

`--csv PATH` writes the profile in long format, one row per level, with this header:

```
level,index,z_m,p_Pa,mass_kg_m2,temperature_K,emission_coefficient_1_m,optical_thickness,
flux_up_W_m2,flux_down_W_m2,flux_net_up_W_m2,emission_solver_W_m2,emission_koenigsberger_W_m2,
absorbed_lw_W_m2,absorbed_sw_W_m2,lw_heating_K_day,net_heating_K_day
```

The `level` column says what each row is:

| level | Rows | Carries |
|---|---|---|
| `SEGMENT` | one per segment | temperature, emission, absorption, heating rates |
| `INTERFACE` | one per boundary between segments | fluxes |
| `INTERFACE_TOA` | the top | fluxes at the top of the atmosphere |
| `INTERFACE_SFC` | the bottom boundary | fluxes at the ground |
| `SURFACE` | one | the ground's own temperature |

Columns that don't apply to a row are left empty. Every row carries the altitude its quantity
belongs to. So, to plot temperature against height, filter to `SEGMENT` rows. To plot flux
against height, filter to `INTERFACE*` rows. Neither is offset by half a segment.

The repository's `.gitignore` ignores `*.csv`, so output written into the repository won't be
committed by accident.

---

## 9. The charts app

### 9.1 Opening it

Installed with setup, open **ClimateColumn Charts** from the Start menu. Otherwise run
`climatecolumn-charts.exe` from inside the repository folder (see [2.3](#23-standalone-programs)),
or `dotnet run --project src/ClimateColumn.Charts -c Release`. The window opens straight away.
The figures fill in once the model has run at every concentration, which takes a minute or two.
Until then, the status bar at the bottom says what it's computing.

Press **F1** in the window at any time to open this guide. It's built into the app and opens as
a formatted page in your web browser, in the app's current theme, so it works offline and
wherever the exe is copied.

### 9.2 The window

- **The toolbar** runs along the top; see 9.3.
- **The tabs** below it choose the chart: CO₂ response, Both gases, Methane, and Absorption bands.
- **The vertical profile** sits to the right of the chart. It's the temperature against height
  at one concentration, drawn over the 285 ppm baseline. It marks the convecting layer, the
  height where the column reaches the planet's emission temperature, and the ground separately
  from the air just above it.
- **The values grid** along the bottom has a row per concentration: dry τ, the model's forcing,
  the accepted 5.35 ln(C/C₀), surface temperature, the convecting top, and the height of the
  emission level.
- **The status bar** shows progress while the model runs, then a readout for the selected
  concentration: forcing against the accepted value, and the surface temperature.

### 9.3 The toolbar

| Control | What it does |
|---|---|
| **Chart ▾** | Choose a chart, the same as clicking its tab. **Vertical profile** in this menu shows or hides the profile pane. |
| **Save chart…** | Save the current tab's chart as a PNG, in the current theme. Greyed out until the chart has finished computing. |
| **Save profile…** | Save the vertical profile as a PNG. |
| **Show …** | Cycle what the CO₂ chart plots: radiative forcing, warming since 285 ppm, or absolute surface temperature. The button names the view it will switch *to*. |
| **Profile at** | Choose which concentration the profile shows, without using the chart. Useful when the window is narrow. |
| **Clouds: off/on** | Re-run every sweep with the calibrated cloud deck, or without it. Both configurations start from the same 286.8 K base state, so the difference between them is the clouds' doing. Takes as long as the first run. |
| **Wings to** | How far each spectral line's wings extend, in cm⁻¹: 100, 200, 400, 800 (the default) or 1600. **It affects the Absorption bands chart only.** The calibrated sweeps keep the shipped cutoff, because changing it would invalidate their calibration. |
| **Expand** | Give the chart the whole window, hiding the profile and the grid. Click again, double-click a chart, or press **Esc** to restore them. |
| **Hide values / Show values** | Hide or show the values grid. |
| **Light / Dark** | Switch theme. The window opens dark. Saved PNGs use whichever theme is showing; `--png` exports are light unless given `--dark`. |
| **Help ▾** | **User guide** opens this guide (also **F1**, from anywhere in the window). **About ClimateColumn…** shows the version, the licence, the HITRAN credit, and whether the HITRAN data was found. |

### 9.4 The charts

**CO₂ response.** Concentration from 285 to 1000 ppm along the bottom. Two configurations are
plotted: the bands derived from HITRAN, and the same bands with water vapour held fixed. The
gap between them is the water-vapour feedback. The forcing view also draws the accepted law
5.35 ln(C/C₀) as a dashed reference. That comparison borrows nothing from the model, because the
accepted law is itself a statement about forcing. The temperature views have no reference
curve: converting that law into a temperature would need the model's own sensitivity.

**Both gases.** CO₂ and methane rise together, following their historical ratio of about 9 ppb
of methane per ppm of CO₂, from 285 ppm / 700 ppb towards and beyond the present day.

**Methane.** Methane alone, from 700 to 3500 ppb, with present-day methane (about 1900 ppb)
called out.

**Absorption bands.** The infrared absorption spectrum of each gas, from the HITRAN line lists,
with the bands the model uses drawn over it. **Wings to** changes this chart.

### 9.5 Hover and pin

The chart and the profile are linked:

- **Hover** over a concentration on the chart, and the profile previews it. A readout box shows
  each configuration's value there.
- **Click** to pin that concentration, so you can move the pointer elsewhere without losing it.
  The **Profile at** box follows the pin, and setting the box moves the pin.

### 9.6 Exporting without the window

The charts app can render a PNG and exit, without opening a window. This is useful in scripts.

| Option | What it does |
|---|---|
| `--png PATH` | Render the CO₂ response chart to PATH. |
| `--profile-png PATH` | Render the vertical profile to PATH. |
| `--profile-ppm N` | Concentration for the profile (default 580). |
| `--clouds` | Use the cloudy configuration. |
| `--warming` | Plot warming since 285 ppm instead of forcing. |
| `--temperature` | Plot absolute surface temperature instead of forcing. |
| `--dark` | Use the dark theme. |
| `--width N`, `--height N` | Image size in pixels: 1100 × 700 for the chart, 620 × 820 for the profile. |
| `--hover PPM` | Draw the readout box at this concentration. |
| `--help` | Print these options. |

For example, a dark forcing chart:

```powershell
climatecolumn-charts --png co2-forcing.png --dark
```

An export runs the model at every concentration, so it takes as long as opening the window:
about a minute and a half.

---

## 10. Recipes

**Earth with clouds:**

```powershell
climatecolumn --cloud-fraction 0.67 --optical-depth 1.1329
```

**A stratosphere that warms with height:**

```powershell
climatecolumn --ozone-fraction 0.3
```

**Doubling CO₂, grey model, calibrated to the accepted forcing:**

```powershell
climatecolumn --co2-fraction 0.06 --co2-scenario 285,570
```

**Doubling CO₂ from real spectroscopy:**

```powershell
climatecolumn --spectral --co2-scenario 285,570
```

**Present-day CO₂ and methane together:**

```powershell
climatecolumn --spectral --co2-ppm 420 --ch4-ppb 1900
```

**Water-vapour feedback in the grey model.** Here `--wv-tau` adds vapour on top of the dry
absorber, so the base state warms too, to 291.3 K. The doubling then warms the surface 2.37 K,
against 1.86 K without the vapour, because the vapour grows as the air warms:

```powershell
climatecolumn --wv-tau 0.5 --co2-fraction 0.06 --co2-scenario 285,570
```

**A profile to plot elsewhere:**

```powershell
climatecolumn --csv profile.csv
```

**Is my grid fine enough?** At default settings, going from 80 to 160 segments moves the surface
temperature by 0.008 K:

```powershell
climatecolumn --segments 160 --grid-convergence
```

---

## 11. Troubleshooting

| Symptom | Cause and fix |
|---|---|
| An option seems to do nothing. | Unknown options are ignored without a warning. Check the spelling, and check the **Configuration** block of the output. |
| `methane exists only in the HITRAN spectral bands: add --spectral to use --ch4-ppb.` | The grey model has no methane. Add `--spectral`. |
| `--ch4-reference-ppb cannot be set` | The spectral calibration fixes methane's reference at 700 ppb. Leave the option out. |
| An option is refused in spectral mode. | It describes the grey absorber; see section 6. Leave it out, or drop `--spectral`. |
| HITRAN line lists not found, or "No HITRAN data". | Installed with setup: use **Download HITRAN data** in the Start menu. From the repository: run `pwsh scripts/fetch-hitran.ps1 -Molecule all`. If the data is there but still not found, the program is outside the repository with no `data\` folder beside it; see [2.3](#23-standalone-programs). |
| Clouds made the planet about 10 K too warm. | The default absorber already stands in for clouds. Add `--optical-depth 1.1329`; see [Clouds](#clouds). |
| A CO₂ doubling gives about 54 W/m². | The grey absorber is all CO₂ by default. Calibrate with `--co2-fraction`, for example 0.06. |
| Exit code 2, `converged : False`. | The run hit `--max-steps`. Raise it, or lower `--surface-heat-capacity` so the column settles in fewer steps. |
| A `--spectral` run seems stuck. | It's slow, not stuck: a few minutes is normal. |
| The charts app is blank for a while after opening. | The model is running at every concentration; the status bar shows which. A minute or two is normal, and the same again after **Clouds**. |
| Native AOT publish fails because it can't find the linker. | Put the Visual Studio Installer folder on `PATH` (section 2.3), and make sure the C++ build tools are installed. |
