using System.Text.Json;
using System.Text.Json.Nodes;
using SurfaceTokenomics.Core;

// Surface Tokenomics - workloads XLSX round-trip (thin CLI over Core.WorkloadsXlsx,
// so the command line and the WinUI app share one schema).
//
//   dotnet run -- export [workloads.json] [out.xlsx]
//   dotnet run -- import <in.xlsx> [workloads.json]

try
{
    var cmd = args.Length > 0 ? args[0].ToLowerInvariant() : "";
    switch (cmd)
    {
        case "export":
        {
            string json = args.Length > 1 ? args[1] : FindWorkloadsJson();
            string xlsx = args.Length > 2 ? args[2]
                : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(json))!, "workloads.xlsx");
            var lib = JsonSerializer.Deserialize<WorkloadLibrary>(File.ReadAllText(json))
                      ?? throw new InvalidOperationException("Could not read the workload library.");
            var dataDir = Path.GetDirectoryName(Path.GetFullPath(json))!;
            WorkloadsXlsx.Export(lib, SiliconKeys(dataDir), PersonaKeys(dataDir), xlsx);
            Console.WriteLine($"Exported {lib.Library.Count} workloads -> {xlsx}");
            return 0;
        }
        case "import":
        {
            if (args.Length < 2) { Console.Error.WriteLine("usage: import <in.xlsx> [workloads.json]"); return 2; }
            string xlsx = args[1];
            string json = args.Length > 2 ? args[2] : FindWorkloadsJson();
            int n = WorkloadsXlsx.Import(xlsx, json);
            Console.WriteLine($"Imported {n} workloads from {xlsx} -> {json}");
            Console.WriteLine("Rebuild SurfaceTokenomics.App (or run the tests) to load the edited catalog.");
            return 0;
        }
        case "roadmap":
        {
            // Optional --client <name> picks up the client's display name + industry from
            // clients/<name>.json, so the roadmap is filtered + branded for that customer.
            var rest = new List<string>(args.Skip(1));
            string? client = null;
            int ci = rest.FindIndex(a => a.Equals("--client", StringComparison.OrdinalIgnoreCase));
            if (ci >= 0)
            {
                if (ci + 1 >= rest.Count) { Console.Error.WriteLine("usage: roadmap --client <name> [workloads.json] [out.html]"); return 2; }
                client = rest[ci + 1];
                rest.RemoveRange(ci, 2);
            }

            string json = rest.Count > 0 ? rest[0] : FindWorkloadsJson();
            var dataDir = Path.GetDirectoryName(Path.GetFullPath(json))!;
            var lib = JsonSerializer.Deserialize<WorkloadLibrary>(File.ReadAllText(json))
                      ?? throw new InvalidOperationException("Could not read the workload library.");

            string? display = null, industry = null;
            if (client != null)
            {
                (display, industry) = ReadClientMeta(dataDir, client);
                if (display == null) { Console.Error.WriteLine($"ERROR: no client config found at {Path.Combine(dataDir, "clients", client + ".json")}"); return 1; }
            }

            string html = rest.Count > 1 ? rest[1]
                : Path.Combine(dataDir, client != null ? $"roadmap-{client}.html" : "roadmap.html");
            File.WriteAllText(html, RoadmapHtml.Build(lib, display, industry));
            int shown = lib.Library.Count(w => TokenomicsEngine.IsRelevant(w, industry ?? ""));
            Console.WriteLine($"Roadmap ({shown} of {lib.Library.Count} workloads{(display != null ? $", {display}" : "")}) -> {html}");
            return 0;
        }
        case "sizing":
        {
            // Standalone Local AI Sizing (SCOPE) tool. --client picks up the fleet +
            // industry so per-persona device recommendations are populated; without it,
            // the persona library is used. Engine-fed physics — never drifts from Step 4.
            var rest = new List<string>(args.Skip(1));
            string? client = null;
            int ci = rest.FindIndex(a => a.Equals("--client", StringComparison.OrdinalIgnoreCase));
            if (ci >= 0)
            {
                if (ci + 1 >= rest.Count) { Console.Error.WriteLine("usage: sizing [--client <name>] [out.html]"); return 2; }
                client = rest[ci + 1];
                rest.RemoveRange(ci, 2);
            }

            var data = DataSpine.Load();
            ClientConfig? cfg = null;
            if (client != null)
            {
                try { cfg = data.LoadClient(client); }
                catch { Console.Error.WriteLine($"ERROR: no embedded client '{client}'. Known: {string.Join(", ", data.ListClients())}"); return 1; }
            }

            string outp = rest.Count > 0 ? rest[0]
                : Path.Combine(Directory.GetCurrentDirectory(), client != null ? $"sizing-{client}.html" : "sizing.html");
            File.WriteAllText(outp, SizingHtml.Build(data, cfg));
            Console.WriteLine($"Local AI Sizing (SCOPE){(cfg != null ? $" for {cfg.DisplayName}" : "")} -> {outp}");
            return 0;
        }
        case "summary":
        {
            // Emits one client's engine-computed headline numbers + identity as JSON,
            // so downstream artifacts (the facilitator guide) stamp real numbers that
            // stay in harmony with the calculator, deck and roadmap.
            var rest = new List<string>(args.Skip(1));
            string? client = null;
            int ci = rest.FindIndex(a => a.Equals("--client", StringComparison.OrdinalIgnoreCase));
            if (ci >= 0)
            {
                if (ci + 1 >= rest.Count) { Console.Error.WriteLine("usage: summary --client <name> [out.json]"); return 2; }
                client = rest[ci + 1];
                rest.RemoveRange(ci, 2);
            }
            if (client == null) { Console.Error.WriteLine("usage: summary --client <name> [out.json]"); return 2; }

            var data = DataSpine.Load();
            var eng = new TokenomicsEngine(data);
            ClientConfig cfg;
            try { cfg = data.LoadClient(client); }
            catch { Console.Error.WriteLine($"ERROR: no embedded client '{client}'. Known: {string.Join(", ", data.ListClients())}"); return 1; }

            var run = eng.Run(eng.ScenarioFromClient(cfg), cfg);
            var s = run.Summary;
            int localPctY3 = run.Years[^1].OverallLocalSharePct;

            string DeviceLabel(string? sil) => sil != null && data.Silicon.Tiers.TryGetValue(sil, out var ti) ? ti.Device : "Surface";
            string SiliconLabel(string? sil) => sil != null && data.Silicon.Tiers.TryGetValue(sil, out var ti) ? ti.Silicon : (sil ?? "");

            var payload = new
            {
                client,
                display = cfg.DisplayName,
                industry = cfg.Industry,
                subtitle = cfg.Subtitle,
                tagline = cfg.Tagline,
                seats = s.FleetSize,
                net3yr = Math.Round(s.Net3yrVsOptimized),
                premiumCapex = Math.Round(s.CapexTotal),
                paybackMonths = s.PaybackMonthsVsOptimized,
                localPctY3,
                pendingSeats = s.PendingPricingSeats,
                subscriptionEnabled = s.SubscriptionEnabled,
                subscriptionLabel = s.SubscriptionLabel,
                subscriptionPerSeatYear = Math.Round(s.SubscriptionPerSeatYear),
                subscription3yr = Math.Round(s.Cum3yrSubscription),
                regulations = cfg.GovernanceContext.Regulations,
                dataSensitivity = cfg.GovernanceContext.DataSensitivity,
                fleet = cfg.Fleet.Select(f => new
                {
                    label = string.IsNullOrEmpty(f.Label) ? f.Persona : f.Label,
                    count = (int)f.Count,
                    device = DeviceLabel(f.Silicon),
                    silicon = SiliconLabel(f.Silicon),
                    localSize = string.IsNullOrEmpty(f.LocalSize) ? "XS" : f.LocalSize,
                }).ToList(),
            };

            string outp = rest.Count > 0 ? rest[0] : Path.Combine(Directory.GetCurrentDirectory(), client + ".summary.json");
            File.WriteAllText(outp, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Summary for {cfg.DisplayName}: seats={s.FleetSize:N0} net={s.Net3yrVsOptimized:N0} local={localPctY3}% payback={s.PaybackMonthsVsOptimized} -> {outp}");
            return 0;
        }
        case "ceiling":
        {
            // Phase 0 (advisory): for every client, compare the hand-set complex-absorption
            // curve against the physics-implied ceiling from the fleet's silicon + RAM.
            // Read-only — no goldens are touched. Informs whether/how to drive absorption
            // from the SCOPE ceilings.
            var data = DataSpine.Load();
            var eng = new TokenomicsEngine(data);
            var fc = new ComputeForecaster(data);

            string Pct(double v) => $"{v * 100,4:0}%";
            Console.WriteLine();
            Console.WriteLine("Fleet-driven absorption — physics-implied ceiling vs today's hand-set curve");
            Console.WriteLine("  hand-set  = scenario.local_complex_absorption (Y2 / Y3), what drives $ today");
            Console.WriteLine("  per-seat  = each seat capped at its OWN device ceiling (silicon+RAM)  [model i]");
            Console.WriteLine("  deploy    = fleet's BEST rung absorbs the pool (desktop GPU / Dev Box) [model ii]");
            Console.WriteLine(new string('-', 108));
            Console.WriteLine("{0,-11} {1,7}  {2,-30} {3,13} {4,10} {5,9}  {6}",
                "client", "seats", "silicon -> ceiling", "hand Y2/Y3", "per-seat", "deploy", "best rung");
            Console.WriteLine(new string('-', 108));

            foreach (var name in data.ListClients())
            {
                if (name == "_template") continue;
                ClientConfig cfg;
                try { cfg = data.LoadClient(name); } catch { continue; }
                var scn = eng.ScenarioFromClient(cfg);
                var cei = fc.FleetComplexCeiling(scn, cfg.Industry ?? "");

                double y2 = scn.LocalComplexAbsorption.Length > 1 ? scn.LocalComplexAbsorption[1] : 0;
                double y3 = scn.LocalComplexAbsorption.Length > 2 ? scn.LocalComplexAbsorption[2] : 0;

                var mix = scn.Fleet.Select(f => f.Silicon).Distinct()
                    .Select(sil =>
                    {
                        var t = data.Silicon.Tiers.TryGetValue(sil, out var tt) ? tt : null;
                        string ceil = (t != null ? fc.DeviceCeiling(t) : null) ?? "?";
                        string shortSil = sil.Replace("_", " ");
                        return $"{shortSil}->{ceil}";
                    });
                string mixStr = string.Join(", ", mix);
                if (mixStr.Length > 30) mixStr = mixStr.Substring(0, 29) + "\u2026";

                Console.WriteLine("{0,-11} {1,7:N0}  {2,-30} {3,6}/{4,-6} {5,10} {6,9}  {7} ({8})",
                    name, scn.FleetSize, mixStr, Pct(y2), Pct(y3),
                    Pct(cei.PerSeat), Pct(cei.Deployment), cei.BestCeilingSize, cei.BestLeaf);
            }
            Console.WriteLine(new string('-', 108));
            Console.WriteLine("Reading: where per-seat/deploy << hand-set, today's curve claims local savings the");
            Console.WriteLine("stated hardware can't physically host. An all-S fleet (no NVIDIA) tops out near 0% —");
            Console.WriteLine("adding a desktop GPU / Surface RTX Spark Dev Box is what unlocks complex absorption (deploy).");
            return 0;
        }
        default:
            Console.WriteLine("Surface Tokenomics - workloads XLSX round-trip");
            Console.WriteLine();
            Console.WriteLine("  export [workloads.json] [out.xlsx]              data  -> editable spreadsheet");
            Console.WriteLine("  import <in.xlsx> [workloads.json]               spreadsheet -> data (then rebuild)");
            Console.WriteLine("  roadmap [--client <name>] [workloads.json] [out.html]  data -> ROI x difficulty roadmap (HTML)");
            Console.WriteLine("  sizing  [--client <name>] [out.html]            SCOPE Local AI Sizing tool (HTML)");
            Console.WriteLine("  summary --client <name> [out.json]              engine numbers + identity -> JSON");
            Console.WriteLine("  ceiling                                         physics-implied absorption vs hand-set (all clients)");
            return cmd == "" ? 0 : 1;
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine("ERROR: " + ex.Message);
    return 1;
}

