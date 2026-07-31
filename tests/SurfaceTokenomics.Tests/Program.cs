using SurfaceTokenomics.Core;

// Golden-number parity harness: the C# engine MUST reproduce the Python golden
// numbers (test_engine.py) so the WinUI app and the original calculator agree.
// Exit 0 = parity holds.

int fails = 0;
void Check(bool cond, string msg)
{
    if (!cond) { Console.WriteLine($"  FAIL: {msg}"); fails++; }
}
bool Approx(double a, double b, double tol = 2.0) => Math.Abs(a - b) <= tol;

var data = DataSpine.Load();
var eng = new TokenomicsEngine(data);

Console.WriteLine("Clients discovered: " + string.Join(", ", data.ListClients()));

// ---- Contoso golden numbers (legacy industrial firm) ----------------------
var bh = eng.ScenarioFromClient(data.LoadClient("contoso"));
var bd = eng.Run(bh, data.LoadClient("contoso"));
var bs = bd.Summary;
Console.WriteLine($"\nContoso: fleet={bs.FleetSize} capex={bs.CapexTotal:N0} " +
                  $"net={bs.Net3yrVsOptimized:N0} payback={bs.PaybackMonthsVsOptimized} " +
                  $"breakeven={bd.BreakEvenTasksPerUserDay}");
Check(bs.FleetSize == 20000, $"Contoso fleet_size {bs.FleetSize} != 20000");
// 3,200 Surface Laptop (Intel) seats x $600 premium over the Surface Pro (Snapdragon) baseline = $1,920,000; NVIDIA unpriced.
Check(Approx(bs.CapexTotal, 1920000.0), $"Contoso capex {bs.CapexTotal} != 1920000");
Check(bs.PendingPricingSeats == 800, $"Contoso pending seats {bs.PendingPricingSeats} != 800");
Check(bs.Net3yrVsOptimized > 0, $"Contoso net {bs.Net3yrVsOptimized} should be positive");
Check(bs.PaybackMonthsVsOptimized.HasValue && bs.PaybackMonthsVsOptimized <= 36,
    $"Contoso payback {bs.PaybackMonthsVsOptimized} should be within horizon");
Check(bd.BreakEvenTasksPerUserDay.HasValue, "Contoso break-even should resolve");

// ---- Zava golden numbers ---------------------------------------------------
var zc = data.LoadClient("zava");
var zs = eng.Run(eng.ScenarioFromClient(zc), zc).Summary;
Console.WriteLine($"Zava: fleet={zs.FleetSize} capex={zs.CapexTotal:N0} " +
                  $"net={zs.Net3yrVsOptimized:N0} payback={zs.PaybackMonthsVsOptimized}");
Check(zs.FleetSize == 28000, $"Zava fleet {zs.FleetSize} != 28000");
Check(Approx(zs.CapexTotal, 9600000.0), $"Zava capex {zs.CapexTotal} != 9.6M");
Check(Approx(zs.Net3yrVsOptimized, 31480789.0, 5.0), $"Zava net {zs.Net3yrVsOptimized} != 31.48M");
Check(zs.PaybackMonthsVsOptimized == 22, $"Zava payback {zs.PaybackMonthsVsOptimized} != 22");

// ---- Invariants ------------------------------------------------------------
Check(eng.SiliconPremium("snapdragon_x2") == 0.0, "snapdragon premium should be 0 (baseline)");
Check(eng.SiliconPremium("nvidia") is null, "NVIDIA premium must be null (Rule 7: unpriced)");
Check(zs.PendingPricingSeats == 3000, $"Zava pending seats {zs.PendingPricingSeats} != 3000");
Check(bd.SiliconMix.Tiers["nvidia"].CapexPremium is null, "NVIDIA capex must be blank (null)");

// plan ordering every year
foreach (var y in bd.Years)
    Check(y.CloudUnoptimizedOpex >= y.CloudOptimizedOpex - 1e-6 &&
          y.CloudOptimizedOpex >= y.HybridOpex - 1e-6, $"Contoso plan ordering broke year {y.Year}");

// cumulative shape + hybrid starts at capex
Check(bd.Cumulative.Months.Count == 37, "cumulative months != 37");
Check(Approx(bd.Cumulative.HybridWithCapex[0], bs.CapexTotal), "hybrid month0 != capex");

// net identity
Check(Approx(bs.Net3yrVsOptimized, bs.Cum3yrCloudOptimized - bs.Cum3yrHybridTotalWithCapex),
    "net identity broken");

// full TCO > premium
var coFull = eng.Project(eng.ScenarioFromClient(data.LoadClient("contoso"), showFullTco: true));
Check(coFull.Summary.CapexTotal > bs.CapexTotal, "full TCO not > premium");

// ---- Custom cloud pricing (the new feature) --------------------------------
Console.WriteLine();
// catalog loaded, first entry is the "default" sentinel
Check(data.CloudModels.Models.Count > 5, "cloud model catalog should have several models");
Check(data.CloudModels.Models[0].IsDefault, "first catalog entry should be the default sentinel");

