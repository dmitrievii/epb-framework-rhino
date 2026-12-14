using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Consumes one actual calculated state. Master must bind to Scope.ForCalculatedState before posting.</summary>
public static class H5058CommonRltLiveBoundary
{
    private static void Need(bool condition,string detail)
    { if(!condition)throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: "+detail); }
    private static bool Same(MonthlyValues<EnergyKWh>? a,MonthlyValues<EnergyKWh> b)=>
        a is not null&&a.ToArray().SequenceEqual(b.ToArray());
    public static H5058CoolingCalculator.CommonRltSourceReceipt Calculate(EawOrchestrationResult state)
    {
        var request=state.Request;
        Need(state.Exception is null&&state.H5050FinalEnergy is null&&state.H5058Cooling is null&&
            request is not null&&request.ClimateOverride is null&&request.MonthlyEnergyNeedOverride is null&&
            !request.EnableApEquivalentRltCoolingComparison&&!request.EnableApEquivalentH5050Settlement,
            "competing or nonnormative calculated state");
        var graph=request!.GroupedCanonicalGraph??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: no canonical graph");
        var climate=state.Climate??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: no actual climate");
        var demand=state.MonthlyDemand??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: no calculated B8110 demand");
        var rlt=state.H5057Rlt??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: no actual H5057 result");
        var heat=state.H5056HeatingDhw??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: no actual H5056 result");
        var air=state.AhuMonthlyHandoff??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: no actual AHU owner handoff");
        Need(state.EffectiveProject is not null&&climate.Basis==request.ClimateBasis&&demand.ClimateBasis==climate.Basis&&
            air.Climate==climate.Basis&&air.Owners.Count>0&&air.Owners.All(o=>o.Branches.Count>0&&o.SourceClosed)&&air.SourceClosed,
            "climate mismatch or open common AHU owners");
        Need(request.CoolingDefinitions.Count==1&&request.CoolingDefinitions[0].GeneratorMachines is {Count:1}&&
            !graph.ZoneEmissionAssignments.Any(a=>a.Service==EawTechnicalService.SpaceCooling),
            "one actual common RLT-only generator and no static cooling required");
        var definition=request.CoolingDefinitions[0];
        var machine=definition.GeneratorMachines![0];
        var links=H505xMonthlyGeneratorRequests.ResolveGraphConnections(graph,new[]{EawTechnicalService.AirCooling});
        var branches=air.Owners.SelectMany(o=>o.Branches.Select(b=>(Owner:o,Branch:b))).ToArray();
        Need(links.Count==branches.Length&&branches.Length==rlt.Zones.Count&&
            branches.Select(x=>x.Branch.ZoneId).Distinct(StringComparer.Ordinal).Count()==branches.Length&&
            branches.Select(x=>x.Branch.VentilationId).Distinct(StringComparer.Ordinal).Count()==branches.Length&&
            air.Owners.All(o=>o.CoolingGeneratorId==machine.Id)&&links.All(l=>l.Link.GeneratorId==machine.Id&&
                branches.Count(b=>b.Owner.AhuId==l.Link.OwnerId&&b.Branch.ZoneId==l.Path.ZoneId.Value)==1),
            "canonical generator/AHU/zone ownership mismatch");
        foreach(var b in branches)
        {
            var row=rlt.Zones.Single(z=>z.ZoneId.Value==b.Branch.ZoneId&&z.VentilationId.Value==b.Branch.VentilationId);
            var physical=request.RltDefinitions.Single(d=>d.VentilationId==row.VentilationId);
            Need(b.Branch.SourceClosed&&b.Branch.Blockers.Count==0&&physical.SourceInputsClosed&&
                physical.SystemKind==H5057SystemKind.ConstantVolumeProcess&&
                (physical.HeatRecoveryKind!=H5057HeatRecoveryKind.None)==(machine.RltHeatRecoveryPresent??definition.RltHeatRecoveryPresent)&&
                Same(b.Branch.UsefulCooling,row.UsefulCoolingConditioning)&&Same(b.Branch.CoolingFan,row.FanFinalEnergyCooling),
                "actual closed air characteristic/fan or heat recovery mismatch: "+b.Branch.ZoneId);
        }
        return new H5058CoolingCalculator().CalculateCommonRltSource(state.EffectiveProject!,definition,demand,rlt,heat);
    }
}
