using System.Text.Json.Serialization;

namespace SurfaceTokenomics.Core;

// ---------------------------------------------------------------------------
// Data-spine DTOs (deserialized from the embedded JSON, snake_case keys).
// ---------------------------------------------------------------------------
public sealed class RateTier
{
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    [JsonPropertyName("input_base")] public double InputBase { get; set; }
    [JsonPropertyName("input_cache_write")] public double InputCacheWrite { get; set; }
    [JsonPropertyName("input_cache_read")] public double InputCacheRead { get; set; }
    [JsonPropertyName("output_base")] public double OutputBase { get; set; }

    /// <summary>
    /// Build a rate tier from a customer's headline price per 1M tokens. Cache rates
    /// follow the same convention as the built-in cards: write ≈ 1.25x input (a cache
    /// write premium) and read ≈ 0.10x input (a cache read discount). This exactly
    /// reproduces the placeholder cards when fed their own input/output numbers.
    /// </summary>
    public static RateTier FromPerMillion(double inputPerM, double outputPerM, string label = "Custom")
        => new()
        {
            Label = label,
            InputBase = inputPerM,
            InputCacheWrite = inputPerM * 1.25,
            InputCacheRead = inputPerM * 0.10,
            OutputBase = outputPerM,
        };
}

public sealed class CloudModel
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    [JsonPropertyName("vendor")] public string Vendor { get; set; } = "";
    [JsonPropertyName("role")] public string Role { get; set; } = "any";
    [JsonPropertyName("input_per_m")] public double? InputPerM { get; set; }
    [JsonPropertyName("output_per_m")] public double? OutputPerM { get; set; }

    public bool IsDefault => InputPerM is null || OutputPerM is null;
}

public sealed class CloudModels
{
    [JsonPropertyName("stamp")] public string Stamp { get; set; } = "";
    [JsonPropertyName("models")] public List<CloudModel> Models { get; set; } = new();
}

public sealed class RateCards
{
    [JsonPropertyName("stamp")] public string Stamp { get; set; } = "";
    [JsonPropertyName("tiers")] public Dictionary<string, RateTier> Tiers { get; set; } = new();
}

public sealed class SiliconTier
{
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    [JsonPropertyName("sku")] public string Sku { get; set; } = "";
    [JsonPropertyName("vendor")] public string Vendor { get; set; } = "";
    [JsonPropertyName("device")] public string Device { get; set; } = "";
    [JsonPropertyName("silicon")] public string Silicon { get; set; } = "";
    [JsonPropertyName("product_tier")] public string ProductTier { get; set; } = "";
    [JsonPropertyName("accelerator")] public string Accelerator { get; set; } = "";
    [JsonPropertyName("tops")] public double Tops { get; set; }
    [JsonPropertyName("mem_bandwidth_gbps")] public double MemBandwidthGbps { get; set; }
    [JsonPropertyName("memory_gb")] public double MemoryGb { get; set; }
    // device_price is null when pricing is pending (NVIDIA today, per Rule 7).
    [JsonPropertyName("device_price")] public double? DevicePrice { get; set; }
    [JsonPropertyName("price_status")] public string? PriceStatus { get; set; }
    [JsonPropertyName("local_model_ceiling")] public string LocalModelCeiling { get; set; } = "S";
    [JsonPropertyName("placement")] public string Placement { get; set; } = "on_device";
    [JsonPropertyName("status")] public string Status { get; set; } = "real";
}

public sealed class Silicon
{
    [JsonPropertyName("stamp")] public string Stamp { get; set; } = "";
    [JsonPropertyName("baseline_tier")] public string? BaselineTier { get; set; }
    [JsonPropertyName("refresh_allowance")] public double RefreshAllowance { get; set; }
    [JsonPropertyName("tiers")] public Dictionary<string, SiliconTier> Tiers { get; set; } = new();
    // The shared departmental edge box is a sibling node (not a per-seat tier); it
    // hosts L-size models in the headroom model. Optional — null if absent.
    [JsonPropertyName("departmental_edge")] public SiliconTier? DepartmentalEdge { get; set; }
    // RAM as a configurable input on Snapdragon/Intel devices: the selectable sizes,
    // the (representative) price add-on ladder, and the Cowork experience-quality bands.
    [JsonPropertyName("ram_options_gb")] public List<int> RamOptionsGb { get; set; } = new();
    [JsonPropertyName("ram_pricing")] public RamPricing? RamPricing { get; set; }
    [JsonPropertyName("fit_bands")] public FitBands? FitBands { get; set; }
}

