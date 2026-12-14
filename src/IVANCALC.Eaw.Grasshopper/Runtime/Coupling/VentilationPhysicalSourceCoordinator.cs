using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Coupling;

/// <summary>Separate frozen Stage J physical source adaptation from the Calculate
/// orchestration. No generator dispatch beyond the existing J5 source binding;
/// AHU/CO2, thermal and carrier physics remain in their original solvers.</summary>
internal static class VentilationPhysicalSourceCoordinator
{
    internal sealed record Prepared(VentilationHourlyCouplingAdapter Driver,
        En16798Part51ClosedLoop? ClosedLoop,
        IReadOnlyDictionary<string,IReadOnlyList<En16798Part51ClosedLoop.HourSource>> BoundHourSources);

    internal static Prepared Materialize(EawModel model,
        EawIso52016HourlyMaterialization materialization,
        IReadOnlyList<En16798Part51AirNetwork.FrozenNetwork> jNetworks,
        IReadOnlyList<En16798Part51NativeAhuAuthoring.FrozenAhu> h,
        bool closedLoopRequested)
    {
        var baseInput=materialization.InputsByZoneId.Values.First();
        var physicalJ2Hours=model.NativeEn16798Part51AirNetworkHourSourcesByAhuId;
        var frozenJ5=model.Systems?.AhuHeatingCircuitBindings;
        if(frozenJ5 is {Count:>0})
        {
            if(!closedLoopRequested || model.HvacGraph is not { } graph ||
               physicalJ2Hours.Count==0 || physicalJ2Hours.Values.Any(v=>v.Count==0))
                throw new InvalidOperationException("STAGEJ5-AHU-GENERATOR-HOLD: AHU and native generator source unavailable");
            var scenario=physicalJ2Hours.Values.First()[0].Scenario;
            var basis=scenario=="SITE"?IVANCALC.Eaw.Core.Model.ClimateBasis.Site:
                IVANCALC.Eaw.Core.Model.ClimateBasis.Reference;
            if(!model.HvacSourceYears.TryGetValue(basis,out var nativeYear))
                throw new InvalidOperationException("STAGEJ5-AHU-GENERATOR-HOLD: no existing H5056 source year for selected climate");
            physicalJ2Hours=AhuGeneratorCoupling.BindExistingH5056HeatingHours(
                physicalJ2Hours,frozenJ5,graph,nativeYear,scenario,baseInput.AnnualHours);
        }
        En16798Part51ClosedLoop? closedLoop=null;
        if(closedLoopRequested)
            closedLoop=new En16798Part51ClosedLoop(h,
                model.Systems?.NativeCo2Zones ?? Array.Empty<En16798Part51Co2Transport.ZonePassport>(),
                model.NativeEn16798Part51InitialHumidityKgKgByZoneId,
                physicalJ2Hours,
                baseInput.InitializationHours,baseInput.AnnualHours);
        ZoneLatentSurfaceCoupling? surfaceLatent=null;
        if(model.NativeJ6ZoneSurfacePhaseChangeByZoneId.Count>0 ||
           model.NativeJ6InitialSurfaceLiquidFilmKgByZoneId.Count>0)
        {
            if(closedLoop is null)
                throw new InvalidOperationException("STAGEJ6-LATENT-HOLD: phase change requires causal AHU/CO2/humidity execution");
            surfaceLatent=new ZoneLatentSurfaceCoupling(
                model.NativeJ6ZoneSurfacePhaseChangeByZoneId,
                model.NativeJ6InitialSurfaceLiquidFilmKgByZoneId,
                materialization.InputsByZoneId.Keys.ToArray(),baseInput.InitializationHours,baseInput.AnnualHours);
        }
        var driver=new VentilationHourlyCouplingAdapter(jNetworks,
            model.NativeEn16798Part51AirNetworkDemandsByAhuId,
            model.NativeEn16798Part7PhysicalAirflowByZoneId,
            materialization.InputsByZoneId.Keys.ToArray(),baseInput.InitializationHours,baseInput.AnnualHours,closedLoop,surfaceLatent);
        return new Prepared(driver,closedLoop,physicalJ2Hours);
    }
}
