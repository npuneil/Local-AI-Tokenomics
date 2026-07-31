using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using ClosedXML.Excel;

namespace SurfaceTokenomics.Core;

// Round-trips the on-device workload catalog between workloads.json and an
// editable spreadsheet, so a non-technical owner can tweak the catalog, grade
// each workload (ROI x difficulty), and feed it back into the engine.
// Shared by the WinUI app's "Export" button and the command-line tool, so both
// produce an identical schema.
public static class WorkloadsXlsx
{
    // Column order in the spreadsheet. id is the stable key linking a workload to
    // personas/silicon/demos. roi and difficulty (1-5) drive the roadmap.
    public static readonly string[] Headers =
    {
        "id", "label", "dept", "placement", "tier", "size", "roi", "difficulty",
        "weight", "local_pct", "demo", "universal", "silicon", "personas",
        "industries", "evaluators", "deck_title", "deck_track",
    };

    private static readonly Dictionary<string, string[]> Enums = new()
    {
        ["placement"] = new[] { "ondevice", "desktop", "departmental", "cloud" },
        ["tier"] = new[] { "routine", "complex", "residual" },
        ["demo"] = new[] { "live", "soon" },
        ["universal"] = new[] { "TRUE", "FALSE" },
        ["roi"] = new[] { "1", "2", "3", "4", "5" },
        ["difficulty"] = new[] { "1", "2", "3", "4", "5" },
    };

    // ---- export -----------------------------------------------------------
    public static void Export(WorkloadLibrary lib, IReadOnlyCollection<string> siliconKeys,
        IReadOnlyCollection<string> personaKeys, string xlsxPath)
    {
        EnsureDir(xlsxPath);
        using var wb = BuildWorkbook(lib, siliconKeys, personaKeys);
        wb.SaveAs(xlsxPath);
    }

    // Stream overload — used by the WinUI app so it can write through a picked
    // StorageFile (MSIX-safe) instead of a raw filesystem path.
    public static void Export(WorkloadLibrary lib, IReadOnlyCollection<string> siliconKeys,
        IReadOnlyCollection<string> personaKeys, Stream stream)
    {
        using var wb = BuildWorkbook(lib, siliconKeys, personaKeys);
        wb.SaveAs(stream);
    }

    private static XLWorkbook BuildWorkbook(WorkloadLibrary lib, IReadOnlyCollection<string> siliconKeys,
        IReadOnlyCollection<string> personaKeys)
    {
        var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Workloads");

        for (int c = 0; c < Headers.Length; c++) ws.Cell(1, c + 1).Value = Headers[c];
        var header = ws.Range(1, 1, 1, Headers.Length);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#0A1F44");
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        int row = 2;
        foreach (var w in lib.Library)
        {
            for (int c = 0; c < Headers.Length; c++)
            {
                var cell = ws.Cell(row, c + 1);
                switch (Headers[c])
                {
                    case "id": cell.Value = w.Id; break;
                    case "label": cell.Value = w.Label; break;
                    case "dept": cell.Value = w.Dept; break;
                    case "placement": cell.Value = w.Leaf; break;
                    case "tier": cell.Value = w.Tier; break;
                    case "size": cell.Value = w.Size; break;
                    case "roi": cell.Value = w.Roi; break;
                    case "difficulty": cell.Value = w.Difficulty; break;
                    case "weight": cell.Value = w.Weight; break;
                    case "local_pct": cell.Value = w.LocalPct; break;
                    case "demo": cell.Value = w.Demo; break;
                    case "universal": cell.Value = w.Universal ? "TRUE" : "FALSE"; break;
                    case "silicon": cell.Value = string.Join("; ", w.Silicon); break;
                    case "personas": cell.Value = string.Join("; ", w.Personas); break;
                    case "industries": cell.Value = string.Join("; ", w.Industries); break;
                    case "evaluators": cell.Value = string.Join("; ", w.Evaluators); break;
                    case "deck_title": cell.Value = w.DeckTitle; break;
                    case "deck_track": cell.Value = w.DeckTrack; break;
                }
            }
            row++;
        }
        int lastRow = Math.Max(2, row - 1);

        foreach (var kv in Enums)
        {
            int col = Array.IndexOf(Headers, kv.Key) + 1;
            if (col <= 0) continue;
            try
            {
                var dv = ws.Range(2, col, lastRow, col).CreateDataValidation();
                dv.List("\"" + string.Join(",", kv.Value) + "\"", true);
                dv.IgnoreBlanks = true;
            }
            catch { /* dropdowns are cosmetic; never fail the export over them */ }
        }

        var widths = new Dictionary<string, double>
        {
            ["id"] = 16, ["label"] = 30, ["dept"] = 18, ["placement"] = 13, ["tier"] = 11,
            ["size"] = 10, ["roi"] = 7, ["difficulty"] = 11, ["weight"] = 9, ["local_pct"] = 10,
            ["demo"] = 8, ["universal"] = 11, ["silicon"] = 26, ["personas"] = 30,
            ["industries"] = 30, ["evaluators"] = 20, ["deck_title"] = 32, ["deck_track"] = 60,
        };
        for (int c = 0; c < Headers.Length; c++)
            ws.Column(c + 1).Width = widths.TryGetValue(Headers[c], out var wd) ? wd : 16;
        ws.Column(Array.IndexOf(Headers, "deck_track") + 1).Style.Alignment.WrapText = true;
        ws.SheetView.FreezeRows(1);
        ws.SheetView.FreezeColumns(1);
        ws.Range(1, 1, lastRow, Headers.Length).SetAutoFilter();

        BuildLegend(wb, siliconKeys, personaKeys);
        return wb;
    }