public sealed class RamPricing
{
    [JsonPropertyName("reference_gb")] public int ReferenceGb { get; set; } = 16;
    // Absolute add-on (USD) keyed by RAM size, relative to the reference config.
    [JsonPropertyName("addon_usd")] public Dictionary<string, double> AddonUsd { get; set; } = new();
    public double Addon(double ramGb)
        => AddonUsd.TryGetValue(((int)Math.Round(ramGb)).ToString(), out var v) ? v : 0.0;
}

public sealed class FitBands
{
    [JsonPropertyName("usable_fraction")] public double UsableFraction { get; set; } = 0.70;
    [JsonPropertyName("thresholds")] public Dictionary<string, double> Thresholds { get; set; } = new();
    public double T(string key, double dflt) => Thresholds.TryGetValue(key, out var v) ? v : dflt;
}

// Cowork experience-quality band for a (RAM, model-size) pairing. Directional overlay,
// separate from the hard SCOPE physics gate.
public enum FitBand { WontFit, Tight, Sweet, Excellent }

public sealed class ModelSize
{
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    [JsonPropertyName("model_class")] public string ModelClass { get; set; } = "";
    [JsonPropertyName("params_b")] public double? ParamsB { get; set; }
    [JsonPropertyName("quant")] public string? Quant { get; set; }
    [JsonPropertyName("weight_gb")] public double? WeightGb { get; set; }
    [JsonPropertyName("min_memory_gb")] public double? MinMemoryGb { get; set; }
    [JsonPropertyName("placement")] public string Placement { get; set; } = "";
    [JsonPropertyName("workload_tier")] public string WorkloadTier { get; set; } = "";
    [JsonPropertyName("example")] public string Example { get; set; } = "";
}

public sealed class Models
{
    [JsonPropertyName("sizes")] public Dictionary<string, ModelSize> Sizes { get; set; } = new();
}

public sealed class Persona
{
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    [JsonPropertyName("tasks_per_day")] public double TasksPerDay { get; set; } = 10;
    [JsonPropertyName("routine_share")] public double RoutineShare { get; set; } = 0.8;
    [JsonPropertyName("default_silicon")] public string DefaultSilicon { get; set; } = "snapdragon_x2";
    [JsonPropertyName("default_local_size")] public string DefaultLocalSize { get; set; } = "XS";
    [JsonPropertyName("software_stack")] public List<string> SoftwareStack { get; set; } = new();
}

public sealed class Personas
{
    [JsonPropertyName("library")] public Dictionary<string, Persona> Library { get; set; } = new();
    [JsonPropertyName("size_guidance")] public SizeGuidance? SizeGuidance { get; set; }
}

// Directional persona -> recommended local model size (Copilot Cowork field guidance).
public sealed class SizeGuidance
{
    [JsonPropertyName("note")] public string Note { get; set; } = "";
    [JsonPropertyName("rows")] public List<SizeGuidanceRow> Rows { get; set; } = new();
}

public sealed class SizeGuidanceRow
{
    [JsonPropertyName("persona")] public string Persona { get; set; } = "";
    [JsonPropertyName("params")] public string Params { get; set; } = "";
    [JsonPropertyName("examples")] public string Examples { get; set; } = "";
    [JsonPropertyName("size")] public string Size { get; set; } = "";
    [JsonPropertyName("comfortable_ram_gb")] public int ComfortableRamGb { get; set; }
}

// ---------------------------------------------------------------------------
// SCOPE — Surface Compute & On-device Placement Estimator data spine.
//   software.json            : the software-stack signal catalog
//   scope_coefficients.json  : the tunable calibration constants
// ---------------------------------------------------------------------------
public sealed class SoftwareSignal
{
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    [JsonPropertyName("category")] public string Category { get; set; } = "productivity";
    [JsonPropertyName("min_size")] public string MinSize { get; set; } = "XS";
    [JsonPropertyName("local_eligible")] public bool LocalEligible { get; set; } = true;
    [JsonPropertyName("modality_factor")] public double ModalityFactor { get; set; } = 1.0;
    [JsonPropertyName("invocations_per_active_hour")] public double InvocationsPerActiveHour { get; set; } = 1.0;
    [JsonPropertyName("loop_turns")] public int LoopTurns { get; set; } = 1;
    [JsonPropertyName("base_context_tokens")] public int BaseContextTokens { get; set; } = 2000;
    [JsonPropertyName("inc_input_tokens")] public int IncInputTokens { get; set; } = 500;
    [JsonPropertyName("gen_tokens_per_turn")] public int GenTokensPerTurn { get; set; } = 150;
}

