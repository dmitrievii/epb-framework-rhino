using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;
using S=IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalService;
using M=IVANCALC.Eaw.Core.TechnicalSystems.EawTransferMedium;

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Final grouped owner projection. No hydraulic lengths, normative periods or
/// generator losses are inferred by this structural reconciliation. Legacy room circuit IDs
/// remain normative distribution references until physical network evidence is resolved.</summary>
public static class CanonicalGroupGraph
{
    const string Source="ZONE_MANAGER:REF15B4:RC2:HF7:GROUP_OWNER";
    static void Need(bool condition,string reason){if(!condition)throw new InvalidOperationException("HF7-CANONICAL-GRAPH-HOLD: "+reason);}
    static string[] Sorted(IEnumerable<string> xs)=>xs.Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    /// <summary>Validate declared common-network physical IDs against the actual canonical model.
    /// No operating hours, pump energy, or recovered heat are manufactured here.</summary>
    public static void ValidateDeclaredCommonNetworks(EawTechnicalSystemModel graph,EawBuildingSystems systems)
    {
        var air=systems.PhysicalProfileSources?.Air;
        if(air is null)return;
        var heat=air.Where(a=>a.ActiveSections?.HeatingNetwork is not null).Select(a=>(a,a.ActiveSections!.HeatingNetwork!)).ToArray();
        var cold=air.Where(a=>a.ActiveSections?.CoolingPump is not null).Select(a=>(a,a.ActiveSections!.CoolingPump!)).ToArray();
        Need(heat.Select(x=>x.Item2.GeneratorId).Distinct(StringComparer.Ordinal).Count()==heat.Length&&cold.Select(x=>x.Item2.GeneratorId).Distinct(StringComparer.Ordinal).Count()==cold.Length,"duplicate common network declaration");
        var pumps=heat.Select(x=>x.Item2.PumpId).Concat(cold.Select(x=>x.Item2.PumpId)).ToArray();
        Need(pumps.All(p=>!string.IsNullOrWhiteSpace(p))&&pumps.Distinct(StringComparer.Ordinal).Count()==pumps.Length&&!pumps.Any(p=>graph.GeneratorUnits.Any(g=>g.Id==p)||graph.Circuits.Any(c=>c.Id==p)),"distinct physical pump identities required");
        foreach(var (a,h) in heat)
        {
            Need(a.ActiveSections!.Heating.GeneratorId==h.GeneratorId&&h.OperationAuthority=="CALCULATED_H5056_HEATING_PERIOD"&&double.IsFinite(h.PumpRatedKw)&&h.PumpRatedKw>0&&double.IsFinite(h.MainMetres)&&h.MainMetres>=0&&double.IsFinite(h.RiserMetres)&&h.RiserMetres>=0,"explicit heating network owner, rating, lengths and calculated operation authority required");
            var plants=graph.Plants.Where(p=>p.Id==h.PlantId&&p.GeneratorUnitIds.SequenceEqual(new[]{h.GeneratorId})).ToArray();
            Need(plants.Length==1&&h.Destinations is {Count:>0},"actual common heating plant required");
            var rows=systems.Heating.Single(x=>x.Data!.ResolvedGenerationPlant!.Generators.Any(g=>g.Id==h.GeneratorId)).Data!.CoreDefinitions;
            var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
            var room=topology.Paths.Where(p=>p.Service==S.SpaceHeating&&p.GeneratorUnitIds.SequenceEqual(new[]{h.GeneratorId})).ToArray();
            Need(h.Destinations.Count==rows.Count&&h.Destinations.Select(d=>d.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(rows.Select(r=>r.ZoneId.Value))&&
                h.Destinations.Select(d=>d.CircuitId).Distinct(StringComparer.Ordinal).Count()==rows.Count&&h.Destinations.All(d=>room.Count(p=>p.ZoneId.Value==d.ZoneId&&p.CircuitIds.SequenceEqual(new[]{d.CircuitId}))==1),"exact local room circuit roster required");
            bool Fraction(double f)=>double.IsFinite(f)&&f>=0&&f<=1;
            Need(h.Destinations.All(d=>Fraction(d.MainFraction)&&Fraction(d.RiserFraction)&&Fraction(d.PumpRecoveryFraction)&&double.IsFinite(d.LocalBranchMetres)&&d.LocalBranchMetres>=0)&&
                Math.Abs(h.Destinations.Sum(d=>d.MainFraction)-1)<1e-10&&Math.Abs(h.Destinations.Sum(d=>d.RiserFraction)-1)<1e-10&&Math.Abs(h.Destinations.Sum(d=>d.PumpRecoveryFraction)-1)<1e-10,"common network allocations must conserve exactly once");
            foreach(var d in h.Destinations)
            {
                var x=rows.Single(r=>r.ZoneId.Value==d.ZoneId).HeatingDistributionAuthoring;
                Need(x is not null&&x.DistributionLengthMetres==h.MainMetres*d.MainFraction&&x.RiserLengthMetres==h.RiserMetres*d.RiserFraction&&x.BranchLengthMetres==d.LocalBranchMetres,"allocated lengths differ from ordinary heating circuit authoring");
            }
        }
        foreach(var (a,p) in cold)
        {
            Need(a.ActiveSections!.Cooling.GeneratorId==p.GeneratorId&&graph.Plants.Count(x=>x.Id==p.PlantId&&x.GeneratorUnitIds.SequenceEqual(new[]{p.GeneratorId}))==1,"actual common cooling plant required");
            var served=air.Where(x=>x.ActiveSections?.Cooling.GeneratorId==p.GeneratorId).ToArray();
            Need(served.Length>0&&served.All(x=>x.ActiveSections!.Cooling.Hydraulics is null),"common water pump cannot compete with branch-local pumps");
            var d=systems.Cooling.Single(x=>x.Data!.Generator.Machine.Id==p.GeneratorId).Data!.CoreDefinition;
            Need(d.CoolingTopology==IVANCALC.Eaw.Normative.At2025.H5058_1.H5058CoolingTopology.RltOnly&&
                d.RltPumpCircuit is not null&&d.StaticPumpCircuit is null&&d.IndependentPumps is null&&
                d.RltCoolingPumpEnergyRatio==0&&d.StaticCoolingPumpEnergyRatio==0,
                "one authored RLT component circuit required; no competing independent or ratio-based pump");
            // WP03 binds the existing circuit to the unique persisted physical PumpId
            // in the calculated request, not in this frozen authoring definition.
        }
    }
    static EawEnergyPort Port(string id,bool output,S service,M medium)=>new(id+(output?".OUT":".IN"),id,output?EawEnergyPortDirection.Output:EawEnergyPortDirection.Input,EawEnergyDomain.Thermal,output?EawEnergyPortRole.UsefulService:EawEnergyPortRole.SourceEnergy,service,medium,"THERMAL",SourceId:Source);
    public static EawTechnicalSystemProductionResolution Resolve(EawZoneAssignmentPlan plan,EawBuildingSystems systems)
    {
        var prior=plan.CanonicalTechnicalSystems??throw new InvalidOperationException("HF7: missing original canonical graph");
        var old=prior.CanonicalModel;
        var zones=plan.Rows.Select(x=>x.ZoneId).ToArray();
        var roster=AhuSourceRegistry.ValidateAuthoringResolved(systems,zones)??throw new InvalidOperationException("HF7: missing grouped physical sources");
        Need(plan.Rows.Select(r=>r.BuildingId).Distinct(StringComparer.Ordinal).Count()==1&&zones.Length==Sorted(zones).Length&&old.StorageUnits.Count==0&&plan.EquipmentAdmissionSnapshot?.HasDraft!=true&&plan.SharedMonthlyPlan is null&&plan.IndependentMonthlyPlantGroups is null,"one building, no competing graph, no storage required");
        var heatRows=roster.Heating;
        var coldRows=roster.Cooling;
        var dhw=systems.PhysicalAhuDhwConnections;
        var localDhw=systems.Dhw.Any(LocalElectricDhwAuthoring.IsDeclared)?
            LocalElectricDhwAuthoring.ValidateRoster(systems.Dhw,zones.Select(z=>new ZoneId(z)).ToArray()):
            new Dictionary<ZoneId,EawDhwSystemData>();
        Need(localDhw.Count==0||dhw is null&&localDhw.Values.All(d=>!heatRows.ContainsKey(d.Generator.PhysicalOwnerId!)&&!coldRows.ContainsKey(d.Generator.PhysicalOwnerId!)),"local electric DHW must be independent of common heating/cooling sources");
        var dhwGen=heatRows.Values.SelectMany(h=>h.ResolvedGenerationPlant!.Generators).Where(g=>g.ServesDhw).ToArray();
        Need(dhwGen.Length==(dhw is null?0:1),"DHW source roster mismatch");
        if(dhw is not null)_=SharedDhw.Resolve(systems,heatRows[dhwGen[0].Id]);
        var heatAliases=old.GeneratorUnits.Where(x=>(x.Services&S.SpaceHeating)!=0).ToArray();
        var coldAliases=old.GeneratorUnits.Where(x=>(x.Services&(S.SpaceCooling|S.AirCooling))!=0).ToArray();
        Need(heatAliases.Length==zones.Length&&coldAliases.Length==coldRows.Count&&old.GeneratorUnits.Count==heatAliases.Length+coldAliases.Length,"expected zone-derived heating aliases and one cooling alias per declared source");
        var heatByZone=heatRows.SelectMany(x=>x.Value.ZoneIds.Select(z=>(z.Value,x.Key))).ToDictionary(x=>x.Value,x=>x.Key,StringComparer.Ordinal);
        Need(heatByZone.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(zones),"exact room heating ownership required");
        S HeatServices(string id)=>S.SpaceHeating|S.AirHeating|(dhwGen.Any(g=>g.Id==id)?S.DomesticHotWater:S.None);
        var cs=S.AirCooling|(systems.PhysicalFanCoils is null?S.None:S.SpaceCooling);
        EawGeneratorUnit Generator(EawGeneratorUnit template,string id,S services,double? rating)
        {
            var input=template.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Input);
            Need(template.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Output).Medium==M.Water,"water-side source required");
            return template with{Id=id,Services=services,Ports=new[]{input with{Id=id+".IN",OwnerId=id,Services=services,SourceId=Source},Port(id,true,services,M.Water)},Capabilities=new[]{new EawGeneratorCapability(services,id+".OUT",rating)},SourceId=Source,SourceNote="Single physical generator; combined services share one nameplate."};
        }
        var roomPaths=prior.Topology.Paths.Where(p=>p.Service==S.SpaceHeating).ToArray();
        Need(roomPaths.Length==zones.Length&&roomPaths.Select(p=>p.ZoneId.Value).ToHashSet(StringComparer.Ordinal).SetEquals(zones)&&roomPaths.All(p=>p.IsComplete&&p.CircuitIds.Count==1&&p.GeneratorUnitIds.Count==1&&heatAliases.Any(a=>a.Id==p.GeneratorUnitIds[0]))&&roomPaths.SelectMany(p=>p.CircuitIds).Distinct(StringComparer.Ordinal).Count()==zones.Length,"unique complete original room-heating references required");
        var generators=new List<EawGeneratorUnit>();
        foreach(var (id,heat) in heatRows.OrderBy(x=>x.Key,StringComparer.Ordinal))
        {
            var aliasIds=roomPaths.Where(p=>heatByZone[p.ZoneId.Value]==id).SelectMany(p=>p.GeneratorUnitIds).ToHashSet(StringComparer.Ordinal);
            var aliases=heatAliases.Where(x=>aliasIds.Contains(x.Id)).ToArray();
            Need(aliases.Length>0&&aliases.All(x=>x.TechnologyId==aliases[0].TechnologyId&&x.Ports.Count==2&&x.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Input).CarrierId==aliases[0].Ports.Single(p=>p.Direction==EawEnergyPortDirection.Input).CarrierId),"conflicting legacy generator technology or carrier");
            generators.Add(Generator(aliases[0],id,HeatServices(id),heat.ResolvedGenerationPlant!.Generators.Single().RatedThermalPowerKilowatts));
        }
        foreach(var (id,cold) in coldRows.OrderBy(x=>x.Key,StringComparer.Ordinal))
        {
            EawGeneratorUnit alias;
            if(coldRows.Count==1)alias=coldAliases[0];
            else
            {
                var data=systems.Cooling.Single(c=>!c.IsPlaceholder&&c.Data?.Generator.Machine.Id==id).Data!;
                var seed=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(cooling:new[]{data.CoreDefinition}).Model.GeneratorUnits.Single();
                alias=coldAliases.Single(a=>a.Id==seed.Id);
            }
            generators.Add(Generator(alias,id,cs,cold.NominalKw));
        }
        var roomIds=roomPaths.SelectMany(p=>p.CircuitIds).ToHashSet(StringComparer.Ordinal);
        var roomEmit=roomPaths.Select(p=>p.EmissionId).ToHashSet(StringComparer.Ordinal);
        var circuits=old.Circuits.Where(c=>roomIds.Contains(c.Id)).Select(c=>c with{SourceNote=c.SourceNote+"; normative local distribution reference only; physical pipe ownership and geometry not established."}).ToList();
        // The existing H5057 branch references are not additional AHU devices.
        var vent=old.Circuits.Where(c=>(c.Services&S.Ventilation)!=0).ToArray();
        var ventByZone=new Dictionary<string,string[]>(StringComparer.Ordinal);
        foreach(var z in zones)
        {
            var ids=systems.Ventilation.Where(v=>!v.IsPlaceholder&&v.CoreVentilation is not null&&v.CoreVentilation.ZoneIds.Any(vz=>vz.Value==z)).Select(v=>v.CoreVentilation!.Id.Value).ToHashSet(StringComparer.Ordinal);
            var refs=vent.Where(c=>c.ScopeReferenceId is not null&&ids.Contains(c.ScopeReferenceId)).Select(c=>c.Id).ToArray();
            Need(refs.Length>0,"missing normative ventilation branch "+z);ventByZone.Add(z,refs);
        }
        foreach(var v in vent)
        {
            var owners=roster.Branches.Where(b=>b.ZoneIds.Any(z=>ventByZone[z].Contains(v.Id))).ToArray();
            Need(owners.Length==1,"ambiguous physical AHU for normative ventilation branch "+v.Id);
            circuits.Add(v with{Services=S.Ventilation,Ports=v.Ports.Select(p=>p with{Services=S.Ventilation}).ToArray(),DetailedModelId=owners[0].AhuId,SourceNote="Normative ventilation branch reference to physical AHU "+owners[0].AhuId});
        }
        var emissions=old.Emissions.Where(e=>roomEmit.Contains(e.Id)).ToList();
        var assignments=old.ZoneEmissionAssignments.Where(a=>a.Service==S.SpaceHeating&&roomEmit.Contains(a.EmissionId)).ToList();
        var connections=new List<EawSystemConnection>();
        var heatCircuits=heatRows.Keys.ToDictionary(id=>id,id=>roomPaths.Where(p=>heatByZone[p.ZoneId.Value]==id).SelectMany(p=>p.CircuitIds).OrderBy(x=>x,StringComparer.Ordinal).ToList(),StringComparer.Ordinal);var coldCircuits=coldRows.Keys.ToDictionary(id=>id,id=>new List<string>(),StringComparer.Ordinal);
        void Connect(string from,string to,S service)=>connections.Add(new("HF7:"+from+"=>"+to,from,to,service,Source));
        foreach(var p in roomPaths)
        {
            var c=circuits.Single(c=>c.Id==p.CircuitIds[0]);var e=emissions.Single(e=>e.Id==p.EmissionId);
            Connect(heatByZone[p.ZoneId.Value]+".OUT",c.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Input).Id,S.SpaceHeating);
            Connect(c.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Output).Id,e.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Input).Id,S.SpaceHeating);
        }
        void Emit(string id,string zone,S service,M medium,string from,string tech)
        {
            emissions.Add(new(id,tech,service,medium==M.Air?EawEmissionSupplyMode.AirSystem:EawEmissionSupplyMode.Circuit,new[]{Port(id,false,service,medium)},Source));
            assignments.Add(new(new ZoneId(zone),id,service,EawEmissionAllocationMode.FullService,null,null,Source));Connect(from,id+".IN",service);
        }
        void Coil(string id,string owner,string generator,S service,double? supply,IReadOnlyList<string> served,List<string> membership)
        {
            circuits.Add(new(id,"AHU.WATER_TO_AIR_COIL",service,M.Water,new[]{Port(id,false,service,M.Water),Port(id,true,service,M.Air)},supply,null,EawThermalQualityClass.AirSide,owner,owner,Source,"Physical section ID; water-to-air transfer, no assumed pipe geometry."));
            membership.Add(id);Connect(generator+".OUT",id+".IN",service);
            foreach(var zone in served.OrderBy(z=>z,StringComparer.Ordinal))Emit(id+":ZONE:"+Uri.EscapeDataString(zone),zone,service,M.Air,id+".OUT","AHU.ZONE_SERVICE_BOUNDARY");
        }
        foreach(var b in roster.Branches)
        {
            Coil(b.Heating.CoilId,b.AhuId,b.Heating.GeneratorId,S.AirHeating,null,b.ZoneIds,heatCircuits[b.Heating.GeneratorId]);
            Coil(b.Cooling.CoilId,b.AhuId,b.Cooling.GeneratorId,S.AirCooling,b.Cooling.WaterSupplyCelsius,b.ZoneIds,coldCircuits[b.Cooling.GeneratorId]);
        }
        if(systems.PhysicalFanCoils is {} fc)
            foreach(var f in fc.Terminals.OrderBy(x=>x.ZoneId,StringComparer.Ordinal))
            {
                Need(f.Hydronic is null,"explicit FC hydraulic branch must be projected separately");
                Emit(f.TerminalId,f.ZoneId,S.SpaceCooling,M.Water,fc.GeneratorId+".OUT","FAN_COIL");
            }
        string? directId=null;
        if(dhw is not null)
        {
            var g=dhwGen.Single();
            directId=g.Id+":DHW:DIRECT";
            circuits.Add(new(directId,"DHW.DIRECT_SERVICE_BOUNDARY",S.DomesticHotWater,M.Water,new[]{Port(directId,false,S.DomesticHotWater,M.Water)},null,null,EawThermalQualityClass.DomesticHotWater,null,g.Id,Source,"One direct building draw group. No pipe, storage or circulation inferred."));
            heatCircuits[g.Id].Add(directId);Connect(g.Id+".OUT",directId+".IN",S.DomesticHotWater);
        }
        var localCircuits=new Dictionary<string,List<string>>(StringComparer.Ordinal);
        foreach(var (zone,d) in localDhw.OrderBy(x=>x.Key.Value,StringComparer.Ordinal))
        {
            var id=d.Generator.PhysicalOwnerId!;var circuit=LocalElectricDhwAuthoring.CircuitId(id);
            generators.Add(new(id,LocalElectricDhwAuthoring.Technology,S.DomesticHotWater,new[]{
                new EawEnergyPort(id+".IN",id,EawEnergyPortDirection.Input,EawEnergyDomain.Electrical,EawEnergyPortRole.DrivingEnergy,S.DomesticHotWater,M.Electricity,"ELECTRICITY",SourceId:LocalElectricDhwAuthoring.Source),
                Port(id,true,S.DomesticHotWater,M.Water)},new[]{new EawGeneratorCapability(S.DomesticHotWater,id+".OUT",d.Generator.RatedPowerKilowatts)},LocalElectricDhwAuthoring.Source));
            circuits.Add(new(circuit,"DHW.DIRECT_SERVICE_BOUNDARY",S.DomesticHotWater,M.Water,new[]{Port(circuit,false,S.DomesticHotWater,M.Water)},null,null,EawThermalQualityClass.DomesticHotWater,zone.Value,id,LocalElectricDhwAuthoring.Source,"Integrated instantaneous point-of-use; no distribution or emitter device."));
            localCircuits.Add(id,new(){circuit});Connect(id+".OUT",circuit+".IN",S.DomesticHotWater);
        }
        EawPlant Plant(string id,S service,List<string> members)=>new(id+":PLANT","PHYSICAL.SINGLE_GENERATOR",service,new[]{id},Array.Empty<string>(),Sorted(members),id+":DISPATCH",Source);
        EawDispatchPolicy Dispatch(string id,S service)=>new(id+":DISPATCH",EawDispatchMode.SingleGenerator,Array.Empty<EawDispatchServicePriority>(),new[]{new EawGeneratorDispatchPriority(id,service,1)},Array.Empty<EawDispatchConstraint>(),Source,"Topology only; existing physical dispatch remains authoritative.");
        var graph=old with{Emissions=emissions.ToArray(),ZoneEmissionAssignments=assignments.ToArray(),Circuits=circuits.ToArray(),GeneratorUnits=generators.ToArray(),Plants=heatRows.Keys.OrderBy(id=>id,StringComparer.Ordinal).Select(id=>Plant(id,HeatServices(id),heatCircuits[id])).Concat(coldRows.Keys.OrderBy(id=>id,StringComparer.Ordinal).Select(id=>Plant(id,cs,coldCircuits[id]))).Concat(localCircuits.Keys.OrderBy(id=>id,StringComparer.Ordinal).Select(id=>Plant(id,S.DomesticHotWater,localCircuits[id]))).ToArray(),Connections=connections.ToArray(),DispatchPolicies=heatRows.Keys.OrderBy(id=>id,StringComparer.Ordinal).Select(id=>Dispatch(id,HeatServices(id))).Concat(coldRows.Keys.OrderBy(id=>id,StringComparer.Ordinal).Select(id=>Dispatch(id,cs))).Concat(localCircuits.Keys.OrderBy(id=>id,StringComparer.Ordinal).Select(id=>Dispatch(id,S.DomesticHotWater))).ToArray()};
        var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
        ValidateDeclaredCommonNetworks(graph,systems);
        Need(topology.IsTopologicallyResolved,"reconciled graph is not resolved: "+string.Join("; ",topology.Findings.Select(f=>f.Message)));
        var ownership=prior.ZoneServices.Where(o=>localDhw.Count==0||o.AuthoringService!="DHW").Select(o=>{
            if(o.AuthoringService=="Ventilation")return o with{CircuitIds=ventByZone[o.ZoneId.Value],EmissionIds=Array.Empty<string>(),GeneratorUnitIds=Array.Empty<string>(),PlantIds=Array.Empty<string>(),ConnectionIds=Array.Empty<string>()};
            var paths=topology.Paths.Where(p=>p.ZoneId==o.ZoneId&&(p.Service&o.CanonicalServices)!=0).ToArray();
            Need(paths.Length>0&&paths.All(p=>p.IsComplete),"missing canonical conditioning path "+o.ZoneId.Value+"/"+o.AuthoringService);
            return o with{State=EawTechnicalSystemAuthoringState.CanonicalResolved,EmissionIds=Sorted(paths.Select(p=>p.EmissionId)),CircuitIds=Sorted(paths.SelectMany(p=>p.CircuitIds)),GeneratorUnitIds=Sorted(paths.SelectMany(p=>p.GeneratorUnitIds)),PlantIds=Sorted(paths.SelectMany(p=>p.PlantIds)),ConnectionIds=Sorted(paths.SelectMany(p=>p.ConnectionIds)),StorageUnitIds=Array.Empty<string>()};
        }).ToList();
        if(directId is not null)foreach(var row in plan.Rows)
        {
            var g=dhwGen.Single();
            ownership.Add(new(new ZoneId(row.ZoneId),"DHW",S.DomesticHotWater,EawTechnicalSystemAuthoringState.ProviderOnly,"SHARED_HEATING_GENERATOR",Source,Array.Empty<string>(),new[]{directId},Array.Empty<string>(),new[]{g.Id},new[]{g.Id+":PLANT"},new[]{"HF7:"+g.Id+".OUT=>"+directId+".IN"},prior.NumericalProviderId,Source));
        }
        foreach(var (zone,d) in localDhw)
        {
            var id=d.Generator.PhysicalOwnerId!;var circuit=LocalElectricDhwAuthoring.CircuitId(id);
            ownership.Add(new(zone,"DHW",S.DomesticHotWater,EawTechnicalSystemAuthoringState.ProviderOnly,LocalElectricDhwAuthoring.Mode,LocalElectricDhwAuthoring.Source,Array.Empty<string>(),new[]{circuit},Array.Empty<string>(),new[]{id},new[]{id+":PLANT"},new[]{"HF7:"+id+".OUT=>"+circuit+".IN"},prior.NumericalProviderId,LocalElectricDhwAuthoring.Source));
        }
        var findings=prior.Findings.Where(f=>!f.Code.StartsWith("EAW-TSR-",StringComparison.Ordinal)&&f.Code!="EAW-TSA-020"&&f.Code!="EAW-TSA-100").Concat(topology.Findings.Select(f=>new EawTechnicalSystemAuthoringFinding(f.Code,f.Severity==EawTopologyResolutionSeverity.Error?EawTechnicalSystemAuthoringFindingSeverity.Error:f.Severity==EawTopologyResolutionSeverity.Warning?EawTechnicalSystemAuthoringFindingSeverity.Warning:EawTechnicalSystemAuthoringFindingSeverity.Information,f.Message,f.SourceId??Source,f.ZoneId))).Append(new(DiagnosticCodes.AhuPhysicalNormativeGraphReconciled,EawTechnicalSystemAuthoringFindingSeverity.Information,"Shared physical generator and section IDs reconciled; normative network lengths, runtime and national admission remain unresolved.",Source)).ToArray();
        return prior with{CanonicalModel=graph,Topology=topology,ZoneServices=ownership.ToArray(),Findings=findings};
    }
}
