using System.Globalization;
using System.Net;
using System.Text;

namespace SurfaceTokenomics.Core;

// Builds a self-contained, Surface AI Factory-branded HTML roadmap from the same
// workload catalog the app and engine use (workloads.json). Each workload is graded
// 1-5 on customer ROI and difficulty-to-implement; this plots them on an ROI x
// difficulty 2x2 and sequences them into delivery waves. No external resources, so
// the file opens anywhere and prints to PDF cleanly.
public static class RoadmapHtml
{
    private enum Quad { QuickWins, BigBets, FillIns, Defer }

    private static Quad Classify(Workload w)
    {
        bool roiHigh = w.Roi >= 4;
        bool diffHard = w.Difficulty >= 4;
        return roiHigh
            ? (diffHard ? Quad.BigBets : Quad.QuickWins)
            : (diffHard ? Quad.Defer : Quad.FillIns);
    }

    private static (string Key, string Title, string Sub, string Color, string Bg) Meta(Quad q) => q switch
    {
        Quad.QuickWins => ("quickwins", "Quick Wins", "High ROI \u00b7 low effort \u2014 start here", "#1E7A46", "#E2F1E8"),
        Quad.BigBets => ("bigbets", "Big Bets", "High ROI \u00b7 higher effort \u2014 fund deliberately", "#1B4D89", "#DCE6F4"),
        Quad.FillIns => ("fillins", "Fill-ins", "Lower ROI \u00b7 low effort \u2014 bundle opportunistically", "#B97C14", "#F6ECD6"),
        _ => ("defer", "Deprioritize / Keep Cloud", "Lower ROI \u00b7 higher effort \u2014 defer or leave in cloud", "#7A8089", "#ECEEF1"),
    };

