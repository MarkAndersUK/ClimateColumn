// Builds the itch.io screenshot pages (1280x720 CSS px) from real model output.
// Called by render.ps1, which runs the model for these inputs first; run that, not this.
const fs = require('fs');
const path = require('path');
const dir = __dirname;
const W = 1280, H = 720;

const C = { // dataviz reference palette, dark-mode steps
  s1: '#338ced', s2: '#e76624', s3: '#00a888', s4: '#d28e05',
  bg: '#141414', card: '#1c1c1c', ink: '#efefef', ink2: '#9c9c9c',
  grid: '#2a2a2a', axis: '#555',
};

function readCsv(name) {
  const lines = fs.readFileSync(path.join(dir, name), 'utf8').trim().split(/\r?\n/);
  const head = lines[0].split(',');
  return lines.slice(1).map(l => {
    const c = l.split(','); const o = {};
    head.forEach((h, i) => { o[h] = c[i] === '' ? null : (isNaN(+c[i]) ? c[i] : +c[i]); });
    return o;
  });
}
const full = readCsv('profile.csv'), surf = readCsv('profile-surface.csv'), none = readCsv('profile-none.csv');
const segs = rows => rows.filter(r => r.level === 'SEGMENT').map(r => ({ z: r.z_m / 1000, T: r.temperature_K })).sort((a, b) => a.z - b.z);
const sfcT = rows => rows.find(r => r.level === 'SURFACE').temperature_K;
const ifc = rows => rows.filter(r => r.level.startsWith('INTERFACE')).map(r => ({ z: r.z_m / 1000, up: r.flux_up_W_m2, down: r.flux_down_W_m2 })).sort((a, b) => a.z - b.z);
const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');

// Generic vertical-profile chart: x = value, y = altitude.
function chart({ w, h, xr, yr, xstep, ystep, xlab, ylab, series, dots = [], notes = '' }) {
  const m = { l: 62, r: 20, t: 14, b: 52 };
  const pw = w - m.l - m.r, ph = h - m.t - m.b;
  const x = v => m.l + (v - xr[0]) / (xr[1] - xr[0]) * pw;
  const y = v => m.t + ph - (v - yr[0]) / (yr[1] - yr[0]) * ph;
  let s = `<svg width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">`;
  for (let v = xr[0]; v <= xr[1] + 1e-9; v += xstep)
    s += `<line x1="${x(v)}" x2="${x(v)}" y1="${m.t}" y2="${m.t + ph}" stroke="${C.grid}"/><text x="${x(v)}" y="${m.t + ph + 22}" text-anchor="middle" class="tick">${v}</text>`;
  for (let v = yr[0]; v <= yr[1] + 1e-9; v += ystep)
    s += `<line x1="${m.l}" x2="${m.l + pw}" y1="${y(v)}" y2="${y(v)}" stroke="${C.grid}"/><text x="${m.l - 10}" y="${y(v) + 5}" text-anchor="end" class="tick">${v}</text>`;
  s += `<line x1="${m.l}" x2="${m.l + pw}" y1="${m.t + ph}" y2="${m.t + ph}" stroke="${C.axis}"/>`;
  s += `<text x="${m.l + pw / 2}" y="${h - 6}" text-anchor="middle" class="axl">${xlab}</text>`;
  s += `<text transform="translate(16 ${m.t + ph / 2}) rotate(-90)" text-anchor="middle" class="axl">${ylab}</text>`;
  s += `<clipPath id="pc"><rect x="${m.l}" y="${m.t - 4}" width="${pw}" height="${ph + 8}"/></clipPath><g clip-path="url(#pc)">`;
  for (const se of [...series].reverse()) {
    const d = se.pts.map((p, j) => `${j ? 'L' : 'M'}${x(p.x).toFixed(1)},${y(p.y).toFixed(1)}`).join('');
    s += `<path d="${d}" fill="none" stroke="${se.color}" stroke-width="3" stroke-linejoin="round" ${se.dash ? `stroke-dasharray="${se.dash}"` : ''}/>`;
  }
  s += `</g>`;
  for (const dt of dots) s += `<circle cx="${x(dt.x)}" cy="${y(dt.y)}" r="7" fill="${dt.color}" stroke="${C.card}" stroke-width="3"/>`;
  return s + notes + `</svg>`;
}

function legend(items) {
  return `<div class="legend">${items.map(i => `<span><i style="background:${i.color}${i.dash ? ';background:repeating-linear-gradient(90deg,' + i.color + ' 0 6px,transparent 6px 10px)' : ''}"></i>${i.label}</span>`).join('')}</div>`;
}

