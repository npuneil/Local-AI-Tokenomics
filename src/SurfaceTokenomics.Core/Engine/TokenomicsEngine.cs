using System.Text;

namespace SurfaceTokenomics.Core;

/// <summary>
/// Surface-silicon-aware, persona-driven tokenomics engine. A faithful C# port of
/// the Python <c>SurfaceTokenomicsEngine</c> — the single source of truth for all
/// math. Every customer-facing number is generated here; nothing is hand-typed.
///
/// Design laws (unchanged): three plans incl. the opponent's best case; a dynamic
/// placement boundary; documented conservative bias (100% cache hits, full annual
/// cloud price drops); NVIDIA pricing is never fabricated (Rule 7) — a blank price
/// yields a blank premium and those seats are tracked as pending, not costed.
/// </summary>
public sealed class TokenomicsEngine
{
    private readonly DataSpine _data;
    private readonly Dictionary<string, RateTier> _rates;
    private readonly double _refreshAllowance;
    private readonly ComputeForecaster _forecaster;

    private readonly TaskProfile _routine = new("routine", 15000, 4, 1000, 150);
    private readonly TaskProfile _complex = new("complex", 50000, 8, 3000, 400);

    public string RatesStamp => _data.RateCards.Stamp;
    public string SiliconStamp => _data.Silicon.Stamp;
    public DataSpine Data => _data;
    /// <summary>The built-in placeholder rate card, by tier — used to prefill the UI.</summary>
    public IReadOnlyDictionary<string, RateTier> DefaultRates => _rates;

    public TokenomicsEngine(DataSpine data)
    {
        _data = data;
        _rates = data.RateCards.Tiers;
        _forecaster = new ComputeForecaster(data);
        var baseline = data.Silicon.BaselineTier;
        if (baseline != null && data.Silicon.Tiers.TryGetValue(baseline, out var b) && b.DevicePrice.HasValue)
            _refreshAllowance = b.DevicePrice.Value;   // premiums measured over the table-stakes baseline
        else
            _refreshAllowance = data.Silicon.RefreshAllowance;
    }

    // Physics-implied ceiling on complex-work absorption (passthrough to the SCOPE
    // forecaster) — the share of the complex pool the deployed edge tier can host.
    // Exposed so the app and tests can read the same gate Project() applies.
    public double EffectiveComplexCeiling(Scenario s, string industry = "")
        => _forecaster.EffectiveComplexCeiling(s, industry);

    // ---- Surface silicon pricing -------------------------------------------
    public double? SiliconDevicePrice(string tier, double? ramGb = null)
    {
        if (!_data.Silicon.Tiers.TryGetValue(tier, out var t)) return null;
        if (t.DevicePrice is not double baseP) return null; // unpriced (NVIDIA) stays null
        double delta = 0.0;
        if (ramGb is double r && _data.Silicon.RamPricing is { } rp)
            delta = rp.Addon(r) - rp.Addon(t.MemoryGb); // nets to 0 at the tier's default RAM
        return Math.Max(0.0, baseP + delta);
    }

    public double? SiliconPremium(string tier, double? ramGb = null)
    {
        var p = SiliconDevicePrice(tier, ramGb);
        return p.HasValue ? Math.Max(0.0, p.Value - _refreshAllowance) : null;
    }

    private double? SeatCapex(PersonaSeat seat, bool fullTco)
        => fullTco ? SiliconDevicePrice(seat.Silicon, seat.RamGb) : SiliconPremium(seat.Silicon, seat.RamGb);

    // ---- Core loop simulation (ported verbatim) ----------------------------
    public double TaskCost(RateTier r, TaskProfile p)
    {
        double cost = 0.0;
        double ctx = p.BaseContext;
        double prevOutput = 0;
        for (int turn = 1; turn <= p.LoopTurns; turn++)
        {
            if (turn == 1)
            {
                cost += ctx * r.InputCacheWrite / 1e6;
            }
            else
            {
                double newTail = p.IncInput + prevOutput;
                double cachedPrefix = ctx - newTail;
                cost += cachedPrefix * r.InputCacheRead / 1e6;
                cost += newTail * r.InputCacheWrite / 1e6;
            }
            cost += p.IncOutput * r.OutputBase / 1e6;
            ctx += p.IncInput + p.IncOutput;
            prevOutput = p.IncOutput;
        }
        return cost;
    }

