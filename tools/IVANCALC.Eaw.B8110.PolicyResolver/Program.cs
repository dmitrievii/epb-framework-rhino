using System.Text.Json;
using IVANCALC.Eaw.Validation;

try
{
    var fixtures = Required("--fixtures");
    var candidates = Required("--candidates");
    var reportPath = Read("--report") ?? "b8110-policy-resolution-report.json";
    fixtures = Path.GetFullPath(fixtures); candidates = Path.GetFullPath(candidates); reportPath = Path.GetFullPath(reportPath);
    if (!Directory.Exists(candidates)) throw new DirectoryNotFoundException(candidates);
    var files = Directory.GetFiles(candidates, "*.json").OrderBy(x => x, StringComparer.Ordinal).ToArray();
    if (files.Length == 0) { Console.Error.WriteLine("No candidate bundles found."); return 20; }
    var scores = files.Select(x => CandidateBundleScorer.Score(x, fixtures)).ToArray();
    var map = new Dictionary<string,string>(StringComparer.Ordinal)
    {
        ["ANOM-001.eq48"]="ANOM-001", ["ANOM-001.eq62"]="ANOM-001",
        ["ANOM-005.eq95"]="ANOM-005", ["ANOM-006.eq34"]="ANOM-006",
        ["ANOM-007.referenceArea"]="ANOM-007", ["ANOM-008.muL"]="ANOM-008",
        ["ANOM-009.cooling"]="ANOM-009"
    };
    var exercised = Read("--exercised-policy-keys")?.Split(',', StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
    var report = PolicyResolutionEngine.Resolve(scores, map, exercised);
    Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
    File.WriteAllText(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions{WriteIndented=true}) + Environment.NewLine);
    Console.WriteLine($"Policy resolution: {report.OverallStatus}; candidates={report.CandidateCount}; passing={report.PassingCandidateCount}");
    foreach (var r in report.Resolutions) Console.WriteLine($"{r.PolicyKey}: {r.Status}{(r.ResolvedValue is null ? "" : " = " + r.ResolvedValue)}");
    var required = Read("--require-resolved")?.Split(',', StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries) ?? Array.Empty<string>();
    var unresolved = report.Resolutions.Where(x => required.Contains(x.AnomalyId, StringComparer.Ordinal) && x.Status != "RESOLVED").ToArray();
    return unresolved.Length == 0 && report.PassingCandidateCount > 0 ? 0 : 21;
}
catch(Exception ex) when(ex is IOException or JsonException or ArgumentException or InvalidOperationException)
{
    Console.Error.WriteLine("ERROR: " + ex.Message); return 2;
}
string Required(string n)=>Read(n)??throw new ArgumentException(n+" is required.");
string? Read(string n){var i=Array.FindIndex(args,x=>string.Equals(x,n,StringComparison.OrdinalIgnoreCase)); return i>=0&&i+1<args.Length?args[i+1]:null;}