public sealed class SoftwareCatalog
{
    [JsonPropertyName("stamp")] public string Stamp { get; set; } = "";
    [JsonPropertyName("signals")] public Dictionary<string, SoftwareSignal> Signals { get; set; } = new();
}

public sealed class ScopeCoefficients
{
    [JsonPropertyName("stamp")] public string Stamp { get; set; } = "";
    [JsonPropertyName("ops_per_param_per_token")] public double OpsPerParamPerToken { get; set; } = 2.0;
    [JsonPropertyName("npu_prefill_efficiency")] public double NpuPrefillEfficiency { get; set; } = 0.35;
    [JsonPropertyName("mem_bandwidth_efficiency")] public double MemBandwidthEfficiency { get; set; } = 0.70;
    [JsonPropertyName("duty_cycle")] public double DutyCycle { get; set; } = 0.30;
    [JsonPropertyName("active_hours_default")] public double ActiveHoursDefault { get; set; } = 8.0;
    [JsonPropertyName("min_decode_tok_s")] public double MinDecodeTokS { get; set; } = 10.0;
    [JsonPropertyName("min_decode_tok_s_agentic")] public double MinDecodeTokSAgentic { get; set; } = 7.0;
    [JsonPropertyName("memory_usable_fraction")] public double MemoryUsableFraction { get; set; } = 0.70;
    [JsonPropertyName("kv_overhead_factor")] public double KvOverheadFactor { get; set; } = 1.15;
    [JsonPropertyName("coverage_percentile")] public double CoveragePercentile { get; set; } = 0.80;
    [JsonPropertyName("saturation_warn")] public double SaturationWarn { get; set; } = 0.70;
    [JsonPropertyName("saturation_max")] public double SaturationMax { get; set; } = 1.00;
    [JsonPropertyName("task_growth_yoy_default")] public double TaskGrowthYoyDefault { get; set; } = 1.00;
}

// ---------------------------------------------------------------------------
// Named-workload spine. The same twelve workloads the harness, the pitch deck
// and the live demos share, so the deck, the demos and the dollars never drift.
// ---------------------------------------------------------------------------
public sealed class Workload
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    [JsonPropertyName("dept")] public string Dept { get; set; } = "";
    [JsonPropertyName("size")] public string Size { get; set; } = "";
    // leaf: ondevice | desktop | departmental | cloud (the routing-tree placement).
    [JsonPropertyName("leaf")] public string Leaf { get; set; } = "ondevice";
    // tier: routine (draws on-device volume, fully local) | complex (the absorbed
    // share) | residual (XL frontier, reserved for cloud, never a local saving).
    [JsonPropertyName("tier")] public string Tier { get; set; } = "routine";
    [JsonPropertyName("weight")] public double Weight { get; set; } = 1;
    [JsonPropertyName("local_pct")] public double LocalPct { get; set; }
    // Roadmap grading (1-5): customer ROI and difficulty to implement on-device.
    // Owner-editable via the workloads spreadsheet; drives the ROI x difficulty roadmap.
    [JsonPropertyName("roi")] public int Roi { get; set; }
    [JsonPropertyName("difficulty")] public int Difficulty { get; set; }
    // Industry relevance (Rule 12): universal=true applies to every industry;
    // otherwise industries[] is the explicit allow-list for the relevance filter.
    [JsonPropertyName("universal")] public bool Universal { get; set; }
    [JsonPropertyName("industries")] public List<string> Industries { get; set; } = new();
    [JsonPropertyName("silicon")] public List<string> Silicon { get; set; } = new();
    [JsonPropertyName("personas")] public List<string> Personas { get; set; } = new();
    [JsonPropertyName("demo")] public string Demo { get; set; } = "soon";
    [JsonPropertyName("evaluators")] public List<string> Evaluators { get; set; } = new();
    [JsonPropertyName("deck_title")] public string DeckTitle { get; set; } = "";
    [JsonPropertyName("deck_track")] public string DeckTrack { get; set; } = "";
}

