namespace SurfaceTokenomics.Core;

// ---------------------------------------------------------------------------
// SCOPE — Surface Compute & On-device Placement Estimator (C# port).
//
// The on-device AI compute forecaster that is the FOUNDATION of the t-shirt
// size model. Faithful port of compute_forecast.py, so the WinUI distributable
// and the Python/harness prototypes agree to the number.
//
// Physics that actually binds on a Surface (not datasheet peaks):
//   * PREFILL is compute-bound      -> accelerator TOPS.
//   * DECODE  is bandwidth-bound    -> one weight pass per generated token (GB/s).
//   * FIT     is capacity-bound     -> quantized weights + KV cache must fit RAM.
// A size is "hostable" only if it fits AND decodes at/above the interactive floor.
// The device's t-shirt CEILING is the largest hostable size. Honors the rules:
// Snapdragon X2 + Intel Core Ultra Series 3 co-equal on-device; NVIDIA is the
// heavy local tier (compute/TOPS only, never priced); the departmental edge hosts L.
// ---------------------------------------------------------------------------
public sealed class ComputeForecaster
{
    public static readonly string[] SizeOrder = { "XS", "S", "M", "L", "XL", "XXL" };

    // Leaf -> the t-shirt ceiling that leaf's hardware can host (mirrors the
    // harness CEILINGS / the LEAVES placement spine).
    public static readonly (string Leaf, string Size, string Label, string Sub)[] Ceilings =
    {
        ("ondevice",     "S", "On-device NPU only", "Snapdragon X2 · Intel Core Ultra Series 3"),
        ("desktop",      "M", "+ Desktop GPU",      "add RTX laptop concept"),
        ("departmental", "L", "+ Departmental edge", "add Surface RTX Spark Dev Box"),
    };

    private readonly DataSpine _data;
    private readonly ScopeCoefficients _c;

    public ComputeForecaster(DataSpine data)
    {
        _data = data;
        _c = data.ScopeCoefficients;
    }

    public string ScopeStamp => _c.Stamp;
    public string SoftwareStamp => _data.Software.Stamp;

    public static int SizeIdx(string? size)
    {
        if (size is null) return -1;
        for (int i = 0; i < SizeOrder.Length; i++) if (SizeOrder[i] == size) return i;
        return -1;
    }

    private ModelSize? Model(string size) =>
        _data.Models.Sizes.TryGetValue(size, out var m) ? m : null;

    // ---- on-device throughput physics -------------------------------------
    public double PrefillTokS(SiliconTier dev, string size)
    {
        var pb = Model(size)?.ParamsB;
        if (pb is null || pb <= 0 || dev.Tops <= 0) return 0.0;
        double opsPerToken = _c.OpsPerParamPerToken * pb.Value * 1e9;
        return dev.Tops * 1e12 * _c.NpuPrefillEfficiency / opsPerToken;
    }

    public double DecodeTokS(SiliconTier dev, string size)
    {
        var w = Model(size)?.WeightGb;
        if (w is null || w <= 0 || dev.MemBandwidthGbps <= 0) return 0.0;
        return dev.MemBandwidthGbps * _c.MemBandwidthEfficiency / w.Value;
    }

    public bool FitsMemory(SiliconTier dev, string size, double? ramOverrideGb = null)
    {
        var w = Model(size)?.WeightGb;
        if (w is null || w <= 0) return false;
        double mem = ramOverrideGb ?? dev.MemoryGb;
        return w.Value * _c.KvOverheadFactor <= mem * _c.MemoryUsableFraction;
    }

