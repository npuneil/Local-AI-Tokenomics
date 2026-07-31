using System.Globalization;
using System.Net;
using System.Text;

namespace SurfaceTokenomics.Core;

// Builds a self-contained, Surface AI Factory-branded "Local AI Sizing" (SCOPE) tool.
// It is the PRECURSOR to Tokenomics: before pricing anything, it answers "which Surface
// does each persona actually need to run their AI on-device?" The device physics come
// straight from ComputeForecaster (the same SCOPE engine Step 4 uses), so the sizing can
// never drift from the calculator. The page is interactive (pick a device, tick the
// workloads you run) but the ceilings and model sizes are engine-computed, not guessed.
public static class SizingHtml
{
    private static readonly string[] SurfaceOrder =
        { "snapdragon_x2", "pro_intel", "laptop_snapdragon", "panther_lake", "nvidia" };
    private static readonly string[] OnDeviceSizes = { "XS", "S", "M", "L", "XL", "XXL" };

    public static string Build(DataSpine data, ClientConfig? client = null)
    {
        var fc = new ComputeForecaster(data);
        var matrix = fc.HeadroomMatrix().ToDictionary(r => r.Device, r => r);
        string industry = client?.Industry ?? "";
        var workloads = data.Workloads.Library
            .Where(w => TokenomicsEngine.IsRelevant(w, industry))
            .ToList();

        // Surface tiers in capability/price order, each with engine-computed ceiling.
        var tiers = SurfaceOrder
            .Where(k => data.Silicon.Tiers.ContainsKey(k) && matrix.ContainsKey(k))
            .Select(k => (Key: k, Tier: data.Silicon.Tiers[k], Head: matrix[k]))
            .ToList();
        // The Surface RTX Spark Dev Box departmental edge tier (XXL) lives in its own slot.
        if (data.Silicon.DepartmentalEdge is { } box && matrix.ContainsKey("departmental_edge"))
            tiers.Add(("departmental_edge", box, matrix["departmental_edge"]));

        string who = string.IsNullOrWhiteSpace(client?.DisplayName) ? "" : WebUtility.HtmlEncode(client!.DisplayName) + " \u00b7 ";
        var sb = new StringBuilder();
        sb.Append(Head());
        sb.Append($@"<header><div class=""logo"">SAF</div><div>
<h1>Local AI Sizing &#183; SCOPE</h1>
<div class=""sub"">{who}Surface AI Factory &#183; Unmetered Intelligence &#8212; which Surface each persona needs to run AI on-device</div>
</div></header>");

        sb.Append($@"<div class=""lede"">Before we price anything, we size it. <b>SCOPE</b> (Surface Compute &amp; On-device Placement Estimator) reads each Surface&#8217;s real silicon and works out the largest local AI model it can run &#8212; its <b>t-shirt ceiling</b> &#8212; then matches your workloads to it. This is the precursor to the Tokenomics calculator: it tells you <b>which device each persona needs</b>, so the dollars that follow are grounded in what actually runs locally.</div>
<div class=""method"">The physics that bind on a Surface (not datasheet peaks): <b>prefill</b> is compute-bound (accelerator TOPS), <b>decode</b> is bandwidth-bound (one weight pass per token, GB/s), <b>fit</b> is capacity-bound (quantized weights + KV cache must fit RAM). Interactive sizes (XS&#8211;M) must clear a chat-latency floor; the heavy NVIDIA tiers (L / XL / XXL) are agentic and gated by memory fit. Numbers are engine-computed &#8212; identical to Step 4 of the calculator.</div>");

        sb.Append(DeviceMatrix(tiers));
        sb.Append(PersonaRecs(data, fc, tiers, workloads, client));
        sb.Append(RamGrid(data, fc));
        sb.Append(PersonaGuidance(data));
        sb.Append(Interactive(data, fc, tiers, workloads));
        sb.Append(SizeLegend(data));

        sb.Append($@"<div class=""foot"">SCOPE &#8212; Surface Compute &amp; On-device Placement Estimator. {WebUtility.HtmlEncode(fc.ScopeStamp)}<br>
Snapdragon (QNN / Hexagon NPU) and Intel (OpenVINO NPU + iGPU) are co-equal on-device targets. NVIDIA is the heavy local tier: <b>XL</b> on an unpriced RTX laptop concept tier, <b>XXL</b> on the pre-release Surface RTX Spark Dev Box departmental edge. Microsoft documents the 100W thermal envelope, developer preload, Secured-core posture, and FCC authorization caveat; deeper compute/memory values remain SCOPE planning assumptions until final specs publish.</div>");
        sb.Append("</div></body></html>");
        return sb.ToString();
    }

    // ---- device headroom matrix -------------------------------------------
    private static string DeviceMatrix(List<(string Key, SiliconTier Tier, DeviceHeadroom Head)> tiers)
    {
        var sb = new StringBuilder();
        sb.Append("<h2>Device headroom &#8212; what each Surface can run locally</h2>");
        sb.Append(@"<table><thead><tr><th>Surface &#215; silicon</th><th>RAM</th><th>NPU/GPU</th>");
        foreach (var s in OnDeviceSizes) sb.Append($"<th class=\"num\">{s}</th>");
        sb.Append("<th>Local ceiling</th></tr></thead><tbody>");
        foreach (var (key, tier, head) in tiers)
        {
            string price = tier.DevicePrice is double p
                ? "$" + p.ToString("#,0", CultureInfo.InvariantCulture)
                : "unpriced";
            sb.Append($@"<tr><td><b>{WebUtility.HtmlEncode(tier.Device)}</b> &#183; {WebUtility.HtmlEncode(tier.Silicon)}<div class=""cell-sub"">{price} &#183; {tier.Tops:0} TOPS &#183; {tier.MemBandwidthGbps:0} GB/s</div></td>");
            sb.Append($"<td class=\"num\">{tier.MemoryGb:0} GB</td>");
            sb.Append($"<td>{WebUtility.HtmlEncode(tier.Accelerator)}</td>");
            foreach (var s in OnDeviceSizes)
            {
                var sh = head.Sizes.FirstOrDefault(x => x.Size == s);
                if (sh is { Hostable: true })
                    sb.Append($"<td class=\"num yes\">&#10003;<div class=\"cell-sub\">{sh.DecodeTokS:0} tok/s</div></td>");
                else
                    sb.Append("<td class=\"num no\">&#8212;</td>");
            }
            sb.Append($"<td>{Badge(head.Ceiling)}</td></tr>");
        }
        sb.Append("</tbody></table>");
        sb.Append("<div class=\"note\">&#10003; = the Surface runs that size locally (decode tok/s shown). XS&#8211;M must clear an interactive-chat floor (&#8805;10 tok/s); L / XL / XXL are agentic tiers gated by whether the model fits in memory, so they run at batch speeds. A dash means it does not fit or is too slow, so that work routes to a heavier Surface or the cloud.</div>");
        return sb.ToString();
    }

    // ---- per-persona device recommendation --------------------------------
    private static string PersonaRecs(DataSpine data, ComputeForecaster fc,
        List<(string Key, SiliconTier Tier, DeviceHeadroom Head)> tiers,
        List<Workload> workloads, ClientConfig? client)
    {
        // Rows come from the client fleet when present, else the persona library.
        var rows = new List<(string Label, string PersonaKey, string? AssignedSilicon)>();
        if (client is { Fleet.Count: > 0 })
            foreach (var f in client.Fleet)
                rows.Add((string.IsNullOrWhiteSpace(f.Label) ? f.Persona : f.Label!, f.Persona, f.Silicon));
        else
            foreach (var kv in data.Personas.Library)
                rows.Add((kv.Value.Label, kv.Key, kv.Value.DefaultSilicon));

        var sb = new StringBuilder();
        sb.Append("<h2>Device recommendation by persona</h2>");
        sb.Append($@"<div class=""note"">For each persona we take the heaviest <b>on-device</b> workload they run, then show the smallest Surface that runs <b>all of it</b> locally. A lighter Surface still runs the routine share on-device and routes only the heaviest queries to an on-prem box (the hybrid in Local + Hybrid AI). Work that is inherently heavier &#8212; an <span class=""leaf desktop"">M desktop</span>, <span class=""leaf departmental"">L departmental</span> or <span class=""leaf cloud"">cloud</span> model &#8212; routes off the device by design.</div>");
        sb.Append(@"<table><thead><tr><th>Persona</th><th>Heaviest on-device</th><th>Runs all local on</th>");
        if (client is { Fleet.Count: > 0 }) sb.Append("<th>Assigned</th><th>Fit</th>");
        sb.Append("<th>Routes off-device</th></tr></thead><tbody>");

        foreach (var (label, pkey, assigned) in rows)
        {
            var mine = workloads.Where(w => w.Personas.Contains(pkey)).ToList();
            // Split by canonical placement (leaf): on-device-leaf workloads set the
            // device ceiling the persona needs; everything else routes off by design.
            string? need = null;
            var escalate = new List<Workload>();
            foreach (var w in mine)
            {
                if (string.Equals(w.Leaf, "ondevice", StringComparison.OrdinalIgnoreCase))
                {
                    var ms = ComputeForecaster.MaxSize(w);
                    if (need == null || ComputeForecaster.SizeIdx(ms) > ComputeForecaster.SizeIdx(need)) need = ms;
                }
                else escalate.Add(w);
            }
            need ??= "XS";
            var rec = SmallestDeviceFor(tiers, need);
            string recCell = rec.HasValue
                ? $"{WebUtility.HtmlEncode(rec.Value.Tier.Device)} &#183; {WebUtility.HtmlEncode(rec.Value.Tier.Silicon)}"
                : "&#8212;";

            sb.Append($"<tr><td><b>{WebUtility.HtmlEncode(label)}</b></td>");
            sb.Append($"<td>{Badge(need)} <span class=\"cell-sub\">{WebUtility.HtmlEncode(SizeExample(data, need))}</span></td>");
            sb.Append($"<td>{recCell}</td>");

            if (client is { Fleet.Count: > 0 })
            {
                var at = assigned != null && data.Silicon.Tiers.TryGetValue(assigned, out var t) ? t : null;
                string assignedCell = at != null ? $"{WebUtility.HtmlEncode(at.Device)} &#183; {WebUtility.HtmlEncode(at.Silicon)}" : "&#8212;";
                sb.Append($"<td>{assignedCell}</td>");
                sb.Append($"<td>{FitFlag(tiers, assigned, need)}</td>");
            }

            if (escalate.Count == 0) sb.Append("<td class=\"cell-sub\">&#8212;</td>");
            else
            {
                sb.Append("<td>");
                foreach (var w in escalate.OrderByDescending(x => ComputeForecaster.SizeIdx(ComputeForecaster.MaxSize(x))))
                    sb.Append($"<span class=\"leaf {LeafClass(w.Leaf)}\">{WebUtility.HtmlEncode(w.Label)}</span> ");
                sb.Append("</td>");
            }
            sb.Append("</tr>");
        }
        sb.Append("</tbody></table>");
        return sb.ToString();
    }

    // ---- interactive workload checklist (engine-fed sizes) ----------------
    private static string Interactive(DataSpine data, ComputeForecaster fc,
        List<(string Key, SiliconTier Tier, DeviceHeadroom Head)> tiers, List<Workload> workloads)
    {
        // Emit workloads + device ceilings as JSON; JS does the fit comparison only.
        string SizeI(string sz) => ComputeForecaster.SizeIdx(sz).ToString(CultureInfo.InvariantCulture);
        var wj = new StringBuilder("[");
        for (int i = 0; i < workloads.Count; i++)
        {
            var w = workloads[i];
            var ms = ComputeForecaster.MaxSize(w);
            wj.Append('{')
              .Append($"\"id\":\"{Js(w.Id)}\",\"label\":\"{Js(w.Label)}\",\"size\":\"{Js(w.Size)}\",")
              .Append($"\"idx\":{SizeI(ms)},\"leaf\":\"{Js(w.Leaf)}\"")
              .Append('}');
            if (i < workloads.Count - 1) wj.Append(',');
        }
        wj.Append(']');

        var dj = new StringBuilder("[");
        for (int i = 0; i < tiers.Count; i++)
        {
            var (key, tier, head) = tiers[i];
            int cidx = ComputeForecaster.SizeIdx(head.Ceiling ?? "XS");
            dj.Append('{')
              .Append($"\"key\":\"{Js(key)}\",\"label\":\"{Js(tier.Device + " \u00b7 " + tier.Silicon)}\",\"ceilingIdx\":{cidx},\"ceiling\":\"{Js(head.Ceiling ?? "")}\"")
              .Append('}');
            if (i < tiers.Count - 1) dj.Append(',');
        }
        dj.Append(']');

        var sb = new StringBuilder();
        sb.Append("<h2>Try it &#8212; tick the workloads you run</h2>");
        sb.Append(@"<div class=""note"">Pick a Surface, then check the AI workloads you run today or plan to. SCOPE tallies how many land <b>on the device</b> at that Surface&#8217;s ceiling versus what routes to an on-prem box or the cloud. Sizes are engine-computed, so this matches the calculator exactly.</div>");
        sb.Append(@"<div class=""ix"">
<div class=""ix-controls"">
<label for=""devsel"">Surface device:</label>
<select id=""devsel""></select>
<span id=""ceilnote"" class=""cell-sub""></span>
</div>
<div id=""wllist"" class=""ix-list""></div>
<div class=""ix-summary"">
<div class=""stat""><div class=""stat-v"" id=""localPct"">&#8212;</div><div class=""stat-l"">of selected run on-device</div></div>
<div class=""stat""><div class=""stat-v"" id=""localN"">0</div><div class=""stat-l"">on the Surface</div></div>
<div class=""stat""><div class=""stat-v"" id=""offN"">0</div><div class=""stat-l"">route off-device</div></div>
</div>
</div>");
        sb.Append($@"<script>
const WL={wj};
const DEVS={dj};
const SIZES=['XS','S','M','L','XL'];
const sel=document.getElementById('devsel');
DEVS.forEach((d,i)=>{{const o=document.createElement('option');o.value=i;o.textContent=d.label+'  (ceiling '+d.ceiling+')';sel.appendChild(o);}});
const list=document.getElementById('wllist');
const checked={{}};
WL.forEach(w=>{{checked[w.id]=false;
  const row=document.createElement('label');row.className='wl';
  row.innerHTML='<input type=""checkbox"" data-id=""'+w.id+'""> <span class=""wl-name"">'+w.label+'</span> <span class=""wl-size"">'+w.size+'</span>';
  list.appendChild(row);}});
function render(){{
  const dev=DEVS[+sel.value];
  document.getElementById('ceilnote').textContent='hosts up to '+dev.ceiling+' locally';
  let on=0,off=0,tot=0;
  WL.forEach(w=>{{
    if(!checked[w.id])return; tot++;
    const fits=(w.leaf==='ondevice')&&(w.idx<=dev.ceilingIdx);
    if(fits)on++; else off++;
    const el=document.querySelector('[data-id=""'+w.id+'""]').closest('.wl');
    el.classList.toggle('on',fits); el.classList.toggle('off',!fits);
  }});
  document.querySelectorAll('.wl').forEach(el=>{{const c=el.querySelector('input');if(!c.checked){{el.classList.remove('on');el.classList.remove('off');}}}});
  document.getElementById('localN').textContent=on;
  document.getElementById('offN').textContent=off;
  document.getElementById('localPct').textContent=tot?Math.round(on/tot*100)+'%':'&#8212;';
  document.getElementById('localPct').innerHTML=tot?Math.round(on/tot*100)+'%':'&#8212;';
}}
list.addEventListener('change',e=>{{const id=e.target.getAttribute('data-id');if(id)checked[id]=e.target.checked;render();}});
sel.addEventListener('change',render);
render();
</script>");
        return sb.ToString();
    }

    // ---- RAM x model-size fit-quality grid (Cowork comfort lens) ----------
    private static string RamGrid(DataSpine data, ComputeForecaster fc)
    {
        var rams = data.Silicon.RamOptionsGb.Count > 0
            ? data.Silicon.RamOptionsGb : new List<int> { 8, 16, 32, 64 };
        var sizes = new[] { "XS", "S", "M", "L", "XL" };
        var sb = new StringBuilder();
        sb.Append("<h2>RAM &#215; model size &#8212; fit comfort</h2>");
        sb.Append(@"<div class=""note"">RAM is a configurable choice on Snapdragon and Intel Surface devices, and it drives both what FITS and how comfortably. Bands below are <b>Copilot Cowork field guidance</b> (directional, not a hardware spec): a ~14B model reads <span class=""band tight"">Tight</span> at 16&#160;GB, <span class=""band sweet"">Sweet spot</span> at 32&#160;GB, <span class=""band excellent"">Excellent</span> at 64&#160;GB. A 16&#160;GB Surface Pro tops out at <b>S</b>; a 32&#160;GB+ Surface Laptop reaches <b>M</b> (14-20B) on-device at an agentic pace &#8212; RAM is the lever from S to M. Heavy tiers (L/XL/XXL) are the NVIDIA story.</div>");
        sb.Append("<table><thead><tr><th>RAM</th>");
        foreach (var s in sizes) sb.Append($"<th class=\"num\">{s}<div class=\"cell-sub\">{WebUtility.HtmlEncode(SizeExample(data, s))}</div></th>");
        sb.Append("</tr></thead><tbody>");
        foreach (var ram in rams)
        {
            sb.Append($"<tr><td><b>{ram} GB</b></td>");
            foreach (var s in sizes) sb.Append($"<td class=\"num\">{BandCell(fc.Band(ram, s))}</td>");
            sb.Append("</tr>");
        }
        sb.Append("</tbody></table>");
        sb.Append("<div class=\"note\">Snapdragon and Intel Surface devices are available at 8 / 16 / 32 / 64&#160;GB; more RAM lifts the comfort band and the price. The unpriced RTX laptop concept tier and pre-release Surface RTX Spark Dev Box departmental edge tier are the heavy local tiers; their unpriced NVIDIA sizing values are assumptions pending final Microsoft specs.</div>");
        return sb.ToString();
    }

    private static string BandCell(FitBand b) => b switch
    {
        FitBand.Excellent => "<span class=\"band excellent\">Excellent</span>",
        FitBand.Sweet => "<span class=\"band sweet\">Sweet spot</span>",
        FitBand.Tight => "<span class=\"band tight\">Tight</span>",
        _ => "<span class=\"band wont\">&#8212;</span>",
    };

    // ---- persona -> recommended model size (Cowork field guidance) --------
    private static string PersonaGuidance(DataSpine data)
    {
        var g = data.Personas.SizeGuidance;
        if (g is null || g.Rows.Count == 0) return "";
        var sb = new StringBuilder();
        sb.Append("<h2>Recommended model size by persona</h2>");
        sb.Append($@"<div class=""note"">{WebUtility.HtmlEncode(g.Note)}</div>");
        sb.Append("<table><thead><tr><th>Persona</th><th>Recommended model</th><th>T-shirt size</th><th>Comfortable at</th></tr></thead><tbody>");
        foreach (var r in g.Rows)
        {
            string ex = string.IsNullOrWhiteSpace(r.Examples) ? "" : $" <span class=\"cell-sub\">({WebUtility.HtmlEncode(r.Examples)})</span>";
            sb.Append($"<tr><td><b>{WebUtility.HtmlEncode(r.Persona)}</b></td>" +
                      $"<td>{WebUtility.HtmlEncode(r.Params)}{ex}</td>" +
                      $"<td>{Badge(r.Size)}</td>" +
                      $"<td>{r.ComfortableRamGb} GB{(r.Size is "XL" or "XXL" ? " &#183; NVIDIA" : "")}</td></tr>");
        }
        sb.Append("</tbody></table>");
        return sb.ToString();
    }

    // ---- t-shirt legend ---------------------------------------------------
    private static string SizeLegend(DataSpine data)
    {
        var sb = new StringBuilder();
        sb.Append("<h2>T-shirt sizes &#8212; where each model runs</h2>");
        sb.Append("<table><thead><tr><th>Size</th><th>Model class</th><th>Runs</th><th>Example work</th></tr></thead><tbody>");
        foreach (var s in new[] { "XS", "S", "M", "L", "XL", "XXL" })
        {
            if (!data.Models.Sizes.TryGetValue(s, out var m)) continue;
            sb.Append($"<tr><td>{Badge(s)}</td><td>{WebUtility.HtmlEncode(m.ModelClass)}</td>" +
                      $"<td>{WebUtility.HtmlEncode(PlacementLabel(m.Placement))}</td>" +
                      $"<td class=\"cell-sub\">{WebUtility.HtmlEncode(m.Example)}</td></tr>");
        }
        sb.Append("</tbody></table>");
        return sb.ToString();
    }

    // ---- helpers ----------------------------------------------------------
    private static (string Key, SiliconTier Tier, DeviceHeadroom Head)? SmallestDeviceFor(
        List<(string Key, SiliconTier Tier, DeviceHeadroom Head)> tiers, string size)
    {
        int need = ComputeForecaster.SizeIdx(size);
        // priced devices first (ascending), unpriced last — smallest capable wins.
        foreach (var t in tiers.OrderBy(t => t.Tier.DevicePrice ?? double.MaxValue))
            if (ComputeForecaster.SizeIdx(t.Head.Ceiling ?? "XS") >= need) return t;
        return null;
    }

    private static string FitFlag(List<(string Key, SiliconTier Tier, DeviceHeadroom Head)> tiers,
        string? assignedKey, string need)
    {
        if (assignedKey == null) return "<span class=\"flag ok\">&#10003;</span>";
        var at = tiers.FirstOrDefault(t => t.Key == assignedKey);
        if (at.Head == null) return "<span class=\"cell-sub\">&#8212;</span>";
        int have = ComputeForecaster.SizeIdx(at.Head.Ceiling ?? "XS");
        int want = ComputeForecaster.SizeIdx(need);
        if (have >= want) return "<span class=\"flag ok\" title=\"runs all their on-device work locally\">&#10003; covers</span>";
        return "<span class=\"flag hybrid\" title=\"runs the routine share locally; heaviest on-device queries route to an on-prem box\">hybrid</span>";
    }

    private static string Badge(string? size)
    {
        if (string.IsNullOrEmpty(size)) return "<span class=\"cell-sub\">&#8212;</span>";
        var c = size switch
        {
            "XS" => "#1E7A46", "S" => "#2E6CA4", "M" => "#1B4D89", "L" => "#7A4E12",
            "XL" => "#8A2BC0", "XXL" => "#6A1B9A", _ => "#7A2E2E",
        };
        return $"<span class=\"tag\" style=\"background:{c}\">{size}</span>";
    }

    private static string LeafClass(string leaf) => leaf.ToLowerInvariant() switch
    {
        "ondevice" => "ondevice", "desktop" => "desktop", "departmental" => "departmental", _ => "cloud",
    };

    private static string PlacementLabel(string p) => p switch
    {
        "on_device" => "On the Surface (NPU/GPU)",
        "on_prem_desktop" => "RTX laptop concept (NVIDIA), local",
        "on_prem_departmental" => "Surface RTX Spark Dev Box departmental edge",
        _ => "Cloud frontier",
    };

    private static string SizeExample(DataSpine data, string size)
        => data.Models.Sizes.TryGetValue(size, out var m) ? m.ModelClass : "";

    private static string Js(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");

    private static string Head() => @"<!doctype html><html lang=""en""><head><meta charset=""utf-8"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1"">
<title>Surface AI Factory - Local AI Sizing (SCOPE)</title>
<style>
:root{--navy:#0A1F44;--green:#1E7A46;--blue:#1B4D89;--amber:#B97C14;--ink:#16213A;--muted:#5D6675;--line:#D9DCE3;--cream:#F7F4EF;}
*{box-sizing:border-box}
body{margin:0;background:var(--cream);color:var(--ink);font-family:'Segoe UI',system-ui,-apple-system,Arial,sans-serif;line-height:1.45}
.wrap{max-width:1060px;margin:0 auto;padding:28px 30px 60px}
header{display:flex;align-items:center;gap:14px;border-bottom:3px solid var(--navy);padding-bottom:14px;margin-bottom:8px}
.logo{width:42px;height:42px;border-radius:10px;background:var(--green);color:#fff;display:flex;align-items:center;justify-content:center;font-weight:700;font-size:16px}
h1{font-size:22px;margin:0;color:var(--navy)}
.sub{color:var(--muted);font-size:13px;margin-top:2px}
.lede{font-size:14px;color:#2c3852;margin:16px 0 6px}
.method{font-size:12.5px;color:#41485a;background:#fff;border:1px solid var(--line);border-radius:9px;padding:10px 13px;margin:10px 0 22px}
h2{font-size:15px;color:var(--navy);margin:28px 0 10px;text-transform:uppercase;letter-spacing:.04em}
table{width:100%;border-collapse:collapse;font-size:12.5px;background:#fff;border:1px solid var(--line);border-radius:12px;overflow:hidden}
th,td{text-align:left;padding:8px 11px;border-bottom:1px solid var(--line);vertical-align:top}
th{background:var(--navy);color:#fff;font-weight:600;font-size:11px;text-transform:uppercase;letter-spacing:.03em}
th.num,td.num{text-align:center}
tr:last-child td{border-bottom:none}
td.yes{color:var(--green);font-weight:700}
td.no{color:#b0b6c0}
.cell-sub{font-size:10.5px;color:var(--muted);font-weight:400;margin-top:2px}
.note{font-size:12px;color:#41485a;margin:9px 0 2px}
.tag{display:inline-block;color:#fff;font-weight:700;font-size:11px;border-radius:5px;padding:1px 7px;letter-spacing:.02em}
.leaf{display:inline-block;font-size:10.5px;border-radius:5px;padding:1px 6px;margin:1px 2px 1px 0;border:1px solid}
.leaf.ondevice{color:#1E7A46;border-color:#B7DCC5;background:#EAF3EE}
.leaf.desktop{color:#1B4D89;border-color:#BBD0E8;background:#E7EEF7}
.leaf.departmental{color:#7A4E12;border-color:#E4CE9F;background:#F6EEDD}
.leaf.cloud{color:#7A2E2E;border-color:#E0BEBE;background:#F6E9E9}
.flag{font-weight:700;font-size:11.5px}
.flag.ok{color:var(--green)}
.flag.hybrid{color:var(--amber)}
.band{display:inline-block;font-weight:700;font-size:11px;border-radius:5px;padding:2px 8px;min-width:74px;text-align:center}
.band.wont{color:#8a9099;background:#eef0f2}
.band.tight{color:#8a5a00;background:#F7ECD3}
.band.sweet{color:#1E7A46;background:#E4F1E9}
.band.excellent{color:#12603A;background:#CBE8D6}
.ix{background:#fff;border:1px solid var(--line);border-radius:12px;padding:16px 18px;margin-top:6px}
.ix-controls{display:flex;align-items:center;gap:10px;flex-wrap:wrap;margin-bottom:12px}
.ix-controls label{font-weight:600;font-size:13px}
select{font-size:13px;padding:6px 10px;border:1px solid var(--line);border-radius:8px;background:#fff;color:var(--ink)}
.ix-list{display:grid;grid-template-columns:1fr 1fr;gap:6px 18px}
.wl{display:flex;align-items:center;gap:8px;font-size:13px;padding:5px 8px;border-radius:7px;border:1px solid transparent}
.wl-size{margin-left:auto;font-size:10.5px;color:var(--muted);font-weight:600}
.wl.on{background:#EAF3EE;border-color:#B7DCC5}
.wl.on .wl-size{color:var(--green)}
.wl.off{background:#F6EEDD;border-color:#E4CE9F}
.wl.off .wl-size{color:var(--amber)}
.ix-summary{display:flex;gap:26px;margin-top:16px;padding-top:14px;border-top:1px solid var(--line)}
.stat-v{font-size:26px;font-weight:700;color:var(--navy)}
.stat-l{font-size:11px;color:var(--muted)}
.foot{margin-top:26px;font-size:11px;color:var(--muted);border-top:1px solid var(--line);padding-top:12px}
@media print{body{background:#fff}.wrap{padding:0}.ix-controls select{border:none}}
</style></head><body><div class=""wrap"">";
}