public sealed class WorkloadLibrary
{
    [JsonPropertyName("stamp")] public string Stamp { get; set; } = "";
    [JsonPropertyName("library")] public List<Workload> Library { get; set; } = new();
}

public sealed class FleetRow
{
    [JsonPropertyName("persona")] public string Persona { get; set; } = "";
    [JsonPropertyName("label")] public string? Label { get; set; }
    [JsonPropertyName("count")] public double Count { get; set; }
    [JsonPropertyName("silicon")] public string? Silicon { get; set; }
    [JsonPropertyName("local_size")] public string? LocalSize { get; set; }
    // Optional RAM override (GB). Null => use the silicon tier's default memory_gb,
    // so existing client configs reproduce their exact numbers.
    [JsonPropertyName("ram_gb")] public double? RamGb { get; set; }
    [JsonPropertyName("tasks_per_day")] public double? TasksPerDay { get; set; }
    [JsonPropertyName("routine_share")] public double? RoutineShare { get; set; }
}

public sealed class ScenarioConfig
{
    [JsonPropertyName("business_days")] public double BusinessDays { get; set; } = 250;
    [JsonPropertyName("price_decline_yoy")] public double PriceDeclineYoy { get; set; } = 0.25;
    [JsonPropertyName("task_growth_yoy")] public double TaskGrowthYoy { get; set; } = 1.00;
    [JsonPropertyName("local_complex_absorption")] public List<double>? LocalComplexAbsorption { get; set; }
    // Optional on-prem edge tier the deployment includes: "ondevice" | "desktop" |
    // "departmental". Sets the ceiling on how much COMPLEX (M/L) work can move local
    // (the hybrid-routing offload target). Null => derived from the fleet's best device.
    [JsonPropertyName("edge_tier")] public string? EdgeTier { get; set; }
}

public sealed class GovernanceContext
{
    [JsonPropertyName("regulations")] public List<string> Regulations { get; set; } = new();
    [JsonPropertyName("data_sensitivity")] public string DataSensitivity { get; set; } = "";
}

// Flat per-seat subscription (e.g. M365 Copilot) the firm already pays — the
// complementary "Subscription · Unlimited" lane, parallel to the metered model.
public sealed class SubscriptionConfig
{
    [JsonPropertyName("label")] public string Label { get; set; } = "Subscription";
    [JsonPropertyName("per_seat_per_year")] public double PerSeatPerYear { get; set; }
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
}

// Optional client mark: a brandable monogram block in the header.
public sealed class LogoConfig
{
    [JsonPropertyName("text")] public string? Text { get; set; }
    [JsonPropertyName("bg")] public string? Bg { get; set; }
    [JsonPropertyName("fg")] public string? Fg { get; set; }
}

public sealed class ClientConfig
{
    [JsonPropertyName("client")] public string Client { get; set; } = "";
    [JsonPropertyName("display_name")] public string DisplayName { get; set; } = "Client";
    [JsonPropertyName("industry")] public string Industry { get; set; } = "";
    [JsonPropertyName("subtitle")] public string Subtitle { get; set; } = "";
    [JsonPropertyName("tagline")] public string Tagline { get; set; } = "";
    [JsonPropertyName("logo")] public LogoConfig? Logo { get; set; }
    [JsonPropertyName("subscription")] public SubscriptionConfig? Subscription { get; set; }
    [JsonPropertyName("brand")] public Dictionary<string, string> Brand { get; set; } = new();
    [JsonPropertyName("scenario")] public ScenarioConfig Scenario { get; set; } = new();
    [JsonPropertyName("fleet")] public List<FleetRow> Fleet { get; set; } = new();
    [JsonPropertyName("governance_context")] public GovernanceContext GovernanceContext { get; set; } = new();
}

// ---------------------------------------------------------------------------
// Runtime engine value types.
// ---------------------------------------------------------------------------
public sealed record TaskProfile(string Name, int BaseContext, int LoopTurns, int IncInput, int IncOutput);

public sealed class PersonaSeat
{
    public string Label { get; init; } = "Seat";
    public int Count { get; init; }
    public double TasksPerDay { get; init; } = 10;
    public double RoutineShare { get; init; } = 0.8;
    public string Silicon { get; init; } = "snapdragon_x2";
    public string LocalSize { get; init; } = "XS";
    public string Persona { get; init; } = "";
    // Optional RAM override (GB); null => the silicon tier's default memory_gb.
    public double? RamGb { get; init; }
}