function page(name, body) {
  const html = `<!DOCTYPE html><html><head><meta charset="utf-8"><style>
*{box-sizing:border-box}html,body{margin:0;width:${W}px;height:${H}px;overflow:hidden}
body{background:${C.bg};color:${C.ink};font-family:"Segoe UI",system-ui,sans-serif;padding:44px 56px;display:flex;flex-direction:column}
h1{font-size:36px;font-weight:650;margin:0;letter-spacing:-.01em}
.sub{color:${C.ink2};font-size:18px;margin:6px 0 22px}
.card{background:${C.card};border:1px solid #262626;border-radius:14px}
.tick{fill:${C.ink2};font-size:15px}.axl{fill:${C.ink2};font-size:16px}
.legend{display:flex;gap:28px;font-size:17px;margin:0 0 10px 4px}
.legend i{display:inline-block;width:26px;height:4px;border-radius:2px;vertical-align:middle;margin-right:10px}
.stat .k{color:${C.ink2};font-size:16px}.stat .v{font-size:40px;font-weight:600;letter-spacing:-.02em;margin-top:2px}
.stat .u{font-size:20px;color:${C.ink2};font-weight:400;margin-left:4px}
.mono{font-family:"Cascadia Mono",Consolas,monospace}
</style></head><body>${body}</body></html>`;
  fs.writeFileSync(path.join(dir, name + '.html'), html);
}

// Pull a few headline numbers from the real CLI output.
const out = fs.readFileSync(path.join(dir, 'run-output.txt'), 'utf8');
const num = re => +out.match(re)[1];
const Ts = num(/surface temperature\s*:\s*([\d.]+)/), gw = num(/greenhouse warming\s*:\s*([\d.]+)/);
const olr = num(/outgoing longwave \(TOA\)\s*:\s*([\d.]+)/), ztop = num(/convecting layer top\s*:\s*([\d.]+)/);
const steps = out.match(/steps \/ simulated time\s*:\s*(.+)/)[1].trim();

const modes = [
  { label: 'Full convection', color: C.s1, rows: full },
  { label: 'Surface heat only', color: C.s2, rows: surf },
  { label: 'Radiation only', color: C.s3, rows: none },
];

// 1 — hero: full-column temperature profile + headline stats
{
  const stats = [['Surface temperature', Ts.toFixed(1), 'K'], ['Greenhouse warming', '+' + gw.toFixed(1), 'K'],
    ['Outgoing longwave', olr.toFixed(1), 'W/m²'], ['Convecting layer', ztop.toFixed(2), 'km']];
  const ch = chart({ w: 760, h: 520, xr: [210, 300], yr: [0, 50], xstep: 15, ystep: 10,
    xlab: 'Temperature (K)', ylab: 'Altitude (km)',
    series: [{ color: C.s1, pts: segs(full).map(p => ({ x: p.T, y: p.z })) }],
    dots: [{ x: sfcT(full), y: 0, color: C.s1 }] });
  page('01-hero', `<h1>ClimateColumn</h1>
<div class="sub">A one-dimensional radiative–convective model of a column of atmosphere, run to equilibrium</div>
<div style="display:flex;gap:28px;flex:1">
 <div class="card" style="padding:18px 18px 8px">${ch}</div>
 <div style="display:flex;flex-direction:column;gap:16px;flex:1">
  ${stats.map(s => `<div class="card stat" style="padding:18px 24px;flex:1"><div class="k">${s[0]}</div><div class="v">${s[1]}<span class="u">${s[2]}</span></div></div>`).join('')}
 </div></div>`);
}

// 2 — terminal: the real summary printed by the CLI
{
  const lines = out.split(/\r?\n/);
  const start = lines.findIndex(l => l.startsWith('==='));
  const end = lines.findIndex(l => l.includes('converged'));
  const mid = lines.findIndex(l => l.startsWith('Result'));
  const cmp = lines.findIndex(l => l.startsWith('Convection comparison'));
  const hl = t => t.replace(/(surface temperature\s*:\s*)([\d.]+ K)/, `$1<b style="color:${C.s1}">$2</b>`)
    .replace(/(converged\s*:\s*)(True)/, `$1<b style="color:${C.s3}">$2</b>`);
  const left = lines.slice(start, mid).map(esc).join('\n');
  const right = hl(lines.slice(mid, end + 1).filter(l => !l.includes('sol-air')).map(esc).join('\n')) + '\n\n' + lines.slice(cmp, cmp + 5).map(esc).join('\n');
  const pre = 'class="mono" style="margin:0;font-size:12.9px;line-height:1.45;color:#d6d6d6;white-space:pre"';
  page('02-terminal', `<div class="card" style="flex:1;overflow:hidden;display:flex;flex-direction:column">
 <div style="padding:12px 18px;border-bottom:1px solid #262626;display:flex;gap:8px;align-items:center">
  <i style="width:12px;height:12px;border-radius:50%;background:#3a3a3a"></i><i style="width:12px;height:12px;border-radius:50%;background:#3a3a3a"></i><i style="width:12px;height:12px;border-radius:50%;background:#3a3a3a"></i>
  <span class="mono" style="color:${C.ink2};font-size:14px;margin-left:12px">ClimateColumn</span></div>
 <div style="padding:18px 26px"><pre ${pre}><span style="color:${C.ink2}">&gt;</span> climatecolumn --compare-convection</pre></div>
 <div style="display:flex;gap:40px;padding:0 26px"><pre ${pre}>${left}</pre><pre ${pre}>${right}</pre></div></div>`);
}