    // ---- Fleet rollup ------------------------------------------------------
    public SiliconMix BuildSiliconMix(Scenario s)
    {
        var rows = new Dictionary<string, SiliconMixTier>();
        foreach (var (tier, def) in _data.Silicon.Tiers)
        {
            var price = SiliconDevicePrice(tier);
            var premium = SiliconPremium(tier);
            rows[tier] = new SiliconMixTier
            {
                Label = def.Label,
                Seats = 0,
                Premium = premium.HasValue ? Math.Round(premium.Value, 2) : null,
                DevicePrice = price,
                CapexPremium = 0.0,
                CapexFull = 0.0,
                PendingPricing = price is null,
                Status = def.Status,
            };
        }
        foreach (var seat in s.Fleet)
        {
            if (!rows.TryGetValue(seat.Silicon, out var r)) continue;
            r.Seats += seat.Count;
            var prem = SiliconPremium(seat.Silicon);
            if (prem.HasValue) r.CapexPremium += seat.Count * prem.Value;
            var price = SiliconDevicePrice(seat.Silicon, seat.RamGb);
            if (price.HasValue) r.CapexFull += seat.Count * price.Value;
        }
        int fleetSize = Math.Max(1, s.FleetSize);
        int heavySeats = s.Fleet
            .Where(seat => _data.Silicon.Tiers.TryGetValue(seat.Silicon, out var t)
                           && (t.LocalModelCeiling == "M" || t.LocalModelCeiling == "L"))
            .Sum(seat => seat.Count);

        int pendingSeats = 0;
        var pendingTiers = new List<string>();
        foreach (var r in rows.Values)
        {
            if (r.PendingPricing)
            {
                r.CapexPremium = null;
                r.CapexFull = null;
                pendingSeats += r.Seats;
                if (r.Seats > 0) pendingTiers.Add(r.Label);
            }
            else
            {
                r.CapexPremium = Math.Round(r.CapexPremium ?? 0, 2);
                r.CapexFull = Math.Round(r.CapexFull ?? 0, 2);
            }
            r.SeatSharePct = Math.Round(100.0 * r.Seats / fleetSize, 1);
        }
        return new SiliconMix
        {
            Tiers = rows,
            HeavySeats = heavySeats,
            HeavySharePct = Math.Round(100.0 * heavySeats / fleetSize, 1),
            PendingPricingSeats = pendingSeats,
            PendingPricingTiers = pendingTiers,
        };
    }