public sealed class Scenario
{
    public List<PersonaSeat> Fleet { get; init; } = new();
    public int BusinessDays { get; init; } = 250;
    public double PriceDeclineYoy { get; init; } = 0.25;
    public double TaskGrowthYoy { get; init; } = 1.00;
    public double[] LocalComplexAbsorption { get; init; } = { 0.0, 0.40, 0.65 };
    public bool ShowFullTco { get; init; }
    // Optional customer rate card: per-tier ("frontier"/"flagship"/"budget") override
    // of cloud token pricing. Null => use the built-in placeholder rate card.
    public Dictionary<string, RateTier>? RateOverride { get; init; }
    // Optional flat per-seat subscription (e.g. M365 Copilot) — the complementary
    // "Subscription · Unlimited" lane, parallel to the metered model, never netted.
    public SubscriptionConfig? Subscription { get; init; }
    // Optional: the customer's known current annual consumption/metered spend (Azure +
    // GitHub token billing + Copilot Cowork + other). When set, calibrates the modeled
    // cloud token costs so Year-1 optimized cloud matches this real number. Null => modeled.
    public double? MeteredBaselineAnnual { get; init; }
    // Industry tag (Rule 12) for the workload relevance filter; "" => no filter.
    public string Industry { get; init; } = "";
    // Optional on-prem edge tier ("ondevice"/"desktop"/"departmental") the deployment
    // includes — the offload target that caps how much complex work can run local.
    // Null => derived from the fleet's best device ceiling (see EffectiveComplexCeiling).
    public string? EdgeTier { get; init; }
    public int FleetSize => Fleet.Sum(s => s.Count);
}

// ---------------------------------------------------------------------------
// Engine output types (mirror the Python projection dict the UI consumes).
// ---------------------------------------------------------------------------
public sealed class YearRow
{
    public int Year { get; set; }
    public double TasksPerUserDay { get; set; }
    public int LocalComplexAbsorptionPct { get; set; }
    public int OverallLocalSharePct { get; set; }
    public double CloudUnoptimizedOpex { get; set; }
    public double CloudOptimizedOpex { get; set; }
    public double HybridOpex { get; set; }
    public double AvoidedVsOptimized { get; set; }
    public double AvoidedVsUnoptimized { get; set; }
    // Three billing lanes for the same firm:
    public double SubscriptionOpex { get; set; }   // flat per-seat (e.g. M365 Copilot)
    public double MeteredOpex { get; set; }         // pay-per-token agentic residual
    public double LocalUnmeteredValue { get; set; } // value moved on-device ($0 variable)
}

public sealed class SiliconMixTier
{
    public string Label { get; set; } = "";
    public int Seats { get; set; }
    public double? Premium { get; set; }
    public double? DevicePrice { get; set; }
    public double? CapexPremium { get; set; }
    public double? CapexFull { get; set; }
    public bool PendingPricing { get; set; }
    public double SeatSharePct { get; set; }
    public string Status { get; set; } = "real";
}

public sealed class SiliconMix
{
    public Dictionary<string, SiliconMixTier> Tiers { get; set; } = new();
    public int HeavySeats { get; set; }
    public double HeavySharePct { get; set; }
    public int PendingPricingSeats { get; set; }
    public List<string> PendingPricingTiers { get; set; } = new();
}

public sealed class GovernanceRow
{
    public int Year { get; set; }
    public double CloudTokensOffprem { get; set; }
    public double HybridTokensOffprem { get; set; }
    public double LocallyRetainedTokens { get; set; }
}

public sealed class Summary
{
    public int FleetSize { get; set; }
    public double CapexTotal { get; set; }
    public double CapexPremium { get; set; }
    public double CapexFullTco { get; set; }
    public string CapexBasis { get; set; } = "premium";
    public int PendingPricingSeats { get; set; }
    public List<string> PendingPricingTiers { get; set; } = new();
    public double Cum3yrCloudUnoptimized { get; set; }
    public double Cum3yrCloudOptimized { get; set; }
    public double Cum3yrHybridOpex { get; set; }
    public double Cum3yrHybridTotalWithCapex { get; set; }
    public double Net3yrVsOptimized { get; set; }
    public double Net3yrVsUnoptimized { get; set; }
    public int? PaybackMonthsVsOptimized { get; set; }
    // Three billing lanes, cumulative 3-year:
    public double Cum3yrSubscription { get; set; }
    public double Cum3yrMetered { get; set; }
    public double Cum3yrLocalUnmeteredValue { get; set; }
    public bool SubscriptionEnabled { get; set; }
    public string SubscriptionLabel { get; set; } = "Subscription";
    public double SubscriptionPerSeatYear { get; set; }
}

