using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// EN 15316-3 distribution-heat / pump-heat bridge to the existing ISO 52016
/// matrix. It never edits user/occupancy internal gains or silently imports an
/// EN15316 Annex B convective split. All source terms originate in ONE plant
/// dispatch with frozen ownership and explicit radiant/convective allocation.
/// A reporting copy of the pump electric joules is not a second posting.
/// </summary>
public static class En15316Part3ThermalFeedbackRuntime
{
    public const string Boundary="STAGE5B_OPT_IN_SOURCED_PIPES_AND_PUMP_HEAT_TO_ISO52016; SINGLE_ELECTRIC_OWNER_DISTRIBUTION; NOT_H505X";
    public sealed record Result(
        IReadOnlyDictionary<string,IReadOnlyList<double>> ConvectiveWattsByZone,
        IReadOnlyDictionary<string,IReadOnlyList<double>> RadiantWattsByZone,
        double PipeHeatToConditionedKwh,double PipeHeatToExternalKwh,
        double PumpHeatToWaterKwh,double PumpHeatToConditionedKwh,
        double PumpHeatToExternalKwh,double PumpElectricityKwh,
        double PipeAndPumpEnergyResidualKwh,string Boundary);
    public sealed record Applied(EawIso52016HourlyMaterialization Materialization,
        Result? Feedback);

    private static void Need(bool ok,string code,string reason)
    {
        if(!ok) throw new InvalidOperationException($"EN3-5B-{code}: {reason}");
    }
    private static bool Close(double a,double b,double tol=1e-7)=>
        double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=tol*Math.Max(1d,Math.Abs(a)+Math.Abs(b));

