using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Stage6B.4: FULL-CALENDAR, source-backed proposal based on a single existing
/// StageH dispatch, never on a second reconstructed bivalent controller.</summary>
public static class En15316Part42NativePostingRuntime
{
    public sealed record Result(IReadOnlyList<H5050NativeHeatPumpCandidate> Candidates,
        IReadOnlyList<string> Holds);
    public sealed record Posting(string ScenarioId,string SystemId,string GeneratorId,
        string ZoneId,double AnnualCompressorKwh,string Status);
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static Result Propose(EawBuildingSystems? systems,
        En15316Part42BivalentHourlyRuntime.Result physical,
        En15316Part4BoilerMonthlyRuntime.Result boilers,
        IReadOnlyList<int> calendar,int initializationHours,int annualHours,
        bool nationalHeatBasisApplied)
    {
        var candidates=new List<H5050NativeHeatPumpCandidate>();
        var holds=new List<string>();
        if(systems is null || !nationalHeatBasisApplied)
            return new(candidates.AsReadOnly(),new[]{"HOLD_UNVERIFIED_NATIONAL_HEAT_BASIS"});
        if(initializationHours<0||annualHours<12||calendar.Count!=initializationHours+annualHours ||
            calendar.Any(m=>m<1||m>12)||Enumerable.Range(1,12).Any(m=>!calendar.Skip(initializationHours).Contains(m)))
            throw new InvalidOperationException("EN4-6B4-200: complete canonical annual ISO calendar required");
        var months=calendar.Skip(initializationHours).ToArray();
        foreach(var p in physical.Plants)
        {
            var prefix=p.SystemId+"/"+p.HeatPumpGeneratorId;
            var parts=p.SystemId.Split('-',StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length!=2||parts[0]!="HeatingSystem"||!int.TryParse(parts[1],out int i)||
                i<1||i>systems.Heating.Count||p.Hours.Count!=annualHours ||
                systems.Heating[i-1].Data is not { } data || data.ZoneIds.Count!=1 ||
                data.ResolvedGenerationPlant is not { } frozen ||
                frozen.Generators.Count<1||frozen.Generators.Count>2 ||
                !frozen.Generators.Any(g=>g.Id==p.HeatPumpGeneratorId&&g.En15316Part42HeatPump is not null&&
                    g.Carrier==H5056EnergyCarrier.Electricity&&g.ServesHeating&&!g.ServesDhw) ||
                frozen.Generators.Any(g=>g.ServesDhw) ||
                !p.Hours.Select((h,j)=>h.Index==j).All(x=>x) ||
                p.Status!="COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY" ||
                p.Hours.Any(h=>!Near(h.UnmetGeneratorHeatKwh,0) ||
                    h.HeatPumpCompressorElectricityKwh is null || h.HeatPumpSourceHeatKwh is null ||
                    h.HeatPumpAuxiliaryElectricityKwh is null))
            {
                holds.Add(prefix+":HOLD_INCOMPLETE_HP_OR_NONEXCLUSIVE_FROZEN_SOURCE");continue;
            }
            var hp=frozen.Generators.Single(g=>g.Id==p.HeatPumpGeneratorId);
            En15316Part42HeatPumpContractRuntime.ValidateFrozen(hp);
            var backup=p.BackupGeneratorId is null?null:frozen.Generators.SingleOrDefault(g=>g.Id==p.BackupGeneratorId);
            if((backup is null)!=(p.BackupGeneratorId is null) ||
                frozen.Generators.Count!=(backup is null?1:2) ||
                backup is not null && (backup.En15316Part4Boiler is null || !backup.ServesHeating || backup.ServesDhw))
            {
                holds.Add(prefix+":HOLD_BACKUP_GENERATOR_NOT_INDEPENDENTLY_FROZEN");continue;
            }
            H5050EnergyCarrier? carrier=backup?.Carrier switch {
                H5056EnergyCarrier.NaturalGas=>H5050EnergyCarrier.GaseousFossil,
                H5056EnergyCarrier.HeatingOil=>H5050EnergyCarrier.LiquidFossil,
                H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or H5056EnergyCarrier.WoodChips
                    =>H5050EnergyCarrier.SolidBiogenic,
                _=>null
            };
            if(backup is not null && carrier is null)
            { holds.Add(prefix+":HOLD_UNSUPPORTED_BACKUP_CARRIER");continue; }
            var fuel=new double[12];var boilerAux=new double[12];
            if(backup is not null)
            {
                var audited=boilers.Generators.Where(g=>g.SystemId==p.SystemId && g.GeneratorId==backup.Id).ToArray();
                if(audited.Length!=1||audited[0].Months.Count!=12 ||
                    audited[0].Status!="ALL_12_MONTHS_PHYSICAL_VERIFIED_NO_NATIONAL_POSTING" ||
                    audited[0].Months.Any(m=>m.MonthIndexOneBased<1||m.MonthIndexOneBased>12||!m.Complete ||
                        !Near(m.UsefulOutputKwh,p.Hours.Where((h,j)=>months[j]==m.MonthIndexOneBased).Sum(h=>h.BackupHeatKwh)) ||
                        !Near(m.FuelInputKwh,p.Hours.Where((h,j)=>months[j]==m.MonthIndexOneBased).Sum(h=>h.BackupCarrierInputKwh))))
                { holds.Add(prefix+":HOLD_BACKUP_EN15316_4_1_PHYSICAL_MONTHS_NOT_VERIFIED");continue; }
                foreach(var m in audited[0].Months)
                {fuel[m.MonthIndexOneBased-1]=m.FuelInputKwh;boilerAux[m.MonthIndexOneBased-1]=m.AuxiliaryElectricityKwh;}
            }
            MonthlyValues<EnergyKWh> Aggregate(Func<En15316Part42BivalentHourlyRuntime.Hour,double> f)=>
                new(Enumerable.Range(1,12).Select(m=>p.Hours.Where((h,j)=>months[j]==m).Sum(f)));
            candidates.Add(new(H5050ScenarioKind.RealSiteClimate,p.SystemId,p.HeatPumpGeneratorId,
                backup?.Id,data.ZoneIds[0].Value,carrier,
                Aggregate(h=>h.HeatPumpHeatKwh),Aggregate(h=>h.BackupHeatKwh),
                Aggregate(h=>h.HeatPumpCompressorElectricityKwh!.Value),
                Aggregate(h=>h.HeatPumpSourceHeatKwh!.Value),new(fuel),
                new(Enumerable.Range(1,12).Select(m=>p.Hours.Where((h,j)=>months[j]==m)
                    .Sum(h=>h.HeatPumpAuxiliaryElectricityKwh!.Value)+boilerAux[m-1])),
                "EN15316-4-2:PHYSICAL_VERIFIED:Stage6B3 existing dispatcher; EN15316-4-1 backup separately certified"));
        }
        if(candidates.GroupBy(c=>c.ZoneId,StringComparer.Ordinal).Any(g=>g.Count()>1))
            throw new InvalidOperationException("EN4-6B4-201: more than one physical plant claims the same zone");
        return new(candidates.AsReadOnly(),holds.AsReadOnly());
    }
    public static Result FromCalculate(EawBuildingSystems? systems,
        En15316Part42BivalentHourlyRuntime.Result physical,
        En15316Part4BoilerMonthlyRuntime.Result boilers,
        EawIso52016HourlyMaterialization materialization,bool nationalHeatBasisApplied)
    {
        var axis=materialization.InputsByZoneId.Values.FirstOrDefault() ??
            throw new InvalidOperationException("EN4-6B4-202: missing ISO year");
        var months=axis.Boundary.MonthIndexOneBased ??
            throw new InvalidOperationException("EN4-6B4-203: missing ISO source calendar");
        if(materialization.InputsByZoneId.Values.Any(z=>z.InitializationHours!=axis.InitializationHours ||
            z.AnnualHours!=axis.AnnualHours || z.Boundary.MonthIndexOneBased is null ||
            !z.Boundary.MonthIndexOneBased.SequenceEqual(months)))
            throw new InvalidOperationException("EN4-6B4-204: disagreeing ISO zone calendars");
        return Propose(systems,physical,boilers,months,axis.InitializationHours,axis.AnnualHours,nationalHeatBasisApplied);
    }
    public static IReadOnlyList<Posting> ReadBack(IReadOnlyList<EawScenarioResultData> scenarios)
    {
        var report=new List<Posting>();
        foreach(var scenario in scenarios)
        {
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var r in scenario.CarrierLedger.Where(r=>r.SourceId.Contains("EN15316-4-2:PHYSICAL_VERIFIED:",StringComparison.Ordinal)))
            {
                if(r.Use!=H5050EnergyUse.SpaceHeating || r.Carrier!=H5050EnergyCarrier.Electricity ||
                    r.NativeGeneratorComponents.Count!=1 || r.Values.Count!=12)
                    throw new InvalidOperationException("EN4-6B4-205: posted HP electricity not owned by one native generator");
                var c=r.NativeGeneratorComponents[0];
                if(!seen.Add(c.SourceComponentPath) ||
                    Enumerable.Range(0,12).Any(m=>!Near(r.Values[m],c.MonthlyKilowattHours[m])))
                    throw new InvalidOperationException("EN4-6B4-206: native H5050 HP component conservation failure");
                report.Add(new(scenario.ScenarioId,c.SystemId,c.GeneratorId,c.ZoneId,r.Values.Sum(),
                    "H5050_NATIVE_HP_COMPRESSOR_REPLACED_NO_ADDITIONAL_ROW"));
            }
        }
        return report.AsReadOnly();
    }
}