public sealed class CumulativeSeries
{
    public List<int> Months { get; set; } = new();
    public List<double> Unoptimized { get; set; } = new();
    public List<double> Optimized { get; set; } = new();
    public List<double> HybridWithCapex { get; set; } = new();
}

// One named workload's contribution to the placement story. The OffMeter3yr
// column is an exact decomposition of the engine's avoided cost — every row sums
// to the headline 3-year avoided-vs-best-case (residual XL work contributes zero,
// because it is reserved for the cloud and never claimed as a local saving).
public sealed class WorkloadRow
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string Dept { get; set; } = "";
    public string Size { get; set; } = "";
    public string Leaf { get; set; } = "";
    public string Tier { get; set; } = "";
    public string Demo { get; set; } = "soon";
    public List<string> Silicon { get; set; } = new();
    public int SeatsTouched { get; set; }
    public double AnnualTasksY3 { get; set; }
    public double AnnualTokensY3 { get; set; }
    public double CloudIfAllCloud3yr { get; set; }
    public int LocalSharePct { get; set; }
    public double OffMeter3yr { get; set; }
}

public sealed class Projection
{
    public string RatesStamp { get; set; } = "";
    public string SiliconStamp { get; set; } = "";
    public Summary Summary { get; set; } = new();
    public SiliconMix SiliconMix { get; set; } = new();
    public List<YearRow> Years { get; set; } = new();
    public List<GovernanceRow> Governance { get; set; } = new();
    public List<WorkloadRow> Workloads { get; set; } = new();
    public CumulativeSeries Cumulative { get; set; } = new();
    public double? BreakEvenTasksPerUserDay { get; set; }
    public string TalkTrack { get; set; } = "";
}

// ---------------------------------------------------------------------------
// SCOPE forecaster output types (mirror compute_forecast.py).
// ---------------------------------------------------------------------------
public sealed class SizeHostability
{
    public string Size { get; set; } = "";
    public bool Hostable { get; set; }
    public bool FitsMemory { get; set; }
    public double DecodeTokS { get; set; }
    public double? WeightGb { get; set; }
}

public sealed class DeviceHeadroom
{
    public string Device { get; set; } = "";
    public string Label { get; set; } = "";
    public string Leaf { get; set; } = "";
    public string? Ceiling { get; set; }
    public double Tops { get; set; }
    public double MemBandwidthGbps { get; set; }
    public double MemoryGb { get; set; }
    public List<SizeHostability> Sizes { get; set; } = new();
}

public sealed class SeatForecast
{
    public string Label { get; set; } = "";
    public int Count { get; set; }
    public string CurrentSilicon { get; set; } = "";
    public List<string> Stack { get; set; } = new();
    public string? NeededSize { get; set; }
    public bool DeviceHostsNeededSize { get; set; }
    public List<string> RecommendedSilicon { get; set; } = new();
    public double OdcdTopsHoursDay { get; set; }
    public double SaturationPct { get; set; }
    public double EscalatedSharePct { get; set; }
    public int? RefreshTriggerYear { get; set; }
    public string? UpgradeKind { get; set; }
}

public sealed class FleetForecast
{
    public string ScopeStamp { get; set; } = "";
    public string SoftwareStamp { get; set; } = "";
    public string Client { get; set; } = "";
    public double TaskGrowthYoy { get; set; }
    public int FleetSize { get; set; }
    public double OdcdTopsHoursDay { get; set; }
    public double AvgSaturationPct { get; set; }
    public Dictionary<string, int> SizeDistribution { get; set; } = new();
    public Dictionary<string, int> RecommendedSiliconDistribution { get; set; } = new();
    public int SeatsNeedingUpgradeNow { get; set; }
    public Dictionary<int, int> RefreshTriggerByYear { get; set; } = new();
    public double EscalatedComputeSharePct { get; set; }
    public List<SeatForecast> Seats { get; set; } = new();
}