// 1) An override that re-states the engine's OWN default rates must reproduce the
//    default projection exactly (proves FromPerMillion + cache derivation is exact).
var dr = eng.DefaultRates;
var echo = new Dictionary<string, RateTier>
{
    ["frontier"] = RateTier.FromPerMillion(dr["frontier"].InputBase, dr["frontier"].OutputBase),
    ["flagship"] = RateTier.FromPerMillion(dr["flagship"].InputBase, dr["flagship"].OutputBase),
    ["budget"] = RateTier.FromPerMillion(dr["budget"].InputBase, dr["budget"].OutputBase),
};
var coScn = eng.ScenarioFromClient(data.LoadClient("contoso"));
var coEcho = eng.Project(new Scenario
{
    Fleet = coScn.Fleet, BusinessDays = coScn.BusinessDays, PriceDeclineYoy = coScn.PriceDeclineYoy,
    TaskGrowthYoy = coScn.TaskGrowthYoy, LocalComplexAbsorption = coScn.LocalComplexAbsorption,
    RateOverride = echo,
});
Check(Approx(coEcho.Summary.Net3yrVsOptimized, bs.Net3yrVsOptimized, 1.0),
    $"echoed-default override changed the result ({coEcho.Summary.Net3yrVsOptimized} vs {bs.Net3yrVsOptimized})");

// 2) A customer entering their OWN (higher) cloud prices raises cloud cost and net.
var pricey = new Dictionary<string, RateTier>
{
    ["frontier"] = RateTier.FromPerMillion(15.0, 75.0),  // Opus-class
    ["flagship"] = RateTier.FromPerMillion(3.0, 15.0),
    ["budget"] = RateTier.FromPerMillion(0.80, 4.0),
};
var coPricey = eng.Project(new Scenario
{
    Fleet = coScn.Fleet, BusinessDays = coScn.BusinessDays, PriceDeclineYoy = coScn.PriceDeclineYoy,
    TaskGrowthYoy = coScn.TaskGrowthYoy, LocalComplexAbsorption = coScn.LocalComplexAbsorption,
    RateOverride = pricey,
});
Check(coPricey.Summary.Cum3yrCloudOptimized > bs.Cum3yrCloudOptimized,
    "pricier frontier should raise the optimized cloud total");
Check(coPricey.Summary.Net3yrVsOptimized > bs.Net3yrVsOptimized,
    "pricier cloud should increase the hybrid net advantage");
Console.WriteLine($"Custom pricing: default net {bs.Net3yrVsOptimized:N0} -> Opus-class net {coPricey.Summary.Net3yrVsOptimized:N0}");

// ---- Emit harness data (engine-generated, never hand-typed) ----------------
// Writes the headline + per-workload off-meter dollars for the real clients so
// the Artifact Harness shows numbers straight from this single source of truth.
{
    string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
    var sb = new System.Text.StringBuilder();
    sb.Append("{\n");
    string[] clients = { "zava", "contoso" };
    for (int ci = 0; ci < clients.Length; ci++)
    {
        var cfg2 = data.LoadClient(clients[ci]);
        var run2 = eng.Run(eng.ScenarioFromClient(cfg2), cfg2);
        var s2 = run2.Summary;
        sb.Append($"  \"{clients[ci]}\": {{\n");
        sb.Append($"    \"display\": \"{Esc(cfg2.DisplayName)}\", \"seats\": {s2.FleetSize}, ");
        sb.Append($"\"net\": {s2.Net3yrVsOptimized}, \"premium\": {s2.CapexTotal}, ");
        sb.Append($"\"payback\": {(s2.PaybackMonthsVsOptimized?.ToString() ?? "null")}, ");
        sb.Append($"\"cloudOpt\": {s2.Cum3yrCloudOptimized}, \"hybrid\": {s2.Cum3yrHybridTotalWithCapex}, ");
        sb.Append($"\"localPctY3\": {run2.Years[2].OverallLocalSharePct}, \"pendingSeats\": {s2.PendingPricingSeats},\n");
        sb.Append("    \"workloads\": [\n");
        var wr = run2.Workloads;
        for (int i = 0; i < wr.Count; i++)
        {
            var w = wr[i];
            sb.Append($"      {{\"id\":\"{w.Id}\",\"label\":\"{Esc(w.Label)}\",\"leaf\":\"{w.Leaf}\",\"tier\":\"{w.Tier}\",\"seats\":{w.SeatsTouched},\"tokensY3\":{w.AnnualTokensY3},\"localPct\":{w.LocalSharePct},\"offMeter\":{w.OffMeter3yr}}}");
            sb.Append(i < wr.Count - 1 ? ",\n" : "\n");
        }
        sb.Append("    ]\n");
        sb.Append(ci < clients.Length - 1 ? "  },\n" : "  }\n");
    }
    sb.Append("}\n");
    var outPath = Path.Combine(AppContext.BaseDirectory, "harness_clients.json");
    File.WriteAllText(outPath, sb.ToString());
    Console.WriteLine($"Harness data written: {outPath}");
}

// ---- Per-workload decomposition (the new granular view) --------------------
Console.WriteLine();
Check(data.Workloads.Library.Count == 16, $"workload spine should have 16 entries, has {data.Workloads.Library.Count}");