// 3 — convection comparison, lower troposphere
{
  const ch = chart({ w: 800, h: 520, xr: [240, 295], yr: [0, 12], xstep: 5, ystep: 2,
    xlab: 'Temperature (K)', ylab: 'Altitude (km)',
    series: modes.map(md => ({ color: md.color, pts: segs(md.rows).map(p => ({ x: p.T, y: p.z })) })),
    dots: [...modes].reverse().map(md => ({ x: sfcT(md.rows), y: 0, color: md.color })) });
  const rows = modes.map(md => `<tr><td><i style="display:inline-block;width:22px;height:4px;border-radius:2px;background:${md.color};vertical-align:middle;margin-right:10px"></i>${md.label}</td><td style="text-align:right">${sfcT(md.rows).toFixed(1)} K</td></tr>`).join('');
  page('03-convection', `<h1>Three convection modes, same sunlight</h1>
<div class="sub">Lowest 12 km of the column. Dots mark the surface; above 4 km the three profiles coincide.</div>
<div style="display:flex;gap:28px;flex:1">
 <div class="card" style="padding:18px 18px 8px">${ch}</div>
 <div class="card" style="flex:1;padding:24px 26px;font-size:18px">
  <div style="color:${C.ink2};font-size:16px;margin-bottom:14px">Surface temperature</div>
  <table style="width:100%;border-collapse:collapse;line-height:2.4">${rows}</table>
  <div style="color:${C.ink2};font-size:16px;line-height:1.5;margin-top:26px">Outgoing longwave is ${olr.toFixed(1)} W/m² in every mode: convection moves heat upward, it doesn't change what leaves the planet.</div>
 </div></div>`);
}

// 4 — longwave fluxes through the column
{
  const f = ifc(full);
  const ch = chart({ w: 1168, h: 470, xr: [0, 400], yr: [0, 50], xstep: 50, ystep: 10,
    xlab: 'Longwave flux (W/m²)', ylab: 'Altitude (km)',
    series: [{ color: C.s1, pts: f.map(p => ({ x: p.up, y: p.z })) },
             { color: C.s2, pts: f.map(p => ({ x: p.down, y: p.z })) },
             { color: C.ink2, dash: '6 5', pts: f.map(p => ({ x: p.up - p.down, y: p.z })) }] });
  page('04-fluxes', `<h1>Longwave radiation through the column</h1>
<div class="sub">Two-stream solution at equilibrium, full convection. Upward flux leaves the top at ${olr.toFixed(1)} W/m².</div>
${legend([{ label: 'Upward', color: C.s1 }, { label: 'Downward (back radiation)', color: C.s2 }, { label: 'Net upward', color: C.ink2, dash: 1 }])}
<div class="card" style="padding:14px 14px 4px;flex:1">${ch}</div>`);
}

// 5 — infrared absorption bands (existing figure from docs/)
{
  fs.copyFileSync(path.join(dir, '..', '..', '..', 'docs', 'ir-absorption-bands.svg'), path.join(dir, 'ir-absorption-bands.svg'));
  page('05-absorption', `<h1>Infrared absorption bands from HITRAN line data</h1>
<div class="sub">Band-averaged absorptivity of an Earth-like column, 100–2000 cm⁻¹, computed line by line</div>
<div class="card" style="flex:1;display:flex;align-items:center;justify-content:center;padding:10px">
 <div style="height:517px;overflow:hidden"><img src="ir-absorption-bands.svg" style="height:546px;display:block"></div></div>`);
}

console.log('built pages; Ts', Ts, 'gw', gw, 'olr', olr, 'steps', steps);
