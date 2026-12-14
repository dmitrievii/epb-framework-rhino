using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Epb.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>REF7X: independent separate solar DHW reference sensitivity. Neither the
/// solar receipts nor the no-solar reference HEB constitute an admitted solar Zul state.
/// The installed definition validates physical identity only; heat demand and climate
/// come from independently executed allowable projections, never the Real solar result.</summary>
public static class H5050SeparateSolarReferenceComparison
{
    public sealed record Candidate(ClimateBasis Climate, double ReferenceRatingKw,
        IReadOnlyList<double> AllowableDhwLoadKwh, H5056PhysicalSolarIntegration.MonthlyDhwExecution Collector,
        string TopologyEvidence, bool StatutoryAdmission=false)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050MaximumReferenceDiagnostic.Receipt? PostedComparison {get;init;}
    }

    public static IReadOnlyList<Candidate> Execute(EawHebStudy study, EawCalculationRequest basis,
        int calendarYear, En15316Part43Numerical.SolarMethod2MonthlyInputs product,
        IReadOnlyList<double> monthlyColdWaterC, double dhwServiceC,
        IReadOnlyDictionary<ClimateBasis,IReadOnlyList<double>> pumpHours,
        string topologyEvidence, CancellationToken cancellationToken=default,bool postSeparateReferenceComparison=false)
    {
        if(study.Mode!=EawHebStudyMode.SixStateComparison || basis.HeatingDhwDefinitions.Count!=1 ||
            !H5056ActualReferenceMethod.IsPhysicalHeatPump(basis.HeatingDhwDefinitions.Single()) ||
            basis.NativeSolarThermalPostingsByClimate is null || basis.NativeSolarThermalPostingsByClimate.Count!=0 ||
            string.IsNullOrWhiteSpace(topologyEvidence) || pumpHours.Count!=2 ||
            !pumpHours.ContainsKey(ClimateBasis.Reference) || !pumpHours.ContainsKey(ClimateBasis.Site))
            throw new InvalidOperationException("REF7X: separate solar comparison requires a clean six-state physical HP basis and explicit independent topology/pump data for both climates.");
        var requests=study.Prepare(basis);
        var installed=basis.HeatingDhwDefinitions.Single();
        var results=new List<Candidate>();
        H5050MaximumReferenceDiagnostic.Receipt? fixedRk=null;
        foreach(var request in new[]{requests[2],requests[5]})
        {
            cancellationToken.ThrowIfCancellationRequested();
            var seed=new At2025EawCalculationOrchestrator().Calculate(At2025EawCalculationOrchestrator.PhysicalHeatPumpBuildingBasis(request),cancellationToken);
            if(seed.Exception is not null || seed.H5050FinalEnergy is null || seed.Climate is null)
                throw new InvalidOperationException("REF7X: independent allowable building basis unavailable.",seed.Exception);
            var reference=H5050MaximumReferenceDiagnostic.CalculatePhysicalHeatPump(seed,study.Benchmark!.Value,fixedRk,
                fixedRk is null && study.HeatPumpRatingPolicy==H5050HeatPumpRatingPolicy.InheritDeclaredNominalThermalRating ? installed.GeneratorClassification!.NominalPowerKilowatts:null);
            var fixedBefore=fixedRk;
            fixedRk??=reference;
            var load=reference.Heating.Zones.Single().FinalBalance!.ServiceBalanceMonths!.Select(x=>x.RequiredDhw).ToArray();
            var execution=H5056PhysicalSolarIntegration.ExecuteSeparateMonthlyDhw(installed,seed.Climate,calendarYear,product,load,monthlyColdWaterC,dhwServiceC,pumpHours[seed.Climate.Basis],topologyEvidence);
            var candidate=new Candidate(seed.Climate.Basis,reference.CombinedPowerKw,Array.AsReadOnly(load),execution,topologyEvidence);
            if(postSeparateReferenceComparison)
            {
                var posted=H5050MaximumReferenceDiagnostic.CalculatePhysicalHeatPump(seed,study.Benchmark!.Value,fixedBefore,
                    fixedBefore is null && study.HeatPumpRatingPolicy==H5050HeatPumpRatingPolicy.InheritDeclaredNominalThermalRating ? installed.GeneratorClassification!.NominalPowerKilowatts:null,execution.Posting);
                var z=posted.Heating.Zones.Single();
                if(posted.StatutoryAdmission || posted.Scenario.IsComplete || !z.Ledger.SolarThermalYieldDhw.ToArray().SequenceEqual(execution.Posting.DhwKWh) ||
                    z.FinalBalance!.ServiceBalanceMonths!.Where((x,i)=>Math.Abs(x.RequiredDhw+execution.Posting.DhwKWh[i]-load[i])>1e-7).Any())
                    throw new InvalidOperationException("REF7Y: posted separate solar service balance does not reconcile to independent allowable demand.");
                candidate=candidate with{PostedComparison=posted};
            }
            results.Add(candidate);
        }
        return results.AsReadOnly();
    }
}
