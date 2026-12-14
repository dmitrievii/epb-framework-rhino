using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Read-only proposal from the single physically committed generator.
/// The normative materializer separately verifies the H5056 generator inlet
/// output, identity and source-closed H5050 carrier row BEFORE any energy changes.
/// Thus no guessed system efficiency, shared multi-zone allocation, bivalence,
/// DHW split or generator auxiliary ownership is permitted.</summary>
public static class En15316Part4NativePostingRuntime
{
    public sealed record Result(IReadOnlyList<H5050NativeBoilerCandidate> Candidates,
        IReadOnlyList<string> Holds);

    public static Result Propose(EawBuildingSystems? systems,
        En15316Part4BoilerMonthlyRuntime.Result monthly,
        bool physicalThermalBasisApplied)
    {
        var candidates=new List<H5050NativeBoilerCandidate>();
        var holds=new List<string>();
        if(systems is null || !physicalThermalBasisApplied)
            return new(candidates.AsReadOnly(),new[]{"HOLD_UNVERIFIED_NATIONAL_HEAT_BASIS"});
        foreach(var g in monthly.Generators)
        {
            var parts=g.SystemId.Split('-',StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length!=2||parts[0]!="HeatingSystem"||!int.TryParse(parts[1],out int index)||
               index<1||index>systems.Heating.Count)
            {
                holds.Add($"{g.QualifiedId}:NONCANONICAL_SYSTEM_ID"); continue;
            }
            var system=systems.Heating[index-1].Data;
            if(system is null||system.ZoneIds.Count!=1||system.ResolvedGenerationPlant is not { Generators.Count:1 } plant ||
               plant.Generators[0] is not { } gen ||gen.Id!=g.GeneratorId ||
               !gen.ServesHeating||gen.ServesDhw||gen.En15316Part4Boiler is not { } boiler ||
               !g.Months.All(m=>m.Complete)||
               g.Status!="ALL_12_MONTHS_PHYSICAL_VERIFIED_NO_NATIONAL_POSTING")
            {
                holds.Add($"{g.QualifiedId}:NOT_EXCLUSIVE_SINGLE_ZONE_PHYSICAL_BOILER"); continue;
            }
            En15316Part4BoilerContractRuntime.ValidateFrozen(gen);
            var carrier=gen.Carrier switch {
                IVANCALC.Eaw.Normative.At2025.H5056_1.H5056EnergyCarrier.NaturalGas=>H5050EnergyCarrier.GaseousFossil,
                IVANCALC.Eaw.Normative.At2025.H5056_1.H5056EnergyCarrier.HeatingOil=>H5050EnergyCarrier.LiquidFossil,
                IVANCALC.Eaw.Normative.At2025.H5056_1.H5056EnergyCarrier.Biomass or
                IVANCALC.Eaw.Normative.At2025.H5056_1.H5056EnergyCarrier.LogWood or
                IVANCALC.Eaw.Normative.At2025.H5056_1.H5056EnergyCarrier.WoodChips=>H5050EnergyCarrier.SolidBiogenic,
                _=> (H5050EnergyCarrier?)null };
            if(carrier is null)
            {
                holds.Add($"{g.QualifiedId}:UNSUPPORTED_COMBUSTION_CARRIER");continue;
            }
            // A boiler generator itself is an independent graph anchor (Stage5F).
            // Positive auxiliary power cannot be attributed to unnamed accessories.
            if(g.Months.Any(m=>m.AuxiliaryElectricityKwh>1e-12) &&
                (boiler.GenerationOnlyAuxiliaryDeviceIds.Count!=1 ||
                 boiler.GenerationOnlyAuxiliaryDeviceIds[0]!=gen.Id))
            {
                holds.Add($"{g.QualifiedId}:AUXILIARY_DEVICE_NOT_GRAPH_ANCHORED");continue;
            }
            candidates.Add(new(H5050ScenarioKind.RealSiteClimate,g.SystemId,g.GeneratorId,
                system.ZoneIds[0].Value,carrier.Value,
                new(g.Months.Select(m=>m.UsefulOutputKwh)),
                new(g.Months.Select(m=>m.FuelInputKwh)),
                new(g.Months.Select(m=>m.AuxiliaryElectricityKwh)),
                "EN15316-4-1:PHYSICAL_VERIFIED:"+g.Source));
        }
        if(candidates.GroupBy(x=>x.ZoneId,StringComparer.Ordinal).Any(g=>g.Count()>1))
            throw new InvalidOperationException("EN4-6A4-400: candidate duplicate source-zone generator assignment");
        return new(candidates.AsReadOnly(),holds.AsReadOnly());
    }

    public sealed record Posting(string ScenarioId,string QualifiedId,string ZoneId,string Status,
        double AnnualFuelKilowattHours,int MonthsVerified);
    public static IReadOnlyList<Posting> ReadBack(IReadOnlyList<EawScenarioResultData> scenarios)
    {
        var reports=new List<Posting>();
        foreach(var scenario in scenarios)
        {
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var row in scenario.CarrierLedger.Where(r=>r.SourceId.Contains(
                "EN15316-4-1:PHYSICAL_VERIFIED:",StringComparison.Ordinal)))
            {
                if(row.NativeGeneratorComponents.Count!=1)
                    throw new InvalidOperationException("EN4-6A4-401: posted fuel lacks exactly one source-native generator");
                var id=row.NativeGeneratorComponents[0];
                var key=id.SourceComponentPath;
                if(!seen.Add(key)||row.Values.Count!=12 || id.MonthlyKilowattHours.ToArray().Length!=12 ||
                    Enumerable.Range(0,12).Any(m=>Math.Abs(row.Values[m]-id.MonthlyKilowattHours[m])>
                        1e-7*Math.Max(1,row.Values[m])))
                    throw new InvalidOperationException("EN4-6A4-402: posted native fuel not uniquely conserved per month");
                reports.Add(new(scenario.ScenarioId,id.SystemId+"/"+id.GeneratorId,id.ZoneId,
                    "H5050_NATIVE_REPLACED_NO_SECOND_FUEL_ROW",row.Values.Sum(),12));
            }
        }
        return reports.AsReadOnly();
    }
}