    // ---- 3-year projection across three plans ------------------------------
    public Projection Project(Scenario s)
    {
        // Resolve cloud token pricing: a customer rate override per tier, else the
        // built-in placeholder card. Everything downstream is unchanged.
        RateTier R(string tier) =>
            (s.RateOverride != null && s.RateOverride.TryGetValue(tier, out var rt)) ? rt : _rates[tier];
        double uRoutineFlagship = TaskCost(R("flagship"), _routine);
        double uRoutineBudget = TaskCost(R("budget"), _routine);
        double uComplexFrontier = TaskCost(R("frontier"), _complex);

        // Optional metered-baseline calibration: anchor the modeled cloud token costs to
        // the customer's real current annual consumption spend, so every dollar downstream
        // speaks in their numbers. Scaling the three unit costs keeps all lanes and the
        // payback crossover consistent; capex and the flat subscription lane are untouched.
        // When no baseline is supplied (all shipped configs) factor == 1 -> nothing changes.
        if (s.MeteredBaselineAnnual is double baseline && baseline > 0)
        {
            double vR1 = 0, vC1 = 0;
            foreach (var seat in s.Fleet)
            {
                double t = seat.Count * seat.TasksPerDay * s.BusinessDays;
                vR1 += t * seat.RoutineShare;
                vC1 += t * (1.0 - seat.RoutineShare);
            }
            double year1Opt = vR1 * uRoutineBudget + vC1 * uComplexFrontier;
            if (year1Opt > 0)
            {
                double factor = baseline / year1Opt;
                uRoutineFlagship *= factor;
                uRoutineBudget *= factor;
                uComplexFrontier *= factor;
            }
        }

        var mix = BuildSiliconMix(s);
        double capexTotal = s.Fleet.Sum(seat => seat.Count * (SeatCapex(seat, s.ShowFullTco) ?? 0.0));
        double capexPremium = s.Fleet.Sum(seat => seat.Count * (SeatCapex(seat, false) ?? 0.0));
        double capexFull = s.Fleet.Sum(seat => seat.Count * (SeatCapex(seat, true) ?? 0.0));
        int fleetSize = s.FleetSize;

        var years = new List<YearRow>();
        double cumUnopt = 0, cumOpt = 0, cumHyb = 0, cumSub = 0, cumLocalVal = 0;

        double subPerSeat = (s.Subscription is { Enabled: true } sub) ? Math.Max(0.0, sub.PerSeatPerYear) : 0.0;

        // Phase 2: the hand-set absorption is an adoption RAMP; the physical CEILING on
        // how much complex work can run local comes from the deployed edge tier (derived
        // from the fleet, or Scenario.EdgeTier). NVIDIA-equipped fleets reach the
        // departmental rung => ceiling 1.0 => numbers unchanged; an all-NPU fleet with no
        // edge => ceiling ~0, so the model never claims complex savings the hardware
        // can't host. effectiveAbsorption = ramp x ceiling.
        double complexCeiling = _forecaster.EffectiveComplexCeiling(s, s.Industry);

        for (int idx = 0; idx < 3; idx++)
        {
            double deflation = Math.Pow(1.0 - s.PriceDeclineYoy, idx);
            double jevons = Math.Pow(1.0 + s.TaskGrowthYoy, idx);

            double volRoutine = 0, volComplex = 0;
            foreach (var seat in s.Fleet)
            {
                double seatTasks = (double)seat.Count * seat.TasksPerDay * s.BusinessDays * jevons;
                volRoutine += seatTasks * seat.RoutineShare;
                volComplex += seatTasks * (1.0 - seat.RoutineShare);
            }
            double annualTasks = volRoutine + volComplex;
            double blendedTasksDay = fleetSize > 0 ? annualTasks / (fleetSize * s.BusinessDays) : 0.0;

            double cRf = uRoutineFlagship * deflation;
            double cRb = uRoutineBudget * deflation;
            double cCf = uComplexFrontier * deflation;

            double absorption = s.LocalComplexAbsorption[idx] * complexCeiling;
            double volComplexCloud = volComplex * (1.0 - absorption);

            double yUnopt = volRoutine * cRf + volComplex * cCf;
            double yOpt = volRoutine * cRb + volComplex * cCf;
            double yHybrid = volComplexCloud * cCf;

            // three billing lanes (mirror Python): Subscription is a flat parallel
            // baseline; Metered is the per-token residual; Local is the value moved
            // on-device (= what metering it would have cost). Subscription is never
            // netted against the hybrid plan.
            double ySubscription = subPerSeat * fleetSize;
            double yMetered = yHybrid;
            double yLocalValue = yOpt - yHybrid;

            cumUnopt += yUnopt;
            cumOpt += yOpt;
            cumHyb += yHybrid;
            cumSub += ySubscription;
            cumLocalVal += yLocalValue;

            double overallLocalShare = annualTasks > 0
                ? (volRoutine + volComplex * absorption) / annualTasks : 0.0;

            years.Add(new YearRow
            {
                Year = idx + 1,
                TasksPerUserDay = Math.Round(blendedTasksDay, 1),
                LocalComplexAbsorptionPct = (int)Math.Round(absorption * 100),
                OverallLocalSharePct = (int)Math.Round(overallLocalShare * 100),
                CloudUnoptimizedOpex = Math.Round(yUnopt, 2),
                CloudOptimizedOpex = Math.Round(yOpt, 2),
                HybridOpex = Math.Round(yHybrid, 2),
                AvoidedVsOptimized = Math.Round(yOpt - yHybrid, 2),
                AvoidedVsUnoptimized = Math.Round(yUnopt - yHybrid, 2),
                SubscriptionOpex = Math.Round(ySubscription, 2),
                MeteredOpex = Math.Round(yMetered, 2),
                LocalUnmeteredValue = Math.Round(yLocalValue, 2),
            });
        }

        double netVsOpt = cumOpt - (cumHyb + capexTotal);
        double netVsUnopt = cumUnopt - (cumHyb + capexTotal);

        int? payback = null;
        double running = 0.0;
        foreach (var y in years)
        {
            double monthly = y.AvoidedVsOptimized / 12.0;
            for (int m = 1; m <= 12; m++)
            {
                running += monthly;
                if (running >= capexTotal) { payback = (y.Year - 1) * 12 + m; break; }
            }
            if (payback.HasValue) break;
        }

        var proj = new Projection
        {
            RatesStamp = RatesStamp,
            SiliconStamp = SiliconStamp,
            SiliconMix = mix,
            Years = years,
            Summary = new Summary
            {
                FleetSize = fleetSize,
                CapexTotal = Math.Round(capexTotal, 2),
                CapexPremium = Math.Round(capexPremium, 2),
                CapexFullTco = Math.Round(capexFull, 2),
                CapexBasis = s.ShowFullTco ? "full_device" : "premium",
                PendingPricingSeats = mix.PendingPricingSeats,
                PendingPricingTiers = mix.PendingPricingTiers,
                Cum3yrCloudUnoptimized = Math.Round(cumUnopt, 2),
                Cum3yrCloudOptimized = Math.Round(cumOpt, 2),
                Cum3yrHybridOpex = Math.Round(cumHyb, 2),
                Cum3yrHybridTotalWithCapex = Math.Round(cumHyb + capexTotal, 2),
                Net3yrVsOptimized = Math.Round(netVsOpt, 2),
                Net3yrVsUnoptimized = Math.Round(netVsUnopt, 2),
                PaybackMonthsVsOptimized = payback,
                Cum3yrSubscription = Math.Round(cumSub, 2),
                Cum3yrMetered = Math.Round(cumHyb, 2),
                Cum3yrLocalUnmeteredValue = Math.Round(cumLocalVal, 2),
                SubscriptionEnabled = subPerSeat > 0,
                SubscriptionLabel = s.Subscription?.Label ?? "Subscription",
                SubscriptionPerSeatYear = subPerSeat,
            },
        };
        return proj;
    }

