# Local AI Tokenomics 📊

A native **WinUI 3 / C# / .NET 9** desktop app that makes the financial case for
**Local + Hybrid AI** on Surface. It turns a fleet's current AI spend into a
three-year picture: what they pay today across three billing lanes, how much of that
work can move **on-device** onto the Surfaces they're already refreshing, and the
**net savings and payback** that follow. It runs natively on the Surface silicon it
models — Intel **x64** and Snapdragon **ARM64** as co-equal first-class targets.

Persona × silicon × RAM fleet modeling, a physics-based on-device sizing engine
(**SCOPE**), and a guided eight-step conversation, all reconciled to the headline by a
golden-number test harness. Every screen carries a **DEMO** badge — this is a
sample-code demonstration, not a product. The bundled companies (**Zava**, **Contoso**,
**Fabrikam**, **Zava University**) are **fictional** and all figures are illustrative.

## On-Device AI Prototypes & Sample Code

### Overview

This repository contains prototypes, demos, and sample code that illustrate patterns
for building on-device AI solutions and for modeling their economics. The content is
provided for educational and demonstration purposes only to help developers and
business leaders explore ideas and implementation approaches.

This repository does not contain Microsoft products and is not a supported or
production-ready offering. "Zava", "Contoso", "Fabrikam", and "Zava University" are
fictional brands used as sample-code branding and are not based on, nor affiliated
with, any real company or institution.

### Prototype & Sample Code Disclosure

- All code and demos are experimental prototypes or samples.
- They may be incomplete, change without notice, or be removed at any
  time.
- The contents are provided "as-is," without warranties or guarantees of
  any kind.

### No Product, Performance, or Business Claims

- This repository makes no claims about performance, accuracy,
  productivity, efficiency, cost savings, reliability, or security.
- Any example outputs, screenshots, logs, **cost figures, savings
  percentages, payback periods, or token-spend projections** are illustrative only
  and should not be interpreted as typical or expected results. The
  tokenomics model is a working hypothesis for discussion, computed against
  tunable, stamped placeholder constants in the JSON data spine, not a benchmark
  and not a quote.

### AI Output Variability

- AI and machine-learning outputs may be non-deterministic, incomplete,
  or incorrect.
- Example outputs shown here are not guaranteed and may vary across runs,
  devices, or environments.

### Responsible AI Considerations

- These samples are intended to demonstrate technical patterns, not
  validated AI systems.
- Developers and operators are responsible for evaluating fairness,
  reliability, privacy, accessibility, and safety before using similar
  approaches in any real workflow.
- Do not deploy AI solutions based on this code without appropriate
  testing, human oversight, and domain-specific safeguards.

### No Financial, Investment, Procurement, Legal, or Tax Advice

This application models AI billing lanes, hardware capex, cloud token spend, net
savings, and payback for illustrative fleets. **Nothing produced by this application
constitutes financial, investment, procurement, accounting, legal, or tax advice, nor
a pricing quote.** It is an illustrative model driven by stamped placeholder
constants. Device prices, cloud token rates, and subscription costs are
representative placeholders, not offers. Real purchasing and budgeting decisions
remain bound by applicable laws, contracts, and institutional policies, and must be
validated against current published pricing and qualified human review before any use
that touches real budgets or procurement.

### Data & Fictitious Content

- All bundled client configurations, personas, workloads, silicon specs, and cost
  constants are **synthetic** and composed for this demo.
- The shipped clients — Zava, Contoso, Fabrikam, and Zava University — are entirely
  **fictional**. No real customer data, contract terms, or confidential information
  is present.
- Do not paste real confidential or non-public information (real customer names,
  contracted rates, fleet inventories) into this app without proper authorization;
  the `.gitignore` keeps any local client file you add out of source control by
  default (see **Clients & onboarding**).

### Third-Party Components

- The repository references third-party libraries and tools (including the Windows
  App SDK / WinUI 3, .NET, and ClosedXML).
- Use of those components is subject to their respective licenses and
  terms.

### No Endorsement / No Affiliation

This is an independent reference demo. "Zava", "Contoso", "Fabrikam", and "Zava
University" are fictional brands. Use of any organization or product name (including
but not limited to Microsoft, Surface, Intel, Qualcomm Snapdragon, and NVIDIA) is for
descriptive context only and does not imply affiliation, sponsorship, or endorsement
by any of those organizations. NVIDIA silicon is modeled as an unpriced compute tier
only and is never costed.

### No Support

The repository owner does not provide support, SLAs, or warranties for the
contents of this repository.

### Summary

By using this repository, you acknowledge that it contains illustrative
prototypes and sample code only, not supported or production-ready
software, and that any use of it in a real financial, procurement, operational, or
commercial setting is solely at your own risk and subject to your own
legal, regulatory, professional, and operational duties.

---

## The guided flow

A client-ready conversation the presenter walks top to bottom; the left rail tracks
% complete.