    private static void BuildLegend(XLWorkbook wb, IReadOnlyCollection<string> siliconKeys,
        IReadOnlyCollection<string> personaKeys)
    {
        var ws = wb.AddWorksheet("Legend");
        var rows = new (string Field, string Meaning)[]
        {
            ("id", "Stable key. Links the workload to personas, silicon and demos. Do not change casually."),
            ("label", "Display name shown in the app and deck."),
            ("dept", "Business function this workload belongs to."),
            ("placement", "Where it runs: ondevice | desktop | departmental | cloud."),
            ("tier", "routine = fully local | complex = absorbed over time | residual = stays cloud."),
            ("size", "Model t-shirt size(s), e.g. 'XS . S' or 'M'."),
            ("roi", "Customer ROI, 1 (low) to 5 (high). Higher = more business value from going local."),
            ("difficulty", "Difficulty to implement on-device, 1 (easy) to 5 (hard). Used with roi for the roadmap: high roi + low difficulty = quick wins."),
            ("weight", "Relative task share (how much of the volume this workload represents)."),
            ("local_pct", "Percent of this workload that stays local (0-100)."),
            ("demo", "live = a working on-device demo exists | soon = planned."),
            ("universal", "TRUE = applies to every industry | FALSE = only the industries listed."),
            ("silicon", "Allowed silicon keys, separated by ';'. Valid: " + string.Join(", ", siliconKeys)),
            ("personas", "Fleet personas that run it, separated by ';'. Valid: " + string.Join(", ", personaKeys)),
            ("industries", "Industries it applies to when universal=FALSE, separated by ';'."),
            ("evaluators", "Which of the six routing evaluators this workload showcases, ';' separated."),
            ("deck_title", "Headline used on the pitch-deck slide for this workload."),
            ("deck_track", "One-line talk track / value statement for the slide."),
        };
        ws.Cell(1, 1).Value = "Column";
        ws.Cell(1, 2).Value = "What it means";
        ws.Range(1, 1, 1, 2).Style.Font.Bold = true;
        ws.Range(1, 1, 1, 2).Style.Fill.BackgroundColor = XLColor.FromHtml("#0A1F44");
        ws.Range(1, 1, 1, 2).Style.Font.FontColor = XLColor.White;
        for (int i = 0; i < rows.Length; i++)
        {
            ws.Cell(i + 2, 1).Value = rows[i].Field;
            ws.Cell(i + 2, 2).Value = rows[i].Meaning;
        }
        ws.Cell(rows.Length + 3, 1).Value = "Lists use ';' between values. Edit the Workloads sheet, then run: workloads import <thisfile>.xlsx";
        ws.Cell(rows.Length + 3, 1).Style.Font.Italic = true;
        ws.Column(1).Width = 16;
        ws.Column(2).Width = 96;
        ws.Column(2).Style.Alignment.WrapText = true;
        ws.SheetView.FreezeRows(1);
    }