    // ---- Governance exposure -----------------------------------------------
    public List<GovernanceRow> GovernanceExposure(Scenario s)
    {
        long tokensRoutine = _routine.BaseContext + (long)_routine.LoopTurns * (_routine.IncInput + _routine.IncOutput);
        long tokensComplex = _complex.BaseContext + (long)_complex.LoopTurns * (_complex.IncInput + _complex.IncOutput);
        var rows = new List<GovernanceRow>();
        double complexCeilingG = _forecaster.EffectiveComplexCeiling(s, s.Industry);
        for (int idx = 0; idx < 3; idx++)
        {
            double jevons = Math.Pow(1.0 + s.TaskGrowthYoy, idx);
            double volRoutine = 0, volComplex = 0;
            foreach (var seat in s.Fleet)
            {
                double seatTasks = (double)seat.Count * seat.TasksPerDay * s.BusinessDays * jevons;
                volRoutine += seatTasks * seat.RoutineShare;
                volComplex += seatTasks * (1.0 - seat.RoutineShare);
            }
            double absorption = s.LocalComplexAbsorption[idx] * complexCeilingG;
            double cloudTokens = volRoutine * tokensRoutine + volComplex * tokensComplex;
            double hybridTokens = volComplex * (1.0 - absorption) * tokensComplex;
            rows.Add(new GovernanceRow
            {
                Year = idx + 1,
                CloudTokensOffprem = Math.Round(cloudTokens),
                HybridTokensOffprem = Math.Round(hybridTokens),
                LocallyRetainedTokens = Math.Round(cloudTokens - hybridTokens),
            });
        }
        return rows;
    }

    // ---- Per-workload placement decomposition ------------------------------
    // Decomposes the SAME routine/complex pools the projection uses across the
    // named-workload spine, so the granular view never contradicts the headline.
    // OffMeter3yr reconciles EXACTLY to the per-year avoided-vs-optimized:
    //   routine work is fully local (saves the budget rate);
    //   the complex absorption pool is shared only among complex (non-residual)
    //   workloads, weighted by volume x local_pct;
    //   residual XL work stays on the cloud meter and is never a local saving.
    // The rates honour any customer cloud-model / custom-rate override.
    // Rule 12 relevance test: universal workloads apply to every industry; else
    // the workload's industries[] must include the client industry.
    public static bool IsRelevant(Workload w, string industry)
        => string.IsNullOrEmpty(industry) || w.Universal ||
           (w.Industries != null && w.Industries.Contains(industry));