void CheckWorkloads(string client)
{
    var cfg = data.LoadClient(client);
    var scn = eng.ScenarioFromClient(cfg);
    var run = eng.Run(scn, cfg);
    var rows = run.Workloads;
    double grossAvoided = run.Years.Sum(y => y.AvoidedVsOptimized);     // cumOpt - cumHyb
    double sumOffMeter = rows.Sum(r => r.OffMeter3yr);
    Console.WriteLine($"{cfg.DisplayName}: {rows.Count} workloads, " +
        $"sum off-meter={sumOffMeter:N0} vs gross avoided={grossAvoided:N0} " +
        $"(top: {rows[0].Label} {rows[0].OffMeter3yr:N0})");
    foreach (var r in rows)
        Console.WriteLine($"    {r.Label,-30} {r.Leaf,-13} seats={r.SeatsTouched,7:N0}  " +
            $"tokY3={r.AnnualTokensY3 / 1e9,6:0.0}B  local={r.LocalSharePct,3}%  offMeter=${r.OffMeter3yr / 1e6,6:0.00}M");
    // 1) the per-workload split reconciles EXACTLY to the engine's avoided cost.
    Check(Approx(sumOffMeter, grossAvoided, 5.0),
        $"{client}: workload off-meter sum {sumOffMeter:N2} != gross avoided {grossAvoided:N2}");
    // 2) residual XL work (Deep Research) is reserved for the cloud: zero local saving.
    var research = rows.First(r => r.Id == "research");
    Check(research.OffMeter3yr == 0.0, $"{client}: residual research off-meter {research.OffMeter3yr} != 0");
    Check(research.Tier == "residual" && research.Leaf == "cloud", $"{client}: research not cloud/residual");
    // 3) every row is real: a workload that moves money local must touch seats and carry tokens.
    foreach (var r in rows.Where(r => r.OffMeter3yr > 0))
        Check(r.SeatsTouched > 0 && r.AnnualTokensY3 > 0, $"{client}: {r.Id} has savings but no seats/tokens");
    // 4) rows are ordered by dollars moved local (most-impactful first).
    for (int i = 1; i < rows.Count; i++)
        Check(rows[i - 1].OffMeter3yr >= rows[i].OffMeter3yr - 1e-6, $"{client}: workload rows not sorted at {i}");
}
CheckWorkloads("contoso");
CheckWorkloads("zava");

// 5) a customer's own (pricier) cloud rates lift the per-workload savings too,
//    proving the granular view honours the cost-per-token / model-catalog inputs.
var zScn = eng.ScenarioFromClient(data.LoadClient("zava"));
var zBase = eng.Run(zScn, data.LoadClient("zava")).Workloads.Sum(r => r.OffMeter3yr);
var zPricey = eng.Project(new Scenario
{
    Fleet = zScn.Fleet, BusinessDays = zScn.BusinessDays, PriceDeclineYoy = zScn.PriceDeclineYoy,
    TaskGrowthYoy = zScn.TaskGrowthYoy, LocalComplexAbsorption = zScn.LocalComplexAbsorption,
    RateOverride = pricey,
});
Check(eng.WorkloadBreakdown(new Scenario
{
    Fleet = zScn.Fleet, BusinessDays = zScn.BusinessDays, PriceDeclineYoy = zScn.PriceDeclineYoy,
    TaskGrowthYoy = zScn.TaskGrowthYoy, LocalComplexAbsorption = zScn.LocalComplexAbsorption,
    RateOverride = pricey,
}).Sum(r => r.OffMeter3yr) > zBase,
    "pricier cloud rates should raise total per-workload off-meter dollars");

// 3) A catalog model resolves to a usable rate tier.
var opus = data.CloudModels.Models.First(m => m.Id == "claude-opus-4");
var rtOpus = RateTier.FromPerMillion(opus.InputPerM!.Value, opus.OutputPerM!.Value, opus.Label);
Check(rtOpus.InputBase == 15.0 && rtOpus.OutputBase == 75.0, "catalog model -> rate tier mismatch");
Check(Approx(rtOpus.InputCacheRead, 1.5, 0.001) && Approx(rtOpus.InputCacheWrite, 18.75, 0.001),
    "derived cache rates wrong");

// ---- Three billing lanes + M365 Copilot subscription + industry filter -----
Console.WriteLine();
var fabCfg = data.LoadClient("fabrikam");
var fabScn = eng.ScenarioFromClient(fabCfg);
var fabRun = eng.Run(fabScn, fabCfg);
var fabSum = fabRun.Summary;
Console.WriteLine($"Fabrikam: fleet={fabSum.FleetSize} industry={fabCfg.Industry} " +
    $"sub={fabSum.Cum3yrSubscription:N0} metered={fabSum.Cum3yrMetered:N0} local={fabSum.Cum3yrLocalUnmeteredValue:N0}");
Check(fabCfg.Industry == "professional_services", $"Fabrikam industry {fabCfg.Industry} != professional_services");
Check(fabSum.SubscriptionEnabled, "Fabrikam subscription (E5 + Copilot) should be enabled");
Check(Approx(fabSum.Cum3yrSubscription, fabSum.FleetSize * fabSum.SubscriptionPerSeatYear * 3, 2.0),
    "Fabrikam subscription != seats x per-seat x 3yr");