static List<string> SiliconKeys(string dataDir)
{
    var p = Path.Combine(dataDir, "silicon.json");
    if (!File.Exists(p)) return new();
    var tiers = JsonNode.Parse(File.ReadAllText(p))?["tiers"]?.AsObject();
    return tiers == null ? new() : tiers.Select(k => k.Key).ToList();
}

static List<string> PersonaKeys(string dataDir)
{
    var p = Path.Combine(dataDir, "personas.json");
    if (!File.Exists(p)) return new();
    var libNode = JsonNode.Parse(File.ReadAllText(p))?["library"]?.AsObject();
    return libNode == null ? new() : libNode.Select(k => k.Key).ToList();
}

static (string? display, string? industry) ReadClientMeta(string dataDir, string client)
{
    var p = Path.Combine(dataDir, "clients", client + ".json");
    if (!File.Exists(p)) return (null, null);
    var root = JsonNode.Parse(File.ReadAllText(p));
    var display = root?["display_name"]?.GetValue<string>() ?? client;
    var industry = root?["industry"]?.GetValue<string>();
    return (display, industry);
}

static string FindWorkloadsJson()
{
    string rel = Path.Combine("src", "SurfaceTokenomics.Core", "Data", "workloads.json");
    foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
    {
        var d = new DirectoryInfo(start);
        while (d != null)
        {
            var c1 = Path.Combine(d.FullName, rel);
            if (File.Exists(c1)) return c1;
            var c2 = Path.Combine(d.FullName, "SurfaceTokenomics.WinUI", rel);
            if (File.Exists(c2)) return c2;
            d = d.Parent;
        }
    }
    throw new FileNotFoundException(
        "Could not locate src/SurfaceTokenomics.Core/Data/workloads.json - pass the path explicitly.");
}