    public bool Hostable(SiliconTier dev, string size, double? ramOverrideGb = null)
    {
        if (Model(size)?.ParamsB is null) return false; // no local weights (cloud-only)
        if (!FitsMemory(dev, size, ramOverrideGb)) return false;
        // XS/S are routine, interactive (chat-latency): they must clear the strict
        // interactive decode floor. These stay S-capped on Snapdragon/Intel at any RAM.
        if (SizeIdx(size) <= SizeIdx("S")) return DecodeTokS(dev, size) >= _c.MinDecodeTokS;
        // M (14-20B) is the CAPABLE / agentic tier — background reasoning, not real-time
        // chat. It only needs the lower agentic decode floor, so a 14-20B model that FITS
        // on a 32 GB+ Intel/Snapdragon Surface is hostable (M) even though it decodes below
        // the interactive floor. A 16 GB Surface Pro can't fit M, so it stays S — RAM is
        // the lever that lifts Intel/Snapdragon from S to M.
        if (SizeIdx(size) == SizeIdx("M")) return DecodeTokS(dev, size) >= _c.MinDecodeTokSAgentic;
        // L/XL/XXL are heavy agentic tiers — NVIDIA silicon only (RTX laptop concept,
        // Surface RTX Spark Dev Box departmental edge). A 32-120B model streams at 2-4 tok/s on
        // an NPU even when it fits in RAM, so RAM alone never unlocks these here.
        return dev.Vendor.Equals("NVIDIA", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The largest t-shirt size this Surface can host — its local AI ceiling.
    /// Pass a RAM override to size a specific Snapdragon/Intel memory configuration.</summary>
    public string? DeviceCeiling(SiliconTier dev, double? ramOverrideGb = null)
    {
        string? ceiling = null;
        foreach (var s in new[] { "XS", "S", "M", "L", "XL", "XXL" })
            if (Hostable(dev, s, ramOverrideGb)) ceiling = s;
        return ceiling;
    }

    /// <summary>Cowork experience-quality band for a (RAM, size) pairing — a directional
    /// "does it fit comfortably" overlay (weights vs usable RAM), deliberately separate
    /// from the conservative Hostable() physics gate. Calibrated so a ~14B model reads
    /// 16 GB = Tight, 32 GB = Sweet, 64 GB = Excellent.</summary>
    public FitBand Band(double ramGb, string size)
    {
        if (Model(size)?.WeightGb is not double ws || ws <= 0) return FitBand.WontFit;
        var fb = _data.Silicon.FitBands;
        double frac = fb?.UsableFraction ?? 0.70;
        double ratio = ramGb * frac / ws;
        double tTight = fb?.T("tight", 1.0) ?? 1.0;
        double tSweet = fb?.T("sweet", 1.4) ?? 1.4;
        double tExc = fb?.T("excellent", 2.5) ?? 2.5;
        if (ratio < tTight) return FitBand.WontFit;
        if (ratio < tSweet) return FitBand.Tight;
        if (ratio < tExc) return FitBand.Sweet;
        return FitBand.Excellent;
    }

    public DeviceHeadroom Headroom(string key, SiliconTier dev)
    {
        var sizes = new List<SizeHostability>();
        foreach (var s in new[] { "XS", "S", "M", "L", "XL", "XXL" })
            sizes.Add(new SizeHostability
            {
                Size = s,
                Hostable = Hostable(dev, s),
                FitsMemory = FitsMemory(dev, s),
                DecodeTokS = Math.Round(DecodeTokS(dev, s), 1),
                WeightGb = Model(s)?.WeightGb,
            });
        return new DeviceHeadroom
        {
            Device = key,
            Label = dev.Label,
            Leaf = dev.Placement,
            Ceiling = DeviceCeiling(dev),
            Tops = dev.Tops,
            MemBandwidthGbps = dev.MemBandwidthGbps,
            MemoryGb = dev.MemoryGb,
            Sizes = sizes,
        };
    }

    /// <summary>Every Surface silicon tier plus the departmental edge, with its
    /// t-shirt ceiling and per-size hostability — the SCOPE physics matrix.</summary>
    public List<DeviceHeadroom> HeadroomMatrix()
    {
        var rows = new List<DeviceHeadroom>();
        foreach (var kv in _data.Silicon.Tiers)
            rows.Add(Headroom(kv.Key, kv.Value));
        if (_data.Silicon.DepartmentalEdge is { } edge)
            rows.Add(Headroom("departmental_edge", edge));
        return rows;
    }

    // ---- workload-based fleet headroom (mirrors the harness Headroom view) --
    /// <summary>The largest t-shirt size a workload needs (its Size may be "M · L").</summary>
    public static string MaxSize(Workload w)
    {
        string mx = "XS";
        foreach (var tok in new[] { "XXL", "XL", "XS", "L", "M", "S" })
            if (w.Size.Contains(tok) && SizeIdx(tok) > SizeIdx(mx)) mx = tok;
        return mx;
    }

    /// <summary>Headroom rollup at a chosen fleet ceiling: the share of workload
    /// volume that stays local vs spills to a heavier tier / the cloud. This is the
    /// split the Tokenomics model turns into dollars.</summary>
    public WorkloadHeadroom WorkloadRollup(string ceilingLeaf)
    {
        var sel = Array.Find(Ceilings, c => c.Leaf == ceilingLeaf);
        if (sel.Leaf is null) sel = Ceilings[1];
        var lib = _data.Workloads.Library;
        double total = lib.Sum(w => w.Weight);
        if (total <= 0) total = 1;

        var within = new List<Workload>();
        var over = new List<Workload>();
        foreach (var w in lib)
        {
            var ms = MaxSize(w);
            // XL/XXL are beyond the coarse Tokenomics tiers (max = departmental L): they
            // stay "over the line" so cloud-residual work (e.g. Deep Research) is never
            // counted as a local saving. Fine-grained device ceilings live in SCOPE.
            if (ComputeForecaster.SizeIdx(ms) >= ComputeForecaster.SizeIdx("XL")) { over.Add(w); continue; }
            if (SizeIdx(ms) <= SizeIdx(sel.Size)) within.Add(w); else over.Add(w);
        }
        return new WorkloadHeadroom
        {
            CeilingLeaf = sel.Leaf,
            CeilingSize = sel.Size,
            CeilingLabel = sel.Label,
            LocalPct = (int)Math.Round(within.Sum(w => w.Weight) / total * 100),
            Within = within,
            Over = over,
        };
    }

    /// <summary>The full ladder: local % at each fleet ceiling (on-device -> +desktop
    /// -> +departmental). The heavier the local tier, the more comes off the meter.</summary>
    public List<WorkloadHeadroom> WorkloadLadder()
        => Ceilings.Select(c => WorkloadRollup(c.Leaf)).ToList();

    // ---- Phase 0: physics-implied complex-absorption ceiling from the fleet ----
    // Advisory only. This does NOT touch Project()/Run(); it exists so the hand-set
    // LocalComplexAbsorption curve can be sanity-checked against (and later driven by)
    // the hardware the fleet actually deploys. Complex (M/L) work cannot run on a
    // laptop NPU (ceiling S) — it needs the desktop-GPU / departmental-edge tier — so
    // this measures how much of the COMPLEX pool the fleet's devices can host.

    private static string LeafForSize(string size) => size switch
    {
        "XS" or "S" => "ondevice",
        "M" => "desktop",
        _ => "departmental",   // L/XL/XXL clear the coarse tokenomics tiers (max complex = L)
    };

    /// <summary>The share of the complex-workload pool whose largest size fits within a
    /// given t-shirt ceiling (weight-based, matching how Project() distributes complex
    /// volume). At ceiling S this is ~0 (complex is M/L); it rises through M and L.</summary>
    public double ComplexWithin(string ceilingSize, string industry = "", IReadOnlyCollection<string>? personas = null)
    {
        bool Rel(Workload w) => string.IsNullOrEmpty(industry) || w.Universal
            || (w.Industries != null && w.Industries.Contains(industry));
        var complex = _data.Workloads.Library
            .Where(w => w.Tier == "complex" && Rel(w)
                        && (personas == null || w.Personas.Any(personas.Contains)))
            .ToList();
        if (complex.Count == 0)
            complex = _data.Workloads.Library.Where(w => w.Tier == "complex").ToList();
        double total = complex.Sum(w => w.Weight);
        if (total <= 0) return 0.0;
        double within = complex.Where(w => SizeIdx(MaxSize(w)) <= SizeIdx(ceilingSize)).Sum(w => w.Weight);
        return within / total;
    }

    /// <summary>Physics-implied ceiling on COMPLEX-work absorption for a fleet, from each
    /// seat's DeviceCeiling(silicon, RAM). Two lenses for the deployment-model choice:
    ///   PerSeat    — seat-weighted by complex volume, each seat capped at its OWN device;
    ///   Deployment — the fleet's best available rung (a desktop GPU / Dev Box) absorbs the pool.
    /// Pure/read-only: the goldens are untouched until this is wired into Scenario.</summary>
    public FleetCeiling FleetComplexCeiling(Scenario s, string industry = "")
    {
        double totW = 0, acc = 0;
        string best = "XS";
        var byCeil = new Dictionary<string, double>();
        foreach (var seat in s.Fleet)
        {
            var t = _data.Silicon.Tiers.TryGetValue(seat.Silicon, out var tt) ? tt : null;
            string ceil = (t != null ? DeviceCeiling(t, seat.RamGb) : null) ?? "XS";
            double w = seat.Count * seat.TasksPerDay * (1.0 - seat.RoutineShare);
            acc += w * ComplexWithin(ceil, industry);
            totW += w;
            byCeil[ceil] = byCeil.GetValueOrDefault(ceil) + w;
            if (SizeIdx(ceil) > SizeIdx(best)) best = ceil;
        }
        if (totW > 0)
            foreach (var k in byCeil.Keys.ToList()) byCeil[k] = Math.Round(byCeil[k] / totW, 4);
        return new FleetCeiling
        {
            PerSeat = totW > 0 ? acc / totW : 0.0,
            Deployment = ComplexWithin(best, industry),
            BestCeilingSize = best,
            BestLeaf = LeafForSize(best),
            ComplexWorkloads = _data.Workloads.Library.Count(w => w.Tier == "complex"),
            ComplexVolumeShareByCeiling = byCeil,
        };
    }

    /// <summary>The ceiling the tokenomics engine applies to the hand-set absorption
    /// ramp: the share of the COMPLEX pool that can run on the edge tier the deployment
    /// includes. Uses Scenario.EdgeTier when set ("ondevice"/"desktop"/"departmental");
    /// otherwise derives the rung from the fleet's best device ceiling (the hybrid-routing
    /// offload target). Returns 1.0 whenever the deployment reaches the departmental rung
    /// (all complex work is M/L &lt;= L) — so any NVIDIA-equipped fleet reproduces the
    /// pre-Phase-2 numbers exactly, while an all-NPU (ceiling S) fleet with no edge
    /// tops out near 0 until a desktop GPU / Dev Box is added. Industry-scoped only — the
    /// complex pool in Project() is a volume sum, not persona-filtered, so the ceiling
    /// must not persona-filter either (keeps engine == API when a payload omits persona).</summary>
    public double EffectiveComplexCeiling(Scenario s, string industry = "")
    {
        string rungSize = (s.EdgeTier?.Trim().ToLowerInvariant()) switch
        {
            "ondevice" or "on_device" => "S",
            "desktop" or "on_prem_desktop" => "M",
            "departmental" or "on_prem_departmental" => "L",
            _ => FleetComplexCeiling(s, industry).BestCeilingSize,   // derive from the fleet hardware
        };
        return ComplexWithin(rungSize, industry);
    }
}

// ---- workload-headroom result types (UI-bound) ----------------------------
public sealed class WorkloadHeadroom
{
    public string CeilingLeaf { get; set; } = "";
    public string CeilingSize { get; set; } = "";
    public string CeilingLabel { get; set; } = "";
    public int LocalPct { get; set; }
    public List<Workload> Within { get; set; } = new();
    public List<Workload> Over { get; set; } = new();
}

// Phase 0 advisory result: the physics-implied complex-absorption ceiling for a fleet.
public sealed class FleetCeiling
{
    public double PerSeat { get; init; }            // seat-weighted, each seat capped at its own device
    public double Deployment { get; init; }          // fleet's best available edge rung absorbs the pool
    public string BestCeilingSize { get; init; } = "XS";
    public string BestLeaf { get; init; } = "ondevice";
    public int ComplexWorkloads { get; init; }
    public Dictionary<string, double> ComplexVolumeShareByCeiling { get; init; } = new();
}