// three lanes reconcile: optimized cloud == metered + local-unmetered value
Check(Approx(fabSum.Cum3yrCloudOptimized, fabSum.Cum3yrMetered + fabSum.Cum3yrLocalUnmeteredValue, 2.0),
    "Fabrikam lanes broken: optimized != metered + local_value");
// subscription is parallel: it must not move the hybrid net identity
Check(Approx(fabSum.Net3yrVsOptimized, fabSum.Cum3yrCloudOptimized - fabSum.Cum3yrHybridTotalWithCapex, 2.0),
    "Fabrikam subscription leaked into the hybrid net");
// clients without a subscription block report the lane off / $0
Check(!zs.SubscriptionEnabled && zs.Cum3yrSubscription == 0.0, "Zava should show subscription off / $0");
// industry filter: Fabrikam's workload breakdown excludes clinical/claims/inspect, includes pro-services ones
var fabWl = fabRun.Workloads.Select(w => w.Id).ToHashSet();
Check(!fabWl.Contains("clinical") && !fabWl.Contains("claims") && !fabWl.Contains("inspect"),
    "Fabrikam breakdown should exclude clinical/claims/inspect (Rule 12)");
Check(fabWl.Contains("tax_research") || fabWl.Contains("audit_evidence"),
    "Fabrikam breakdown should include professional-services workloads");
// industry filter preserves reconciliation (sum off-meter == gross avoided)
double fabGross = fabRun.Years.Sum(y => y.AvoidedVsOptimized);
double fabSumOff = fabRun.Workloads.Sum(w => w.OffMeter3yr);
Check(Approx(fabSumOff, fabGross, 5.0), $"Fabrikam filtered breakdown {fabSumOff:N0} != gross {fabGross:N0}");
// per-year lanes reconcile
foreach (var y in fabRun.Years)
    Check(Approx(y.CloudOptimizedOpex, y.MeteredOpex + y.LocalUnmeteredValue),
        $"Fabrikam year {y.Year} lanes don't reconcile");

// ---- SCOPE: Local AI Headroom / t-shirt size modeling (parity with Python) -
Console.WriteLine();
var fc = new ComputeForecaster(data);
var ceil = fc.HeadroomMatrix().ToDictionary(r => r.Device, r => r.Ceiling);
Console.WriteLine("SCOPE headroom ceilings: " +
    string.Join("  ", fc.HeadroomMatrix().Select(r => $"{r.Device}={r.Ceiling}")));
Check(ceil.GetValueOrDefault("snapdragon_x2") == "S", $"X2 (Surface Pro, 16GB) ceiling {ceil.GetValueOrDefault("snapdragon_x2")} != S");
Check(ceil.GetValueOrDefault("pro_intel") == "S", $"Pro Intel (16GB) ceiling {ceil.GetValueOrDefault("pro_intel")} != S");
// The 32 GB Surface Laptop SKUs reach M: a 14-20B fits and runs at an agentic pace.
Check(ceil.GetValueOrDefault("panther_lake") == "M", $"Intel Surface Laptop (32GB) ceiling {ceil.GetValueOrDefault("panther_lake")} != M");
Check(ceil.GetValueOrDefault("laptop_snapdragon") == "M", $"Laptop Snapdragon (32GB) ceiling {ceil.GetValueOrDefault("laptop_snapdragon")} != M");
Check(ceil.GetValueOrDefault("nvidia") == "XL", $"NVIDIA RTX laptop concept ceiling {ceil.GetValueOrDefault("nvidia")} != XL");
Check(ceil.GetValueOrDefault("departmental_edge") == "XXL", $"Surface RTX Spark Dev Box ceiling {ceil.GetValueOrDefault("departmental_edge")} != XXL");

var x2 = data.Silicon.Tiers["snapdragon_x2"];
Check(Approx(fc.DecodeTokS(x2, "S"), 20.5, 0.6), $"X2 decode S {fc.DecodeTokS(x2, "S"):0.0} != ~20.5 tok/s");
Check(!fc.Hostable(x2, "M"), "X2 (16GB) must NOT host M");
Check(fc.Hostable(x2, "XS") && fc.Hostable(x2, "S"), "X2 must host XS and S");
Check(!fc.Hostable(x2, "XL") && !fc.Hostable(x2, "XXL"), "X2 must not host XL/XXL");
var nv = data.Silicon.Tiers["nvidia"];
Check(fc.Hostable(nv, "M") && fc.Hostable(nv, "L") && fc.Hostable(nv, "XL"), "NVIDIA RTX laptop concept must host M, L and XL");
Check(!fc.Hostable(nv, "XXL"), "NVIDIA RTX laptop concept (64GB) must NOT host XXL");
var box = data.Silicon.DepartmentalEdge!;
Check(fc.Hostable(box, "XXL"), "Surface RTX Spark Dev Box (128GB) must host XXL");

// workload rollup: a heavier fleet ceiling keeps strictly more work local
var ladder = fc.WorkloadLadder();
Console.WriteLine("SCOPE fleet headroom ladder: " +
    string.Join("  ", ladder.Select(h => $"{h.CeilingLeaf}={h.LocalPct}%")));
