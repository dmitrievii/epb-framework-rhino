using IVANCALC.Epb.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Iso52016;
using Hydro=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HydronicMaterializer;
using Env=IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnvironmentalMaterializer;
using PF=IVANCALC.Eaw.Grasshopper.Runtime.Generation.Preflight;
using H5=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Explicit research-only native route. No legacy Result or national energy claim is constructed here.</summary>
public static class PhysicalHourlyCalculationCoordinator
{
    public const string Route="R7H6PHYSICAL";
    public sealed record Binding(string ModelId,string ModelFingerprint,string PlanFingerprint,string ResolvedFingerprint,string SystemsFingerprint,string Fingerprint,EawZoneAssignmentPlan Plan);
    public sealed record Sources(string Evidence,
        IReadOnlyDictionary<string,EawIso52016SharedInterzoneMapper.PhysicalLayerOwnership>? SharedWalls=null,
        EawEn15193HourlySource? Lighting=null,
        IReadOnlyDictionary<string,IReadOnlyList<J.Demand>>? AhuDemands=null,
        IReadOnlyDictionary<string,IReadOnlyList<J2.HourSource>>? AhuHours=null,
        IReadOnlyDictionary<string,double>? InitialHumidity=null,
        IReadOnlyDictionary<string,IReadOnlyList<V.Input>>? ExteriorAirflow=null);
    public sealed record Request(string SnapshotFingerprint,Hydro.Passport Hydronic,Env.Passport Environmental,string Evidence,
        IReadOnlyList<Hydro.Hour>? Hours=null,bool RatedPowerAllocation=false,IReadOnlyDictionary<string,double>? ExplicitWeights=null,Sources? Supplemental=null);
    public enum Status { Hold, PreflightReady, Completed, Cancelled, Failed }
    public sealed record Execution(Status State,PF.Report Preflight,string? SnapshotFingerprint,string? ExecutionFingerprint,CoupledHourlySolver.Result? PhysicalResult,string Message) : IDisposable
    {
        // Only the automatic route transfers ownership; caller-owned archives are never disposed here.
        [System.Text.Json.Serialization.JsonIgnore] internal AcceptedEvidenceArchive? OwnedArchive {get;init;}
        [System.Text.Json.Serialization.JsonIgnore] public bool EvidenceReleased=>OwnedArchive is {} a&&!a.IsSealed;
        public void Dispose()=>OwnedArchive?.Dispose();
        public IReadOnlyList<PhysicalExport.Clock> Calendar {get;init;}=[];
        public string? AcceptedEvidenceFingerprint {get;init;}
        public HourlyBoundaryResolution.ResourceReceipt? ResourceAdmission {get;init;}
        public EawDiagnostics Diagnostics()=>EawDiagnosticsFactory.Build(Route,Preflight.Findings.Select(f=>EawDiagnosticsFactory.Error(f.Code,$"[{f.Category}] {f.Message} Action: {f.Action}"+(f.FirstHour is int h?$" First solver hour {h}; occurrences {f.Occurrences}.":""),f.Owner,f.Parameter)).Concat(new[]{State is Status.Hold or Status.Failed?EawDiagnosticsFactory.Error("D4A-STATUS",Message):EawDiagnosticsFactory.Info("D4A-STATUS",Message)}));
        public string Summary=>$"{Route} · {State}\nSnapshot: {SnapshotFingerprint??"unbound"}\n{Message}\n{Preflight.Summary}"+(ResourceAdmission is {} r?$"\nResource: {r.Decision.Choice} — {r.Decision.Reason}\n{r.Scope}":"");
    }
    public static Binding Capture(EawModel model,EawZoneAssignmentPlan plan)
    {
        using var phase=CoupledHourlyPerformance.Measure("snapshot_binding");
        if(model.IsPlaceholder||model.ResolvedEpbModel is not {} r||plan.IsPlaceholder||r.ModelId!=plan.ModelId||plan.Systems is null||model.Systems is null||EawFingerprint.Of(plan.Systems)!=EawFingerprint.Of(model.Systems)||string.IsNullOrWhiteSpace(model.ValueFingerprint))throw new InvalidOperationException("D4A-001: model and Assignment Plan do not share the same physical ownership.");
        var p=EawFingerprint.Of(plan);var t=EawFingerprint.Of(r);var s=EawFingerprint.Of(model.Systems);
        return new(r.ModelId,model.ValueFingerprint,p,t,s,EawFingerprint.Of(new{r.ModelId,model.ValueFingerprint,p,t,s}),plan);
    }
    private static PF.Finding Finding(string code,string owner,string parameter,string message,string action,PF.Kind kind=PF.Kind.ContractRejected)=>new(code,kind,"Native Calculate",owner,parameter,message,action);
    public static Execution Hold(EawModel model,string code,string parameter,string message,string action)=>new(Status.Hold,new([Finding(code,model.ResolvedEpbModel?.ModelId??"Model",parameter,message,action)],[],null),model.PhysicalEquipmentSnapshot?.Fingerprint,null,null,message);
    private static T Profile<T>(string name,Func<T> action){using var phase=CoupledHourlyPerformance.Measure(name);return action();}
    private static bool Expected(Exception e)=>e is InvalidOperationException or ArgumentException or NotSupportedException or KeyNotFoundException or System.Text.Json.JsonException;
    public static Execution Execute(EawModel model,Request? request,bool run,EawIncidentSolarField? solar=null,CancellationToken cancellationToken=default)
        =>ExecuteCore(model,request,run,solar,cancellationToken,null);
    /// <summary>Normal native static-owner route; resolve independent reporting-year data against the prepared calendar.</summary>
    public static Execution ExecuteResolved(EawModel model,HourlyBoundaryResolution.Boundary? boundary,bool run,EawIncidentSolarField? solar=null,CancellationToken cancellationToken=default)
        =>ExecuteCore(model,null,run,solar,cancellationToken,null,true,boundary);
    public static Execution ExecuteDiskBacked(AcceptedEvidenceArchive archive,EawModel model,Request? request,bool run,EawIncidentSolarField? solar=null,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(archive);archive.EnsureUnused();
        try{var result=ExecuteCore(model,request,run,solar,cancellationToken,archive);if(result.State!=Status.Completed)archive.Dispose();return result;}
        catch{archive.Dispose();throw;}
    }
    /// <summary>Explicit caller-owned adaptive execution. Estimated resource demand is supplied
    /// by the caller; this is not a guarantee of available process memory or disk space.</summary>
    public sealed class AdaptiveEvidenceResult : IDisposable
    {
        private readonly AcceptedEvidenceArchive? archive;
        public EvidenceResourceAdmission.Decision Decision {get;}
        public Execution Result {get;}
        internal AdaptiveEvidenceResult(EvidenceResourceAdmission.Decision decision,Execution result,AcceptedEvidenceArchive? archive=null){Decision=decision;Result=result;this.archive=archive;}
        public void Dispose()=>archive?.Dispose();
    }
    public static AdaptiveEvidenceResult ExecuteAdaptiveEvidence(EawModel model,Request? request,bool run,string scratchRoot,
        EvidenceResourceAdmission.Estimate estimate,long ramReserveBytes,long diskReserveBytes,
        EawIncidentSolarField? solar=null,CancellationToken cancellationToken=default)
    {
        var budget=EvidenceResourceAdmission.Observe(scratchRoot);
        var decision=EvidenceResourceAdmission.Select(estimate,budget.RamBytes,budget.DiskBytes,ramReserveBytes,diskReserveBytes);
        if(!run)return new(decision,Execute(model,request,false,solar,cancellationToken));
        if(decision.Choice==EvidenceStorageChoice.Hold)return new(decision,Hold(model,"E4E2C-RESOURCE","Evidence storage",decision.Reason,"Reduce resource demand or provide a larger budget."));
        if(decision.Choice==EvidenceStorageChoice.CompactRam)return new(decision,Execute(model,request,true,solar,cancellationToken));
        var archive=new AcceptedEvidenceArchive(scratchRoot,true,estimate.DiskBytes,diskReserveBytes);
        try{return new(decision,ExecuteDiskBacked(archive,model,request,true,solar,cancellationToken),archive);}
        catch{archive.Dispose();throw;}
    }
    private static Execution ExecuteCore(EawModel model,Request? request,bool run,EawIncidentSolarField? solar,CancellationToken cancellationToken,AcceptedEvidenceArchive? archive,bool resolve=false,HourlyBoundaryResolution.Boundary? boundary=null)
    {
        using var phase=CoupledHourlyPerformance.Measure("native_calculate_other");
        var binding=model.PhysicalEquipmentSnapshot;PF.Report? preflight=null;string? executionFingerprint=null;HourlyBoundaryResolution.ResourceReceipt? resource=null;AcceptedEvidenceArchive? ownedArchive=null;bool published=false;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if(!model.PhysicalResearchOnly||binding is null)return Hold(model,"D4A-002","Snapshot","Explicit research-only EPB Model snapshot is required.","Enable Physical Research on EPB Model and reconnect it.");
            var current=Capture(model,binding.Plan);
            if(current.Fingerprint!=binding.Fingerprint||current.ModelFingerprint!=binding.ModelFingerprint||current.PlanFingerprint!=binding.PlanFingerprint||current.ResolvedFingerprint!=binding.ResolvedFingerprint||current.SystemsFingerprint!=binding.SystemsFingerprint||current.ModelId!=binding.ModelId)return Hold(model,"D4A-003","Snapshot","Model or frozen Assignment Plan has changed.","Reassemble EPB Model and rebind the supplemental request.");
            if(!resolve&&binding.Plan.Systems?.PhysicalProfileSources is not null)return Hold(model,"E5C3-OWNER","Physical Inputs","Persistent profile sources cannot be bypassed by an explicit request.","Use automatic Calculate or clear the persistent owner.");
            if(request is null&&!resolve)return Hold(model,"D4A-004","Physical Inputs","Missing typed physical research request.","Supply a source-labelled hydronic/environmental request bound to the displayed snapshot fingerprint.");
            if(request is not null&&(request.SnapshotFingerprint!=binding.Fingerprint||string.IsNullOrWhiteSpace(request.Evidence)))return Hold(model,"D4A-005","Physical Inputs","Foreign/stale request or missing evidence.","Rebind the request to the current snapshot and identify its physical source.");
            if(!model.IsAuthoringReady||model.ResolvedEpbModel is not {IsResolved:true} resolved||model.AuthoringRoute!="HOURLY_EPW")return Hold(model,"D4A-006","Hourly Model","Native hourly model is not resolved.","Resolve EPB Model diagnostics and use HOURLY_EPW.");
            if(model.TerminalCapacitySchedules.Count>0||model.HydronicBindings.Count>0||model.SharedHydronicBindings.Count>0||model.NativeJ6ConditioningSourceHours.Count>0||model.NativeJ6ExistingCarrierMonths.Count>0||model.NativeJ6ZoneSurfacePhaseChangeByZoneId.Count>0||model.NativeJ6InitialSurfaceLiquidFilmKgByZoneId.Count>0)return Hold(model,"D4A-007","Legacy Sources","Competing legacy thermal/conditioning source.","Use only the physical research source owners.");
            EawIso52016HourlyMaterialization? material=null;
            EawIso52016HourlyMaterialization Prepare()=>Profile("thermal_materialization",()=>EawIso52016HourlyMaterializer.Materialize(resolved,solar));
            if(resolve)
            {
                material=Prepare();cancellationToken.ThrowIfCancellationRequested();
                if(!material.IsReady)return Hold(model,"D4A-010","Thermal Materialization",string.Join("; ",material.Diagnostics),"Resolve the native thermal inputs.");
                request=Profile("independent_boundary_resolution",()=>HourlyBoundaryResolution.Resolve(model,boundary,material));
            }
            if(request is null)throw new InvalidOperationException("Missing physical request after boundary resolution");
            var effective=model;
            if(request.Supplemental is {} src)
            {
                if(string.IsNullOrWhiteSpace(src.Evidence))return Hold(model,"D4A-008","Supplemental Sources","Missing source evidence.","Identify the independent physical source.");
                if(src.SharedWalls is not null&&model.NativeSharedWallLayersByPairId.Count>0||src.Lighting is not null&&model.NativeEn15193Lighting is not null||src.AhuDemands is not null&&model.NativeEn16798Part51AirNetworkDemandsByAhuId.Count>0||src.AhuHours is not null&&model.NativeEn16798Part51AirNetworkHourSourcesByAhuId.Count>0||src.InitialHumidity is not null&&model.NativeEn16798Part51InitialHumidityKgKgByZoneId.Count>0||src.ExteriorAirflow is not null&&model.NativeEn16798Part7PhysicalAirflowByZoneId.Count>0)return Hold(model,"D4A-009","Supplemental Sources","Competing physical source in Model and request.","Keep one owner per physical source.");
                effective=model with{NativeSharedWallLayersByPairId=src.SharedWalls??model.NativeSharedWallLayersByPairId,NativeEn15193Lighting=src.Lighting??model.NativeEn15193Lighting,NativeEn16798Part51AirNetworkDemandsByAhuId=src.AhuDemands??model.NativeEn16798Part51AirNetworkDemandsByAhuId,NativeEn16798Part51AirNetworkHourSourcesByAhuId=src.AhuHours??model.NativeEn16798Part51AirNetworkHourSourcesByAhuId,NativeEn16798Part51InitialHumidityKgKgByZoneId=src.InitialHumidity??model.NativeEn16798Part51InitialHumidityKgKgByZoneId,NativeEn16798Part7PhysicalAirflowByZoneId=src.ExteriorAirflow??model.NativeEn16798Part7PhysicalAirflowByZoneId};
            }
            material??=Prepare();cancellationToken.ThrowIfCancellationRequested();
            if(!material.IsReady)return Hold(model,"D4A-010","Thermal Materialization",string.Join("; ",material.Diagnostics),"Resolve the native thermal inputs.");
            var zones=material.InputsByZoneId.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>p.Value).ToArray();
            if(resolve&&effective.NativeSharedWallLayersByPairId.Count==0&&material.ResolvedModel.AnnexDInterfaces.Count>0)
                effective=effective with {NativeSharedWallLayersByPairId=EawIso52016SharedInterzoneMapper.ResolveConstructionOwners(material)};
            var walls=EawIso52016SharedInterzoneMapper.BuildLayered(material,effective.NativeSharedWallLayersByPairId);
            var calendar=Env.Calendar.From(material,"MODEL:Native Calculate prepared weather and operating profiles");
            var hours=request.Hours??calendar.Weather.Select(w=>new Hydro.Hour(Env.SourceHour(w,calendar.TimestampMeaning)-1,[1d])).ToArray();
            executionFingerprint=EawFingerprint.OfStreaming(new{binding.Fingerprint,request,solar,calendar,WallLayers=effective.NativeSharedWallLayersByPairId,effective.NativeEn15193Lighting,FingerprintAirNetworkDemandsByAhuId = effective.NativeEn16798Part51AirNetworkDemandsByAhuId,FingerprintAirNetworkHourSourcesByAhuId = effective.NativeEn16798Part51AirNetworkHourSourcesByAhuId,FingerprintAirNetworkInitialHumidityByZoneId = effective.NativeEn16798Part51InitialHumidityKgKgByZoneId,effective.NativeEn16798Part7PhysicalAirflowByZoneId});
            var environmental=StaticEnvironmentalAuthoring.Bind(binding.Plan.Systems?.StaticEnvironmentalEquipment,request.Environmental);
            StaticEnvironmentalAuthoring.Validate(binding.Plan.Systems?.StaticEnvironmentalEquipment,zones.Select(z=>z.Zone.ZoneId).ToArray(),binding.Plan.Systems?.NativeAhus??[],binding.Plan.EquipmentAdmissionSnapshot?.AuthoredGraph??MultiEmitterAuthoring.Graph.Empty);
            SurfaceAuthoring.ValidatePrepared(environmental.PredictiveSurfaces,zones,walls);
            var staticHydronic=binding.Plan.Systems?.StaticHydronicEquipment;
            StaticHydronicAuthoring.Validate(staticHydronic,binding.Plan.EquipmentAdmissionSnapshot?.AuthoredGraph??MultiEmitterAuthoring.Graph.Empty,binding.Plan.EquipmentAdmissionSnapshot?.Storage?.Units??[],zones.Select(z=>z.Zone.ZoneId).ToArray());
            var hydronic=StaticHydronicAuthoring.Bind(staticHydronic,request.Hydronic);
            var evaluation=Profile("preflight",()=>PF.Inspect(binding.Plan,binding.ModelId,effective,zones,walls,hydronic,hours,calendar,environmental,request.RatedPowerAllocation,request.ExplicitWeights));preflight=evaluation.Report;
            if(evaluation.Prepared is not {} p)return new(Status.Hold,preflight,binding.Fingerprint,executionFingerprint,null,"Physical preflight rejected. No physical hour executed.");
            if(resolve)
            {
                resource=Profile("resource_admission",()=>HourlyBoundaryResolution.Admit(zones.Length,calendar.Weather.Count,environmental.PredictiveSurfaces?.Count??0,boundary?.Resources));
                if(resource.Decision.Choice==EvidenceStorageChoice.Hold)
                {
                    var f=Finding("E5C1-RESOURCE",binding.ModelId,"Evidence storage",resource.Decision.Reason,"Increase available memory/disk space or reduce the explicit resource caps or model demand.");
                    return new Execution(Status.Hold,new(preflight.Findings.Append(f).ToArray(),preflight.Sources,null),binding.Fingerprint,executionFingerprint,null,"Resource admission HOLD. No physical hour executed."){ResourceAdmission=resource};
                }
            }
            if(!run)return new Execution(Status.PreflightReady,preflight,binding.Fingerprint,executionFingerprint,null,"Preflight resolved. Run is false; no physical hour executed."){ResourceAdmission=resource};
            cancellationToken.ThrowIfCancellationRequested();
            if(resource?.Decision.Choice==EvidenceStorageChoice.BinaryDisk)
            {
                ownedArchive=new AcceptedEvidenceArchive(HourlyBoundaryResolution.ScratchRoot(boundary?.Resources),true,resource.Estimate.DiskBytes,resource.ReserveBytes,true);
                archive=ownedArchive;
            }
            var c=p.Hydronic.Contracts;var s=BuildingEquipmentGraph.Bind(binding.Plan.EquipmentAdmissionSnapshot!,c.Graph);
            var physical=archive is null?CoupledHourlySolver.Calculate(s,H5.Initialize(s),c.Zones,walls,c.Schedules,c.Weights,p.Hydronic.StorageFractions,ventilationFactory:p.VentilationFactory,coils:p.Coils,steam:p.Steam,comfort:p.Comfort,lighting:p.Lighting,envelope:p.Envelope,cancellationToken:cancellationToken):CoupledHourlySolver.CalculateDiskBacked(archive,s,H5.Initialize(s),c.Zones,walls,c.Schedules,c.Weights,p.Hydronic.StorageFractions,ventilationFactory:p.VentilationFactory,coils:p.Coils,steam:p.Steam,comfort:p.Comfort,lighting:p.Lighting,envelope:p.Envelope,cancellationToken:cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if(ownedArchive is not null&&resource is not null)resource=resource with {ActualScratchBytes=ownedArchive.BytesOnDisk};
            var accepted=new Execution(Status.Completed,preflight,binding.Fingerprint,executionFingerprint,physical,$"Accepted {physical.Thermal.Hours.Count} physical hours. Research result only; legacy and national reporting are not executed."){Calendar=PhysicalExport.Calendar(calendar,physical),ResourceAdmission=resource,OwnedArchive=ownedArchive};
            accepted=accepted with {AcceptedEvidenceFingerprint=PhysicalExport.Fingerprint(accepted)};
            cancellationToken.ThrowIfCancellationRequested();published=true;return accepted;
        }
        catch(OperationCanceledException){return new(Status.Cancelled,preflight??new([],[],null),binding?.Fingerprint,executionFingerprint,null,"Physical calculation cancelled; no accepted result published."){ResourceAdmission=resource};}
        catch(Exception ex) when(Expected(ex)||(archive is not null||resolve)&&(ex is System.IO.IOException or System.IO.InvalidDataException)){var f=Finding("D4A-011",binding?.ModelId??"Model",preflight?.CanMaterialize==true?"Physical execution":"Native materialization",ex.Message,"Resolve the named physical contract and retry.");return new(preflight?.CanMaterialize==true?Status.Failed:Status.Hold,new((preflight?.Findings??[]).Append(f).ToArray(),preflight?.Sources??[],null),binding?.Fingerprint,executionFingerprint,null,ex.Message){ResourceAdmission=resource};}
        finally{if(!published&&ownedArchive is not null)try{ownedArchive.Dispose();}catch(Exception e){System.Diagnostics.Trace.TraceWarning("E5C: failed-run scratch cleanup: "+e.Message);}}
    }
}