    public List<WorkloadRow> WorkloadBreakdown(Scenario s)
    {
        var lib = _data.Workloads.Library;
        if (lib.Count == 0) return new List<WorkloadRow>();
        // Rule 12 — industry relevance: keep universal workloads + those tagged for
        // the client's industry. The routine/complex pools are unchanged (they come
        // from seat volumes), so filtering only re-distributes the SAME dollars
        // across the relevant workloads — the headline still reconciles exactly.
        if (!string.IsNullOrEmpty(s.Industry))
        {
            var relevant = lib.Where(w => IsRelevant(w, s.Industry)).ToList();
            if (relevant.Count > 0) lib = relevant;
        }

        RateTier R(string tier) =>
            (s.RateOverride != null && s.RateOverride.TryGetValue(tier, out var rt)) ? rt : _rates[tier];
        double budgetBase = TaskCost(R("budget"), _routine);
        double frontierBase = TaskCost(R("frontier"), _complex);
        long tokRoutine = _routine.BaseContext + (long)_routine.LoopTurns * (_routine.IncInput + _routine.IncOutput);
        long tokComplex = _complex.BaseContext + (long)_complex.LoopTurns * (_complex.IncInput + _complex.IncOutput);

        bool Routine(Workload w) => w.Tier == "routine";
        var fleetPersonas = s.Fleet.Select(f => f.Persona).ToHashSet();
        var present = lib.Where(w => w.Personas.Any(fleetPersonas.Contains)).ToList();
        if (present.Count == 0) present = lib;                       // never blank the view

        var routineWl = present.Where(Routine).ToList();
        var complexWl = present.Where(w => !Routine(w)).ToList();    // complex + residual
        var absorbableWl = present.Where(w => w.Tier == "complex").ToList(); // gets the local pool

        var vol = present.ToDictionary(w => w.Id, _ => new double[3]); // tasks/yr per year
        var offMeter = present.ToDictionary(w => w.Id, _ => 0.0);      // 3-yr $ off the meter
        var cloudAll = present.ToDictionary(w => w.Id, _ => 0.0);      // 3-yr cloud cost if never local

        // Same hardware ceiling as Project(), so the granular breakdown reconciles to the
        // headline exactly (absorption = ramp x deployed-edge ceiling).
        double complexCeilingW = _forecaster.EffectiveComplexCeiling(s, s.Industry);
        for (int idx = 0; idx < 3; idx++)
        {
            double deflation = Math.Pow(1.0 - s.PriceDeclineYoy, idx);
            double jevons = Math.Pow(1.0 + s.TaskGrowthYoy, idx);
            double absorption = s.LocalComplexAbsorption[idx] * complexCeilingW;
            double cRb = budgetBase * deflation;
            double cCf = frontierBase * deflation;

            // 1) split each seat's routine + complex task volume across the
            //    workloads that seat's persona runs (by weight), so the per-year
            //    routine/complex totals match the projection exactly.
            foreach (var seat in s.Fleet)
            {
                double seatTasks = (double)seat.Count * seat.TasksPerDay * s.BusinessDays * jevons;
                double rVol = seatTasks * seat.RoutineShare;
                double cVol = seatTasks * (1.0 - seat.RoutineShare);

                var rElig = routineWl.Where(w => w.Personas.Contains(seat.Persona)).ToList();
                if (rElig.Count == 0) rElig = routineWl;
                double rwSum = rElig.Sum(w => w.Weight);
                if (rwSum > 0) foreach (var w in rElig) vol[w.Id][idx] += rVol * (w.Weight / rwSum);

                var cElig = complexWl.Where(w => w.Personas.Contains(seat.Persona)).ToList();
                if (cElig.Count == 0) cElig = complexWl;
                double cwSum = cElig.Sum(w => w.Weight);
                if (cwSum > 0) foreach (var w in cElig) vol[w.Id][idx] += cVol * (w.Weight / cwSum);
            }

            // 2) the year's pools (mirror Project): routine saves the budget rate,
            //    the absorbed share of complex saves the frontier rate.
            double volRoutineY = routineWl.Sum(w => vol[w.Id][idx]);
            double volComplexY = complexWl.Sum(w => vol[w.Id][idx]);
            double routinePool = volRoutineY * cRb;
            double complexPool = volComplexY * cCf * absorption;

            // 3) routine workloads each take their share of the (fully local) routine pool.
            if (volRoutineY > 0)
                foreach (var w in routineWl)
                    offMeter[w.Id] += routinePool * (vol[w.Id][idx] / volRoutineY);

            // 4) the absorbed complex pool is shared only among absorbable (non-residual)
            //    workloads, weighted by volume x local_pct. Residual XL gets none.
            double aw = absorbableWl.Sum(w => vol[w.Id][idx] * (w.LocalPct / 100.0));
            if (aw > 0)
                foreach (var w in absorbableWl)
                    offMeter[w.Id] += complexPool * (vol[w.Id][idx] * (w.LocalPct / 100.0) / aw);

            // 5) descriptive "if it never left the cloud" cost: routine at budget, complex/residual at frontier.
            foreach (var w in routineWl) cloudAll[w.Id] += vol[w.Id][idx] * cRb;
            foreach (var w in complexWl) cloudAll[w.Id] += vol[w.Id][idx] * cCf;
        }

        int SeatsFor(Workload w) => s.Fleet.Where(f => w.Personas.Contains(f.Persona)).Sum(f => f.Count);

        return present.Select(w => new WorkloadRow
        {
            Id = w.Id, Label = w.Label, Dept = w.Dept, Size = w.Size, Leaf = w.Leaf,
            Tier = w.Tier, Demo = w.Demo, Silicon = w.Silicon,
            SeatsTouched = SeatsFor(w),
            AnnualTasksY3 = Math.Round(vol[w.Id][2]),
            AnnualTokensY3 = Math.Round(vol[w.Id][2] * (Routine(w) ? tokRoutine : tokComplex)),
            CloudIfAllCloud3yr = Math.Round(cloudAll[w.Id], 2),
            LocalSharePct = (int)Math.Round(w.LocalPct),
            OffMeter3yr = Math.Round(offMeter[w.Id], 2),
        })
        .OrderByDescending(r => r.OffMeter3yr)
        .ToList();
    }
    public CumulativeSeries CumulativeSeries(Projection p)
    {
        double capex = p.Summary.CapexTotal;
        double runU = 0, runO = 0, runH = capex;
        var su = new List<double> { 0.0 };
        var so = new List<double> { 0.0 };
        var sh = new List<double> { Math.Round(runH, 2) };
        foreach (var y in p.Years)
        {
            double mU = y.CloudUnoptimizedOpex / 12.0;
            double mO = y.CloudOptimizedOpex / 12.0;
            double mH = y.HybridOpex / 12.0;
            for (int i = 0; i < 12; i++)
            {
                runU += mU; runO += mO; runH += mH;
                su.Add(Math.Round(runU, 2));
                so.Add(Math.Round(runO, 2));
                sh.Add(Math.Round(runH, 2));
            }
        }
        return new CumulativeSeries
        {
            Months = Enumerable.Range(0, 37).ToList(),
            Unoptimized = su, Optimized = so, HybridWithCapex = sh,
        };
    }

