using System.Text.Json;
using System.Text.Json.Serialization;
using GH_IO.Serialization;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Supplement to the one existing default building heating owner. No second nameplate,
/// temperature, emitter, insulation, fuel, or monthly energy input. Branch-only and year-round
/// availability are explicit physical/operating declarations, not inferred defaults.</summary>
public static class AhuHeatingSources
{
    public sealed record Branch(string ZoneId,string CircuitId,string PumpId,double BranchLengthMetres,
        double PumpRatedWatts,bool RunsThroughoutHeatingPeriod,string Evidence)
    {
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public AhuHeatingCircuitBinding.Physics? HourlyPhysics {get;init;}
    }
    public sealed record Installation(string SystemId,string GeneratorId,int ConstructionYear,
        H5056PhysicalBoilerInstallation Boiler,bool IndependentConditionedBranchesOnly,bool YearRoundAvailable,
        string CalendarEvidence,IReadOnlyList<Branch> Branches)
    {
        public string SupplyControlSource {get;init;}="SOURCE_DEFINED";
    }
    private static readonly JsonSerializerOptions Options=new(){UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
    private static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition,string detail){if(!condition)throw new InvalidOperationException("HF2C HF4 heating installation: "+detail);}
    private static bool Text(string? s)=>!string.IsNullOrWhiteSpace(s);
    private static bool Nonnegative(double v)=>double.IsFinite(v)&&v>=0;
    public static string? Save(Installation? value)=>value is null?null:JsonSerializer.Serialize(value,Options);
    public static Installation? Read(string? value)=>string.IsNullOrWhiteSpace(value)?null:JsonSerializer.Deserialize<Installation>(value,Options)??throw new InvalidOperationException("Missing heating installation.");
    public static void WriteDeclaration(GH_IWriter w,int i,string? value){if(value is not null)w.SetString($"StageGSystemSet{i}SharedHeatingInstallation",value);}
    public static string? ReadDeclaration(GH_IReader r,int i){var k=$"StageGSystemSet{i}SharedHeatingInstallation";return r.ItemExists(k)?Save(Read(r.GetString(k))):null;}
    /// <summary>Bind only the frozen ordinary source to the existing native monthly request.
    /// No new calculation route, no change to physical RLT classification, no posting admission.</summary>
    public static EawCalculationRequest BindRequest(EawBuildingSystems? systems,EawCalculationRequest request)
    {
        if(systems?.AhuMonthlyHeatingSources?.Installation is null)return request;
        var projection=AhuMonthlySources.Resolve(systems);
        var declaration=projection.UpstreamDeclaration??throw new InvalidOperationException("HF2C HF4 stale/incomplete heating installation source.");
        Need(request.SharedHeatingPhysicalSource is null&&request.SharedHeatingUpstreamSource is null&&request.SharedHeatingInletSource is null,"competing monthly heating request source");
        var ids=declaration.Circuits.Select(c=>c.Owner.ZoneId).ToHashSet();
        Need(request.Project.UseZones.Select(z=>z.Id).ToHashSet().SetEquals(ids)&&request.Project.UseZones.Count==ids.Count&&request.RltDefinitions.Count==ids.Count&&
            request.RltDefinitions.All(r=>r.SharedFanOwner?.OwnerKey==declaration.AhuOwnerId&&r.AirHeating?.Topology==projection.AirTopology),"request zone/RLT topology differs from frozen physical declaration");
        return request with{SharedHeatingPhysicalSource=declaration};
    }
    public static H5056SharedHeatingUpstream.DeferredSource Bind(EawBuildingSystems s,Installation input)
    {
        Need(AhuSharedHeating.IsApplicable(s)&&s.HeatingCoil is not null&&s.Rlt.Count==1&&s.Rlt[0].Data?.CanonicalSharedProcessProjection==true,"one existing shared boiler and RLT required");
        var owner=s.Heating.Single().Data!;var g=owner.ResolvedGenerationPlant!.Generators.Single();var rlt=s.Rlt.Single().Data!;
        Need(Text(input.SystemId)&&input.GeneratorId==g.Id&&s.HeatingCoil!.GeneratorId==g.Id&&g.RatedThermalPowerKilowatts is double kw&&kw>0&&double.IsFinite(kw),"stale generator or missing installed nameplate");
        Need(s.Dhw.Count==0&&owner.Dhw is null&&owner.Storage is null&&owner.ResolvedHourlyStorage is null,"heating-only installation required");
        Need(input.IndependentConditionedBranchesOnly&&input.YearRoundAvailable&&Text(input.CalendarEvidence)&&input.Boiler is not null&&input.ConstructionYear>0,"explicit branch-only topology, installation and calendar required");
        Need(s.StaticHydronicEquipment is null&&!s.FrozenPumps.Any(p=>p.Services.Contains(NativePumpSourceClosure.Service.Heating)),"competing existing physical heating hydraulic inventory; do not redeclare pumps");
        var rows=owner.CoreDefinitions.OrderBy(d=>d.ZoneId.Value,StringComparer.Ordinal).ToArray();var branches=input.Branches;
        Need(branches is not null&&rows.Length>=2&&branches.Count==rows.Length&&rows.Select(d=>d.ZoneId).Distinct().Count()==rows.Length&&rows.Select(d=>d.ZoneId).ToHashSet().SetEquals(owner.ZoneIds)&&rlt.ZoneIds.ToHashSet().SetEquals(owner.ZoneIds)&&branches.Select(x=>x.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(rows.Select(d=>d.ZoneId.Value)),"exact zone/branch roster required");
        Need(branches!.All(b=>Text(b.CircuitId)&&Text(b.PumpId)&&Text(b.Evidence)&&Nonnegative(b.BranchLengthMetres)&&double.IsFinite(b.PumpRatedWatts)&&b.PumpRatedWatts>0&&b.RunsThroughoutHeatingPeriod)&&branches.SelectMany(b=>new[]{b.CircuitId,b.PumpId}).Distinct(StringComparer.Ordinal).Count()==2*branches.Count,"unique physical circuits/pumps and explicit full heating-period operation required");
        var cls=new H5056GeneratorClassification(g.Kind,g.Carrier,"GAS_STANDARD_BOILER",null,g.RatedThermalPowerKilowatts){IndependentProductionGenerator=true,AutomaticNominalPower=false,ConstructionYear=input.ConstructionYear,Section18BoilerFamily=H5056Section18BoilerFamily.Standard,BoilerInstallation=input.Boiler};
        _=input.Boiler!.Validate(cls);
        var selector=new H5056Section18BoilerSelector(H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Standard,input.ConstructionYear,g.RatedThermalPowerKilowatts!.Value);
        var defaults=H5056Section18BoilerDefaultCatalog.Resolve(selector);Need(defaults.Row.C.HasValue&&defaults.Row.D.HasValue,"Section 18 part-load data unavailable");
        var circuits=new List<H5056SharedHeatingUpstream.CircuitDeclaration>();
        foreach(var d in rows)
        {
            var b=branches.Single(x=>x.ZoneId==d.ZoneId.Value);var c=d.GeneratorClassification;var a=d.HeatingDistributionAuthoring;
            Need(c is null||c.GeneratorKind==g.Kind&&c.Fuel==g.Carrier&&(c.AutomaticNominalPower||c.NominalPowerKilowatts is null||c.NominalPowerKilowatts==g.RatedThermalPowerKilowatts)&&
                (c.ConstructionYear is null||c.ConstructionYear==input.ConstructionYear)&&(c.Section18BoilerFamily is null||c.Section18BoilerFamily==H5056Section18BoilerFamily.Standard)&&
                (c.BoilerInstallation is null||c.BoilerInstallation==input.Boiler)&&(c.Section18BoilerSelector is null||c.Section18BoilerSelector==selector),"competing generator classification: "+b.ZoneId);
            Need(d.NativeGeneratorIdentity is null||d.NativeGeneratorIdentity.SystemId==input.SystemId&&d.NativeGeneratorIdentity.GeneratorId==g.Id&&d.NativeGeneratorIdentity.ZoneId==d.ZoneId&&d.NativeGeneratorIdentity.Kind==g.Kind&&d.NativeGeneratorIdentity.Carrier==g.Carrier&&d.NativeGeneratorIdentity.ServesHeating&&!d.NativeGeneratorIdentity.ServesDhw,"competing native identity: "+b.ZoneId);
            // The OIB template is not proof of installed main/riser pipes. Only the exact
            // unedited template may be superseded by an explicit independent-branch declaration.
            var inheritedLocations=a is not null&&a.SourceId==Oib2025ReferenceTemplates.Source+" / pipe topology; insulation ratio inherited without pre-2025 proof"&&a.DistributionLocation==H5056PipeLocation.Unconditioned&&a.RiserLocation==H5056PipeLocation.Conditioned;
            Need((a?.BranchLengthMetres is null||a.BranchLengthMetres==b.BranchLengthMetres)&&!(a?.DistributionLengthMetres>0)&&!(a?.RiserLengthMetres>0)&&
                (a?.DistributionLocation is null&&a?.RiserLocation is null||inheritedLocations)&&a?.SharedTwoPipeDistribution!=true,"competing existing pipe declaration: "+b.ZoneId);
            var e=H5056ResolvedHeatingEquipment.Emission(d);var p=H5056ResolvedHeatingEquipment.Distribution(d);
            Need(input.SupplyControlSource=="FIXED"&&a?.CircuitControlMode!=H5056HeatingCircuitControlMode.Sliding,"normative constant-temperature operation must explicitly be confirmed: "+b.ZoneId);
            Need(e.SourceTranscribed&&p.SourceTranscribed&&p.SystemUnitCount==1&&!p.SharedTwoPipeDistribution&&p.EmitterType==e.EmitterType&&e.EmitterType is H5056EmitterType.RadiatorOrIndividualHeater or H5056EmitterType.SurfaceHeating,"unsupported local heating classification: "+b.ZoneId);
            // Explicit physical absence replaces template pipe locations only in this derived monthly contract.
            // The original normative rows and hourly plant remain unchanged.
            p=p with{CircuitControlMode=H5056HeatingCircuitControlMode.Constant,DistributionLocation=H5056PipeLocation.NotApplicable,RiserLocation=H5056PipeLocation.NotApplicable};
            var identity=d.NativeGeneratorIdentity??new H5056NativeGeneratorIdentity(input.SystemId,g.Id,d.ZoneId,g.Kind,g.Carrier,true,false,"ZONE_MANAGER:HF2C_HF4:"+b.Evidence);
            identity.Validate();circuits.Add(new(identity,b.CircuitId,b.PumpId,e,p,b.BranchLengthMetres,b.PumpRatedWatts/1000,b.RunsThroughoutHeatingPeriod,"ZONE_MANAGER:HF2C_HF4:"+b.Evidence));
        }
        var ids=rlt.ZoneIds.Select(z=>z.Value).OrderBy(z=>z,StringComparer.Ordinal).ToArray();
        var result=new H5056SharedHeatingUpstream.DeferredSource("RLT:"+EawFingerprint.Of(ids),g.Id,cls,circuits.AsReadOnly(),input.YearRoundAvailable,"ZONE_MANAGER:HF2C_HF4:"+input.CalendarEvidence);
        _=AhuHeatingCircuitBinding.Resolve(s,input,result);
        return result;
    }
}
