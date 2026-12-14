using System.Text.Json;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Reference-only cross-method links. The existing persisted R7C/R7E equipment
/// objects own their parameters; the link document has no ratings, tank volumes or coefficients.
/// Projection creates a method-specific candidate, never changes accepted-only admission.</summary>
public static class CrossMethodEquipmentProjection
{
    public sealed record TankLink(H5056StorageServiceRole Role,string Id);
    public sealed record Link(string ZoneId,string HeatingGeneratorId,string? DhwGeneratorId,TankLink[] Tanks);
    public sealed record Manifest(int SchemaVersion,Link[] Links);
    public sealed record Receipt(string ZoneId,string EquipmentId,string Quantity,string Unit,double Value,string Source);
    public sealed record Result(H5056HeatingDhwDefinition Candidate,IReadOnlyList<Receipt> Receipts,IReadOnlyList<string> Issues)
    { public bool CalculationAdmitted=>false; }
    private static void Need(bool condition,string message)
    { if(!condition)throw new InvalidOperationException("REF3E-HOLD: "+message); }
    private static string? OptionalId(string? s)=>string.IsNullOrWhiteSpace(s)?null:s;
    private static readonly JsonSerializerOptions Json=new(){WriteIndented=true,PropertyNameCaseInsensitive=false};
    public static Manifest Capture(IReadOnlyList<H5056HeatingDhwDefinition> rows)
    {
        var links=rows.Where(d=>d.NativeGeneratorIdentity is not null).Select(d=>{
            var id=d.NativeGeneratorIdentity!;id.Validate();Need(id.ZoneId==d.ZoneId&&id.ServesHeating,"Heating identity must belong to its own zone");
            var tanks=d.StorageTopology.Select(t=>new TankLink(t.ServiceRole,t.PhysicalStorageId)).ToList();
            if(d.HeatingStorageAuthoring is { } h&&OptionalId(h.PhysicalStorageId) is {} tank&&!tanks.Any(t=>t.Role!=H5056StorageServiceRole.DomesticHotWater&&t.Id==tank))
                tanks.Add(new(H5056StorageServiceRole.SpaceHeating,tank));
            return new Link(d.ZoneId.Value,id.GeneratorId,OptionalId(d.DhwTopology?.GeneratorPhysicalId),tanks.OrderBy(t=>t.Role).ThenBy(t=>t.Id,StringComparer.Ordinal).ToArray());
        }).OrderBy(l=>l.ZoneId,StringComparer.Ordinal).ToArray();
        var manifest=new Manifest(1,links);Validate(manifest);return manifest;
    }
    public static string Save(Manifest manifest){Validate(manifest);return JsonSerializer.Serialize(manifest,Json);}
    public static Manifest Read(string json){var m=JsonSerializer.Deserialize<Manifest>(json,Json)??throw new InvalidOperationException("REF3E-HOLD: missing link manifest");Validate(m);return m;}
    private static void Validate(Manifest m)
    {
        if(m.SchemaVersion!=1||m.Links is null)throw new InvalidOperationException("REF3E-HOLD: Unsupported link manifest");
        Need(m.Links.All(l=>l is not null&&!string.IsNullOrWhiteSpace(l.ZoneId)&&!string.IsNullOrWhiteSpace(l.HeatingGeneratorId)&&l.Tanks is not null),"Invalid zone/equipment reference");
        Need(m.Links.Select(l=>l.ZoneId).Distinct(StringComparer.Ordinal).Count()==m.Links.Length,"Duplicate zone link");
        foreach(var l in m.Links)
            Need(l.Tanks.All(t=>t is not null&&Enum.IsDefined(t.Role)&&!string.IsNullOrWhiteSpace(t.Id))&&l.Tanks.Select(t=>t.Role).Distinct().Count()==l.Tanks.Length,"Missing or ambiguous storage role in "+l.ZoneId);
    }
    private static bool SameLink(Link a,Link b)=>a.ZoneId==b.ZoneId&&a.HeatingGeneratorId==b.HeatingGeneratorId&&a.DhwGeneratorId==b.DhwGeneratorId&&a.Tanks.SequenceEqual(b.Tanks);
    private static H5056EnergyCarrier? Fuel(string? declared,H5056Section18FuelClass fuel,H5056Section18BoilerFamily family)=>(declared,fuel,family) switch {
        ("NaturalGas",H5056Section18FuelClass.Gaseous,_)=>H5056EnergyCarrier.NaturalGas,
        ("HeatingOil",H5056Section18FuelClass.Liquid,_)=>H5056EnergyCarrier.HeatingOil,
        ("LogWood",H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.SolidHandFed)=>H5056EnergyCarrier.LogWood,
        ("WoodChips",H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.WoodChipAutomatic)=>H5056EnergyCarrier.WoodChips,
        _=>null};
    private static H5056GeneratorKind Kind(H5056Section18BoilerFamily f)=>f switch {H5056Section18BoilerFamily.Condensing or H5056Section18BoilerFamily.PelletCondensing=>H5056GeneratorKind.CondensingBoiler,H5056Section18BoilerFamily.CombinationInstantaneous=>H5056GeneratorKind.CombinationBoiler,_=>H5056GeneratorKind.Boiler};
    private static H5056PipeLocation? Location(string s)=>s switch {"Conditioned"=>H5056PipeLocation.Conditioned,"Unconditioned"=>H5056PipeLocation.Unconditioned,_=>null};
    /// <summary>Re-resolve the reference manifest against the CURRENT equipment graph. A changed
    /// physical parameter is read again; a changed identity or service allocation is not guessed.
    /// Scope: single-zone, single-generator nameplate, separate single-service tanks. Shared/multi-zone
    /// and temperature-dependent nameplates remain unresolved. Candidate is not an admission receipt.</summary>
    public static IReadOnlyList<Result> Project(EquipmentAdmission.Snapshot snapshot,EawTechnicalSystemModel graph,
        IReadOnlyList<H5056HeatingDhwDefinition> rows,Manifest manifest)
    {
        Validate(manifest);var current=Capture(rows);
        Need(current.Links.Length==manifest.Links.Length&&current.Links.All(a=>manifest.Links.Any(b=>SameLink(a,b))),"Persisted links differ from explicit authored references; rebind before projection");
        Need(rows.Select(d=>d.ZoneId).Distinct().Count()==rows.Count,"Duplicate monthly zone definition");
        Need(snapshot.PhysicalPayloadFingerprint is not null&&snapshot.PhysicalPayloadFingerprint==EquipmentAdmission.PhysicalFingerprint(snapshot),"Stale or mutated physical registry");
        var binding=InstalledEquipmentContracts.Bind(snapshot,graph);
        var reach=snapshot.CanonicalDraft?.GeneratorSources??[];
        var terminals=snapshot.AuthoredProjection?.Instances??[];
        var output=new List<Result>();
        foreach(var d in rows)
        {
            var receipts=new List<Receipt>();var issues=new List<string>();var projected=d;var link=manifest.Links.SingleOrDefault(l=>l.ZoneId==d.ZoneId.Value);
            if(link is null){output.Add(new(d,receipts,["No explicit installed heating identity"]));continue;}
            var id=d.NativeGeneratorIdentity!;
            var gen=binding.Generators.SingleOrDefault(g=>g.Equipment.Id==link.HeatingGeneratorId);
            var source=reach.SingleOrDefault(g=>g.Id==link.HeatingGeneratorId);
            bool exclusive=gen is not null&&gen.Equipment.Enabled&&gen.Equipment.Services.HasFlag(GeneratorService.Heating)&&source is not null&&source.Enabled&&source.ReachableHeatingZones.SequenceEqual(new[]{link.ZoneId})&&
                reach.Count(s=>s.Enabled&&s.ReachableHeatingZones.Contains(link.ZoneId,StringComparer.Ordinal))==1&&
                manifest.Links.Count(l=>l.HeatingGeneratorId==link.HeatingGeneratorId||l.DhwGeneratorId==link.HeatingGeneratorId)==1&&
                snapshot.Plants.Single(p=>p.SetId==gen.PlantId).Plant is {Arrangement:GeneratorArrangement.Independent,Generators.Count:1};
            bool sharedDhw=rows.Count==1&&link.Tanks.Any(t=>t.Role==H5056StorageServiceRole.DomesticHotWater&&t.Id==gen?.Equipment.DhwStorageId)&&link.DhwGeneratorId==link.HeatingGeneratorId&&id.ServesDhw&&gen?.Equipment.Services.HasFlag(GeneratorService.Dhw)==true&&source?.HasDhwStoragePath==true&&
                d.DhwTopology?.GeneratorConnection==H5056DhwGeneratorConnection.SharedHeatingGenerator;
            // A per-zone combined monthly boiler operator cannot receive the entire shared plant nameplate.
            if(!exclusive)issues.Add("Heating generator ownership is not exclusive; no per-zone nameplate replication");
            else if(gen!.Equipment.Technology==GeneratorTechnology.Boiler&&gen.Equipment.InstalledBoilerSource is {} boiler&&
                d.GeneratorClassification is {IndependentProductionGenerator:true} classification&&sharedDhw)
            {
                var defaults=CanonicalDraftReconciliation.ResolveBoiler(gen.Equipment)!;
                var family=defaults.Row.BoilerFamily;var fuel=Fuel(boiler.ExactFuelCarrierId,defaults.Row.FuelClass,family);var kind=Kind(family);
                if(family==H5056Section18BoilerFamily.CombinationInstantaneous||defaults.EfficiencyAtThirtyPercent is null||fuel is null||
                    classification.GeneratorKind!=kind||classification.Fuel!=fuel||id.Kind!=kind||id.Carrier!=fuel||
                    d.UseOibReferenceBoilerCoefficients||d.Overrides is {GeneratorEfficiencyAtFullLoad:not null} or {GeneratorEfficiencyAtPartLoad:not null} or {StandbyLossFraction:not null})
                    issues.Add("Installed boiler family/fuel or coefficient boundary not qualified for this monthly operator");
                else
                {
                    var selector=new H5056Section18BoilerSelector(defaults.Row.FuelClass,family,boiler.ConstructionYear,boiler.NominalPowerKilowatts);
                    projected=projected with {GeneratorClassification=classification with {Section18BoilerFamily=family,Section18BoilerSelector=selector,ConstructionYear=boiler.ConstructionYear,NominalPowerKilowatts=boiler.NominalPowerKilowatts,AutomaticNominalPower=false},
                        Overrides=(d.Overrides??new()) with {NominalHeatingPowerKilowatts=boiler.NominalPowerKilowatts}};
                    receipts.Add(new(link.ZoneId,gen.Equipment.Id,"Installed boiler nominal thermal power","kW",boiler.NominalPowerKilowatts,boiler.Evidence));
                }
            }
            else issues.Add("No source-exact nameplate projection for this generator/service topology; operating map capacity is not nameplate");
            foreach(var t in link.Tanks)
            {
                var tank=binding.Storage.SingleOrDefault(s=>s.Equipment.Id==t.Id)?.Equipment;
                if(tank is null||t.Role==H5056StorageServiceRole.Combined||manifest.Links.Count(l=>l.Tanks.Any(x=>x.Id==t.Id))!=1||link.Tanks.Count(x=>x.Id==t.Id)!=1)
                {issues.Add("Unresolved, shared or combined tank "+t.Id);continue;}
                var location=Location(tank.Location);
                if(location is null){issues.Add("Tank location not mapped to an exact national location: "+t.Id);continue;}
                var h=projected.HeatingStorageAuthoring;
                bool heating=t.Role==H5056StorageServiceRole.SpaceHeating&&exclusive&&tank.Kind==StorageKind.HeatingBuffer&&tank.Services==StorageService.Heating&&h?.PhysicalStorageId==t.Id&&
                    tank.ChargingGeneratorIds.SequenceEqual(new[]{link.HeatingGeneratorId})&&tank.DischargeCircuitIds.Length>0&&
                    tank.DischargeCircuitIds.All(c=>terminals.Any(x=>x.Definition.CircuitId==c&&x.ZoneId==link.ZoneId)&&terminals.Where(x=>x.Definition.CircuitId==c).All(x=>x.ZoneId==link.ZoneId));
                var dhw=projected.DhwTopology;
                bool dhwOwn=t.Role==H5056StorageServiceRole.DomesticHotWater&&sharedDhw&&exclusive&&rows.Count==1&&tank.Kind==StorageKind.DhwCylinder&&tank.Services==StorageService.Dhw&&
                    dhw?.LossInput is {SystemUnitCount:1,StorageType:H5056DhwStorageType.IndirectPost1994 or H5056DhwStorageType.IndirectHeatPumpPost1994}&&
                    gen!.Equipment.DhwStorageId==t.Id&&tank.ChargingGeneratorIds.All(g=>g==link.HeatingGeneratorId);
                if(!heating&&!dhwOwn){issues.Add("Tank service/connection/age-loss contract not qualified: "+t.Id);continue;}
                if(heating)
                {
                    projected=projected with {HeatingStorageAuthoring=h! with {ExplicitVolumeLitres=tank.VolumeLitres,SizingRoute=H5056HeatingStorageSizingRoute.ExplicitVolume,Location=location}};
                    if(!H5056HeatingStorageCatalog.TryResolve(projected.Preset,projected.HeatingStorageAuthoring,out _))issues.Add("Heating storage physical dimensions projected, but the national loss catalog has no route for this preset: "+t.Id);
                }
                else projected=projected with {DhwTopology=dhw! with {LossInput=dhw.LossInput with {StorageVolumeLitres=tank.VolumeLitres,StorageLocation=location.Value}}};
                projected=projected with {StorageTopology=projected.StorageTopology.Select(s=>s.PhysicalStorageId==t.Id&&s.ServiceRole==t.Role?s with {VolumeLitres=tank.VolumeLitres,LocationId=location.Value.ToString()}:s).ToArray()};
                receipts.Add(new(link.ZoneId,t.Id,"Installed tank volume","L",tank.VolumeLitres,tank.Evidence));
            }
            if(link.DhwGeneratorId is {} dhwId&&dhwId!=link.HeatingGeneratorId)issues.Add("Independent DHW generator "+dhwId+" remains unprojected; separate service connection must be qualified");
            output.Add(new(projected,receipts.AsReadOnly(),issues.AsReadOnly()));
        }
        return output.AsReadOnly();
    }
}