    // ---- Break-even (bisection over full engine runs) ----------------------
    public double? BreakEvenTasksPerDay(Scenario s)
    {
        double baseBlended = s.FleetSize > 0
            ? s.Fleet.Sum(seat => (double)seat.Count * seat.TasksPerDay) / s.FleetSize : 0.0;

        double NetAt(double mult)
        {
            var scaled = s.Fleet.Select(seat => new PersonaSeat
            {
                Label = seat.Label, Count = seat.Count, TasksPerDay = seat.TasksPerDay * mult,
                RoutineShare = seat.RoutineShare, Silicon = seat.Silicon,
                LocalSize = seat.LocalSize, Persona = seat.Persona,
            }).ToList();
            var scn = CloneWithFleet(s, scaled);
            return Project(scn).Summary.Net3yrVsOptimized;
        }

        double lo = 0.001, hi = 100.0;
        if (NetAt(hi) < 0) return null;
        if (NetAt(lo) >= 0) return Math.Round(baseBlended * lo, 1);
        for (int i = 0; i < 40; i++)
        {
            double mid = (lo + hi) / 2;
            if (NetAt(mid) >= 0) hi = mid; else lo = mid;
        }
        return Math.Round(baseBlended * hi, 1);
    }

    private static Scenario CloneWithFleet(Scenario s, List<PersonaSeat> fleet) => new()
    {
        Fleet = fleet,
        BusinessDays = s.BusinessDays,
        PriceDeclineYoy = s.PriceDeclineYoy,
        TaskGrowthYoy = s.TaskGrowthYoy,
        LocalComplexAbsorption = s.LocalComplexAbsorption,
        ShowFullTco = s.ShowFullTco,
        RateOverride = s.RateOverride,
        Subscription = s.Subscription,
        MeteredBaselineAnnual = s.MeteredBaselineAnnual,
        Industry = s.Industry,
        EdgeTier = s.EdgeTier,
    };