Check(ladder[0].LocalPct < ladder[1].LocalPct && ladder[1].LocalPct < ladder[2].LocalPct,
    "headroom ladder must rise on-device < +desktop < +departmental");
// residual XL (Deep Research) is always over the line, never local at any ceiling
foreach (var h in ladder)
    Check(h.Over.Any(w => w.Id == "research"), $"research must be over-the-line at {h.CeilingLeaf}");
// every within-headroom workload genuinely fits the chosen ceiling
var deskRoll = fc.WorkloadRollup("desktop");
Check(deskRoll.Within.All(w => ComputeForecaster.SizeIdx(ComputeForecaster.MaxSize(w)) <= ComputeForecaster.SizeIdx("M")),
    "desktop ceiling within-list must be <= M");
Console.WriteLine($"SCOPE: {deskRoll.LocalPct}% of workload volume stays local at the +Desktop GPU ceiling");

// ---- Phase 0: physics-implied complex-absorption ceiling (advisory, pure) --
// Complex work is M/L: it can't run at ceiling S, and fits within L. This is the
// contract the fleet-driven-absorption work (later phases) will build on.
Check(Approx(fc.ComplexWithin("S"), 0.0, 0.001), $"ComplexWithin(S) {fc.ComplexWithin("S"):0.00} != 0 (complex is M/L)");
Check(fc.ComplexWithin("L") > 0.99, $"ComplexWithin(L) {fc.ComplexWithin("L"):0.00} != ~1 (all complex <= L)");
Check(fc.ComplexWithin("M") > 0.0 && fc.ComplexWithin("M") <= fc.ComplexWithin("L"),
    "ComplexWithin(M) must sit in (0, ComplexWithin(L)]");
// Fabrikam runs 32 GB Surface Laptops (panther_lake) + 16 GB Surface Pros (snapdragon_x2):
// the Laptops now reach M on-device (best rung M). BUT professional-services complex work
// is entirely L-sized (tax / audit / M&A / diligence / finreport), so an M-capable laptop
// still absorbs ~0 of it — the L majority genuinely needs the departmental edge box, which
// Fabrikam declares. Best rung rose S->M, yet the pro-services deploy ceiling stays ~0.
var fabCei = fc.FleetComplexCeiling(eng.ScenarioFromClient(data.LoadClient("fabrikam")), "professional_services");
Check(fabCei.BestCeilingSize == "M", $"Fabrikam best rung {fabCei.BestCeilingSize} != M (32GB Laptops reach M)");
Check(Approx(fabCei.Deployment, fc.ComplexWithin("M", "professional_services"), 0.001),
    $"Fabrikam deploy {fabCei.Deployment:0.00} != ComplexWithin(M, pro-services)");
Check(Approx(fc.ComplexWithin("M", "professional_services"), 0.0, 0.001),
    "pro-services complex work is all L-sized, so the M rung must absorb ~0");
// In a MIXED-size industry the M rung DOES help: insurance has a pure-M complex workload
// (claims), so an M-capable Laptop absorbs it without a departmental edge box.
Check(fc.ComplexWithin("M", "insurance") > 0.0,
    $"insurance M rung {fc.ComplexWithin("M", "insurance"):0.00} should be > 0 (claims is M-sized)");
// A fleet WITH NVIDIA (Zava) unlocks the departmental rung: deploy absorbs the whole
// complex pool, and the per-seat lens is > 0 (weighted by the NVIDIA seat share).
var zavCei = fc.FleetComplexCeiling(eng.ScenarioFromClient(data.LoadClient("zava")), "retail");
Check(zavCei.PerSeat > 0.0, $"Zava per-seat ceiling {zavCei.PerSeat:0.00} should be > 0 (has NVIDIA)");
Check(zavCei.Deployment > 0.99, $"Zava deploy ceiling {zavCei.Deployment:0.00} != ~1 (NVIDIA XL rung)");
Console.WriteLine($"Phase-0 absorption ceiling: Fabrikam(32GB Laptops->M) perSeat={fabCei.PerSeat:P0}/deploy={fabCei.Deployment:P0} " +
    $"vs Zava(+NVIDIA) perSeat={zavCei.PerSeat:P0}/deploy={zavCei.Deployment:P0}");

// ---- Phase 2: absorption = hand-set ramp x deployed-edge ceiling -----------
// EffectiveComplexCeiling gates the ramp by the hardware the deployment reaches.
// A) NVIDIA-equipped fleets reach the departmental rung -> ceiling 1.0 -> the
//    pre-Phase-2 goldens are reproduced exactly (already asserted above; here we
//    assert the ceiling itself is 1.0 so the mechanism, not luck, preserves them).
Check(Approx(eng.EffectiveComplexCeiling(zScn, "retail"), 1.0, 0.001),
    $"Zava effective ceiling {eng.EffectiveComplexCeiling(zScn, "retail"):0.00} != 1.0 (has NVIDIA)");
