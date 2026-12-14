using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
using N=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NativeNwgUpstream;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Source-bound common service receipts for a district secondary plant.
/// No hourly demand, assumed pipe length or synthetic local DHW circuit is admitted.
/// This component is not a statutory posting or a complete building execution route.</summary>
public static class H5056CanonicalNwgCommonServices
{
    public sealed record DirectDhwEvidence(string CircuitId,string SourceId,H5056DhwLossInput LossInput,string ExchangerPumpId);
    public sealed record DhwZone(EawUseZone Zone,ResolvedUsageProfile Profile,double ReferenceArea,H5056HeatingDhwDefinition Definition);
    public sealed record DirectDhwReceipt(string GeneratorId,string CircuitId,string SourceId,string ExchangerPumpId,
        H5056DhwPreBalanceResult PreBalance,H5056DhwLossDiagnostics CommonLosses,MonthlyValues<EnergyKWh> Useful,
        MonthlyValues<EnergyKWh> ExchangerAuxiliary,MonthlyValues<EnergyKWh> RequiredDhw)
    {public bool StatutoryAdmission=>false;}
    public sealed record AirHeatingReceipt(string CircuitId,string AhuId,string GeneratorId,
        IReadOnlyList<ZoneId> Zones,MonthlyValues<EnergyKWh> IndirectSupply)
    {public bool StatutoryAdmission=>false;}
    private static void Need(bool b,string message){if(!b)throw new InvalidOperationException("EAW-HF9-COMMON: "+message);}
    private static bool Text(string? s)=>!string.IsNullOrWhiteSpace(s);
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-12*Math.Max(Math.Abs(a),Math.Abs(b));
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));

    /// <summary>Structural identity only, not evidence that the water network has zero length.</summary>
    public static EawDistributionCircuit ResolveDirectDhw(EawTechnicalSystemModel graph,string generatorId)
    {
        var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
        Need(topology.IsCalculationReady,"canonical graph is unresolved");
        var g=graph.GeneratorUnits.SingleOrDefault(g=>g.Id==generatorId);
        Need(g is not null&&(g.Services&EawTechnicalService.DomesticHotWater)!=0,"DHW generator absent");
        var plants=graph.Plants.Where(p=>p.GeneratorUnitIds.Contains(generatorId)).ToArray();
        Need(plants.Length==1&&plants[0].GeneratorUnitIds.Count==1&&plants[0].StorageUnitIds.Count==0,"one storage-free plant required");
        var circuits=graph.Circuits.Where(c=>plants[0].CircuitIds.Contains(c.Id)&&(c.Services&EawTechnicalService.DomesticHotWater)!=0).ToArray();
        Need(circuits.Length==1,"one common DHW boundary without competing local circuits required");
        var c=circuits[0];
        Need(c.TechnologyId=="DHW.DIRECT_SERVICE_BOUNDARY"&&c.ScopeReferenceId==generatorId&&c.Services==EawTechnicalService.DomesticHotWater&&c.Medium==EawTransferMedium.Water&&c.Ports.Count==1&&c.Ports[0].Direction==EawEnergyPortDirection.Input,"invalid direct draw service boundary");
        var outputs=g!.Ports.Where(p=>p.Direction==EawEnergyPortDirection.Output&&(p.Services&EawTechnicalService.DomesticHotWater)!=0).Select(p=>p.Id).ToHashSet(StringComparer.Ordinal);
        var links=graph.Connections.Where(e=>e.ToPortId==c.Ports[0].Id).ToArray();
        Need(links.Length==1&&outputs.Contains(links[0].FromPortId)&&(links[0].Services&EawTechnicalService.DomesticHotWater)!=0,"direct DHW has no unique canonical generator connection");
        return c;
    }

    /// <summary>Scoped zero-pipe, no-storage, no-circulation direct draw. Zero lengths must be
    /// explicitly declared; the graph's direct service boundary alone does not establish them.
    /// Per-zone useful demand and emission gains are native; exchanger auxiliary and Eq38 are evaluated once.</summary>
    internal static H5056DhwPreBalanceResult PrepareDirectDhw(EawTechnicalSystemModel graph,IReadOnlyList<DhwZone> zones,DirectDhwEvidence evidence)
    {
        Need(zones.Count>=2&&zones.Select(z=>z.Zone.Id).Distinct().Count()==zones.Count&&Text(evidence.SourceId)&&Text(evidence.ExchangerPumpId),"complete unique owner and pump evidence required");
        var ordered=zones.OrderBy(z=>z.Zone.Id.Value,StringComparer.Ordinal).ToArray();
        foreach(var z in ordered)N.Scope(z.Definition);
        var generator=ordered[0].Definition.NativeGeneratorIdentity!.GeneratorId;
        var circuit=ResolveDirectDhw(graph,generator);
        Need(circuit.Id==evidence.CircuitId&&evidence.ExchangerPumpId!=generator&&evidence.ExchangerPumpId!=circuit.Id&&!graph.Circuits.Any(c=>c.Id==evidence.ExchangerPumpId)&&!graph.GeneratorUnits.Any(g=>g.Id==evidence.ExchangerPumpId),"common circuit or pump identity mismatch");
        var owners=EawTechnicalSystemTopologyResolver.Resolve(graph).Paths.Where(p=>p.Service==EawTechnicalService.SpaceHeating&&p.GeneratorUnitIds.Contains(generator)).Select(p=>p.ZoneId).ToHashSet();
        Need(owners.SetEquals(ordered.Select(z=>z.Zone.Id)),"incomplete common generator roster");
        var p=ordered[0].Profile; var row=evidence.LossInput;
        Need(row.ProjectDeclaredAndValidated&&!row.SourceTranscribed&&Text(row.Source)&&row.SystemUnitCount==1&&row.StorageType==H5056DhwStorageType.None&&!row.HasCirculation&&!row.StorageHasElectricImmersionHeater&&!row.StorageHasSolarRegister&&row.LocalStorageUnitCount is null&&row.GrossFloorAreaPerSystemSquareMetres is null&&row.StorageVolumeLitres is null or 0,"explicit storage-free project DHW evidence required");
        Need(row.DistributionLengthMetres==0&&row.RiserLengthMetres==0&&row.BranchLengthMetres==0&&row.CirculationDistributionLengthMetres==0&&row.CirculationRiserLengthMetres==0,"direct no-pipe scope requires five explicit zero lengths");
        foreach(var z in ordered)
        {
            var d=z.Definition;var q=z.Profile;var authored=d.DhwTopology!.LossInput;
            Need(d.ZoneId==z.Zone.Id&&d.NativeGeneratorIdentity!.ZoneId==z.Zone.Id&&d.NativeGeneratorIdentity.GeneratorId==generator&&d.DhwTopology.GeneratorPhysicalId==generator&&q.Id==p.Id&&q.Group==UsageProfileGroup.NonResidential&&q.MonthlyUsageDays.ToArray().SequenceEqual(p.MonthlyUsageDays.ToArray())&&Near(q.DailyHeatingHours,p.DailyHeatingHours)&&Near(q.DailyDhwHeatDemandWhPerSquareMetre,p.DailyDhwHeatDemandWhPerSquareMetre)&&Near(q.HeatingSetpointCelsius,p.HeatingSetpointCelsius),"common profile, identity or timebase mismatch");
            // No change to fitting, accounting, location, insulation, or installed topology.
            Need((authored with{DistributionLengthMetres=0,RiserLengthMetres=0,BranchLengthMetres=0,CirculationDistributionLengthMetres=0,CirculationRiserLengthMetres=0,Source=row.Source,StorageVolumeLitres=row.StorageVolumeLitres})==row&&new[]{authored.DistributionLengthMetres,authored.RiserLengthMetres,authored.BranchLengthMetres,authored.CirculationDistributionLengthMetres,authored.CirculationRiserLengthMetres}.All(v=>v is null or 0),"explicit common evidence conflicts with frozen local declaration");
        }
        var pre=ordered.Select(z=>new H5056HeatingDhwCalculator().CalculateZonePreBalance(z.Zone,z.Profile,z.ReferenceArea,z.Definition with{DhwTopology=z.Definition.DhwTopology! with{LossInput=row}})).ToArray();
        return new(pre,Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
    }
    public static DirectDhwReceipt CalculateDirectDhw(EawTechnicalSystemModel graph,IReadOnlyList<DhwZone> zones,ClimateResult climate,DirectDhwEvidence evidence)
    {
        var prepared=PrepareDirectDhw(graph,zones,evidence);
        var pre=prepared.Zones;var ordered=zones.OrderBy(z=>z.Zone.Id.Value,StringComparer.Ordinal).ToArray();
        var generator=ordered[0].Definition.NativeGeneratorIdentity!.GeneratorId;
        var circuit=ResolveDirectDhw(graph,generator);var row=evidence.LossInput;var p=ordered[0].Profile;
        var gross=pre.Sum(z=>z.GrossFloorAreaSquareMetres);var area=pre.Sum(z=>z.ReferenceFloorAreaSquareMetres);var days=p.MonthlyUsageDays.ToArray();
        var loss=H5056DhwLossCalculator.Calculate(ordered[0].Definition.Preset,row,gross,area,days,p.DailyHeatingHours,climate.MonthlyOutdoorTemperatureCelsius.ToArray(),p.HeatingSetpointCelsius);
        var useful=V(m=>pre.Sum(z=>z.UsefulDhwHeatDemandKilowattHours[m]));var recovery=V(m=>pre.Sum(z=>z.RecoverableDhwLossesKilowattHours[m]));
        Need(loss.DistributionLosses.AnnualSum==0&&loss.StorageLosses.AnnualSum==0&&Enumerable.Range(0,12).All(m=>Near(recovery[m],loss.RecoverableLosses[m])),"common DHW loss/prebalance mismatch");
        var agg=pre[0] with{GrossFloorAreaSquareMetres=gross,ReferenceFloorAreaSquareMetres=area,UsefulDhwHeatDemandKilowattHours=useful,RecoverableDhwLossesKilowattHours=recovery};
        var aux=H5056AuxiliaryEnergyCatalog.Resolve(ordered[0].Definition.Preset) with{HasDhwCirculationPump=row.HasCirculation};
        Need(aux.SystemUnitCount==1&&aux.HasDhwHeatExchangerChargingPump&&!aux.HasDhwCirculationPump&&!aux.HasDhwStorageChargingPump,"native exchanger auxiliary boundary unsupported");
        var a=H5056AuxiliaryEnergyCalculator.CalculatePreGenerationDhw(aux,row,agg,p,days);
        Need(a.DhwDistributionAuxiliary.AnnualSum==0&&a.DhwStorageAuxiliary.AnnualSum==0,"unexpected storage or circulation auxiliary");
        var w=V(m=>K.Eq38RequiredDhwEnergy(useful[m],loss.EmissionLosses[m],0,0,0,0,0,a.DhwHeatExchangerAuxiliary[m]));
        return new(generator,circuit.Id,evidence.SourceId,evidence.ExchangerPumpId,prepared,loss,useful,a.DhwHeatExchangerAuxiliary,w);
    }

    /// <summary>Resolve native, source-closed indirect AHU receipts to actual coil paths.
    /// The caller must supply the complete canonical roster; no fan/air treatment source is opened here.</summary>
    public sealed record AirBranch(ZoneId ZoneId,string AhuId,VentilationId VentilationId,string SourceId);
    public static IReadOnlyList<AirHeatingReceipt> BindAirHeating(EawTechnicalSystemModel graph,string generatorId,IReadOnlyList<N.ZoneInput> zones,IReadOnlyList<AirBranch> evidence)
    {
        var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
        Need(topology.IsCalculationReady,"unresolved graph");
        var paths=topology.Paths.Where(p=>p.Service==EawTechnicalService.AirHeating&&p.GeneratorUnitIds.Contains(generatorId)).ToArray();
        Need(paths.Length>0&&paths.All(p=>p.IsComplete&&p.CircuitIds.Count==1&&p.GeneratorUnitIds.Count==1)&&paths.Select(p=>p.ZoneId).Distinct().Count()==paths.Length&&zones.Count==paths.Length&&zones.Select(z=>z.Zone.Id).ToHashSet().SetEquals(paths.Select(p=>p.ZoneId)),"incomplete or duplicate AHU zone paths");
        Need(evidence.Count==paths.Length&&evidence.Select(e=>e.ZoneId).Distinct().Count()==evidence.Count&&evidence.Select(e=>e.ZoneId).ToHashSet().SetEquals(zones.Select(z=>z.Zone.Id))&&evidence.All(e=>Text(e.SourceId))&&evidence.Select(e=>e.VentilationId).Distinct().Count()==evidence.Count,"complete independent ventilation identity evidence required");
        var result=new List<AirHeatingReceipt>();
        foreach(var group in paths.GroupBy(p=>p.CircuitIds[0],StringComparer.Ordinal).OrderBy(g=>g.Key,StringComparer.Ordinal))
        {
            var c=graph.Circuits.Single(c=>c.Id==group.Key);var ids=group.Select(p=>p.ZoneId).OrderBy(z=>z.Value,StringComparer.Ordinal).ToArray();
            Need(c.TechnologyId=="AHU.WATER_TO_AIR_COIL"&&c.Services==EawTechnicalService.AirHeating&&c.Medium==EawTransferMedium.Water&&Text(c.ScopeReferenceId)&&c.ScopeReferenceId==c.DetailedModelId,"invalid AHU heating circuit");
            var receipts=ids.Select(id=>{
                var z=zones.Single(z=>z.Zone.Id==id);var d=z.RltDefinition;var r=z.Rlt;
                Need(z.Definition.NativeGeneratorIdentity?.GeneratorId==generatorId&&d is not null&&r is not null&&r.ZoneId==id&&r.VentilationId==d.VentilationId&&d.SourceInputsClosed&&r.SourceInputsClosed,"missing or source-open AHU handoff");
                // Grouped native definitions use RLT:AHU:<escaped physical ID> as owner key.
                var e=evidence.Single(e=>e.ZoneId==id);
                Need(e.AhuId==c.ScopeReferenceId&&e.VentilationId==d!.VentilationId,"AHU branch evidence differs from native definition and graph");
                Need(d!.SharedFanOwner is {} owner ? owner.OwnerKey=="RLT:AHU:"+Uri.EscapeDataString(c.ScopeReferenceId!)&&owner.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(ids.Select(x=>x.Value)) : ids.Length==1,"AHU owner and canonical coil roster mismatch");
                var air=H5056AirHeatingCalculator.Resolve(r!,d!);
                Need(air.SourceClosed&&air.DirectSupply.AnnualSum==0&&air.FrostProtectionElectricity.AnnualSum==0,"only closed indirect air heating admitted");
                return air.IndirectSupply;
            }).ToArray();
            result.Add(new(c.Id,c.ScopeReferenceId!,generatorId,ids,V(m=>receipts.Sum(r=>r[m]))));
        }
        return result.AsReadOnly();
    }
}
