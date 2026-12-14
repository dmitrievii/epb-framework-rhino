using System.Globalization;
using System.Text.Json;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: IVANCALC.Eaw.SpecificationValidator <repository-root>");
    return 2;
}

var root = Path.GetFullPath(args[0]);
var failures = new List<string>();
var formulaPath = Path.Combine(root, "specification", "formula_register.csv");
var transcriptionPath = Path.Combine(root, "specification", "equation_transcription.csv");
ValidateEquationRegister(formulaPath, "ONORM_B_8110_5_2025_10", 1, 8, failures);
ValidateEquationRegister(formulaPath, "ONORM_B_8110_6_1_2025_10", 1, 108, failures);
ValidateTranscriptions(transcriptionPath, failures);
ValidateEmbeddedEquationJson(Path.Combine(root, "src", "IVANCALC.Eaw.Normative.At2025", "Resources", "equation-specification.json"), failures);
RequireFile(Path.Combine(root, "specification", "equation_branch_register.csv"), failures);
RequireFile(Path.Combine(root, "specification", "normative_anomaly_register.csv"), failures);
RequireFile(Path.Combine(root, "specification", "normative_document_register.csv"), failures);
RequireFile(Path.Combine(root, "specification", "validation_case_register.csv"), failures);
RequireFile(Path.Combine(root, "normative-data", "AT-OIB6-2025", "manifest.json"), failures);
RequireFile(Path.Combine(root, "normative-data", "AT-OIB6-2025", "usage_profiles_b8110_5_2025.json"), failures);

if (failures.Count > 0)
{
    foreach (var failure in failures) Console.Error.WriteLine("FAIL: " + failure);
    return 1;
}
Console.WriteLine("Specification validation PASS: 116 mathematical transcriptions.");
return 0;

static void RequireFile(string path, List<string> failures)
{
    if (!File.Exists(path) || new FileInfo(path).Length == 0) failures.Add($"Missing or empty file: {path}");
}

static void ValidateEquationRegister(string path, string documentId, int first, int last, List<string> failures)
{
    RequireFile(path, failures);
    if (!File.Exists(path)) return;
    var lines = File.ReadAllLines(path).Skip(1);
    var found = new HashSet<int>();
    foreach (var line in lines)
    {
        var columns = ParseCsvLine(line);
        if (columns.Count < 12 || columns[1] != documentId) continue;
        if (int.TryParse(columns[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) found.Add(number);
        if (!string.Equals(columns[11], "MathematicallyTranscribed", StringComparison.Ordinal)) failures.Add($"Equation register row not transcribed: {columns[0]}");
    }
    foreach (var n in Enumerable.Range(first, last-first+1)) if (!found.Contains(n)) failures.Add($"Missing {documentId} equation {n}.");
}

static void ValidateTranscriptions(string path, List<string> failures)
{
    RequireFile(path, failures);
    if (!File.Exists(path)) return;
    var lines=File.ReadAllLines(path).Skip(1).Select(ParseCsvLine).ToList();
    if (lines.Count != 116) failures.Add($"Expected 116 transcription rows, found {lines.Count}.");
    var ids=new HashSet<string>(StringComparer.Ordinal);
    foreach (var c in lines)
    {
        if (c.Count < 14) { failures.Add("Malformed transcription CSV row."); continue; }
        if (!ids.Add(c[0])) failures.Add($"Duplicate equation transcription: {c[0]}");
        if (string.IsNullOrWhiteSpace(c[5]) || string.IsNullOrWhiteSpace(c[6])) failures.Add($"Empty mathematical expression: {c[0]}");
        if (!string.Equals(c[12], "MathematicallyTranscribed", StringComparison.Ordinal)) failures.Add($"Wrong transcription status: {c[0]}");
    }
}

static void ValidateEmbeddedEquationJson(string path, List<string> failures)
{
    RequireFile(path, failures);
    if (!File.Exists(path)) return;
    using var doc=JsonDocument.Parse(File.ReadAllText(path));
    if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength()!=116) failures.Add("Embedded equation JSON must contain 116 rows.");
}

static List<string> ParseCsvLine(string line)
{
    var result = new List<string>(); var current = new System.Text.StringBuilder(); var quoted=false;
    for (var i=0;i<line.Length;i++)
    {
        var c=line[i];
        if (c=='\"') { if (quoted && i+1<line.Length && line[i+1]=='\"') { current.Append('\"'); i++; } else quoted=!quoted; }
        else if (c==',' && !quoted) { result.Add(current.ToString()); current.Clear(); }
        else current.Append(c);
    }
    result.Add(current.ToString()); return result;
}