// B) Explicit edge_tier drives the ceiling regardless of the fleet: Fabrikam declares
//    a departmental Surface RTX Spark Dev Box, so its ceiling is 1.0 and its local value is preserved.
var fabScnP2 = eng.ScenarioFromClient(data.LoadClient("fabrikam"));
Check(fabScnP2.EdgeTier == "departmental", $"Fabrikam edge_tier {fabScnP2.EdgeTier} != departmental");
Check(Approx(eng.EffectiveComplexCeiling(fabScnP2, "professional_services"), 1.0, 0.001),
    "Fabrikam declared-departmental ceiling != 1.0");
// C) THE NEW HONEST BEHAVIOUR: strip the edge tier off an all-S fleet and the complex
//    absorption collapses to ~0 — the model stops claiming savings the hardware can't
//    host. Routine (fully local) is unaffected; only the complex lane shrinks.
var fabNoEdge = CloneScenario(fabScnP2, edgeTier: "ondevice");
Check(Approx(eng.EffectiveComplexCeiling(fabNoEdge, "professional_services"), 0.0, 0.001),
    "all-S fleet pinned on-device must have ~0 complex ceiling");
var fabFull = eng.Project(fabScnP2);          // departmental edge
var fabColl = eng.Project(fabNoEdge);         // on-device only
Check(fabColl.Summary.Cum3yrLocalUnmeteredValue < fabFull.Summary.Cum3yrLocalUnmeteredValue,
    "collapsing the edge tier must lower the Local-Unmetered value");
Check(fabColl.Summary.Cum3yrMetered > fabFull.Summary.Cum3yrMetered,
    "collapsing the edge tier must push complex work back onto the meter");
// D) Reconciliation still holds under the collapse (lanes must always tie out).
Check(Approx(fabColl.Summary.Cum3yrCloudOptimized,
    fabColl.Summary.Cum3yrMetered + fabColl.Summary.Cum3yrLocalUnmeteredValue, 2.0),
    "collapsed-edge lanes must still reconcile (optimized == metered + local)");
// E) Edge rungs are monotonic non-decreasing; the span strictly rises (departmental
//    hosts L-work that on-device can't). NOTE: for professional services the complex
//    pool is L-sized (tax/audit/M&A), so the desktop (M) rung can equal on-device here
//    — an honest, industry-specific detail — hence <= not < on the middle rung.
double cOn = eng.EffectiveComplexCeiling(CloneScenario(fabScnP2, "ondevice"), "professional_services");
double cDk = eng.EffectiveComplexCeiling(CloneScenario(fabScnP2, "desktop"), "professional_services");
double cDp = eng.EffectiveComplexCeiling(CloneScenario(fabScnP2, "departmental"), "professional_services");
Check(cOn <= cDk && cDk <= cDp && cOn < cDp,
    $"edge rung ceilings must be monotonic and rise on->dept: on={cOn:0.00} desk={cDk:0.00} dept={cDp:0.00}");
// The desktop (M) rung only helps where complex work is M-sized. Across the catalog
// almost all complex work is L (contract/code/finreport/audit/M&A) — only insurance
// 'claims' is a pure-M complex workload — so the M rung hosts it while L work still
// needs the departmental Dev Box. (This is the honest Dev-Box upsell signal.)
Check(fc.ComplexWithin("M", "insurance") > 0.0,
    $"insurance M-rung ceiling {fc.ComplexWithin("M", "insurance"):0.00} should be > 0 (claims is M-sized)");
Check(Approx(fc.ComplexWithin("S", "insurance"), 0.0, 0.001),
    "insurance on-device (S) ceiling must be ~0 (complex is >= M)");
Console.WriteLine($"Phase-2 edge gate: Fabrikam local ${fabFull.Summary.Cum3yrLocalUnmeteredValue:N0} (dept) " +
    $"-> ${fabColl.Summary.Cum3yrLocalUnmeteredValue:N0} (on-device only); rung ceilings {cOn:0.00}/{cDk:0.00}/{cDp:0.00}");

