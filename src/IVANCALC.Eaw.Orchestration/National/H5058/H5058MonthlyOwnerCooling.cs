using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Owner-keyed H5058 numerical settlement for local or shared hydronic compression
/// with RLT-only or combined RLT/static cooling.
/// Reuses the existing nonposting operator; neither a carrier posting nor source admission.
/// Each machine is executed once across all of its AHU branches.</summary>
public static class H5058MonthlyOwnerCooling
{
    static void Need(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("H5058 monthly owner cooling: " + message);
    }
    static bool Valid(MonthlyValues<EnergyKWh>? v) =>
        v is not null && v.ToArray().Length == 12 && v.ToArray().All(x => double.IsFinite(x) && x >= 0);
    static bool Close(double a, double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b) <= 1e-8 + 1e-10*Math.Abs(b);
    static MonthlyValues<EnergyKWh> Sum(IEnumerable<MonthlyValues<EnergyKWh>> values)
    {
        var rows=values.ToArray();
        return new(Enumerable.Range(0,12).Select(m=>rows.Sum(v=>v[m])));
    }

    public static IReadOnlyDictionary<string,H5058SharedCoolingReceipt> Calculate(
        EawProject project, IReadOnlyList<H5058CoolingDefinition> definitions,
        MonthlyDemandResult demand, H5057RltResult template, H5057OwnerMonthlyHandoff.Receipt air,
        H5056DhwPreBalanceResult? dhw,
        H5056SharedHeatingUpstream.DeferredSource? heatingOnly=null,
        H5056SharedHeatingUpstream.Receipt? heatingUpstream=null)
    {
        Need(air.Climate==demand.ClimateBasis && template.IsCalculated,"inconsistent climate or failed H5057");
        Need(air.Owners.Count>0 && air.Owners.All(o=>!string.IsNullOrWhiteSpace(o.AhuId)&&
            !string.IsNullOrWhiteSpace(o.CoolingGeneratorId)&&o.Branches.Count>0) &&
            air.Owners.Select(o=>o.AhuId).Distinct(StringComparer.Ordinal).Count()==air.Owners.Count,
            "missing or duplicate AHU/source identity");
        var branches=air.Owners.SelectMany(o=>o.Branches).ToArray();
        var ids=branches.Select(b=>new ZoneId(b.ZoneId)).ToHashSet();
        Need(ids.Count==branches.Length && branches.Select(b=>b.VentilationId).Distinct(StringComparer.Ordinal).Count()==branches.Length &&
            branches.All(b=>!string.IsNullOrWhiteSpace(b.ZoneId)&&!string.IsNullOrWhiteSpace(b.VentilationId)&&Valid(b.UsefulCooling)&&Valid(b.CoolingFan)),
            "missing, duplicate or invalid branch energy");
        Need(demand.Zones.Count==ids.Count && demand.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(ids) &&
            demand.Zones.All(z=>z.ClimateBasis==air.Climate&&Valid(z.CoolingDemand)) &&
            template.Zones.Count==ids.Count && template.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(ids) &&
            project.UseZones.Count==ids.Count && project.UseZones.Select(z=>z.Id).ToHashSet().SetEquals(ids),
            "incomplete thermal/RLT/project roster");
        Need(branches.All(b=>template.Zones.Any(z=>z.ZoneId.Value==b.ZoneId&&z.VentilationId.Value==b.VentilationId)),
            "RLT branch identity mismatch");
        var groups=air.Owners.GroupBy(o=>o.CoolingGeneratorId!,StringComparer.Ordinal).OrderBy(g=>g.Key,StringComparer.Ordinal).ToArray();
        Need(definitions.Count==groups.Length && definitions.All(d=>d.GeneratorMachines is {Count:1}) &&
            definitions.Select(d=>d.GeneratorMachines![0].Id).Distinct(StringComparer.Ordinal).Count()==groups.Length &&
            definitions.Select(d=>d.GeneratorMachines![0].Id).ToHashSet(StringComparer.Ordinal).SetEquals(groups.Select(g=>g.Key)),
            "missing, duplicate or competing machine definitions");
        Need(dhw is not null ? heatingOnly is null&&heatingUpstream is null&&dhw.IsCalculated&&dhw.Zones.Count==ids.Count&&
            dhw.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(ids)&&dhw.Zones.All(z=>Valid(z.RecoverableDhwLossesKilowattHours)) :
            heatingOnly is not null&&heatingUpstream is not null&&groups.Length==1,
            "explicit matching DHW pre-balance or single-group heating-only evidence required");

        var result=new Dictionary<string,H5058SharedCoolingReceipt>(StringComparer.Ordinal);
        var calculator=new H5058CoolingCalculator();
        foreach(var group in groups)
        {
            var b=group.SelectMany(o=>o.Branches).ToArray();
            var zones=b.Select(x=>new ZoneId(x.ZoneId)).ToHashSet();
            var d=definitions.Single(x=>x.GeneratorMachines![0].Id==group.Key);
            var combined=d.CoolingTopology==H5058CoolingTopology.CombinedRltAndStatic;
            Need(zones.Count>0 && d.ZoneIds.Count==zones.Count && d.ZoneIds.ToHashSet().SetEquals(zones) &&
                (combined
                    ? d.StaticCoolingSystem is not (H5058StaticCoolingSystemKind.None or H5058StaticCoolingSystemKind.DirectExpansion) &&
                      (d.StaticPumpCircuit is not null||d.IndependentPumps is not null)
                    : d.CoolingTopology==H5058CoolingTopology.RltOnly && d.StaticCoolingSystem==H5058StaticCoolingSystemKind.None &&
                      d.RoomFanKind==H5058RoomFanKind.None && d.StaticPumpCircuit is null && d.StaticCoolingPumpEnergyRatio==0) &&
                d.SystemKind is H5058CoolingSystemKind.WaterCooledCentralCompression or H5058CoolingSystemKind.RltPlusFanCoilCompression &&
                d.FinalEnergyCarrier==H5050EnergyCarrier.Electricity &&
                d.AnnexBSharedHeatGeneratorId is null && d.CoolingOperatingTimeKind==H5058CoolingOperatingTimeKind.YearRound &&
                d.HeatRejectionKind!=H5058HeatRejectionKind.None && (d.RltPumpCircuit is not null || d.IndependentPumps is not null),
                "unsupported or incomplete owner-keyed hydronic compression topology: "+group.Key);
            var machineInput=d.GeneratorMachines![0];
            if (d.UseNormativeGenerationDefaults && machineInput.UseNormativeDefaults)
            {
                Need((machineInput.Refrigerant!=H5058Refrigerant.Unspecified||d.Refrigerant!=H5058Refrigerant.Unspecified) &&
                    (machineInput.CompressorKind!=H5058CompressorKind.Unspecified||d.CompressorKind!=H5058CompressorKind.Unspecified) &&
                    (machineInput.CoolingWaterTemperatures!=H5058CoolingWaterTemperaturePair.Unspecified||d.CoolingWaterTemperatures!=H5058CoolingWaterTemperaturePair.Unspecified) &&
                    (machineInput.ChilledWaterTemperatures!=H5058ChilledWaterTemperaturePair.Unspecified||d.ChilledWaterTemperatures!=H5058ChilledWaterTemperaturePair.Unspecified) &&
                    (machineInput.PartLoadControlKind!=H5058PartLoadControlKind.Unspecified||d.PartLoadControlKind!=H5058PartLoadControlKind.Unspecified) &&
                    (machineInput.CoolingWaterOperation!=H5058CoolingWaterOperationKind.Unspecified||d.CoolingWaterOperation!=H5058CoolingWaterOperationKind.Unspecified),
                    "missing normative generation selector: "+group.Key);
            }
            else
                Need(machineInput.DeclaredEnergyEfficiencyRatio is double declared && double.IsFinite(declared) && declared>0 &&
                    double.IsFinite(d.PartLoadFactor)&&d.PartLoadFactor>0 &&
                    double.IsFinite(d.HeatRejectionPartLoadFactor)&&d.HeatRejectionPartLoadFactor>0,
                    "missing declared machine rating or part-load factor: "+group.Key);
            var ds=demand.Zones.Where(z=>zones.Contains(z.ZoneId)).ToArray();
            var h=Sum(ds.Select(z=>z.HeatingDemand));var c=Sum(ds.Select(z=>z.CoolingDemand));
            var subset=demand with {Zones=ds,HeatingDemand=h,CoolingDemand=c,
                AnnualHeatingDemandKilowattHours=h.AnnualSum,AnnualCoolingDemandKilowattHours=c.AnnualSum};
            var rlt=template with {Zones=template.Zones.Where(z=>zones.Contains(z.ZoneId)).Select(z=>{
                var branch=b.Single(x=>x.ZoneId==z.ZoneId.Value);
                return z with {UsefulCoolingConditioning=branch.UsefulCooling!,FanFinalEnergyCooling=branch.CoolingFan!,SourceInputsClosed=false};
            }).ToArray(),SourceSurfaceClosed=false,H5057_2NumericallyAccepted=false};
            var fan=Sum(b.Select(x=>x.CoolingFan!));
            var receipt=dhw is not null
                ? calculator.CalculateSharedDiagnostic(project,d,subset,rlt,dhw with {Zones=dhw.Zones.Where(z=>zones.Contains(z.ZoneId)).ToArray()},fan)
                : calculator.CalculateSharedHeatingOnlyDiagnostic(project,d,subset,rlt,heatingOnly!,heatingUpstream!,fan);
            var final=receipt.IndependentFinal??receipt.Auxiliary?.Final;
            Need(receipt.GeneratorId==group.Key && receipt.Generation.Machines.Count==1 &&
                receipt.Generation.Machines[0].Id==group.Key && receipt.Branches.Count==zones.Count &&
                receipt.Branches.Select(x=>x.ZoneId).ToHashSet().SetEquals(zones) && final is not null &&
                receipt.AuxiliaryHold is null && receipt.Diagnostics.All(x=>x.Severity!=IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error) && receipt.CapacityChecks.Count==12 &&
                receipt.CapacityChecks.All(x=>double.IsFinite(x.RequiredKwh)&&double.IsFinite(x.FullCalendarMaximumKwh)&&x.MinimumShortfallKwh<=1e-8) &&
                receipt.PeriodChecks.Count==12*zones.Count && !receipt.PeriodChecks.Any(x=>x.PositiveLoadWithoutPeriod),
                "incomplete owner settlement, cooling period or capacity: "+group.Key);
            var f=final!;
            var vectors=new[]{f.MonthlyCompressionMachineElectricity,f.MonthlyHeatRejectionElectricity,
                f.MonthlyRltPumpElectricity,f.MonthlyStaticPumpElectricity,f.MonthlyRoomFanElectricity,
                f.MonthlyAirTransportCoolingElectricity,f.MonthlyAbsorptionMachineHeat,f.MonthlyDistrictCoolingEnergy,
                f.MonthlyCoolingEnergyDemand};
            Need(vectors.All(Valid),"invalid final vector: "+group.Key);
            var machine=receipt.Generation.Machines.Single();
            Need(!receipt.Diagnostics.Any(x=>x.Code=="EAW-H5058-EQ19-25-003" || x.Code=="EAW-H5058-EQ26-31-001" ||
                x.Code=="EAW-H5058-EQ32-60-001") && machine.EnergyEfficiencyRatio is >0 &&
                double.IsFinite(machine.EnergyEfficiencyRatio.Value) && double.IsFinite(machine.PartLoadFactor) && machine.PartLoadFactor>0 &&
                machine.HeatRejectionPartLoadFactor is >0 && double.IsFinite(machine.HeatRejectionPartLoadFactor.Value),
                "open machine, rejection or pump selector: "+group.Key);
            if(machineInput.DeclaredEnergyEfficiencyRatio is double requestedEer)
                Need(machine.EnergyEfficiencyRatio is double actualEer && Close(requestedEer,actualEer),"declared machine EER not used: "+group.Key);
            for(int m=0;m<12;m++)
            {
                var load=receipt.Branches.Sum(x=>x.Ledger.TotalGeneratorUsefulCooling[m]);
                Need(Close(load,machine.MonthlyAllocatedGeneratorUsefulCooling[m]) &&
                    Close(machine.MonthlyFinalEnergy[m],f.MonthlyCompressionMachineElectricity[m]) &&
                    Close(f.MonthlyAirTransportCoolingElectricity[m],fan[m]) &&
                    Close(f.MonthlyCoolingEnergyDemand[m],vectors.Take(8).Sum(v=>v[m])) &&
                    (combined || f.MonthlyStaticPumpElectricity[m]==0 && f.MonthlyRoomFanElectricity[m]==0) &&
                    f.MonthlyAbsorptionMachineHeat[m]==0 && f.MonthlyDistrictCoolingEnergy[m]==0,
                    "monthly generation, auxiliary or carrier identity failed: "+group.Key+"/"+(m+1));
                foreach(var row in receipt.Branches)
                    Need((combined || row.Ledger.StaticGeneratorUsefulCooling[m]==0) &&
                        Close(row.Ledger.TotalGeneratorUsefulCooling[m],row.Ledger.StaticGeneratorUsefulCooling[m]+row.Ledger.RltGeneratorUsefulCooling[m]) &&
                        Close(row.Ledger.RltCoolingAtSite[m],b.Single(x=>x.ZoneId==row.ZoneId.Value).UsefulCooling![m]) &&
                        Close(row.Ledger.RltGeneratorUsefulCooling[m],row.Ledger.RltTotalUsefulCooling[m]+
                            row.Ledger.RltWaterEmissionLoss[m]+row.Ledger.RltWaterDistributionLoss[m]+row.Ledger.RltStorageLoss[m]),
                        "physical cooling upstream identity failed: "+row.ZoneId.Value+"/"+(m+1));
            }
            Need(Close(f.MonthlyCoolingEnergyDemand.AnnualSum,f.AnnualCoolingEnergyDemandKilowattHours),
                "annual final energy mismatch: "+group.Key);
            result.Add(group.Key,receipt);
        }
        return result;
    }
}