    public static Applied Apply(EawIso52016HourlyMaterialization materialization,
        IReadOnlyList<En15316SourceChainRuntime.Plant> plants,
        IReadOnlyList<En15316SourceChainRuntime.PlantResult> dispatch)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        if(!plants.Any(p=>p.Link.EnableThermalFeedback))return new(materialization,null);
        Need(plants.All(p=>p.Link.EnableThermalFeedback),"060",
            "partial thermal ownership between linked plants is not allowed in Stage5B");
        int n=materialization.InputsByZoneId.Values.First().Boundary.Count;
        // An existing ISO system-heat vector has no immutable device owner here.
        // Replacing it loses heat; summing it risks posting the same physical pipe
        // or pump twice. Require an explicit upstream ownership reconciliation before
        // the Stage5B source term can be installed. Explicit zero vectors are safe.
        foreach(var (zone,input) in materialization.InputsByZoneId)
        {
            Need(input.Boundary.Count==n,"077","zone ISO time axes differ");
            foreach(var series in new[]{input.Boundary.AdditionalSystemConvectiveHeatWatts,
                                        input.Boundary.AdditionalSystemRadiantHeatWatts})
                if(series is not null)
                {
                    Need(series.Count==n && series.All(double.IsFinite),"078",
                        "preexisting ISO system heat axis/nonfinite source: "+zone);
                    Need(series.All(x=>x==0d),"079",
                        "nonzero preexisting ISO system heat has no separately authenticated device owner: "+zone);
                }
        }
        var conv=materialization.InputsByZoneId.Keys.ToDictionary(z=>z,z=>new double[n],StringComparer.Ordinal);
        var rad=materialization.InputsByZoneId.Keys.ToDictionary(z=>z,z=>new double[n],StringComparer.Ordinal);
        var allPipes=new HashSet<string>(StringComparer.Ordinal);
        var allPumps=new HashSet<string>(StringComparer.Ordinal);
        double pipeInside=0,pipeOutside=0,pumpWater=0,pumpRoom=0,pumpOutside=0,pumpElectric=0;
        foreach(var plant in plants)
        {
            var result=dispatch.Single(x=>x.SystemId==plant.SystemId);
            var network=plant.Link.SharedHydraulicNetwork!;
            var fractions=network.ThermalPartition!;
            Need(result.PumpThermalAudits?.Count==n && result.PipeThermalHours?.Count==n &&
                result.HydraulicHours?.Count==n && allPumps.Add(network.PumpDeviceId),"061",
                "one shared physical pump, EN3 heat audit and pipe series required per plant");
            var pipes=plant.Link.ThermalPipeSections.ToDictionary(x=>x.Id,StringComparer.Ordinal);
            foreach(var pipe in pipes.Values)Need(allPipes.Add(pipe.Id),"062","pipe identity duplicated across plants");
            for(int i=0;i<n;i++)
            {
                var t=materialization.InputsByZoneId.Values.First().Boundary.DurationSeconds[i]/3600d;
                Need(double.IsFinite(t)&&t>0,"063","ISO hourly interval must be positive");
                var pump=result.PumpThermalAudits![i];
                var networkHour=result.HydraulicHours![i];
                Need(Close(pump.ElectricalEnergyKwh,networkHour.ElectricalKwh) &&
                    Close(pump.ToWaterKwh,result.Hours[i].PumpHeatToWaterKwh),"064",
                    "physical pump heat and electrical report must match the single network posting");
                pumpElectric+=pump.ElectricalEnergyKwh;
                pumpWater+=pump.ToWaterKwh;
                pumpRoom+=pump.ToConditionedZoneKwh;
                pumpOutside+=pump.ToExternalKwh;
                if(pump.ToConditionedZoneKwh>0)
                {
                    var id=fractions.ConditionedZoneId!;
                    var f=fractions.ConditionedZoneConvectiveFraction!.Value;
                    Need(conv.ContainsKey(id),"065","pump conditioned-zone heat has no ISO recipient");
                    conv[id][i]+=pump.ToConditionedZoneKwh*f*1000/t;
                    rad[id][i]+=pump.ToConditionedZoneKwh*(1-f)*1000/t;
                }
                var pipeHeat=result.PipeThermalHours![i];
                Need(pipeHeat.Sections.Count==pipes.Count,"066","pipe physical sections do not match frozen inventory");
                foreach(var section in pipeHeat.Sections)
                {
                    Need(pipes.TryGetValue(section.Id,out var config) &&
                        section.ZoneId==config.ZoneId,"067","pipe gain belongs to a different frozen zone");
                    pipeInside+=section.HeatWaterToConditionedZoneKwh;
                    pipeOutside+=section.HeatWaterToExternalKwh;
                    if(config!.AmbientIsConditionedZone)
                    {
                        var f=config.ZoneConvectiveFraction!.Value;
                        conv[config.ZoneId][i]+=section.HeatWaterToConditionedZoneKwh*f*1000/t;
                        rad[config.ZoneId][i]+=section.HeatWaterToConditionedZoneKwh*(1-f)*1000/t;
                    }
                }
                Need(Close(pipeHeat.HeatWaterToAmbientKwh,result.Hours[i].DistributionLossKwh),
                    "068","pipe to zone plus pipe to external must equal the ONE source distribution loss");
            }
        }
        Need(conv.Values.Concat(rad.Values).All(v=>v.All(double.IsFinite)),
            "069","nonfinite conditioned heat feedback");
        // Maintain separate system heat sources: never mutate ordinary occupancy or lighting gains.
        var inputs=new Dictionary<string,IVANCALC.Epb.Iso52016.Iso52016HourlySolverInput>(StringComparer.Ordinal);
        foreach(var (id,input) in materialization.InputsByZoneId)
        {
            var boundary=input.Boundary with {
                AdditionalSystemConvectiveHeatWatts=Array.AsReadOnly(conv[id]),
                AdditionalSystemRadiantHeatWatts=Array.AsReadOnly(rad[id])};
            var next=input with {Boundary=boundary};
            next.Validate();
            inputs.Add(id,next);
        }
        double residual=(pipeInside+pipeOutside)-dispatch.Sum(p=>p.Hours.Sum(h=>h.DistributionLossKwh))+
                        pumpElectric-pumpWater-pumpRoom-pumpOutside;
        Need(Close(residual,0),"070","system-wide first-law heat redistribution failed");
        var report=new Result(conv.ToDictionary(x=>x.Key,x=>(IReadOnlyList<double>)Array.AsReadOnly(x.Value)),
            rad.ToDictionary(x=>x.Key,x=>(IReadOnlyList<double>)Array.AsReadOnly(x.Value)),
            pipeInside,pipeOutside,pumpWater,pumpRoom,pumpOutside,pumpElectric,residual,Boundary);
        return new Applied(materialization with{InputsByZoneId=inputs},report);
    }

    public static Result? Audit(EawIso52016HourlyMaterialization materialization,
        IReadOnlyList<En15316SourceChainRuntime.Plant> plants,
        IReadOnlyList<En15316SourceChainRuntime.PlantResult> committed,
        Result? feedback)
    {
        if(feedback is null)
        {
            Need(plants.All(p=>!p.Link.EnableThermalFeedback),"071",
                "active thermal feedback missing at system commitment");
            return null;
        }
        Need(plants.All(p=>p.Link.EnableThermalFeedback),"072",
            "mixed committed source feedback ownership");
        double finalPumpElectric=committed.Sum(p=>p.PumpThermalAudits?.Sum(x=>x.ElectricalEnergyKwh)??0);
        double finalPumpWater=committed.Sum(p=>p.Hours.Sum(x=>x.PumpHeatToWaterKwh));
        Need(Close(finalPumpElectric,feedback.PumpElectricityKwh) &&
            Close(finalPumpWater,feedback.PumpHeatToWaterKwh),"073",
            "final source pump heat and auxiliary electricity differ from ISO inputs");
        foreach(var plant in committed)
        {
            foreach(var h in plant.Hours)
                Need(Close(h.GeneratedKwh+h.PumpHeatToWaterKwh,
                    h.StorageAmbientExchangeKwh+h.StorageDeltaKwh+h.DistributionLossKwh+
                    h.DeliveredToRoomsKwh+h.UnusedTerminalKwh),"074",
                    "generator + pump-water enthalpy != stored + distributed + emitted heat");
        }
        VerifyCrossZoneHourlyClosure(materialization,plants,committed,feedback);
        return feedback;
    }

    /// <summary>Stage 7.1: replay ONLY the accepted source-receipt partition at
    /// each solver hour and zone. A global annual first-law residual can hide a
    /// missing, displaced, or counterbalancing zone gain. This is a verification
    /// of the actual committed distribution/pump owner, not another generation
    /// calculation and not a national H505x posting.</summary>
    public static void VerifyCrossZoneHourlyClosure(EawIso52016HourlyMaterialization materialization,
        IReadOnlyList<En15316SourceChainRuntime.Plant> plants,
        IReadOnlyList<En15316SourceChainRuntime.PlantResult> committed,
        Result feedback)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(plants);
        ArgumentNullException.ThrowIfNull(committed);
        ArgumentNullException.ThrowIfNull(feedback);
        Need(materialization.InputsByZoneId.Count>0 && plants.Count>0 &&
            plants.Count==committed.Count,"080","incomplete physical source inventory");
        var n=materialization.InputsByZoneId.Values.First().Boundary.Count;
        var expectedC=materialization.InputsByZoneId.Keys.ToDictionary(x=>x,x=>new double[n],StringComparer.Ordinal);
        var expectedR=materialization.InputsByZoneId.Keys.ToDictionary(x=>x,x=>new double[n],StringComparer.Ordinal);
        var seenSystems=new HashSet<string>(StringComparer.Ordinal);
        var seenPipes=new HashSet<string>(StringComparer.Ordinal);
        var seenPumps=new HashSet<string>(StringComparer.Ordinal);
        double pipeZone=0,pipeOutside=0,pumpZone=0,pumpOutside=0,pumpWater=0,pumpElectric=0;
        foreach(var plant in plants)
        {
            Need(seenSystems.Add(plant.SystemId),"081","physical plant duplicated");
            var results=committed.Where(x=>x.SystemId==plant.SystemId).ToArray();
            Need(results.Length==1,"082","missing or duplicated committed plant");
            var row=results[0];
            var pipeSpecs=plant.Link.ThermalPipeSections.ToDictionary(x=>x.Id,StringComparer.Ordinal);
            var pumpId=plant.Link.SharedHydraulicNetwork?.PumpDeviceId;
            var fractions=plant.Link.SharedHydraulicNetwork?.ThermalPartition;
            Need(pumpId is not null && seenPumps.Add(pumpId) && fractions is not null &&
                row.PumpDeviceId==pumpId && row.PumpThermalAudits?.Count==n &&
                row.PipeThermalHours?.Count==n && row.HydraulicHours?.Count==n &&
                row.Hours.Count==n,"083","source ledger/axis/pump ownership incomplete");
            foreach(var spec in pipeSpecs.Values)
                Need(seenPipes.Add(spec.Id),"084","physical pipe duplicated across plants");
            for(int i=0;i<n;i++)
            {
                var dt=materialization.InputsByZoneId.Values.First().Boundary.DurationSeconds[i]/3600d;
                Need(double.IsFinite(dt)&&dt>0,"085","invalid physical ISO time step");
                var pipe=row.PipeThermalHours![i];
                var pump=row.PumpThermalAudits![i];
                Need(pipe.Sections.Count==pipeSpecs.Count &&
                    pipe.Sections.Select(x=>x.Id).Distinct(StringComparer.Ordinal).Count()==pipeSpecs.Count,
                    "086","pipe receipt missing or repeated in hour");
                double signed=0;
                foreach(var receipt in pipe.Sections)
                {
                    Need(pipeSpecs.TryGetValue(receipt.Id,out var spec) &&
                        receipt.ZoneId==spec.ZoneId,"087","pipe receipt assigned to wrong zone");
                    Need(Close(receipt.HeatWaterToAmbientKwh,
                            receipt.HeatWaterToConditionedZoneKwh+receipt.HeatWaterToExternalKwh),
                        "088","signed pipe heat balance failed in hour");
                    signed+=receipt.HeatWaterToAmbientKwh;
                    pipeZone+=receipt.HeatWaterToConditionedZoneKwh;
                    pipeOutside+=receipt.HeatWaterToExternalKwh;
                    if(spec!.AmbientIsConditionedZone)
                    {
                        Need(expectedC.ContainsKey(spec.ZoneId) &&
                            spec.ZoneConvectiveFraction is >=0d and <=1d,"089",
                            "conditioned pipe heat has no sourced recipient/split");
                        var f=spec.ZoneConvectiveFraction!.Value;
                        expectedC[spec.ZoneId][i]+=receipt.HeatWaterToConditionedZoneKwh*f*1000d/dt;
                        expectedR[spec.ZoneId][i]+=receipt.HeatWaterToConditionedZoneKwh*(1-f)*1000d/dt;
                    }
                    else Need(Close(receipt.HeatWaterToConditionedZoneKwh,0),"090",
                        "external pipe heat improperly delivered to zone");
                }
                Need(Close(signed,pipe.HeatWaterToAmbientKwh) &&
                    Close(signed,row.Hours[i].DistributionLossKwh),"091",
                    "hourly generator distribution enthalpy differs from pipe receipt");
                Need(Close(pump.ElectricalEnergyKwh,row.HydraulicHours![i].ElectricalKwh) &&
                    Close(pump.ToWaterKwh,row.Hours[i].PumpHeatToWaterKwh) &&
                    Close(pump.ElectricalEnergyKwh,
                        pump.ToWaterKwh+pump.ToConditionedZoneKwh+pump.ToExternalKwh),
                    "092","hourly pump electrical/thermal ownership mismatch");
                pumpZone+=pump.ToConditionedZoneKwh;
                pumpOutside+=pump.ToExternalKwh;
                pumpWater+=pump.ToWaterKwh;
                pumpElectric+=pump.ElectricalEnergyKwh;
                if(pump.ToConditionedZoneKwh!=0)
                {
                    var z=fractions!.ConditionedZoneId;
                    var f=fractions.ConditionedZoneConvectiveFraction;
                    Need(z is not null && expectedC.ContainsKey(z) && f is >=0d and <=1d,
                        "093","pump heat has no sourced zone and signed split");
                    expectedC[z!][i]+=pump.ToConditionedZoneKwh*f!.Value*1000d/dt;
                    expectedR[z!][i]+=pump.ToConditionedZoneKwh*(1-f!.Value)*1000d/dt;
                }
            }
        }
        Need(feedback.ConvectiveWattsByZone.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(expectedC.Keys) &&
            feedback.RadiantWattsByZone.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(expectedR.Keys),
            "094","actual ISO zone feedback inventory incomplete");
        foreach(var zone in expectedC.Keys)
        {
            var input=materialization.InputsByZoneId[zone];
            Need(input.Boundary.Count==n && feedback.ConvectiveWattsByZone[zone].Count==n &&
                feedback.RadiantWattsByZone[zone].Count==n,"095","cross-zone solver time axis mismatch");
            for(int i=0;i<n;i++)
                Need(Close(feedback.ConvectiveWattsByZone[zone][i],expectedC[zone][i]) &&
                    Close(feedback.RadiantWattsByZone[zone][i],expectedR[zone][i]),
                    "096",$"wrong zone/air/radiant thermal feedback: {zone} step={i}");
        }
        Need(Close(pipeZone,feedback.PipeHeatToConditionedKwh) &&
             Close(pipeOutside,feedback.PipeHeatToExternalKwh) &&
             Close(pumpZone,feedback.PumpHeatToConditionedKwh) &&
             Close(pumpOutside,feedback.PumpHeatToExternalKwh) &&
             Close(pumpWater,feedback.PumpHeatToWaterKwh) &&
             Close(pumpElectric,feedback.PumpElectricityKwh) &&
             Close(feedback.PipeAndPumpEnergyResidualKwh,0),"097",
             "source-specific energy sums differ from committed cross-zone receipts");
    }

    public static void VerifyAuxiliaryOwner(En15316SourceChainRuntime.Coupled source,
        En15316Part2BuildingLedger.Result building,int initializationHours)
    {
        if(source.ThermalFeedback is null)return;
        foreach(var plant in source.Plants)
        {
            var id=plant.PumpDeviceId;
            Need(!string.IsNullOrWhiteSpace(id),"075","sourced pump lacks device identity");
            var booked=building.Devices.Where(x=>x.DeviceId==id).ToArray();
            Need(booked.Length==1 && booked[0].Owner=="DISTRIBUTION" &&
                Close(booked[0].TotalKwh,plant.AnnualPumpElectricityKwh(initializationHours)),
                "076","single owner electricity ledger mismatch");
        }
    }
}
