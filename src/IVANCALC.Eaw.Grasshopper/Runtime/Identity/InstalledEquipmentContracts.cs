using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Reference bindings to the existing installed payload and graph. No duplicate equipment,
/// normative coefficients, or posting authority. A row identity is not a service allocation.</summary>
public static class InstalledEquipmentContracts
{
    public sealed record GeneratorBinding(string PlantId, PhysicalGenerator Equipment, EawGeneratorUnit Node);
    public sealed record StorageBinding(PhysicalStorageUnit Equipment, EawStorageUnit Node);
    public sealed record Binding(IReadOnlyList<GeneratorBinding> Generators,IReadOnlyList<StorageBinding> Storage);
    public sealed record NationalBinding(string ZoneId,string EquipmentId,string Role,bool IdentityMatched,string Detail)
    {
        public H5056HeatingDhwDefinition? NationalDefinition {get;init;}
        public GeneratorBinding? Generator {get;init;}
        public StorageBinding? Tank {get;init;}
    }
    private static void Need(bool condition,string message)
    { if(!condition)throw new InvalidOperationException("REF3D-HOLD: "+message); }
    private static bool Equal(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<1e-9;
    private static void Exact(IEnumerable<string> a,IEnumerable<string> b,string label)
    {
        var x=a.OrderBy(i=>i,StringComparer.Ordinal).ToArray();var y=b.OrderBy(i=>i,StringComparer.Ordinal).ToArray();
        Need(x.All(i=>!string.IsNullOrWhiteSpace(i))&&x.Distinct(StringComparer.Ordinal).Count()==x.Length&&x.SequenceEqual(y),label);
    }
    public static Binding Bind(EquipmentAdmission.Snapshot snapshot,EawTechnicalSystemModel model)
    {
        var units=snapshot.Plants.SelectMany(p=>p.Plant.Generators.Select(g=>(p.SetId,g))).ToArray();
        var tanks=snapshot.Storage?.Units??[];
        Exact(units.Select(x=>x.g.Id),model.GeneratorUnits.Select(x=>x.Id),"Generator coverage");
        Exact(tanks.Select(x=>x.Id),model.StorageUnits.Select(x=>x.Id),"Storage coverage");
        Exact(snapshot.Plants.Select(p=>"draft-plant/"+Uri.EscapeDataString(p.SetId)),model.Plants.Select(p=>p.Id),"Plant coverage");
        var ids=model.GeneratorUnits.Select(x=>x.Id).Concat(model.StorageUnits.Select(x=>x.Id)).Concat(model.Circuits.Select(x=>x.Id)).Concat(model.Emissions.Select(x=>x.Id)).Concat(model.Plants.Select(x=>x.Id)).ToArray();
        Need(ids.All(i=>!string.IsNullOrWhiteSpace(i))&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,"Equipment identity collision");
        var generators=units.Select(x=>{
            var node=model.GeneratorUnits.Single(n=>n.Id==x.g.Id);
            Need(node.TechnologyId==x.g.Technology.ToString()&&node.Services==(EawTechnicalService)(int)x.g.Services,"Generator graph technology/service mismatch "+x.g.Id);
            Need(model.Plants.Count(p=>p.GeneratorUnitIds.Contains(x.g.Id,StringComparer.Ordinal))==1&&model.Plants.Single(p=>p.Id=="draft-plant/"+Uri.EscapeDataString(x.SetId)).GeneratorUnitIds.Contains(x.g.Id,StringComparer.Ordinal),"Generator plant owner mismatch "+x.g.Id);
            return new GeneratorBinding(x.SetId,x.g,node);
        }).ToArray();
        var storage=tanks.Select(t=>{
            var node=model.StorageUnits.Single(n=>n.Id==t.Id);
            Need(node.TechnologyId==t.Kind.ToString()&&node.Services==(EawTechnicalService)(int)t.Services&&node.VolumeLitres is double v&&Equal(v,t.VolumeLitres),"Storage graph type/service/volume mismatch "+t.Id);
            return new StorageBinding(t,node);
        }).ToArray();
        return new(Array.AsReadOnly(generators),Array.AsReadOnly(storage));
    }
    /// <summary>Bind only previously declared physical IDs. Never infer identity from size, zone,
    /// name, or catalog. Shared rows are not a measured/calculated service energy allocation.</summary>
    public static IReadOnlyList<NationalBinding> CompareNational(EquipmentAdmission.Snapshot snapshot,
        EawTechnicalSystemModel model,IReadOnlyList<H5056HeatingDhwDefinition> definitions)
    {
        var b=Bind(snapshot,model);var rows=new List<NationalBinding>();
        var sources=snapshot.CanonicalDraft?.GeneratorSources??[];
        foreach(var d in definitions)
        {
            var zone=d.ZoneId.Value;
            if(d.NativeGeneratorIdentity is {} id)
            {
                var g=b.Generators.SingleOrDefault(x=>x.Equipment.Id==id.GeneratorId);
                var reach=sources.SingleOrDefault(x=>x.Id==id.GeneratorId);
                var meta=H5056HeatingDhwCatalog.Metadata(d.Preset);
                var kind=d.GeneratorClassification?.GeneratorKind??meta.GeneratorKind;
                var carrier=d.GeneratorClassification?.Fuel??meta.EnergyCarrier;
                bool valid=false;try{id.Validate();valid=true;}catch(InvalidOperationException){}
                var technology=kind switch {H5056GeneratorKind.HeatPump=>GeneratorTechnology.HeatPump,H5056GeneratorKind.Boiler or H5056GeneratorKind.CondensingBoiler or H5056GeneratorKind.CombinationBoiler=>GeneratorTechnology.Boiler,H5056GeneratorKind.DirectElectric=>GeneratorTechnology.DirectElectric,H5056GeneratorKind.DistrictHeating=>GeneratorTechnology.DistrictHeat,_=>(GeneratorTechnology?)null};
                var match=valid&&id.ZoneId==d.ZoneId&&id.Kind==kind&&id.Carrier==carrier&&g is not null&&g.Equipment.Enabled&&technology==g.Equipment.Technology&&reach is not null&&reach.Enabled&&
                    (!id.ServesHeating||g.Equipment.Services.HasFlag(GeneratorService.Heating)&&reach.ReachableHeatingZones.Contains(zone,StringComparer.Ordinal))&&
                    (!id.ServesDhw||g.Equipment.Services.HasFlag(GeneratorService.Dhw)&&reach.HasDhwStoragePath)&&
                    (d.DhwTopology is null||!id.ServesDhw||d.DhwTopology.GeneratorPhysicalId==id.GeneratorId);
                rows.Add(new(zone,id.GeneratorId,"Generator",match,match?"Explicit installed ID and service reach agree; carrier performance and allocation not qualified":"Missing, stale, disabled or incompatible declared generator identity"){NationalDefinition=d,Generator=match?g:null});
            }
            else rows.Add(new(zone,"","Generator",false,"No declared physical generator ID; no inference"));
            foreach(var t in d.StorageTopology)
            {
                var s=b.Storage.SingleOrDefault(x=>x.Equipment.Id==t.PhysicalStorageId);
                var service=t.ServiceRole switch {H5056StorageServiceRole.SpaceHeating=>StorageService.Heating,H5056StorageServiceRole.DomesticHotWater=>StorageService.Dhw,H5056StorageServiceRole.Combined=>StorageService.Heating|StorageService.Dhw,_=>StorageService.None};
                var match=s is not null&&service!=StorageService.None&&s.Equipment.Services.HasFlag(service)&&t.VolumeLitres is double v&&Equal(v,s.Equipment.VolumeLitres);
                rows.Add(new(zone,t.PhysicalStorageId,"Storage",match,match?"Explicit tank ID, volume and service agree; loss allocation not qualified":"Missing tank ID, incompatible service or unresolved/conflicting volume"){NationalDefinition=d,Tank=match?s:null});
            }
            if(d.HeatingStorageAuthoring is { } h&&!string.IsNullOrWhiteSpace(h.PhysicalStorageId))
            {
                var s=b.Storage.SingleOrDefault(x=>x.Equipment.Id==h.PhysicalStorageId);
                var match=s is not null&&s.Equipment.Services.HasFlag(StorageService.Heating)&&h.ExplicitVolumeLitres is double v&&Equal(v,s.Equipment.VolumeLitres)&&
                    d.StorageTopology.Where(t=>t.ServiceRole!=H5056StorageServiceRole.DomesticHotWater).All(t=>t.PhysicalStorageId==h.PhysicalStorageId);
                rows.Add(new(zone,h.PhysicalStorageId,"Heating storage authoring",match,match?"Explicit authoring tank matches; no loss posting":"Tank ID, volume or topology conflicts"){NationalDefinition=d,Tank=match?s:null});
            }
        }
        // Do not treat repeated appearances of one installed device as independent postings.
        var shared=rows.Where(r=>r.IdentityMatched).GroupBy(r=>(r.EquipmentId,r.Role)).Where(g=>g.Select(r=>r.ZoneId).Distinct(StringComparer.Ordinal).Count()>1).Select(g=>g.Key).ToHashSet();
        return Array.AsReadOnly(rows.Select(r=>shared.Contains((r.EquipmentId,r.Role))?r with {Detail=r.Detail+"; shared across zones, explicit conserved allocation required"}:r).ToArray());
    }
    /// <summary>Verify the same declared physical connection consumed by the dispatch operator.
    /// Zero-flow receipts do not imply a service allocation; positive flow requires a live edge.</summary>
    internal static void RequireDelivery(EquipmentAdmission.Snapshot snapshot,PhysicalGenerator g,string target,GeneratorService service,PhysicalStorageUnit? tank,double kwh)
    {
        if(kwh==0)return;
        var suppliers=tank is null?null:tank.ChargingGeneratorIds.Concat(service==GeneratorService.Dhw&&g.DhwStorageId==target?new[]{g.Id}:Array.Empty<string>()).Distinct(StringComparer.Ordinal).ToArray();
        var demand=new CircuitDemand(target,service,0,0){StorageSupplierIds=suppliers};
        Need(BuildingDispatcher.Connected(g,demand),"Delivery outside installed generator service/target "+g.Id+" -> "+target);
        Need(snapshot.Connections.Any(c=>c.Resolved&&(c.Services&(int)service)!=0&&((c.OwnerId==g.Id&&c.TargetId==target&&c.Role==(tank is null?(service==GeneratorService.Heating?"Heating supply":"Cooling supply"):"DHW supply"))||(tank is not null&&c.OwnerId==target&&c.TargetId==g.Id&&c.Role=="Storage charging"))),"Delivery lacks resolved equipment connection "+g.Id+" -> "+target);
    }
}