1. **The Fleet** — personas × Surface silicon × **RAM**, editable per row.
2. **Cloud AI Intake — where are you today?** A high-level form that captures the two
   anchors:
   - **Current AI subscriptions** (e.g. Microsoft 365 Copilot) → sets the
     **Subscription** baseline. Enter licensed users, per-seat (or total) cost, and
     period; the per-seat/year and the fleet total compute live. Surface *complements*
     this lane — it never nets against it.
   - **Current consumption spend** (Azure, GitHub token billing, other pay-per-use)
     → anchors the **Metered · Cloud** baseline. If the customer knows their number,
     the whole model calibrates to it; if not, it's estimated from the fleet.
3. **The Memory Tax** — the three billing lanes as they stand today.
4. **Three Plans** — cumulative three-year spend across cloud-unoptimized,
   cloud-optimized, and the local-hybrid plan (with the Surface capex from month zero).
5. **What Moves to the Edge** — SCOPE on-device headroom and the workload mix.
6. **The Surface Investment** — device × silicon mix and the one-time premium.
7. **The Payoff** — net savings and payback once work moves local.
8. **The Roadmap** — the ROI × difficulty quadrant.

## Three billing lanes

The dashboard frames the same firm's AI spend across **three billing lanes** — the
crux of the local-AI story — all generated by the engine and reconciled to the
headline:

- **Subscription** — a per-seat baseline the firm already pays (e.g. **Microsoft 365
  Copilot**). Set per client via `subscription: { label, per_seat_per_year, enabled }`.
  It is a **parallel, complementary** cloud line — Surface never nets against it.
  Absent ⇒ lane off / $0.
- **Metered · Cloud** — pay-per-token agentic work still on the meter in the hybrid plan.
- **Local · Unmetered** — value moved on-device (= what metering it would have cost);
  $0 variable.

`Metered + Local = Cloud-Optimized` every year and over three years (verified in the
test harness). For the **Fabrikam** professional-services example (50,000 seats, E5 +
Copilot across the board): **$180.0M Subscription · $108.6M Metered · $99.8M Local**
— all illustrative.

**Industry relevance:** each client carries an `industry`; each workload is `universal`
or tagged with `industries[]`. The breakdown and the live-demo shelf show only relevant
workloads. Filtering re-distributes the same pools, so the headline still reconciles
exactly.

## Local AI Headroom — SCOPE (t-shirt sizing + RAM)

`Engine/ComputeForecaster.cs` is the **SCOPE** engine (Surface Compute & On-device
Placement Estimator) — the foundation of the t-shirt size model. It forecasts each
Surface's **local AI ceiling** (the largest t-shirt size it can host) from device
physics, not datasheet peaks:

- **Prefill is compute-bound** (accelerator TOPS), **decode is memory-bandwidth-bound**
  (one weight pass per generated token, GB/s), **fit is capacity-bound** (quantized
  weights + KV cache vs RAM).
- **RAM is a configurable variable** (8 / 16 / 32 / 64 GB on Intel and Snapdragon). It
  moves the fit ceiling, the comfort band, *and* the device price — so the model
  reflects the exact configuration modeled.
- A size is *hostable* only if it fits **and** decodes at/above the interactive floor.
  Snapdragon X2 and Intel Core Ultra Series 3 → **S/M depending on RAM**; an unpriced
  RTX laptop concept tier → **XL**; a pre-release Surface RTX Spark Dev Box → **XXL**.
  NVIDIA stays a compute/TOPS tier — **unpriced** — and its sizing values are planning
  assumptions only.

The **Local AI Headroom** card renders the silicon × t-shirt physics matrix and the
**fleet-ceiling ladder** (how much workload volume stays local at on-device → +desktop
GPU → +departmental). A standalone interactive **SCOPE sizer**
(`Core/Tools/SizingHtml.cs`) exports the device matrix, per-persona device
recommendations, a workload checklist, and the RAM × size fit-comfort grid.

### Fleet-driven absorption (hardware gates the savings)

The Payoff's Local savings aren't a free dial. The engine computes an **effective
complex-absorption ceiling** — the share of the complex (M/L) work pool the
deployment's **on-prem edge tier** can host — and multiplies the hand-set adoption ramp
by it (`absorption = ramp × ceiling`, `ComputeForecaster.EffectiveComplexCeiling`).
The edge tier comes from the client's `scenario.edge_tier`
(`ondevice` / `desktop` / `departmental`) or is derived from the fleet's best device
ceiling. An all-NPU fleet with no edge tops out near **0** complex absorption — the
model refuses to claim frontier-class savings a laptop NPU can't host; adding a
departmental edge box is the visible lever that unlocks it.

## Metered cloud AI rates (customer rates)