    public static string Build(WorkloadLibrary lib, string? clientName = null, string? industry = null)
    {
        var items = lib.Library
            .Where(w => TokenomicsEngine.IsRelevant(w, industry ?? ""))
            .ToList();

        var byQuad = new Dictionary<Quad, List<Workload>>();
        foreach (Quad q in Enum.GetValues(typeof(Quad))) byQuad[q] = new List<Workload>();
        foreach (var w in items) byQuad[Classify(w)].Add(w);
        foreach (var q in byQuad.Keys.ToList())
            byQuad[q] = byQuad[q].OrderByDescending(w => w.Roi).ThenBy(w => w.Difficulty).ThenBy(w => w.Label).ToList();

        string who = string.IsNullOrWhiteSpace(clientName) ? "" : WebUtility.HtmlEncode(clientName) + " \u00b7 ";
        var sb = new StringBuilder();

        sb.Append(@"<!doctype html><html lang=""en""><head><meta charset=""utf-8"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1"">
<title>Surface AI Factory - Local AI Roadmap</title>
<style>
:root{--navy:#0A1F44;--green:#1E7A46;--blue:#1B4D89;--amber:#B97C14;--ink:#16213A;--muted:#6B7280;--line:#D9DCE3;--cream:#F7F4EF;}
*{box-sizing:border-box}
body{margin:0;background:var(--cream);color:var(--ink);font-family:'Segoe UI',system-ui,-apple-system,Arial,sans-serif;line-height:1.45}
.wrap{max-width:1040px;margin:0 auto;padding:28px 30px 60px}
header{display:flex;align-items:center;gap:14px;border-bottom:3px solid var(--navy);padding-bottom:14px;margin-bottom:8px}
.logo{width:42px;height:42px;border-radius:10px;background:var(--green);color:#fff;display:flex;align-items:center;justify-content:center;font-weight:700;font-size:16px}
h1{font-size:22px;margin:0;color:var(--navy)}
.sub{color:var(--muted);font-size:13px;margin-top:2px}
.lede{font-size:14px;color:#33405a;margin:16px 0 6px}
.method{font-size:12.5px;color:var(--muted);background:#fff;border:1px solid var(--line);border-radius:9px;padding:10px 13px;margin:10px 0 22px}
h2{font-size:15px;color:var(--navy);margin:26px 0 10px;text-transform:uppercase;letter-spacing:.04em}
.grid2{display:grid;grid-template-columns:1fr 1fr;gap:14px}
.card{background:#fff;border:1px solid var(--line);border-radius:12px;padding:14px 16px}
.card h3{margin:0;font-size:15px}
.card .csub{font-size:12px;color:var(--muted);margin:2px 0 10px}
.chip{display:inline-flex;align-items:center;gap:7px;background:#fff;border:1px solid var(--line);border-radius:999px;padding:5px 11px;margin:3px 4px 3px 0;font-size:12.5px}
.dot{width:8px;height:8px;border-radius:50%;display:inline-block}
.live{font-size:9.5px;font-weight:700;color:#2A7A2A;background:#E7F3E7;border-radius:5px;padding:1px 5px;letter-spacing:.03em}
.score{color:var(--muted);font-size:11px}
table{width:100%;border-collapse:collapse;font-size:12.5px;background:#fff;border:1px solid var(--line);border-radius:12px;overflow:hidden}
th,td{text-align:left;padding:8px 11px;border-bottom:1px solid var(--line)}
th{background:var(--navy);color:#fff;font-weight:600;font-size:11px;text-transform:uppercase;letter-spacing:.03em}
tr:last-child td{border-bottom:none}
.wave{font-weight:700}
.foot{margin-top:26px;font-size:11px;color:var(--muted);border-top:1px solid var(--line);padding-top:12px}
svg{display:block;max-width:100%;height:auto;background:#fff;border:1px solid var(--line);border-radius:12px}
@media print{body{background:#fff}.wrap{padding:0}}
</style></head><body><div class=""wrap"">");

        sb.Append($@"<header><div class=""logo"">SAF</div><div>
<h1>Local AI Roadmap</h1>
<div class=""sub"">{who}Surface AI Factory &#183; Unmetered Intelligence &#8212; sequencing on-device AI by value and effort</div>
</div></header>");

        sb.Append($@"<div class=""lede"">Every on-device workload graded on two axes &#8212; <b>customer ROI</b> and <b>difficulty to implement</b> &#8212; then placed on a 2&#215;2 so you can see where to start. <b>{items.Count}</b> workloads in view.</div>
<div class=""method"">Grades are 1&#8211;5 in <code>workloads.json</code> (owner-editable, live). Quadrants split at <b>ROI&#8201;&#8805;&#8201;4</b> (high value) and <b>difficulty&#8201;&#8805;&#8201;4</b> (higher effort). The dots are the same workloads as the calculator and the deck &#8212; one source, so this can never drift.</div>");

        // ---- 2x2 scatter (SVG) ----
        sb.Append(BuildScatter(items));

        // ---- quadrant cards ----
        sb.Append("<h2>The four plays</h2><div class=\"grid2\">");
        foreach (var q in new[] { Quad.QuickWins, Quad.BigBets, Quad.FillIns, Quad.Defer })
        {
            var m = Meta(q);
            sb.Append($@"<div class=""card"" style=""border-top:4px solid {m.Color}"">
<h3 style=""color:{m.Color}"">{WebUtility.HtmlEncode(m.Title)} <span class=""score"">({byQuad[q].Count})</span></h3>
<div class=""csub"">{WebUtility.HtmlEncode(m.Sub)}</div>");
            if (byQuad[q].Count == 0) sb.Append("<div class=\"csub\">\u2014 none in view \u2014</div>");
            foreach (var w in byQuad[q])
            {
                var leaf = WorkloadColor(w.Leaf);
                string live = string.Equals(w.Demo, "live", StringComparison.OrdinalIgnoreCase) ? "<span class=\"live\">LIVE</span>" : "";
                sb.Append($@"<span class=""chip""><span class=""dot"" style=""background:{leaf}""></span>{WebUtility.HtmlEncode(w.Label)} <span class=""score"">R{w.Roi}/D{w.Difficulty}</span> {live}</span>");
            }
            sb.Append("</div>");
        }
        sb.Append("</div>");

        // ---- delivery waves table ----
        sb.Append("<h2>Suggested delivery sequence</h2><table><thead><tr><th>Wave</th><th>Workload</th><th>Where it runs</th><th>ROI</th><th>Difficulty</th><th>Demo</th><th>Talk track</th></tr></thead><tbody>");
        var order = new[] { Quad.QuickWins, Quad.BigBets, Quad.FillIns, Quad.Defer };
        var waveName = new Dictionary<Quad, string> { [Quad.QuickWins] = "1 \u00b7 Quick Win", [Quad.BigBets] = "2 \u00b7 Big Bet", [Quad.FillIns] = "3 \u00b7 Fill-in", [Quad.Defer] = "4 \u00b7 Defer" };
        foreach (var q in order)
        {
            var m = Meta(q);
            foreach (var w in byQuad[q])
            {
                string live = string.Equals(w.Demo, "live", StringComparison.OrdinalIgnoreCase) ? "<span class=\"live\">LIVE</span>" : "<span class=\"score\">soon</span>";
                string track = string.IsNullOrWhiteSpace(w.DeckTrack) ? (w.DeckTitle ?? "") : w.DeckTrack;
                sb.Append($@"<tr><td class=""wave"" style=""color:{m.Color}"">{waveName[q]}</td>
<td><b>{WebUtility.HtmlEncode(w.Label)}</b><br><span class=""score"">{WebUtility.HtmlEncode(w.Dept)}</span></td>
<td>{WebUtility.HtmlEncode(PlacementLabel(w.Leaf))}</td>
<td>{w.Roi}</td><td>{w.Difficulty}</td><td>{live}</td>
<td class=""score"">{WebUtility.HtmlEncode(track)}</td></tr>");
            }
        }
        sb.Append("</tbody></table>");

        sb.Append($@"<div class=""foot"">Illustrative roadmap generated from the Surface Tokenomics workload catalog on {DateTime.Now:yyyy-MM-dd}. ROI and difficulty are working hypotheses for discussion, editable in the workloads spreadsheet &#8212; not commitments. Surface AI Factory &#183; Local + Hybrid AI.</div>");

        sb.Append("</div></body></html>");
        return sb.ToString();
    }

    private static string BuildScatter(List<Workload> items)
    {
        const double W = 760, H = 520, left = 78, right = 724, top = 34, bottom = 452;
        double plotW = right - left, plotH = bottom - top;
        string XInv(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        double XFor(double d) => left + ((d - 0.5) / 5.0) * plotW;
        double YFor(double r) => top + (1.0 - (r - 0.5) / 5.0) * plotH;
        double xMid = XFor(3.5), yMid = YFor(3.5);

        var sb = new StringBuilder();
        sb.Append($"<h2>ROI &#215; difficulty</h2><svg viewBox=\"0 0 {XInv(W)} {XInv(H)}\" role=\"img\" aria-label=\"ROI by difficulty 2x2 scatter\">");
        // quadrant tints
        sb.Append($"<rect x=\"{XInv(left)}\" y=\"{XInv(top)}\" width=\"{XInv(xMid - left)}\" height=\"{XInv(yMid - top)}\" fill=\"#E2F1E8\"/>");
        sb.Append($"<rect x=\"{XInv(xMid)}\" y=\"{XInv(top)}\" width=\"{XInv(right - xMid)}\" height=\"{XInv(yMid - top)}\" fill=\"#DCE6F4\"/>");
        sb.Append($"<rect x=\"{XInv(left)}\" y=\"{XInv(yMid)}\" width=\"{XInv(xMid - left)}\" height=\"{XInv(bottom - yMid)}\" fill=\"#F6ECD6\"/>");
        sb.Append($"<rect x=\"{XInv(xMid)}\" y=\"{XInv(yMid)}\" width=\"{XInv(right - xMid)}\" height=\"{XInv(bottom - yMid)}\" fill=\"#ECEEF1\"/>");
        // divider lines
        sb.Append($"<line x1=\"{XInv(xMid)}\" y1=\"{XInv(top)}\" x2=\"{XInv(xMid)}\" y2=\"{XInv(bottom)}\" stroke=\"#fff\" stroke-width=\"2\"/>");
        sb.Append($"<line x1=\"{XInv(left)}\" y1=\"{XInv(yMid)}\" x2=\"{XInv(right)}\" y2=\"{XInv(yMid)}\" stroke=\"#fff\" stroke-width=\"2\"/>");
        // quadrant captions
        sb.Append($"<text x=\"{XInv(left + 8)}\" y=\"{XInv(top + 18)}\" fill=\"#1E7A46\" font-size=\"12\" font-weight=\"700\" font-family=\"Segoe UI,Arial\">QUICK WINS</text>");
        sb.Append($"<text x=\"{XInv(right - 8)}\" y=\"{XInv(top + 18)}\" fill=\"#1B4D89\" font-size=\"12\" font-weight=\"700\" text-anchor=\"end\" font-family=\"Segoe UI,Arial\">BIG BETS</text>");
        sb.Append($"<text x=\"{XInv(left + 8)}\" y=\"{XInv(bottom - 8)}\" fill=\"#B97C14\" font-size=\"12\" font-weight=\"700\" font-family=\"Segoe UI,Arial\">FILL-INS</text>");
        sb.Append($"<text x=\"{XInv(right - 8)}\" y=\"{XInv(bottom - 8)}\" fill=\"#7A8089\" font-size=\"12\" font-weight=\"700\" text-anchor=\"end\" font-family=\"Segoe UI,Arial\">DEPRIORITIZE</text>");
        // axes ticks 1..5
        for (int t = 1; t <= 5; t++)
        {
            sb.Append($"<text x=\"{XInv(XFor(t))}\" y=\"{XInv(bottom + 18)}\" fill=\"#6B7280\" font-size=\"11\" text-anchor=\"middle\" font-family=\"Segoe UI,Arial\">{t}</text>");
            sb.Append($"<text x=\"{XInv(left - 14)}\" y=\"{XInv(YFor(t) + 4)}\" fill=\"#6B7280\" font-size=\"11\" text-anchor=\"middle\" font-family=\"Segoe UI,Arial\">{t}</text>");
        }
        sb.Append($"<text x=\"{XInv((left + right) / 2)}\" y=\"{XInv(H - 6)}\" fill=\"#16213A\" font-size=\"12\" font-weight=\"600\" text-anchor=\"middle\" font-family=\"Segoe UI,Arial\">Difficulty to implement \u2192</text>");
        sb.Append($"<text transform=\"translate(20,{XInv((top + bottom) / 2)}) rotate(-90)\" fill=\"#16213A\" font-size=\"12\" font-weight=\"600\" text-anchor=\"middle\" font-family=\"Segoe UI,Arial\">Customer ROI \u2192</text>");
        // dots (deterministic jitter so equal grades don't fully overlap)
        foreach (var w in items)
        {
            int seed = Math.Abs(StableHash(w.Id));
            double jx = ((seed % 1000) / 1000.0 - 0.5) * 0.28;
            double jy = (((seed / 1000) % 1000) / 1000.0 - 0.5) * 0.28;
            double cx = XFor(Math.Clamp(w.Difficulty + jx, 0.7, 5.3));
            double cy = YFor(Math.Clamp(w.Roi + jy, 0.7, 5.3));
            string col = Meta(Classify(w)).Color;
            sb.Append($"<circle cx=\"{XInv(cx)}\" cy=\"{XInv(cy)}\" r=\"6.5\" fill=\"{col}\" stroke=\"#fff\" stroke-width=\"1.5\"><title>{WebUtility.HtmlEncode(w.Label)} (ROI {w.Roi}, difficulty {w.Difficulty})</title></circle>");
        }
        sb.Append("</svg>");
        sb.Append("<div class=\"method\" style=\"margin-top:8px\">Each dot is a workload, coloured by where it runs (green on-device &#183; blue desktop GPU &#183; navy departmental &#183; amber cloud). Hover a dot for its name, or read the four plays below.</div>");
        return sb.ToString();
    }

    private static string Short(string s) => s.Length <= 26 ? s : s.Substring(0, 24) + "\u2026";

    private static int StableHash(string s)
    {
        unchecked
        {
            int h = 23;
            foreach (var c in s) h = h * 31 + c;
            return h;
        }
    }

    private static string WorkloadColor(string leaf) => leaf switch
    {
        "ondevice" => "#1E7A46",
        "desktop" => "#1B4D89",
        "departmental" => "#0A1F44",
        _ => "#B97C14",
    };

    private static string PlacementLabel(string leaf) => leaf switch
    {
        "ondevice" => "On-device NPU",
        "desktop" => "Desktop GPU",
        "departmental" => "Departmental edge",
        _ => "Cloud frontier",
    };
}