    // ---- Full run ----------------------------------------------------------
    public Projection Run(Scenario s, ClientConfig? client = null)
    {
        var proj = Project(s);
        proj.Governance = GovernanceExposure(s);
        proj.Workloads = WorkloadBreakdown(s);
        proj.Cumulative = CumulativeSeries(proj);
        proj.BreakEvenTasksPerUserDay = BreakEvenTasksPerDay(s);
        proj.TalkTrack = TalkTrack(proj, client);
        return proj;
    }

    // ---- Code-locked narrative ---------------------------------------------
    public string TalkTrack(Projection d, ClientConfig? client)
    {
        var s = d.Summary;
        var y1 = d.Years[0]; var y2 = d.Years[1]; var y3 = d.Years[2];
        string M(double v) => Math.Abs(v) >= 1e6
            ? $"{v / 1e6:0.00} million dollars"
            : $"{v:#,##0} dollars";
        string T(double v) => v.ToString("0.#");
        string pbText = s.PaybackMonthsVsOptimized.HasValue
            ? $"{s.PaybackMonthsVsOptimized} months" : "beyond the 36 month horizon";
        string name = client?.DisplayName ?? "this organization";

        var sb = new StringBuilder();
        sb.AppendLine($"THE 90 SECOND PITCH (every number below was generated by the engine for {name};");
        sb.AppendLine($"cloud rates stamp: {d.RatesStamp}; Surface pricing stamp: {d.SiliconStamp})");
        sb.AppendLine();
        sb.AppendLine("Autonomous agents loop: plan, act, call tools, check, repeat. Cloud platforms do");
        sb.AppendLine("not remember the previous step, so the agent re-sends its entire history every");
        sb.AppendLine("cycle, and the cloud bills you to re-read it even with caching. Most of your token");
        sb.AppendLine("budget is not buying answers. It is paying a memory tax as the agent re-reads its");
        sb.AppendLine("own history.");
        sb.AppendLine();
        sb.AppendLine($"A sharp architect routes routine work to a cheap model; we built that exact plan in");
        sb.AppendLine($"as the line to beat. Across {s.FleetSize:#,##0} Surface seats running a blended");
        sb.AppendLine($"{T(y1.TasksPerUserDay)} agentic tasks per user per day, the discounted cloud plan costs");
        sb.AppendLine($"{M(y1.CloudOptimizedOpex)} in Year 1. The hybrid plan costs {M(y1.HybridOpex)} to");
        sb.AppendLine($"operate, plus a one-time Surface hardware premium of {M(s.CapexTotal)} over the laptop");
        sb.AppendLine("refresh you were already going to buy. Year 1 is a capital investment to stand up the");
        sb.AppendLine("capability, not a savings story.");
        sb.AppendLine();
        sb.AppendLine($"The boundary then moves. In Year 1 your Surface devices already handle the routine");
        sb.AppendLine($"{y1.OverallLocalSharePct} percent of the work on-device, at zero variable cost. By Year 2");
        sb.AppendLine($"heavier Surface silicon takes on {y2.LocalComplexAbsorptionPct} percent of the complex");
        sb.AppendLine($"work too, lifting the local share to {y2.OverallLocalSharePct} percent; by Year 3 it");
        sb.AppendLine($"reaches {y3.OverallLocalSharePct} percent. By Year 3 the discounted cloud bill is");
        sb.AppendLine($"{M(y3.CloudOptimizedOpex)} per year while the hybrid bill is {M(y3.HybridOpex)}.");
        sb.AppendLine();
        sb.AppendLine($"Over three years the discounted cloud plan totals {M(s.Cum3yrCloudOptimized)}. The hybrid");
        sb.AppendLine($"plan, Surface hardware fully included, totals {M(s.Cum3yrHybridTotalWithCapex)}. Net");
        sb.AppendLine($"result: {M(s.Net3yrVsOptimized)} against the architect's best case, with full payback at");
        sb.AppendLine($"{pbText}. Against an unoptimized cloud rollout the gap is {M(s.Net3yrVsUnoptimized)}.");
        sb.AppendLine();
        sb.AppendLine("And the model is biased against its own conclusion: it grants the cloud perfect cache");
        sb.AppendLine("hits and full annual price drops. The sliders are yours.");
        return sb.ToString().TrimEnd();
    }

