using IVANCALC.Epb.Core.Graph;
using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Time;
using IVANCALC.Epb.Profile.At2025;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Require(new EpbModuleReference(EpbModule.M2Building, 5).ToString() == "M2-5", "M2-5 identity failed.");

var graph = new EpbCalculationGraph();
graph.AddNode("climate");
graph.AddNode("envelope", new[] { "climate" });
graph.AddNode("needs", new[] { "envelope" });
Require(graph.TopologicalOrder().SequenceEqual(new[] { "climate", "envelope", "needs" }), "Graph ordering failed.");

var cyclic = new EpbCalculationGraph();
cyclic.AddNode("a", new[] { "b" });
cyclic.AddNode("b", new[] { "a" });
try { _ = cyclic.TopologicalOrder(); throw new InvalidOperationException("Cycle was not rejected."); }
catch (InvalidOperationException ex) when (ex.Message.Contains("cycle", StringComparison.OrdinalIgnoreCase)) { }

var at = At2025EpbProfile.Descriptor;
Require(at.IsNumericallyValidated, "AT2025 must remain marked as validated.");
Require(at.SupportedTimeBases.SetEquals(new[] { EpbTimeBasis.Monthly }), "Phase 7 must not add hourly AT2025 support.");
Require(at.Standards.Count == 7, "AT2025 production standard descriptor count changed unexpectedly.");

Console.WriteLine("PASS: Generic EPB foundation / AT2025 specialization contract.");