// ---- RAM as a configurable input: price ladder + Cowork fit bands ----------
Console.WriteLine();
// Default RAM nets to zero add-on -> prices unchanged (goldens safe).
Check(eng.SiliconDevicePrice("snapdragon_x2") == 1499, "X2 base price 1499 (no RAM)");
Check(eng.SiliconDevicePrice("snapdragon_x2", 16) == 1499, "X2 @16GB (default) == 1499");
Check(eng.SiliconDevicePrice("snapdragon_x2", 32) == 1699, "X2 @32GB == 1699 (+200)");
Check(eng.SiliconDevicePrice("snapdragon_x2", 64) == 1999, "X2 @64GB == 1999 (+500)");
Check(eng.SiliconDevicePrice("snapdragon_x2", 8) == 1399, "X2 @8GB == 1399 (-100)");
Check(eng.SiliconDevicePrice("laptop_snapdragon", 32) == 1799, "Laptop Snapdragon @32GB (default) == 1799");
Check(eng.SiliconDevicePrice("laptop_snapdragon", 16) == 1599, "Laptop Snapdragon @16GB == 1599 (-200)");
Check(eng.SiliconDevicePrice("nvidia", 64) is null, "NVIDIA stays unpriced at any RAM (Rule 7)");
// Cowork fit-band calibration: ~14B (our M) reads Tight@16 / Sweet@32 / Excellent@64.
Check(fc.Band(16, "M") == FitBand.Tight, $"Band(16,M) {fc.Band(16, "M")} != Tight");
Check(fc.Band(32, "M") == FitBand.Sweet, $"Band(32,M) {fc.Band(32, "M")} != Sweet");
Check(fc.Band(64, "M") == FitBand.Excellent, $"Band(64,M) {fc.Band(64, "M")} != Excellent");
Check(fc.Band(8, "M") == FitBand.WontFit, $"Band(8,M) {fc.Band(8, "M")} != WontFit");
// RAM lifts the ceiling: a 16 GB Surface Pro X2 can't fit M (stays S); at 32/64 GB it
// fits AND clears the agentic decode floor (9 tok/s >= 7), so its ceiling rises to M.
// This is the lever — beef up RAM and Intel/Snapdragon reach M, not S.
Check(!fc.FitsMemory(x2, "M", 16), "X2 @16GB must NOT fit M (12GB need > 11.2GB usable)");
Check(fc.DeviceCeiling(x2, 16) == "S", $"X2 @16GB ceiling {fc.DeviceCeiling(x2, 16)} != S");
Check(fc.FitsMemory(x2, "M", 32) && fc.Hostable(x2, "M", 32), "X2 @32GB must host M (fits + agentic floor)");
Check(fc.DeviceCeiling(x2, 32) == "M", $"X2 @32GB ceiling {fc.DeviceCeiling(x2, 32)} != M");
Check(fc.DeviceCeiling(x2, 64) == "M", $"X2 @64GB ceiling {fc.DeviceCeiling(x2, 64)} != M");
// ...but L/XL/XXL stay NVIDIA-only: a 32-120B fits at 64GB yet decodes at 2-4 tok/s, so
// RAM alone never unlocks the heavy tiers on an NPU.
Check(fc.FitsMemory(x2, "L", 64) && !fc.Hostable(x2, "L", 64), "X2 @64GB fits L but must NOT host it (NPU too slow)");
Check(fc.DecodeTokS(x2, "M") >= 7.0 && fc.DecodeTokS(x2, "M") < 10.0,
    $"X2 M decode {fc.DecodeTokS(x2, "M"):0.0} should clear the agentic floor (7) but miss interactive (10)");
Console.WriteLine($"RAM: X2 ceiling 16/32/64GB = {fc.DeviceCeiling(x2, 16)}/{fc.DeviceCeiling(x2, 32)}/{fc.DeviceCeiling(x2, 64)}; M decode {fc.DecodeTokS(x2, "M"):0.0} tok/s (agentic \u22657, interactive \u226510)");

// ---- Metered-baseline calibration (optional Step-1 intake anchor) ----------
Console.WriteLine();
var zScnCal = eng.ScenarioFromClient(data.LoadClient("zava"));
double target = 20_000_000.0; // customer states $20M/yr current consumption spend
var zCal = eng.Project(new Scenario
{
    Fleet = zScnCal.Fleet, BusinessDays = zScnCal.BusinessDays, PriceDeclineYoy = zScnCal.PriceDeclineYoy,
    TaskGrowthYoy = zScnCal.TaskGrowthYoy, LocalComplexAbsorption = zScnCal.LocalComplexAbsorption,
    MeteredBaselineAnnual = target,
});
Check(Approx(zCal.Years[0].CloudOptimizedOpex, target, 5.0),
    $"calibrated Year-1 optimized {zCal.Years[0].CloudOptimizedOpex:N0} != stated {target:N0}");
// A null baseline must reproduce the modeled projection exactly (goldens safe).
var zNull = eng.Project(new Scenario
{
    Fleet = zScnCal.Fleet, BusinessDays = zScnCal.BusinessDays, PriceDeclineYoy = zScnCal.PriceDeclineYoy,
    TaskGrowthYoy = zScnCal.TaskGrowthYoy, LocalComplexAbsorption = zScnCal.LocalComplexAbsorption,
});
Check(Approx(zNull.Summary.Net3yrVsOptimized, zs.Net3yrVsOptimized, 1.0), "null metered baseline changed the modeled net");
Console.WriteLine($"Calibration: Year-1 optimized anchored to {zCal.Years[0].CloudOptimizedOpex:N0} (stated {target:N0}); null-baseline net matches modeled");