    // ---- Scenario construction from a client config (hardened) -------------
    private static double CoerceDouble(double? v, double dflt) => v ?? dflt;

    private double[] SanitizeAbsorption(List<double>? raw)
    {
        double[] bas = { 0.0, 0.40, 0.65 };
        var outv = new double[3];
        for (int i = 0; i < 3; i++)
        {
            double v = (raw != null && i < raw.Count) ? raw[i] : bas[i];
            outv[i] = Math.Min(0.95, Math.Max(0.0, v));
        }
        outv[0] = 0.0;
        outv[1] = Math.Max(outv[0], outv[1]);
        outv[2] = Math.Max(outv[1], outv[2]);
        return outv;
    }

    public Scenario ScenarioFromClient(ClientConfig cfg, bool showFullTco = false)
    {
        var personas = _data.Personas.Library;
        var tiers = _data.Silicon.Tiers;
        string fallbackSilicon = _data.Silicon.BaselineTier is { } bt && tiers.ContainsKey(bt)
            ? bt : tiers.Keys.First();

        var seats = new List<PersonaSeat>();
        foreach (var row in cfg.Fleet)
        {
            personas.TryGetValue(row.Persona ?? "", out var arch);
            string silicon = row.Silicon ?? arch?.DefaultSilicon ?? fallbackSilicon;
            if (!tiers.ContainsKey(silicon)) silicon = fallbackSilicon;
            string localSize = row.LocalSize ?? arch?.DefaultLocalSize ?? "XS";
            int count = Math.Max(0, (int)Math.Round(row.Count));
            double tasks = Math.Max(0.0, CoerceDouble(row.TasksPerDay, arch?.TasksPerDay ?? 10));
            double routine = Math.Min(1.0, Math.Max(0.0, CoerceDouble(row.RoutineShare, arch?.RoutineShare ?? 0.8)));
            seats.Add(new PersonaSeat
            {
                Label = !string.IsNullOrWhiteSpace(row.Label) ? row.Label! : arch?.Label ?? "Seat",
                Count = count, TasksPerDay = tasks, RoutineShare = routine,
                Silicon = silicon, LocalSize = localSize, Persona = row.Persona ?? "",
                RamGb = row.RamGb,
            });
        }
        var sc = cfg.Scenario ?? new ScenarioConfig();
        return new Scenario
        {
            Fleet = seats,
            BusinessDays = Math.Max(1, (int)Math.Round(sc.BusinessDays)),
            PriceDeclineYoy = Math.Min(0.95, Math.Max(0.0, sc.PriceDeclineYoy)),
            TaskGrowthYoy = Math.Max(0.0, sc.TaskGrowthYoy),
            LocalComplexAbsorption = SanitizeAbsorption(sc.LocalComplexAbsorption),
            ShowFullTco = showFullTco,
            Subscription = cfg.Subscription,
            Industry = cfg.Industry ?? "",
            EdgeTier = string.IsNullOrWhiteSpace(sc.EdgeTier) ? null : sc.EdgeTier!.Trim(),
        };
    }
}
