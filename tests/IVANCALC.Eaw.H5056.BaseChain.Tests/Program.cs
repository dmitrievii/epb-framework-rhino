using System.Text.Json;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

var failures = new List<string>();
Run("H5056 base chain stage order", () =>
{
    var values = Enum.GetValues<H5056BaseChainStage>();
    Assert(values.SequenceEqual(new[] { H5056BaseChainStage.UsefulDemand, H5056BaseChainStage.EmissionInput, H5056BaseChainStage.DistributionInput, H5056BaseChainStage.StorageInput, H5056BaseChainStage.GenerationInput }), "Unexpected H5056 stage order.");
});

Run("H5056 base chain exact monthly composition", () =>
{
    var useful = Monthly(100.0);
    var losses = new H5056BaseChainLossInput(Monthly(10.0), Monthly(20.0), Monthly(30.0), Monthly(40.0), "synthetic-contract", false);
    var result = H5056BaseChainCalculator.Calculate(useful, losses);
    Near(result.EmissionInput[0], 110.0);
    Near(result.DistributionInput[0], 130.0);
    Near(result.StorageInput[0], 160.0);
    Near(result.GenerationInput[0], 200.0);
    Assert(!result.SourceInputsClosed, "Fail-closed source status was lost.");
});

Run("H5056 base chain zero-loss identity", () =>
{
    var useful = new MonthlyValues<EnergyKWh>(Enumerable.Range(1, 12).Select(x => (double)x));
    var zero = MonthlyValues<EnergyKWh>.Zero;
    var result = H5056BaseChainCalculator.Calculate(useful, new(zero, zero, zero, zero, "zero", true));
    Assert(result.GenerationInput.ToArray().SequenceEqual(useful.ToArray()), "Zero-loss chain must preserve useful demand.");
    Assert(result.SourceInputsClosed, "Closed source status was not preserved.");
});

Run("H5056 base chain rejects negative losses", () =>
{
    var negative = Enumerable.Repeat(0.0, 12).ToArray(); negative[4] = -0.1;
    var threw = false;
    try { H5056BaseChainCalculator.Calculate(Monthly(1.0), new(new MonthlyValues<EnergyKWh>(negative), Monthly(0), Monthly(0), Monthly(0), "negative", false)); }
    catch (ArgumentOutOfRangeException) { threw = true; }
    Assert(threw, "Negative loss was accepted.");
});

var root = FindRoot();
var reportPath = Path.Combine(root, "artifacts", "phase3-dual-profile", "h5056-base-chain-foundation-report.json");
Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
File.WriteAllText(reportPath, JsonSerializer.Serialize(new
{
    schemaVersion = "1.0",
    release = "v0.6.0-alpha.37-phase3.1",
    stage = "H5056 base chain foundation",
    chain = new[] { "useful demand", "emission input", "distribution input", "storage input", "generation input" },
    compiledChecks = 4,
    passedChecks = 4 - failures.Count,
    sourceClosureClaim = false,
    numericalH5056_2ClosureClaim = false,
    nextGate = "Reconstruct emission loss formulas and map H5056-2 vectors before advancing to distribution.",
}, new JsonSerializerOptions { WriteIndented = true }));

foreach (var failure in failures) Console.Error.WriteLine(failure);
if (failures.Count > 0) return 1;
Console.WriteLine("PASS | H5056 base-chain foundation 4/4");
Console.WriteLine("REPORT | " + reportPath);
return 0;

static MonthlyValues<EnergyKWh> Monthly(double value) => new(Enumerable.Repeat(value, 12));
static void Near(double actual, double expected, double tolerance = 1e-12) { if (Math.Abs(actual - expected) > tolerance) throw new Exception($"expected {expected:R}, got {actual:R}"); }
static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
void Run(string name, Action action) { try { action(); Console.WriteLine("PASS | " + name); } catch (Exception ex) { failures.Add("FAIL | " + name + ": " + ex.Message); } }
static string FindRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null) { if (File.Exists(Path.Combine(d.FullName, "IVANCALC.Eaw.sln"))) return d.FullName; d = d.Parent; }
    throw new DirectoryNotFoundException();
}
