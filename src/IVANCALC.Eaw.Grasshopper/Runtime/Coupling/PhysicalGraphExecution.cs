using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using B=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Single dispatch boundary for the existing monthly physical equipment contracts.
/// The graph is a projection over the authoritative typed declaration, not an independently
/// editable or persisted registry. Links describe service ownership, never energy allocations.
/// Existing operators remain responsible for dispatch and coupled carrier settlement.</summary>
public static class PhysicalGraphExecution
{
    public enum Route { None, LocalPhysical, SharedPhysical, ApCompatibility, IndependentGroups, OrdinaryShared }
    public sealed record Node(string Id,string Kind,string Technology,string PropertyPath,string IdentityAuthority);
    public sealed record ServiceLink(string ZoneId,string Service,string NodeId,string Role);
    public sealed record Graph(Route ExecutionRoute,IReadOnlyList<Node> Nodes,IReadOnlyList<ServiceLink> Links,string DispatchAuthority,string Limitation);
    internal static Route Select(EawZoneAssignmentPlan? plan)
    {
        if(plan is null)return Route.None;
        int count=(plan.InstalledPhysicalSelection is null?0:1)+(plan.SharedMonthlyPlan is null?0:1)+(plan.InstalledT59ApSelection is null?0:1)+(plan.IndependentMonthlyPlantGroups is null?0:1)+(plan.OrdinaryDistrictEvidence is null?0:1);
        if(count>1||count>0&&(plan.HebStudy is not null||plan.InstalledCatalogInputs is not null))throw new InvalidOperationException("Physical graph dispatch requires one authoritative monthly contract; independent legacy owners cannot be summed.");
        return plan.OrdinaryDistrictEvidence is not null?Route.OrdinaryShared:plan.IndependentMonthlyPlantGroups is not null?Route.IndependentGroups:plan.SharedMonthlyPlan is not null?Route.SharedPhysical:plan.InstalledT59ApSelection is not null?Route.ApCompatibility:plan.InstalledPhysicalSelection is not null?Route.LocalPhysical:Route.None;
    }
    /// <summary>Resolve saved and external inputs through the same gate; preserve explicit legacy reference override.</summary>
    public static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan plan,string? saved,H5056InstalledPhysicalSelection? local=null,H5056SharedMonthlyPlan? shared=null,bool? automatic=null)
    {
        if(!string.IsNullOrWhiteSpace(saved)&&(local is not null||shared is not null)||local is not null&&shared is not null)throw new InvalidOperationException("Competing monthly equipment owners; clear one explicitly.");
        if(!string.IsNullOrWhiteSpace(saved))
        {
            if(IndependentPlantAuthoring.IsContract(saved))
            {
                if(automatic.HasValue)throw new InvalidOperationException("Independent groups do not accept a reference-topology override.");
                plan=IndependentPlantAuthoring.Attach(plan,IndependentPlantAuthoring.Parse(saved));
            }
            else if(MonthlyEquipmentAuthoring.IsShared(saved))
            {
                shared=MonthlyEquipmentAuthoring.ParseShared(saved);
                if(!automatic.HasValue)shared=MonthlyEquipmentAuthoring.ResolveSavedSharedReferenceDefaults(shared);
            }
            else if(T59AuthoringRuntime.IsContract(saved))plan=T59AuthoringRuntime.Attach(plan,T59AuthoringRuntime.Parse(saved));
            else
            {
                local=InstalledEquipmentAuthoring.Parse(saved);
                if(plan.Rows.Count!=1||plan.Rows[0].ZoneId!=local.ZoneId.Value||plan.Rows[0].UseProfileId!=local.Equipment.UsageProfileId)throw new InvalidOperationException("Installed equipment must match the active zone and usage profile.");
            }
        }
        if(local is not null){H5056PhysicalOperatorResolution.ValidateBoundRows(local.Materialize());plan=PhysicalAuthoringRuntime.Attach(plan,local);}
        if(shared is not null)plan=SharedAuthoringRuntime.Attach(plan,automatic.HasValue?SharedAuthoringRuntime.SelectReferenceTopology(shared,automatic.Value):shared);
        else if(automatic==true&&plan.SharedMonthlyPlan is null)throw new InvalidOperationException("Automatic Reference Topology requires Shared Monthly Equipment.");
        _=Select(plan);return plan;
    }
    public static EawModel Bind(EawModel model,EawZoneAssignmentPlan? plan)=>BindSelected(model,plan,Select(plan));
    internal static EawModel BindSelected(EawModel model,EawZoneAssignmentPlan? plan,Route route)
    {
        if(plan?.OrdinaryDistrictEvidenceHold is {} hold)throw new InvalidOperationException("REF18B-HF3-HOLD: "+hold);
        if(Select(plan)!=route)throw new InvalidOperationException("Physical graph dispatch: stale route selection.");
        if(plan is not null&&model.OrdinaryDistrictEvidence is not null&&route!=Route.None)
            throw new InvalidOperationException("Physical graph dispatch: competing pre-bound shared district equipment owner.");
        return route switch
    {
        Route.OrdinaryShared=>BindOrdinaryShared(model,plan!),
        Route.IndependentGroups=>IndependentPlantAuthoring.Bind(model,plan!),
        Route.LocalPhysical=>PhysicalAuthoringRuntime.Bind(model,plan),
        Route.SharedPhysical=>SharedAuthoringRuntime.Bind(model,plan),
        Route.ApCompatibility=>T59AuthoringRuntime.Bind(model,plan),
        _=>model
    };
    }
    private static EawModel BindOrdinaryShared(EawModel model,EawZoneAssignmentPlan plan)
    {
        var district=plan.OrdinaryDistrictEvidence!;
        DistrictBoundaryAuthoring.Validate(plan,district);
        if(model.SharedMonthlyPlan is not null||model.IndependentMonthlyPlantGroups is not null||model.InstalledPhysicalSelection is not null||model.InstalledT59ApSelection is not null||model.InstalledCatalogInputs is not null)
            throw new InvalidOperationException("Physical graph dispatch: competing installed plant owner.");
        return model with{OrdinaryDistrictEvidence=district.Freeze(),ValueFingerprint=EawFingerprint.Of(new{Base=model.ValueFingerprint,District=district})};
    }
    // Projection only: existing canonical ordinary ownership is the authority for device connections.
    public static Graph DescribeOrdinary(EawZoneAssignmentPlan plan)
    {
        var route=Select(plan);
        if(route!=Route.None&&route!=Route.OrdinaryShared)throw new InvalidOperationException("Ordinary graph requires an ordinary owner.");
        var contract=CanonicalEquipment.Resolve(plan);
        var nodes=contract.Assets.Where(a=>a.Owner==CanonicalEquipment.Owner.Building)
            .Select(a=>new Node(a.Id,a.Kind,a.Id==DistrictBoundaryAuthoring.Owner(plan)?"District heating":a.Kind,a.SourcePath,a.IdentityAuthority)).ToArray();
        var kinds=nodes.ToDictionary(n=>n.Id,n=>n.Kind,StringComparer.Ordinal);
        var links=contract.Connections.Where(l=>kinds.ContainsKey(l.AssetId)).Select(l=>new ServiceLink(l.ZoneId,l.Service,l.AssetId,kinds[l.AssetId])).Distinct().ToArray();
        return new(route,Array.AsReadOnly(nodes),Array.AsReadOnly(links),"Existing canonical building ownership", "Resolved service paths only; no inferred physical loss allocation or numerical admission.");
    }
    // An ordinary editor shows only the connections belonging to its equipment category.
    public static IReadOnlyList<ServiceLink> OrdinarySectionConnections(Graph graph,string section)
    {
        if(graph.ExecutionRoute is not (Route.None or Route.OrdinaryShared))throw new InvalidOperationException("Ordinary section projection requires an ordinary graph.");
        bool Applicable(string kind)=>section switch{
            "Generation"=>kind=="Generator",
            "Distribution"=>kind is "DistributionCircuit" or "Distribution" or "Circuit" or "Pipe" or "Pump",
            "Storage"=>kind=="Storage",
            _=>false};
        var ids=graph.Nodes.Where(n=>Applicable(n.Kind)).Select(n=>n.Id).ToHashSet(StringComparer.Ordinal);
        return Array.AsReadOnly(graph.Links.Where(l=>ids.Contains(l.NodeId)).ToArray());
    }
    public static Graph DescribeSaved(EawZoneAssignmentPlan plan,string text)
    {
        // Preview the draft rather than the previous saved owner; no mutation or calculation.
        var owner=plan.BuildingOwnershipView;
        if(plan.SharedMonthlyPlan is not null||plan.IndependentMonthlyPlantGroups is not null)owner=null;
        return Describe(Attach(plan with{InstalledPhysicalSelection=null,InstalledT59ApSelection=null,SharedMonthlyPlan=null,IndependentMonthlyPlantGroups=null,BuildingOwnershipView=owner},text));
    }
    public static Graph Describe(EawZoneAssignmentPlan? plan)
    {
        var route=Select(plan);var nodes=new List<Node>();var links=new List<ServiceLink>();
        const string limitation="Service ownership only; not a new energy allocation or statutory admission. Arbitrary graph rewiring is not admitted.";
        if(route==Route.OrdinaryShared)return DescribeOrdinary(plan!);
        if(route==Route.None)return new(route,nodes,links,"Existing ordinary system definitions", "AHU, cooling and other ordinary system contracts remain separate; no monthly equipment graph declared.");
        if(plan!.IndependentMonthlyPlantGroups is {} independent)
        {
            foreach(var pair in independent.Groups.Select((group,index)=>(group,index)))
            {
                var g=Describe(plan with{IndependentMonthlyPlantGroups=null,SharedMonthlyPlan=pair.group});
                nodes.AddRange(g.Nodes.Select(n=>n with{PropertyPath=$"/groups/{pair.index}"+n.PropertyPath}));links.AddRange(g.Links);
            }
            foreach(var pair in (independent.HeatPumps??Array.Empty<H5056IndependentMonthlyPlantGroups.HeatPumpGroup>()).Select((group,index)=>(group,index)))
            {
                var heatPumpGroup=pair.group;var owner=H5056IndependentMonthlyPlantGroups.ResolveHeatPumpOwnership(heatPumpGroup);
                var prefix=$"/heatPumps/{pair.index}";
                foreach(var asset in owner.BuildingEquipment)
                {
                    var additional=(heatPumpGroup.AdditionalHeatingCircuits??Array.Empty<H5056MultiCircuitNetwork.HeatingCircuit>())
                        .Select((c,i)=>(c,i)).Where(x=>x.c.Id==asset.Id).Select(x=>x.i).DefaultIfEmpty(-1).Single();
                    var path=asset.Kind switch{
                        "Generator"=>asset.Id==heatPumpGroup.GeneratorId?prefix+"/classification":prefix+"/services",
                        "DistributionCircuit"=>additional>=0?prefix+"/additionalHeatingCircuits/"+additional:
                            asset.Services==EawTechnicalService.SpaceHeating?prefix+"/physical/heatingNetwork":prefix+"/physical/dhwNetwork",
                        "Storage"=>asset.Id==heatPumpGroup.Buffer?.Boundary.Id?prefix+"/buffer":prefix+"/physical/dhwNetwork/storageVolumeLitres",
                        _=>prefix+"/graph"};
                    var technology=asset.Kind=="Generator"?heatPumpGroup.Graph.GeneratorUnits.Single(x=>x.Id==asset.Id).TechnologyId:asset.Kind;
                    nodes.Add(new(asset.Id,asset.Kind,technology,path,"Declared canonical graph ID"));
                }
                foreach(var p in owner.ZoneEmitters)
                {
                    foreach(var id in p.GeneratorIds)links.Add(new(p.ZoneId,p.Service.ToString(),id,"Generator"));
                    foreach(var id in p.CircuitIds)links.Add(new(p.ZoneId,p.Service.ToString(),id,"Circuit"));
                    foreach(var id in p.StorageIds)links.Add(new(p.ZoneId,p.Service.ToString(),id,"Storage"));
                    foreach(var id in p.PlantIds)links.Add(new(p.ZoneId,p.Service.ToString(),id,"Plant"));
                }
            }
            return Finish("Independent physical groups; each serves a disjoint zone roster",
                independent.HeatPumps is {Count:>0}?"Graph-owned HP and boiler services; independent Ref/Zul subject to reference allocation authority.":"Actual only. Shared devices or cross-group dispatch not admitted.");
        }
        if(plan.SharedMonthlyPlan is {} s)
        {
            var top=B.ResolveTopology(s.Owner,s.BuildingId,s.Emissions.Select(e=>e.Id).ToArray());
            foreach(var asset in s.Owner.BuildingEquipment)
            {
                var path=asset.Id==top.Generator.Id?"/sharedMonthly/generator":asset.Id==top.HeatingCircuit.Id?"/sharedMonthly/physical/heatingNetwork":asset.Id==top.DhwCircuit.Id?"/sharedMonthly/physical/dhwNetwork":asset.Id==top.Storage.Id?"/sharedMonthly/physical/dhwNetwork/storageVolumeLitres":"/sharedMonthly/owner";
                nodes.Add(new(asset.Id,asset.Kind,asset.Id==top.Generator.Id?s.Generator.Fuel.ToString():asset.Kind,path,"Declared physical ID"));
            }
            foreach(var p in s.Owner.ZoneEmitters)
            {
                foreach(var id in p.GeneratorIds)links.Add(new(p.ZoneId,p.Service.ToString(),id,"Generator"));
                foreach(var id in p.CircuitIds)links.Add(new(p.ZoneId,p.Service.ToString(),id,"Circuit"));
                foreach(var id in p.StorageIds)links.Add(new(p.ZoneId,p.Service.ToString(),id,"Storage"));
            }
            return Finish("Existing shared building monthly operator; one coupled generator",limitation);
        }
        // Local contracts did not persist separate physical generator IDs for all roles.
        // Stable view keys are explicitly labelled; they never become carrier ledger identities.
        string zone=plan.InstalledPhysicalSelection?.ZoneId.Value??plan.InstalledT59ApSelection!.ZoneId.Value;
        string Add(string role,string kind,string tech,string path,string? id=null)
        {
            if(string.IsNullOrWhiteSpace(id))id=null;var key=id??("view:"+zone+":"+role);nodes.Add(new(key,kind,tech,path,id is null?"Contract role (view key only)":"Declared physical ID"));return key;
        }
        void Link(string service,string id,string role)=>links.Add(new(zone,service,id,role));
        const string h="SpaceHeating",d="DomesticHotWater";
        if(plan.InstalledT59ApSelection is {} t59)
        {
            if(t59.ActualPhysicalGeneration is {} actual){
                Link(h,Add("chp","Generator","Physical fuel cell","/t59Ap/actualPhysicalGeneration/chp",actual.Chp.GeneratorId),"Actual physical generator");
                if(actual.Backup is {} backup)Link(h,Add("backup","Generator","Physical gas backup","/t59Ap/actualPhysicalGeneration/backup",backup.OwnerId),"Actual physical backup");
                Link(d,Add("electric-dhw","Generator","Independent electric DHW","/t59Ap/actualPhysicalGeneration/dhwOwnerId",actual.DhwOwnerId),"Independent DHW");
                Link(h,Add("heat-circuit","Circuit","Heating distribution","/t59Ap/actualPhysicalGeneration/distributionOwnerId",actual.DistributionOwnerId),"Circuit");
                Link(d,Add("water-circuit","Circuit","DHW branch","/t59Ap/equipment/dhwBranchMetres"),"Circuit");
                Link(d,Add("cylinder","Storage","Electric DHW cylinder","/t59Ap/equipment/dhwStorageLitres"),"Storage");
                return Finish("Existing independent Actual physical dispatch; AP reporting remains separate",limitation+" Ref/Zul are separate declared candidates; no statutory promotion.");
            }
            Link(h,Add("chp","Generator","Fuel-cell compatibility slot","/t59Ap/equipment/chpBasePowerKilowatts"),"Historical CHP slot");
            Link(h,Add("backup","Generator","Gas backup boiler","/t59Ap/equipment/backupPowerKilowatts"),"Backup");
            Link(d,Add("electric-dhw","Generator","Independent electric DHW","/t59Ap/equipment/dhwStorageTemperatureCelsius"),"Independent DHW");
            Link(h,Add("heat-circuit","Circuit","Heating branch","/t59Ap/equipment/heatingBranchMetres"),"Circuit");
            Link(d,Add("water-circuit","Circuit","DHW branch","/t59Ap/equipment/dhwBranchMetres"),"Circuit");
            Link(d,Add("cylinder","Storage","Electric DHW cylinder","/t59Ap/equipment/dhwStorageLitres"),"Storage");
            return Finish("Existing AP-equivalent CHP/backup and independent electric DHW operator",limitation+" No independent hydrogen settlement inferred.");
        }
        var local=plan.InstalledPhysicalSelection!;var e=local.Equipment;
        bool heat=e.Services.HasFlag(H5056SystemFeature.SpaceHeating),water=e.Services.HasFlag(H5056SystemFeature.DomesticHotWater),combined=e.Services.HasFlag(H5056SystemFeature.CombinedGeneration);
        bool bivalent=e.GeneratorKind==H5056GeneratorKind.BivalentHeatPump;
        string? generator=null;string? bivalentPlant=null;
        if(heat||water)
        {
            var sharedId=local.DhwTopology?.GeneratorConnection==H5056DhwGeneratorConnection.SharedHeatingGenerator?local.DhwTopology.GeneratorPhysicalId:null;
            generator=Add("generator","Generator",bivalent?"Primary heat pump":e.GeneratorKind.ToString(),bivalent?"/climateAndAssessment/localHeatPumpEquipment/nominalHeatPumpKilowatts":"/equipment/generatorKind",bivalent?null:sharedId);
            if(heat)Link(h,generator,"Primary generator");
            if(bivalent&&heat)
            {
                bivalentPlant=Add("combined-plant","Plant","Coupled heat pump + log boiler","/climateAndAssessment/localHeatPumpEquipment",sharedId);
                Link(h,bivalentPlant,"Coupled operator owner");
                Link(h,Add("backup","Generator","Alternative log boiler","/climateAndAssessment/localHeatPumpEquipment/backupBoilerKilowatts"),"Alternative / existing coupled dispatch");
            }
        }
        if(water)
        {
            if(local.DhwTopology?.GeneratorConnection==H5056DhwGeneratorConnection.IndependentDirectElectric)
                Link(d,Add("dhw-generator","Generator","Independent direct electric DHW","/dhwTopology",local.DhwTopology.GeneratorPhysicalId),"Independent generator");
            else if(bivalentPlant is not null)Link(d,bivalentPlant,"Combined plant (dispatch by existing operator)");
            else if(generator is not null&&(combined||local.DhwTopology?.GeneratorConnection==H5056DhwGeneratorConnection.SharedHeatingGenerator))
                Link(d,generator,"Shared generator");
            else if(generator is not null&&!heat)Link(d,generator,"DHW generator");
            else Link(d,Add("dhw-owner","UnresolvedRole","DHW owner not separately declared","/equipment/dhw"),"Retain original operator; no inferred identity");
            if(e.Dhw is not null)Link(d,Add("dhw-circuit","Circuit","DHW distribution",local.DhwTopology is null?"/equipment/dhw":"/dhwTopology/lossInput"),"Circuit");
            if(e.Services.HasFlag(H5056SystemFeature.DhwStorage))Link(d,Add("dhw-storage","Storage","DHW storage",local.DhwTopology is null?"/equipment/dhw":"/dhwTopology/lossInput"),"Storage");
        }
        if(heat&&e.Distribution is not null)Link(h,Add("heating-circuit","Circuit","Heating distribution",local.HeatingDistribution is null?"/equipment/distribution":"/heatingDistribution"),"Circuit");
        if(heat&&e.Services.HasFlag(H5056SystemFeature.HeatingStorage))Link(h,Add("heating-storage","Storage","Heating storage",local.HeatingStorage is null?"/equipment/heatingStorage":"/heatingStorage",local.HeatingStorage?.PhysicalStorageId),"Storage");
        if(e.Services.HasFlag(H5056SystemFeature.SolarThermal))
        {
            var solar=Add("solar-thermal","Renewable","Solar thermal","/equipment/thermalAndRenewableParameters");
            if(heat)Link(h,solar,"Coupled solar contribution");if(water)Link(d,solar,"Coupled solar contribution");
        }
        if(e.Services.HasFlag(H5056SystemFeature.Photovoltaics))Link("ElectricityProduction",Add("pv","Renewable","Photovoltaics",local.PvPartition is null?"/equipment/thermalAndRenewableParameters":"/pvPartition"),"Existing PV accounting");
        if(e.Services.HasFlag(H5056SystemFeature.ElectricalStorage))Link("StorageCharging",Add("battery","Storage","Electrical storage",local.ClimateAndAssessment.DeclaredElectricalStorage is null?"/equipment/thermalAndRenewableParameters":"/climateAndAssessment/declaredElectricalStorage"),"Existing restricted storage accounting");
        return Finish("Existing local physical operator: "+e.GeneratorKind,limitation);
        Graph Finish(string authority,string note)
        {
            if(nodes.Select(n=>n.Id).Distinct(StringComparer.Ordinal).Count()!=nodes.Count||links.Any(l=>nodes.All(n=>n.Id!=l.NodeId)))throw new InvalidOperationException("Duplicate graph identity or unresolved service link.");
            return new(route,nodes.AsReadOnly(),links.AsReadOnly(),authority,note);
        }
    }
}
