using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Canonical ISO month-index aggregation of the SAME physically committed boiler
/// hours. Non-additive national crosswalk: verifies a single sourced H5050 row only
/// when the Zone Manager has asserted explicit exclusive component identity.</summary>
public static class En15316Part4BoilerMonthlyRuntime
{
    public const string Boundary="EN15316_4_1_MONTHLY_CANDIDATE_FROM_COMMITTED_HOURLY_SOURCE; " +
        "NO_H5056_OR_H5050_REPLACEMENT_UNTIL_EXCLUSIVE_NATIVE_ROW_AND_THERMAL_BASIS_CLOSED";
    public sealed record Month(int MonthIndexOneBased, bool Complete,
        double UsefulOutputKwh,double BoilerThermalLossKwh,double AuxiliaryElectricityKwh,
        double AuxiliaryToMediumKwh,double FuelInputKwh,double InternalEnergyChangeKwh,
        double RecoverableRoomHeatKwh,double FirstLawResidualKwh,int HeldHours);
    public sealed record Generator(string SystemId,string GeneratorId,string Status,
        IReadOnlyList<Month> Months,string Source)
    {
        public string QualifiedId=>SystemId+"/"+GeneratorId;
        public double AnnualFuelKwh=>Months.Sum(m=>m.FuelInputKwh);
        public double AnnualAuxiliaryKwh=>Months.Sum(m=>m.AuxiliaryElectricityKwh);
    }
    public sealed record NativeComparison(string ScenarioId,string QualifiedGeneratorId,string Kind,
        string NormativeSourceId,string Status,double CandidateAnnualKwh,double NativeAnnualKwh);
    public sealed record Result(string Status,IReadOnlyList<Generator> Generators,
        IReadOnlyList<NativeComparison> Comparisons,string Boundary);

