using System.Reflection;
using System.Text.Json;

namespace SurfaceTokenomics.Core;

/// <summary>
/// Loads the JSON data spine embedded in this assembly. Single source of truth
/// shared by the engine, the tests, and the WinUI app — the C# equivalent of the
/// Python <c>load_data()</c>, reading the very same JSON files.
/// </summary>
public sealed class DataSpine
{
    public RateCards RateCards { get; }
    public Silicon Silicon { get; }
    public Models Models { get; }
    public Personas Personas { get; }
    public CloudModels CloudModels { get; }
    public WorkloadLibrary Workloads { get; }
    public SoftwareCatalog Software { get; }
    public ScopeCoefficients ScopeCoefficients { get; }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private DataSpine(RateCards rc, Silicon si, Models mo, Personas pe, CloudModels cm, WorkloadLibrary wl,
                     SoftwareCatalog sw, ScopeCoefficients sc)
    {
        RateCards = rc; Silicon = si; Models = mo; Personas = pe; CloudModels = cm; Workloads = wl;
        Software = sw; ScopeCoefficients = sc;
    }

    public static DataSpine Load()
    {
        return new DataSpine(
            Read<RateCards>("rate_cards.json"),
            Read<Silicon>("silicon.json"),
            Read<Models>("models.json"),
            Read<Personas>("personas.json"),
            Read<CloudModels>("cloud_models.json"),
            Read<WorkloadLibrary>("workloads.json"),
            Read<SoftwareCatalog>("software.json"),
            Read<ScopeCoefficients>("scope_coefficients.json"));
    }

    public IReadOnlyList<string> ListClients()
    {
        var asm = typeof(DataSpine).Assembly;
        const string prefix = "SurfaceTokenomics.Core.Data.clients";
        var result = new List<string>();
        foreach (var n in asm.GetManifestResourceNames())
        {
            // The clients subfolder is embedded with a path separator before the
            // filename (e.g. "...Data.clients\zava.json"); accept '.', '\' or '/'.
            if (!n.StartsWith(prefix, StringComparison.Ordinal) || !n.EndsWith(".json")) continue;
            var rest = n.Substring(prefix.Length).TrimStart('.', '\\', '/');
            result.Add(rest.Substring(0, rest.Length - ".json".Length));
        }
        result.Sort(StringComparer.Ordinal);
        return result;
    }

    public ClientConfig LoadClient(string name)
        => Read<ClientConfig>($"clients.{name}.json");

    private static string Norm(string s) => s.Replace('\\', '.').Replace('/', '.');

    private static T Read<T>(string logicalTail)
    {
        var asm = typeof(DataSpine).Assembly;
        var wanted = Norm("SurfaceTokenomics.Core.Data." + logicalTail);
        var match = asm.GetManifestResourceNames()
            .FirstOrDefault(n => string.Equals(Norm(n), wanted, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Embedded data resource not found: {wanted}");
        using var stream = asm.GetManifestResourceStream(match)
            ?? throw new InvalidOperationException($"Embedded data resource stream null: {match}");
        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();
        // utf-8 BOM tolerance + comment/trailing-comma tolerance, matching the
        // hardened Python loader so a hand-edited config never crashes the app.
        return JsonSerializer.Deserialize<T>(json, JsonOpts)
            ?? throw new InvalidOperationException($"Failed to parse {match}");
    }
}