The model runs on the customer's real numbers: enter **cost per 1M tokens**
(input/output) for the cloud roles, or pick the cloud models you use from a catalog
(`Core/Data/cloud_models.json`) and the rates fill in. Cache read/write are derived
automatically (read ≈ 0.10× input, write ≈ 1.25× input). Leaving both on "Default"
uses the built-in placeholder card. Catalog prices are **approximate public list
prices, stamped — verify before use.**

## Solution layout

```
SurfaceTokenomics.WinUI/
  SurfaceTokenomics.sln
  src/
    SurfaceTokenomics.Core/        # .NET 9 class library — the engine (no UI)
      Data/                        # the JSON data spine (embedded resources)
        silicon.json, models.json, personas.json, rate_cards.json,
        workloads.json, software.json, scope_coefficients.json, cloud_models.json
        clients/ _template.json, zava.json, contoso.json, fabrikam.json,
                 zava_university.json                       # all fictional
      Engine/ Models.cs, DataSpine.cs, TokenomicsEngine.cs, ComputeForecaster.cs
      Tools/  SizingHtml.cs, RoadmapHtml.cs, WorkloadsXlsx.cs
    SurfaceTokenomics.App/         # WinUI 3 desktop app (x64;ARM64, MSIX)
      App.xaml, MainWindow.xaml, Controls/SurfaceDashboard.xaml(.cs)
  tools/  SurfaceTokenomics.WorkloadsTool/   # CLI: workload/roadmap/sizing exporters
  tests/  SurfaceTokenomics.Tests/           # golden-number parity + invariant harness
  collateral/                                # generic customer & partner one-pagers
```

`SurfaceTokenomics.Core` is the single source of truth for all math. The data spine is
JSON, embedded in the Core assembly, so the engine is self-contained for both the app
and the test harness.

## Build & run

```powershell
# x64 (Intel)
dotnet build src\SurfaceTokenomics.App\SurfaceTokenomics.App.csproj -c Release -p:Platform=x64

# ARM64 (Snapdragon) — co-equal target, never x64-only
dotnet build src\SurfaceTokenomics.App\SurfaceTokenomics.App.csproj -c Release -p:Platform=ARM64 -r win-arm64

# golden-number parity + invariants (engine reconciles every client end-to-end)
dotnet run --project tests\SurfaceTokenomics.Tests -c Release
```

Then open the `.sln` in Visual Studio and **F5**. To run outside Visual Studio, publish
self-contained (bundles the Windows App SDK so no separate runtime install is needed):

```powershell
dotnet publish src\SurfaceTokenomics.App\SurfaceTokenomics.App.csproj -c Release -p:Platform=x64 `
  -r win-x64 --self-contained true -p:WindowsAppSDKSelfContained=true -p:WindowsPackageType=None `
  -o dist\LocalAITokenomics-win-x64        # then run dist\...\SurfaceTokenomics.App.exe
```

## Verified reconciliation

The engine is pinned by a test harness that reconciles **every** bundled client
end-to-end — net identity, per-year and three-year lane reconciliation, the cumulative
chart series, the per-workload breakdown, and the chart's payback crossover vs the
headline payback. Two of the fictional golden clients (all figures illustrative):

| Client | Industry | Fleet | Surface capex | 3-yr net vs cloud-optimized | Payback |
| --- | --- | --- | --- | --- | --- |
| **Zava** | Retail | 28,000 | $9.60M | **+$31.48M** | 22 mo |
| **Contoso** | Cross-industry | 20,000 | $1.92M | **+$10.59M** | 18 mo |

NVIDIA pricing is blank/pending: its premium and capex render as **—** and its seats
are tracked as pending, never costed.

## Clients & onboarding

The repo ships five **fictional** demo clients — `zava` (retail), `contoso`
(cross-industry), `fabrikam` (professional services), `zava_university` (higher
education), and `_template` (copy this to start a new one). To onboard a client, add
`Core/Data/clients/<name>.json` (same schema) and rebuild.

> **Names.** Real-customer configs must never reach source control. The `.gitignore`
> ignores *every* client JSON except the allow-listed fictional ones, so any
> real-customer file you create locally stays on your machine by default.

## Publishing to the Microsoft Store (MSIX)

The app is packaged (MSIX) and **builds Store-ready packages for both x64 and ARM64**.
Stamp your Partner Center identity into `src\SurfaceTokenomics.App\Package.appxmanifest`
(currently placeholders), then build the `.msixupload` bundle:

```powershell
dotnet build src\SurfaceTokenomics.App\SurfaceTokenomics.App.csproj -c Release `
  -p:GenerateAppxPackageOnBuild=true -p:UapAppxPackageBuildMode=StoreUpload `
  -p:AppxBundle=Always -p:AppxBundlePlatforms="x64|arm64"   # -> *.msixupload
```

## Notes

- Cloud, device, and subscription pricing are stamped **placeholders** in the JSON —
  representative only; verify before any real use.
- The app is build-verified per release; **F5 in Visual Studio** before a live session.
