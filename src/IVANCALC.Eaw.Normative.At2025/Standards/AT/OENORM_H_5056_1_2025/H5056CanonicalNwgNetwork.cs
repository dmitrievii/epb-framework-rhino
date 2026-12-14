using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using N=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NativeNwgUpstream;
using S=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedNwgSecondarySettlement;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Bind explicit normative local distribution evidence to the canonical physical graph.
/// The graph supplies circuit ownership; it does not supply normative pipe lengths or pump hours.
/// Shared pipe mains and unresolved aliases are deliberately not admitted.</summary>
public static class H5056CanonicalNwgNetwork
{
    public sealed record LocalEvidence(ZoneId ZoneId,string DhwCircuitId,string SourceId,
        string? HeatingPumpId,string? DhwExchangerPumpId,double HeatingPumpRatedKw,IReadOnlyList<double> HeatingPumpHours);
    /// <summary>Ephemeral evidence from a resolved local network owner. Not a UI field or energy input.</summary>
    public sealed record ExecutionEvidence(IReadOnlyList<LocalEvidence> Local,IReadOnlyList<S.CommonHeatingPump> CommonPumps,string TimebaseSource)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5056CanonicalNwgCommonServices.DirectDhwEvidence? CommonDirectDhw {get;init;}
    }
    /// <summary>Project-declared method-specific pump evidence. Pipe lengths and DHW loss
    /// inputs are read from the frozen native definitions, not duplicated in this declaration.</summary>
    public sealed record AuthoredEvidence(IReadOnlyList<LocalEvidence> Local,IReadOnlyList<S.CommonHeatingPump> CommonPumps,
        string TimebaseSource,string? CommonDhwExchangerPumpId);
    public static ExecutionEvidence BindAuthored(EawTechnicalSystemModel graph,
        IReadOnlyList<H5056HeatingDhwDefinition> definitions,AuthoredEvidence authored)
    {
        if(authored.Local is null||authored.CommonPumps is null||string.IsNullOrWhiteSpace(authored.TimebaseSource))
            throw new InvalidOperationException("HF10: explicit normative pump roster and timebase required");
        Need(authored.Local.All(e=>e is not null&&e.HeatingPumpHours is not null)&&authored.CommonPumps.All(p=>p is not null&&p.RuntimeHours is not null),"incomplete authored pump rows");
        Need(definitions.Count>=2&&definitions.Select(d=>d.ZoneId).Distinct().Count()==definitions.Count&&
            authored.Local.Count==definitions.Count&&authored.Local.Select(e=>e.ZoneId).ToHashSet().SetEquals(definitions.Select(d=>d.ZoneId)),"exact authored network owner roster required");
        var generator=definitions.Select(d=>d.NativeGeneratorIdentity?.GeneratorId).Distinct(StringComparer.Ordinal).ToArray();
        Need(generator.Length==1&&!string.IsNullOrWhiteSpace(generator[0]),"one native common generator required");
        H5056CanonicalNwgCommonServices.DirectDhwEvidence? direct=null;
        if(authored.CommonDhwExchangerPumpId is {} pump)
        {
            Need(!string.IsNullOrWhiteSpace(pump),"empty common exchanger identity");
            var circuit=H5056CanonicalNwgCommonServices.ResolveDirectDhw(graph,generator[0]!);
            var row=definitions[0].DhwTopology?.LossInput;
            Need(row is {ProjectDeclaredAndValidated:true,SourceTranscribed:false,StorageType:H5056DhwStorageType.None,HasCirculation:false,SystemUnitCount:1,
                DistributionLengthMetres:0,RiserLengthMetres:0,BranchLengthMetres:0,CirculationDistributionLengthMetres:0,CirculationRiserLengthMetres:0},
                "common direct DHW requires explicitly authored zero lengths, not a template");
            Need(definitions.All(d=>d.DhwTopology is {} w&&w.GeneratorPhysicalId==generator[0]&&
                (w.LossInput with{Source=row!.Source})==row),"common DHW declarations differ between owners");
            Need(authored.Local.All(e=>e.DhwCircuitId==circuit.Id&&e.DhwExchangerPumpId is null),"common DHW conflicts with local pump or circuit evidence");
            direct=new(circuit.Id,authored.TimebaseSource,row!,pump);
        }
        // Defensive copy: the authored calendar arrays must not mutate after publication.
        return new(authored.Local.Select(e=>e with{HeatingPumpHours=Array.AsReadOnly(e.HeatingPumpHours.ToArray())}).ToArray(),
            authored.CommonPumps.Select(p=>p with{RuntimeHours=Array.AsReadOnly(p.RuntimeHours.ToArray())}).ToArray(),authored.TimebaseSource){CommonDirectDhw=direct};
    }
    public static IReadOnlyList<EvidenceFinding> InspectExecution(EawTechnicalSystemModel graph,
        IReadOnlyList<H5056HeatingDhwDefinition> definitions,ExecutionEvidence evidence)
        =>InspectCore(graph,definitions,evidence.Local,evidence.CommonDirectDhw);
    private static void Need(bool b,string message){if(!b)throw new InvalidOperationException("RC2HF6 canonical network: "+message);}
    /// <summary>Source preflight for the actual frozen graph. Structural readiness does not
    /// establish hydraulic evidence. No physical hourly calendar or default length is substituted.</summary>
    public sealed record EvidenceFinding(string Code,string? ZoneId,string Detail);
    public static IReadOnlyList<EvidenceFinding> Inspect(EawTechnicalSystemModel graph,
        IReadOnlyList<H5056HeatingDhwDefinition> definitions,IReadOnlyList<LocalEvidence>? evidence=null)
        =>InspectCore(graph,definitions,evidence,null);
    private static IReadOnlyList<EvidenceFinding> InspectCore(EawTechnicalSystemModel graph,
        IReadOnlyList<H5056HeatingDhwDefinition> definitions,IReadOnlyList<LocalEvidence>? evidence,H5056CanonicalNwgCommonServices.DirectDhwEvidence? direct,IReadOnlySet<string>? diagnosticAhuCircuits=null)
    {
        var findings=new List<EvidenceFinding>();
        void Hold(string code,string? zone,string detail)=>findings.Add(new(code,zone,detail));
        var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
        if(!topology.IsCalculationReady)Hold("EAW-HF8-GRAPH",null,"Canonical graph is not calculation-ready.");
        var defs=definitions.OrderBy(d=>d.ZoneId.Value,StringComparer.Ordinal).ToArray();
        if(defs.Length<2||defs.Select(d=>d.ZoneId).Distinct().Count()!=defs.Length)
            Hold("EAW-HF8-ROSTER",null,"Unique multi-zone native owner roster required.");
        var ids=defs.Select(d=>d.NativeGeneratorIdentity?.GeneratorId).Distinct(StringComparer.Ordinal).ToArray();
        var genMatches=ids.Length==1&&!string.IsNullOrWhiteSpace(ids[0])?graph.GeneratorUnits.Where(g=>g.Id==ids[0]).ToArray():Array.Empty<EawGeneratorUnit>();
        var gen=genMatches.Length==1?genMatches[0]:null;
        if(gen is null)Hold("EAW-HF8-GENERATOR",null,"Native common generator is absent or ambiguous in the frozen graph.");
        else if((gen.Services&(EawTechnicalService.SpaceHeating|EawTechnicalService.DomesticHotWater))!=(EawTechnicalService.SpaceHeating|EawTechnicalService.DomesticHotWater))
            Hold("EAW-HF8-GENERATOR-SCOPE",null,"HF4-HF6 secondary-exchanger settlement requires a common heating/DHW source.");
        var expected=defs.Select(d=>d.ZoneId).ToHashSet();
        if(gen is not null&&!topology.Paths.Where(p=>p.Service==EawTechnicalService.SpaceHeating&&p.GeneratorUnitIds.Contains(gen.Id)).Select(p=>p.ZoneId).ToHashSet().SetEquals(expected))
            Hold("EAW-HF8-OWNER",null,"Frozen graph and native heating owner roster differ.");
        if(evidence is not null&&(evidence.Count!=defs.Length||!evidence.Select(e=>e.ZoneId).ToHashSet().SetEquals(expected)))
            Hold("EAW-HF8-EVIDENCE-ROSTER",null,"Incomplete or duplicate explicit local network evidence.");
        var localCircuits=new HashSet<string>(StringComparer.Ordinal);
        EawDistributionCircuit? commonDhw=null;
        if(gen is not null)
        {
            // Identify the existing common service boundary, not three missing fictitious local circuits.
            // A structural claim is not a numerical settlement claim: always retain an explicit hold.
            try{commonDhw=H5056CanonicalNwgCommonServices.ResolveDirectDhw(graph,gen.Id);}
            catch(InvalidOperationException){/* Independent or unresolved local network; retain original checks. */}
            if(commonDhw is not null)
            {
                if(direct is null||direct.CircuitId!=commonDhw.Id)Hold("EAW-HF9-COMMON-DHW",null,$"Common direct DHW boundary '{commonDhw.Id}' requires one explicit common network and exchanger auxiliary receipt; local-network execution cannot consume it.");
                localCircuits.Add(commonDhw.Id);
            }
        }
        if(direct is not null&&commonDhw is null)Hold("EAW-HF9-COMMON-DHW",null,"Common DHW evidence does not match the canonical graph.");
        foreach(var d in defs)
        {
            var zone=d.ZoneId.Value;
            if(d.Preset!=H5056HeatingDhwPreset.NwgDistrictHeating60_35||d.NativeGeneratorIdentity is not {Kind:H5056GeneratorKind.DistrictHeating,Carrier:H5056EnergyCarrier.DistrictHeat,ServesHeating:true,ServesDhw:true})
                Hold("EAW-HF8-NATIVE-SCOPE",zone,"Native topology is outside HF4-HF6 district-heating/DHW scope.");
            var paths=topology.Paths.Where(p=>p.ZoneId==d.ZoneId&&p.Service==EawTechnicalService.SpaceHeating).ToArray();
            if(paths.Length!=1||!paths[0].IsComplete||paths[0].CircuitIds.Count!=1||gen is null||!paths[0].GeneratorUnitIds.SequenceEqual(new[]{gen.Id})||paths[0].StorageUnitIds.Count!=0||paths[0].PlantIds.Count!=1)
                Hold("EAW-HF8-HEATING-PATH",zone,"One direct local heating circuit and common generator required.");
            else
            {
                var c=graph.Circuits.Single(x=>x.Id==paths[0].CircuitIds[0]);
                if(!localCircuits.Add(c.Id)||c.Medium!=EawTransferMedium.Water||c.Services!=EawTechnicalService.SpaceHeating||topology.Paths.Any(p=>p.CircuitIds.Contains(c.Id)&&p.ZoneId!=d.ZoneId))
                    Hold("EAW-HF8-HEATING-OWNERSHIP",zone,"Shared/non-hydronic room circuit requires separate settlement.");
                if(!c.DesignSupplyTemperatureCelsius.HasValue||!c.DesignReturnTemperatureCelsius.HasValue||d.HeatingDistributionAuthoring?.DesignFlowTemperatureCelsius!=c.DesignSupplyTemperatureCelsius||d.HeatingDistributionAuthoring?.DesignReturnTemperatureCelsius!=c.DesignReturnTemperatureCelsius)
                    Hold("EAW-HF8-HEATING-TEMPERATURE",zone,"Graph and normative circuit design temperatures not closed.");
            }
            if(d.HeatingDistributionAuthoring is not {DistributionLengthMetres:>=0,RiserLengthMetres:>=0,BranchLengthMetres:>=0,SharedTwoPipeDistribution:false})
                Hold("EAW-HF8-HEATING-LENGTHS",zone,"Explicit local heating distribution/riser/branch lengths and ownership required.");
            if(d.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,LossInput:{StorageType:H5056DhwStorageType.None,HasCirculation:false,SystemUnitCount:1}}||gen is null||d.DhwTopology.GeneratorPhysicalId!=gen.Id)
                Hold("EAW-HF8-DHW-TOPOLOGY",zone,"Native storage-free local DHW topology and common source required.");
            if(commonDhw is null && d.DhwTopology?.LossInput is not {DistributionLengthMetres:>=0,RiserLengthMetres:>=0,BranchLengthMetres:>=0,GrossFloorAreaPerSystemSquareMetres:null,LocalStorageUnitCount:null})
                Hold("EAW-HF8-DHW-LENGTHS",zone,"Explicit local DHW distribution/riser/branch lengths required; default lengths are not ownership evidence.");
            var localDhw=graph.Circuits.Where(c=>c.Services==EawTechnicalService.DomesticHotWater&&c.Medium==EawTransferMedium.Water&&c.ScopeReferenceId==zone).ToArray();
            if(commonDhw is null)
            {
                if(localDhw.Length!=1)Hold("EAW-HF8-DHW-CIRCUIT",zone,"No unique local DHW circuit.");
                else localCircuits.Add(localDhw[0].Id);
            }
            var e=evidence?.FirstOrDefault(e=>e.ZoneId==d.ZoneId);
            if(e is null)Hold("EAW-HF8-PUMP-EVIDENCE",zone,"Explicit local pump identity/rating/monthly operating evidence (or verified absence) required.");
            else if((commonDhw is null?(localDhw.Length!=1||e.DhwCircuitId!=localDhw[0].Id):(e.DhwCircuitId!=commonDhw.Id||e.DhwExchangerPumpId is not null))||string.IsNullOrWhiteSpace(e.SourceId)||e.HeatingPumpHours.Count!=12||e.HeatingPumpHours.Any(v=>!double.IsFinite(v)||v<0)||!double.IsFinite(e.HeatingPumpRatedKw)||e.HeatingPumpRatedKw<0)
                Hold("EAW-HF8-PUMP-EVIDENCE",zone,"Local evidence does not match the canonical circuit or has invalid runtime/rating.");
        }
        if(gen is not null)
        {
            var plants=graph.Plants.Where(p=>p.GeneratorUnitIds.Contains(gen.Id)).ToArray();
            if(plants.Length!=1||plants[0].StorageUnitIds.Count!=0||plants[0].GeneratorUnitIds.Count!=1)
                Hold("EAW-HF8-PLANT",null,"One storage-free common-generator plant required.");
            else foreach(var c in graph.Circuits.Where(c=>plants[0].CircuitIds.Contains(c.Id)&&(c.Services&(EawTechnicalService.SpaceHeating|EawTechnicalService.DomesticHotWater|EawTechnicalService.AirHeating))!=0&&!localCircuits.Contains(c.Id)&&!(diagnosticAhuCircuits?.Contains(c.Id)??false)).OrderBy(c=>c.Id,StringComparer.Ordinal))
                Hold("EAW-HF8-SHARED-CIRCUIT",null,$"Circuit '{c.Id}' ({c.Services}) has no local-network settlement claim; shared main/direct DHW/AHU branch must be settled explicitly.");
        }
        return findings.AsReadOnly();
    }
    public static IReadOnlyList<N.LocalNetwork> Materialize(EawTechnicalSystemModel graph,
        IReadOnlyList<N.ZoneInput> zones,IReadOnlyList<LocalEvidence> evidence)
        => MaterializeDefinitions(graph,zones.Select(z=>z.Definition).ToArray(),evidence);

    public static IReadOnlyList<N.LocalNetwork> MaterializeDefinitions(EawTechnicalSystemModel graph,
        IReadOnlyList<H5056HeatingDhwDefinition> definitions,IReadOnlyList<LocalEvidence> evidence)
        => MaterializeDefinitionsCore(graph,definitions,evidence,null);
    private static IReadOnlyList<N.LocalNetwork> MaterializeDefinitionsCore(EawTechnicalSystemModel graph,
        IReadOnlyList<H5056HeatingDhwDefinition> definitions,IReadOnlyList<LocalEvidence> evidence,H5056CanonicalNwgCommonServices.DirectDhwEvidence? direct,IReadOnlySet<string>? diagnosticAhuCircuits=null)
    {
        var preflight=InspectCore(graph,definitions,evidence,direct,diagnosticAhuCircuits);
        Need(preflight.Count==0,string.Join("; ",preflight.Select(f=>f.Code+":"+f.ZoneId+":"+f.Detail)));
        var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
        Need(topology.IsCalculationReady,"canonical graph not resolved");
        Need(definitions.Count>=2&&definitions.Select(z=>z.ZoneId).Distinct().Count()==definitions.Count&&evidence.Count==definitions.Count&&evidence.Select(e=>e.ZoneId).ToHashSet().SetEquals(definitions.Select(z=>z.ZoneId)),"incomplete local evidence roster");
        var ids=definitions.Select(z=>z.NativeGeneratorIdentity?.GeneratorId).Distinct(StringComparer.Ordinal).ToArray();
        Need(ids.Length==1&&!string.IsNullOrWhiteSpace(ids[0]),"one canonical generator required");
        var generator=graph.GeneratorUnits.SingleOrDefault(g=>g.Id==ids[0]);
        Need(generator is not null&&(generator.Services&(EawTechnicalService.SpaceHeating|EawTechnicalService.DomesticHotWater))==(EawTechnicalService.SpaceHeating|EawTechnicalService.DomesticHotWater),"native generator ID/services not represented in graph");
        var expectedZones=definitions.Select(z=>z.ZoneId).ToHashSet();
        Need(topology.Paths.Where(p=>p.Service==EawTechnicalService.SpaceHeating&&p.GeneratorUnitIds.Contains(generator!.Id)).Select(p=>p.ZoneId).ToHashSet().SetEquals(expectedZones),"incomplete heating generator owner roster");
        var result=new List<N.LocalNetwork>();
        foreach(var z in definitions.OrderBy(z=>z.ZoneId.Value,StringComparer.Ordinal))
        {
            var e=evidence.Single(x=>x.ZoneId==z.ZoneId);
            var paths=topology.Paths.Where(p=>p.ZoneId==z.ZoneId&&p.Service==EawTechnicalService.SpaceHeating).ToArray();
            Need(paths.Length==1&&paths[0].IsComplete&&paths[0].CircuitIds.Count==1&&paths[0].GeneratorUnitIds.SequenceEqual(ids!)&&paths[0].StorageUnitIds.Count==0&&paths[0].PlantIds.Count==1,"one direct local hydronic branch required");
            var path=paths[0];var h=graph.Circuits.Single(c=>c.Id==path.CircuitIds[0]);
            var w=graph.Circuits.SingleOrDefault(c=>c.Id==e.DhwCircuitId);
            Need(h.Medium==EawTransferMedium.Water&&h.Services==EawTechnicalService.SpaceHeating&&topology.Paths.Where(p=>p.CircuitIds.Contains(h.Id)).All(p=>p.ZoneId==z.ZoneId),"shared or non-hydronic heating circuit");
            if(direct is null)
            {
                Need(w is not null&&w.Medium==EawTransferMedium.Water&&w.Services==EawTechnicalService.DomesticHotWater&&w.ScopeReferenceId==z.ZoneId.Value,"DHW circuit must explicitly reference its local zone");
            }
            else Need(w is not null&&w.Id==direct.CircuitId&&w.Id==H5056CanonicalNwgCommonServices.ResolveDirectDhw(graph,generator!.Id).Id&&e.DhwExchangerPumpId is null,"common DHW cannot compete with local circuit or pump");
            Need(topology.Ownership.Any(o=>o.NodeId==w!.Id&&o.State==EawOwnershipState.ExplicitSinglePlant&&o.PlantIds.SequenceEqual(path.PlantIds)),"DHW and heating plant ownership differ");
            var wInputs=w!.Ports.Where(p=>p.Direction==EawEnergyPortDirection.Input).Select(p=>p.Id).ToHashSet(StringComparer.Ordinal);
            var genOutputs=generator!.Ports.Where(p=>p.Direction==EawEnergyPortDirection.Output&&(p.Services&EawTechnicalService.DomesticHotWater)!=0).Select(p=>p.Id).ToHashSet(StringComparer.Ordinal);
            var incoming=graph.Connections.Where(c=>wInputs.Contains(c.ToPortId)).ToArray();
            Need(incoming.Length==1&&genOutputs.Contains(incoming[0].FromPortId)&&(incoming[0].Services&EawTechnicalService.DomesticHotWater)!=0,"DHW circuit lacks unique direct generator connection");
            Need(z.DhwTopology?.GeneratorPhysicalId==generator.Id,"DHW native generator mismatch");
            var hd=z.HeatingDistributionAuthoring;
            Need(hd is {DistributionLengthMetres:>=0,RiserLengthMetres:>=0,BranchLengthMetres:>=0,SharedTwoPipeDistribution:false},"normative pipe lengths not explicitly resolved");
            Need(h.DesignSupplyTemperatureCelsius.HasValue&&h.DesignReturnTemperatureCelsius.HasValue&&hd!.DesignFlowTemperatureCelsius==h.DesignSupplyTemperatureCelsius&&hd.DesignReturnTemperatureCelsius==h.DesignReturnTemperatureCelsius,"canonical and normative design temperatures differ");
            result.Add(new(z.ZoneId,h.Id,w.Id,e.SourceId,e.HeatingPumpId,e.DhwExchangerPumpId,e.HeatingPumpRatedKw,e.HeatingPumpHours));
        }
        Need(result.SelectMany(n=>new[]{n.HeatingCircuitId,n.DhwCircuitId}).Distinct(StringComparer.Ordinal).Count()==(direct is null?2*result.Count:result.Count+1),"duplicate local circuit assignment");
        var generatorPlants=graph.Plants.Where(p=>p.GeneratorUnitIds.Contains(generator!.Id)).ToArray();
        Need(generatorPlants.Length==1&&generatorPlants[0].StorageUnitIds.Count==0&&generatorPlants[0].GeneratorUnitIds.Count==1,"one storage-free plant required");
        var plantCircuitIds=graph.Circuits.Where(c=>generatorPlants[0].CircuitIds.Contains(c.Id)&&(c.Services&(EawTechnicalService.SpaceHeating|EawTechnicalService.DomesticHotWater|EawTechnicalService.AirHeating))!=0).Select(c=>c.Id).ToHashSet(StringComparer.Ordinal);
        Need(plantCircuitIds.SetEquals(result.SelectMany(n=>new[]{n.HeatingCircuitId,n.DhwCircuitId}).Concat(diagnosticAhuCircuits is null?Array.Empty<string>():diagnosticAhuCircuits)),"unaccounted heating/DHW circuit or shared main in common plant");
        return result.AsReadOnly();
    }
    /// <summary>Original local DHW pre-balance under a verified independent-local-network graph.
    /// No generator is assessed here; ordinary exclusive-owner facade is not bypassed for unresolved topology.</summary>
    public static H5056DhwPreBalanceResult Prepare(EawProject project,EawTechnicalSystemModel graph,
        IReadOnlyList<H5056HeatingDhwDefinition> definitions,IUsageProfileService profiles,ExecutionEvidence evidence)
        =>PrepareCore(project,graph,definitions,profiles,evidence,null);

    /// <summary>Only the native DHW prebalance may precede an unresolved AHU heating boundary.
    /// All other network evidence remains mandatory. This does not admit any generator settlement.</summary>
    public static H5056DhwPreBalanceResult PrepareForAhuDiagnostic(EawProject project,EawTechnicalSystemModel graph,
        IReadOnlyList<H5056HeatingDhwDefinition> definitions,IUsageProfileService profiles,ExecutionEvidence evidence)
    {
        Need(evidence.CommonDirectDhw is not null,"diagnostic requires resolved common direct DHW");
        var generator=definitions.Select(d=>d.NativeGeneratorIdentity?.GeneratorId).Distinct(StringComparer.Ordinal).ToArray();
        Need(generator.Length==1&&!string.IsNullOrWhiteSpace(generator[0]),"one shared diagnostic generator required");
        var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
        var paths=topology.Paths.Where(p=>p.Service==EawTechnicalService.AirHeating&&p.GeneratorUnitIds.Contains(generator[0]!)).ToArray();
        Need(topology.IsCalculationReady&&paths.Length>0&&paths.All(p=>p.IsComplete&&p.CircuitIds.Count==1&&p.GeneratorUnitIds.Count==1&&p.StorageUnitIds.Count==0&&p.PlantIds.Count==1)&&
            paths.Select(p=>p.ZoneId).Distinct().Count()==paths.Length&&paths.Select(p=>p.ZoneId).ToHashSet().SetEquals(definitions.Select(d=>d.ZoneId)),"exact diagnostic AHU owner paths required");
        var coilIds=paths.Select(p=>p.CircuitIds[0]).ToHashSet(StringComparer.Ordinal);
        Need(coilIds.All(id=>graph.Circuits.Single(c=>c.Id==id) is {TechnologyId:"AHU.WATER_TO_AIR_COIL",Services:EawTechnicalService.AirHeating,Medium:EawTransferMedium.Water} c&&
            !string.IsNullOrWhiteSpace(c.ScopeReferenceId)&&c.ScopeReferenceId==c.DetailedModelId),"unresolved shared main cannot be treated as an AHU coil");
        return PrepareCore(project,graph,definitions,profiles,evidence,coilIds);
    }

    private static H5056DhwPreBalanceResult PrepareCore(EawProject project,EawTechnicalSystemModel graph,
        IReadOnlyList<H5056HeatingDhwDefinition> definitions,IUsageProfileService profiles,ExecutionEvidence evidence,IReadOnlySet<string>? diagnosticAhuCircuits)
    {
        Need(project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding&&project.UseZones.Count==definitions.Count&&project.UseZones.Select(z=>z.Id).ToHashSet().SetEquals(definitions.Select(d=>d.ZoneId)),"exact NWG project owner roster required");
        Need(!string.IsNullOrWhiteSpace(evidence.TimebaseSource),"normative timebase source required");
        _=MaterializeDefinitionsCore(graph,definitions,evidence.Local,evidence.CommonDirectDhw,diagnosticAhuCircuits);
        if(evidence.CommonDirectDhw is {} common)
            return H5056CanonicalNwgCommonServices.PrepareDirectDhw(graph,definitions.Select(d=>{
                var zone=project.UseZones.Single(z=>z.Id==d.ZoneId);
                return new H5056CanonicalNwgCommonServices.DhwZone(zone,zone.ResolveUsageProfile(profiles),H5056HeatingDhwCalculator.ResolveZoneReferenceArea(project,zone),d);
            }).ToArray(),common);
        var calculator=new H5056HeatingDhwCalculator();
        var pre=new List<H5056ZonePreBalanceResult>();
        foreach(var d in definitions.OrderBy(d=>d.ZoneId.Value,StringComparer.Ordinal))
        {
            N.Scope(d);
            var zone=project.UseZones.Single(z=>z.Id==d.ZoneId);
            var profile=zone.ResolveUsageProfile(profiles);
            Need(profile.Group==UsageProfileGroup.NonResidential,"NWG profile required");
            pre.Add(calculator.CalculateZonePreBalance(zone,profile,H5056HeatingDhwCalculator.ResolveZoneReferenceArea(project,zone),d));
        }
        return new(pre.AsReadOnly(),Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
    }
    public static N.BuildingReceipt Calculate(EawTechnicalSystemModel graph,IReadOnlyList<N.ZoneInput> zones,ClimateResult climate,
        IReadOnlyList<LocalEvidence> evidence,IReadOnlyList<S.CommonHeatingPump> commonPumps,string timebaseSource)
        =>N.Calculate(zones,climate,Materialize(graph,zones,evidence),commonPumps,timebaseSource);
    public static N.BuildingReceipt Calculate(EawTechnicalSystemModel graph,IReadOnlyList<N.ZoneInput> zones,ClimateResult climate,ExecutionEvidence evidence)
    {
        if(evidence.CommonDirectDhw is not {} common)return Calculate(graph,zones,climate,evidence.Local,evidence.CommonPumps,evidence.TimebaseSource);
        var networks=MaterializeDefinitionsCore(graph,zones.Select(z=>z.Definition).ToArray(),evidence.Local,common);
        var receipt=H5056CanonicalNwgCommonServices.CalculateDirectDhw(graph,zones.Select(z=>new H5056CanonicalNwgCommonServices.DhwZone(z.Zone,z.Profile,z.PreBalance.ReferenceFloorAreaSquareMetres,z.Definition)).ToArray(),climate,common);
        var resolved=zones.Select(z=>z with{Definition=z.Definition with{DhwTopology=z.Definition.DhwTopology! with{LossInput=common.LossInput}}}).ToArray();
        return N.CalculateCore(resolved,climate,networks,evidence.CommonPumps,evidence.TimebaseSource,receipt);
    }
}