// ---- Universal per-client reconciliation: EVERY discovered client's math must
//      tie out end-to-end so the whole app experience is internally consistent
//      (headline == lanes == cumulative chart == workload breakdown). Runs on new
//      clients automatically (e.g. zava_university), not just the golden three.
Console.WriteLine();
foreach (var name in data.ListClients())
{
    if (name == "_template") continue;
    var ccfg = data.LoadClient(name);
    var crun = eng.Run(eng.ScenarioFromClient(ccfg), ccfg);
    var cs = crun.Summary;
    var cum = crun.Cumulative;

    // 1) headline net identity: net == optimized-cloud minus hybrid-with-capex.
    Check(Approx(cs.Net3yrVsOptimized, cs.Cum3yrCloudOptimized - cs.Cum3yrHybridTotalWithCapex, 2.0),
        $"{name}: net identity broken");
    // 2) plan ordering + per-year three-lane reconciliation.
    foreach (var y in crun.Years)
    {
        Check(y.CloudUnoptimizedOpex >= y.CloudOptimizedOpex - 1e-6 &&
              y.CloudOptimizedOpex >= y.HybridOpex - 1e-6, $"{name}: plan ordering broke year {y.Year}");
        Check(Approx(y.CloudOptimizedOpex, y.MeteredOpex + y.LocalUnmeteredValue, 2.0),
            $"{name}: year {y.Year} lanes don't reconcile (optimized != metered + local)");
    }
    // 3) 3-yr lanes reconcile.
    Check(Approx(cs.Cum3yrCloudOptimized, cs.Cum3yrMetered + cs.Cum3yrLocalUnmeteredValue, 3.0),
        $"{name}: 3yr lanes broken (optimized != metered + local value)");
    // 4) cumulative series shape: 37 points, hybrid starts at capex, monotonic, ends match summary.
    Check(cum.Months.Count == 37 && cum.Unoptimized.Count == 37 &&
          cum.Optimized.Count == 37 && cum.HybridWithCapex.Count == 37,
        $"{name}: cumulative series must have 37 points");
    Check(Approx(cum.HybridWithCapex[0], cs.CapexTotal, 2.0), $"{name}: hybrid month0 != capex");
    for (int i = 1; i < 37; i++)
        Check(cum.Unoptimized[i] >= cum.Unoptimized[i - 1] - 1e-6 &&
              cum.Optimized[i] >= cum.Optimized[i - 1] - 1e-6 &&
              cum.HybridWithCapex[i] >= cum.HybridWithCapex[i - 1] - 1e-6,
              $"{name}: cumulative series must be non-decreasing at month {i}");
    Check(Approx(cum.Unoptimized[36], cs.Cum3yrCloudUnoptimized, 5.0), $"{name}: cum unopt end != summary");
    Check(Approx(cum.Optimized[36], cs.Cum3yrCloudOptimized, 5.0), $"{name}: cum opt end != summary");
    Check(Approx(cum.HybridWithCapex[36], cs.Cum3yrHybridTotalWithCapex, 5.0), $"{name}: cum hybrid end != summary");
    // 5) workload breakdown reconciles to the engine's avoided cost.
    double gross = crun.Years.Sum(y => y.AvoidedVsOptimized);
    double offSum = crun.Workloads.Sum(w => w.OffMeter3yr);
    Check(Approx(offSum, gross, 6.0), $"{name}: workload off-meter sum {offSum:N0} != gross avoided {gross:N0}");
    // 6) THE chart<->headline lock: the month the green (hybrid) line first meets/crosses
    //    the gold (optimized) line in the SERIES must equal the reported payback month
    //    (or both are "never within horizon"). This is what the Step-4 chart draws.
    int? chartCross = null;
    for (int m = 1; m <= 36; m++)
        if (cum.HybridWithCapex[m] <= cum.Optimized[m] + 1.0) { chartCross = m; break; }
    Check(chartCross == cs.PaybackMonthsVsOptimized,
        $"{name}: chart crossover {chartCross?.ToString() ?? ">36"} != headline payback {cs.PaybackMonthsVsOptimized?.ToString() ?? ">36"}");
    // 7) subscription, when enabled, is a parallel lane sized seats x per-seat x 3yr,
    //    and never leaks into the hybrid net (already covered by the net identity in 1).
    if (cs.SubscriptionEnabled)
        Check(Approx(cs.Cum3yrSubscription, cs.FleetSize * cs.SubscriptionPerSeatYear * 3, 3.0),
            $"{name}: subscription != seats x per-seat x 3yr");
    // 8) local share is a valid percentage.
    int lp = crun.Years[2].OverallLocalSharePct;
    Check(lp >= 0 && lp <= 100, $"{name}: local share {lp}% out of range");

    Console.WriteLine($"  {ccfg.DisplayName,-18} net={cs.Net3yrVsOptimized,14:N0}  " +
        $"payback={(cs.PaybackMonthsVsOptimized?.ToString() ?? ">36"),3}mo  local(Y3)={lp,3}%  " +
        $"lanes+chart+workloads reconciled");
}

// Helper: clone a scenario overriding only the edge tier (Phase-2 gate tests).
static Scenario CloneScenario(Scenario s, string edgeTier) => new()
{
    Fleet = s.Fleet, BusinessDays = s.BusinessDays, PriceDeclineYoy = s.PriceDeclineYoy,
    TaskGrowthYoy = s.TaskGrowthYoy, LocalComplexAbsorption = s.LocalComplexAbsorption,
    ShowFullTco = s.ShowFullTco, RateOverride = s.RateOverride, Subscription = s.Subscription,
    MeteredBaselineAnnual = s.MeteredBaselineAnnual, Industry = s.Industry, EdgeTier = edgeTier,
};

Console.WriteLine();
Console.WriteLine();
if (fails == 0)
{
    Console.WriteLine("PASS: C# engine reproduces the Python golden numbers and invariants.");
    return 0;
}
Console.WriteLine($"FAIL: {fails} issue(s).");
return 1;