    private static bool Close(double a,double b)=> double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static Result Aggregate(En15316Part4BoilerPhysicalRuntime.Result physical,
        IReadOnlyList<int> monthIndexOneBased,int initializationHours,int annualHours,
        IReadOnlyList<EawScenarioResultData>? scenarios=null,
        IReadOnlyList<EawEn15316Part4NationalRowBinding>? bindings=null)
    {
        ArgumentNullException.ThrowIfNull(physical);
        ArgumentNullException.ThrowIfNull(monthIndexOneBased);
        scenarios??=Array.Empty<EawScenarioResultData>();
        bindings??=Array.Empty<EawEn15316Part4NationalRowBinding>();
        if(initializationHours<0 || annualHours<0 || monthIndexOneBased.Count!=initializationHours+annualHours ||
           monthIndexOneBased.Any(x=>x<1||x>12))
            throw new InvalidOperationException("EN4-6A3-100: full canonical ISO month axis is mandatory; never infer month from EPW timestamp");
        var ms=monthIndexOneBased.Skip(initializationHours).Take(annualHours).ToArray();
        var list=new List<Generator>();
        foreach(var plant in physical.Plants)
        {
            if(plant.Hours.Count==0 && plant.Status=="HOLD_NO_HOURLY_GENERATION")
            {
                list.Add(new(plant.SystemId,plant.GeneratorId,
                    "INCOMPLETE_HOURLY_SOURCE_NO_NATIONAL_POSTING",
                    Enumerable.Range(1,12).Select(m=>new Month(m,false,0,0,0,0,0,0,0,0,0)).ToArray(),
                    plant.Source));
                continue;
            }
            if(plant.Hours.Count!=annualHours)
                throw new InvalidOperationException("EN4-6A3-101: boiler physical axis does not match canonical calendar");
            var b=new List<Month>();
            for(int m=1;m<=12;m++)
            {
                var hours=plant.Hours.Where((_,i)=>ms[i]==m).ToArray();
                var held=hours.Count(h=>h.Status.StartsWith("HOLD_",StringComparison.Ordinal));
                // Summed values are diagnostic only until ALL hours of a month are resolved.
                var fuel=hours.Sum(h=>h.FuelInputKilowattHours??0);
                var aux=hours.Sum(h=>h.AuxiliaryElectricityKilowattHours??0);
                var medium=hours.Sum(h=>h.AuxiliaryToMediumKilowattHours??0);
                var loss=hours.Sum(h=>h.ThermalLossKilowattHours??0);
                var outKwh=hours.Sum(h=>h.OutputKilowattHours);
                var dU=hours.Sum(h=>h.BoilerInternalEnergyChangeKilowattHours);
                var residual=fuel+aux-outKwh-loss-(aux-medium)-dU;
                if(held==0 && hours.Length>0 && !Close(residual,0))
                    throw new InvalidOperationException($"EN4-6A3-102: monthly first-law residual for {plant.GeneratorId}, month {m}");
                b.Add(new(m,held==0&&hours.Length>0,outKwh,loss,aux,medium,fuel,dU,
                    hours.Sum(h=>h.RecoverableRoomHeatKilowattHours??0),residual,held));
            }
            list.Add(new(plant.SystemId,plant.GeneratorId,
                plant.Status=="ALL_COMMITTED_HOURS_CALCULATED" && b.All(x=>x.Complete)
                ?"ALL_12_MONTHS_PHYSICAL_VERIFIED_NO_NATIONAL_POSTING"
                :"INCOMPLETE_HOURLY_SOURCE_NO_NATIONAL_POSTING",b.AsReadOnly(),plant.Source));
        }
        if(list.Select(x=>x.QualifiedId).Distinct(StringComparer.Ordinal).Count()!=list.Count)
            throw new InvalidOperationException("EN4-6A3-103: duplicate physically sourced generator identity");
        if(bindings.Select(x=>(x.ScenarioId,x.CarrierRowPath)).Distinct().Count()!=bindings.Count)
            throw new InvalidOperationException("EN4-6A3-104: H5050 row cannot be claimed twice");
        if(bindings.Select(x=>(x.ScenarioId,x.SystemId,x.GeneratorId,x.Kind)).Distinct().Count()!=bindings.Count)
            throw new InvalidOperationException("EN4-6A3-105: one generator fuel/auxiliary component cannot be assigned to several H5050 rows");
        var comparisons=new List<NativeComparison>();
        foreach(var binding in bindings)
        {
            binding.Validate();
            var generator=list.SingleOrDefault(g=>g.SystemId==binding.SystemId&&g.GeneratorId==binding.GeneratorId)
                ??throw new InvalidOperationException("EN4-6A3-106: native identity has no physical generator");
            var scenario=scenarios.SingleOrDefault(s=>s.ScenarioId==binding.ScenarioId)
                ??throw new InvalidOperationException("EN4-6A3-107: H5050 scenario identity not found");
            var row=scenario.CarrierLedger.SingleOrDefault(r=>r.Path==binding.CarrierRowPath &&
                r.SourceId==binding.NormativeSourceId)
                ??throw new InvalidOperationException("EN4-6A3-108: native H5050 row/source evidence not found");
            if(row.Values.Count!=12 || row.IsExport ||
               row.Values.Any(x=>!double.IsFinite(x)||x<0))
                throw new InvalidOperationException("EN4-6A3-109: native row must be 12-month non-export energy");
            if(binding.Kind=="GENERATOR_FUEL" && (row.Carrier==H5050EnergyCarrier.Electricity ||
                row.Use is not (H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater)))
                throw new InvalidOperationException("EN4-6A3-110: boiler fuel cannot be matched to electric or non-heat source");
            if(binding.Kind=="GENERATOR_AUXILIARY" && (row.Carrier!=H5050EnergyCarrier.Electricity ||
                row.Use!=H5050EnergyUse.HeatingAuxiliary))
                throw new InvalidOperationException("EN4-6A3-111: boiler auxiliary must be electric heating auxiliary");
            var candidate=generator.Months.Select(m=>binding.Kind=="GENERATOR_FUEL" ? m.FuelInputKwh : m.AuxiliaryElectricityKwh).ToArray();
            // Matching the full 12-month vector is required; a single annual total is insufficient.
            var equal=generator.Months.All(m=>m.Complete) &&
                Enumerable.Range(0,12).All(i=>Close(candidate[i],row.Values[i]));
            comparisons.Add(new(binding.ScenarioId,generator.QualifiedId,binding.Kind,binding.NormativeSourceId,
                equal?"EXACT_NATIVE_MONTHLY_ENERGY_ALREADY_PRESENT_NO_DOUBLE_POSTING":
                "NOT_MATCHED_PHYSICAL_AND_NATIONAL_BASIS_DIFFER_NO_POSTING",candidate.Sum(),row.Values.Sum()));
        }
        return new(list.Count==0?"NO_NUMERICAL_BOILER_ACTIVATION":
            list.All(g=>g.Months.All(m=>m.Complete)) && comparisons.All(c=>c.Status.StartsWith("EXACT_",StringComparison.Ordinal))
            ? (comparisons.Count==0 ? "PHYSICAL_12_MONTHS_ONLY_NO_H505X_POSTING" :
                "PHYSICAL_AND_EXPLICIT_NATIVE_ROWS_MATCHED_NONADDITIVE")
            : "PARTIAL_OR_UNMATCHED_NO_NATIONAL_POSTING",
            list.AsReadOnly(),comparisons.AsReadOnly(),Boundary);
    }

    public static Result FromCalculate(EawIso52016HourlyMaterialization materialization,
        En15316Part4BoilerPhysicalRuntime.Result physical,
        IReadOnlyList<EawScenarioResultData>? scenarios=null,
        IReadOnlyList<EawEn15316Part4NationalRowBinding>? bindings=null)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        var axis=materialization.InputsByZoneId.Values.FirstOrDefault()
            ??throw new InvalidOperationException("EN4-6A3-112: no ISO52016 climate time base");
        var calendar=axis.Boundary.MonthIndexOneBased
            ??throw new InvalidOperationException("EN4-6A3-113: absent canonical ISO calendar");
        if(materialization.InputsByZoneId.Values.Any(z=>z.InitializationHours!=axis.InitializationHours ||
            z.AnnualHours!=axis.AnnualHours || z.Boundary.MonthIndexOneBased is null ||
            !z.Boundary.MonthIndexOneBased.SequenceEqual(calendar)))
            throw new InvalidOperationException("EN4-6A3-114: inconsistent multi-zone ISO month ownership");
        return Aggregate(physical,calendar,axis.InitializationHours,axis.AnnualHours,scenarios,bindings);
    }
}