    // ---- import -----------------------------------------------------------
    public static int Import(string xlsxPath, string jsonPath)
    {
        using var wb = new XLWorkbook(xlsxPath);
        var ws = wb.Worksheets.Contains("Workloads") ? wb.Worksheet("Workloads") : wb.Worksheet(1);
        var used = ws.RangeUsed() ?? throw new InvalidOperationException("The spreadsheet is empty.");
        int firstRow = used.FirstRow().RowNumber(), lastRow = used.LastRow().RowNumber();
        int firstCol = used.FirstColumn().ColumnNumber(), lastCol = used.LastColumn().ColumnNumber();

        var colByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int c = firstCol; c <= lastCol; c++)
        {
            var h = ws.Cell(firstRow, c).GetString().Trim();
            if (h.Length > 0 && !colByName.ContainsKey(h)) colByName[h] = c;
        }
        if (!colByName.ContainsKey("id"))
            throw new InvalidOperationException("No 'id' column found on the Workloads sheet.");

        var library = new JsonArray();
        int count = 0;
        for (int r = firstRow + 1; r <= lastRow; r++)
        {
            string id = Cell(ws, r, colByName, "id");
            if (string.IsNullOrWhiteSpace(id)) continue;
            library.Add(new JsonObject
            {
                ["id"] = id,
                ["label"] = Cell(ws, r, colByName, "label"),
                ["dept"] = Cell(ws, r, colByName, "dept"),
                ["size"] = Cell(ws, r, colByName, "size"),
                ["leaf"] = LowerOr(Cell(ws, r, colByName, "placement"), "ondevice"),
                ["tier"] = LowerOr(Cell(ws, r, colByName, "tier"), "routine"),
                ["roi"] = (int)NumCell(ws, r, colByName, "roi", 0),
                ["difficulty"] = (int)NumCell(ws, r, colByName, "difficulty", 0),
                ["weight"] = NumCell(ws, r, colByName, "weight", 1),
                ["local_pct"] = NumCell(ws, r, colByName, "local_pct", 0),
                ["silicon"] = SplitList(Cell(ws, r, colByName, "silicon")),
                ["personas"] = SplitList(Cell(ws, r, colByName, "personas")),
                ["demo"] = LowerOr(Cell(ws, r, colByName, "demo"), "soon"),
                ["evaluators"] = SplitList(Cell(ws, r, colByName, "evaluators")),
                ["deck_title"] = Cell(ws, r, colByName, "deck_title"),
                ["deck_track"] = Cell(ws, r, colByName, "deck_track"),
                ["universal"] = ParseBool(Cell(ws, r, colByName, "universal")),
                ["industries"] = SplitList(Cell(ws, r, colByName, "industries")),
            });
            count++;
        }
        if (count == 0) throw new InvalidOperationException("No workload rows found (need an 'id' in each row).");

        var root = JsonNode.Parse(File.ReadAllText(jsonPath))!.AsObject();
        root["library"] = library;
        if (root["stamp"] is JsonValue)
            root["stamp"] = $"Workload spine, edited via spreadsheet {DateTime.Now:yyyy-MM-dd}. {count} workloads.";
        var opts = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        File.WriteAllText(jsonPath, root.ToJsonString(opts) + "\n");
        return count;
    }

    // ---- helpers ----------------------------------------------------------
    private static string Cell(IXLWorksheet ws, int r, Dictionary<string, int> cols, string name)
        => cols.TryGetValue(name, out var c) ? ws.Cell(r, c).GetString().Trim() : "";

    private static double NumCell(IXLWorksheet ws, int r, Dictionary<string, int> cols, string name, double dflt)
    {
        if (!cols.TryGetValue(name, out var c)) return dflt;
        var cell = ws.Cell(r, c);
        if (cell.TryGetValue<double>(out var d)) return d;
        var s = cell.GetString().Trim().Replace("%", "");
        return double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : dflt;
    }

    private static JsonArray SplitList(string s)
    {
        var arr = new JsonArray();
        if (string.IsNullOrWhiteSpace(s)) return arr;
        foreach (var part in s.Split(new[] { ';', ',', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var t = part.Trim();
            if (t.Length > 0) arr.Add(t);
        }
        return arr;
    }

    private static bool ParseBool(string s)
    {
        s = s.Trim().ToLowerInvariant();
        return s is "true" or "1" or "yes" or "y";
    }

    private static string LowerOr(string s, string dflt)
        => string.IsNullOrWhiteSpace(s) ? dflt : s.Trim().ToLowerInvariant();

    private static void EnsureDir(string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
    }
}
