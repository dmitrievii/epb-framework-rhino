using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Scoped service authority for ordinary REF15B2 physical projects. Does not
/// change H5056 demand, national carrier rows, reference plant or statutory formulas.
/// No claim that a normative service posting is an installed physical device receipt.</summary>
public static class DhwOwnership
{
    public sealed record Declaration(string Mode,IReadOnlyList<string> ZoneIds,
        IReadOnlyList<string> SharedGeneratorIds,string Source)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<string>? IndependentGeneratorIds {get;init;}
    }
    public sealed record ActualNormativePosting(string ScenarioId,double? NormativeNeedKwh,
        double? NormativeGeneratorInputKwh,double? NormativeAuxiliaryKwh,
        IReadOnlyDictionary<string,double> NormativeMetricsKwh);
    public sealed record Receipt(Declaration Service,string Basis,string Status,
        IReadOnlyList<ActualNormativePosting> ActualNormativePostings,
        double? PhysicalUsefulDeliveredKwh,double? PhysicalPurchasedEnergyKwh,string Boundary);

    public static Declaration? Resolve(EawZoneAssignmentPlan plan)
    {
        if(!CanonicalHeating.Requested(plan) || plan.DefaultDhwServiceMode is null)return null;
        var mode=plan.DefaultDhwServiceMode;
        var s=plan.Systems!;
        var zones=plan.Rows.Select(x=>x.ZoneId).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        var heating=s.Heating.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!).ToArray();
        var dhw=s.Dhw.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!).ToArray();
        if(mode=="NOT_INSTALLED")
        {
            if(dhw.Length!=0 || heating.Any(h=>h.Dhw is not null||h.ResolvedGenerationPlant?.Generators.Any(g=>g.ServesDhw)==true||h.ResolvedHourlyStorage?.TankInTank is not null))
                throw Hold("DHW Not installed conflicts with an active typed service or potable storage");
            return new(mode,Array.AsReadOnly(zones),Array.Empty<string>(),"ZONE_MANAGER:EXPLICIT_DEFAULT_DHW_OFF");
        }
        if(mode==IndependentDhwSystems.Mode)
        {
            if(heating.Length!=1||dhw.Length!=1||DhwTankSource.ResolveDirect(s,heating[0])?.IndependentGenerator is not {} independent)throw Hold("missing independent DHW owner");
            DhwServiceScope.Validate(plan,heating[0]);
            return new(mode,Array.AsReadOnly(zones),Array.Empty<string>(),IndependentDhwSystems.Source){IndependentGeneratorIds=new[]{independent.Id}};
        }
        if(mode!="SHARED_HEATING_GENERATOR")throw Hold("unknown DHW declaration");
        if(s.PhysicalAhuDhwConnections is {} group)
        {
            if(heating.Length!=1||plan.Rows.Select(r=>r.BuildingId).Distinct(StringComparer.Ordinal).Count()!=1||!group.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(zones))throw Hold("shared district group does not match building roster");
            _=SharedDhw.Resolve(s,heating[0]);
            return new(mode,Array.AsReadOnly(zones),new[]{group.GeneratorId},"ZONE_MANAGER:SHARED_DISTRICT_DHW_GROUP");
        }
        // Existing monthly bridge is the authority on generator identity, not a second hash schema.
        var owners=new List<string>();var claimed=new HashSet<string>(StringComparer.Ordinal);
        foreach(var d in dhw)
        {
            var ids=d.ZoneIds.Select(x=>x.Value).ToHashSet(StringComparer.Ordinal);
            if(ids.Count==0||ids.Any(z=>!zones.Contains(z)||!claimed.Add(z)))throw Hold("ambiguous DHW recipient");
            var matches=heating.Where(h=>ids.SetEquals(h.ZoneIds.Select(z=>z.Value))&&
                BuildingModelComponentRuntime.GeneratorIdentity(h.Generator)==BuildingModelComponentRuntime.GeneratorIdentity(d.Generator)).ToArray();
            if(matches.Length!=1||matches[0].ResolvedGenerationPlant is not {} p||!p.Generators.Any(g=>g.ServesHeating&&g.ServesDhw))throw Hold("DHW has no matching physical heating generator");
            foreach(var g in p.Generators.Where(g=>g.ServesDhw))owners.Add(g.Id);
        }
        if(!claimed.SetEquals(zones)||owners.Count==0||owners.Distinct(StringComparer.Ordinal).Count()!=owners.Count)
            throw Hold("incomplete or duplicate shared DHW ownership");
        return new(mode,Array.AsReadOnly(zones),Array.AsReadOnly(owners.OrderBy(x=>x,StringComparer.Ordinal).ToArray()),"ZONE_MANAGER:SHARED_HEATING_GENERATOR");
    }

    // Explicit isolated operator binding only. Do not admit this to the accepted
    // same-hour ISO route until room delivery, storage and DHW share its commit.
    public sealed record BoundTank(Declaration Service,string BuildingId,
        EawHeatingSystemData Heating,EawDhwSystemData Dhw,EawResolvedHourlyStorage Storage);

    public static BoundTank BindTank(EawZoneAssignmentPlan plan)
    {
        var service=Resolve(plan);
        if(service?.Mode!="SHARED_HEATING_GENERATOR")throw Hold("shared DHW required for tank binding");
        var buildings=plan.Rows.Select(r=>r.BuildingId).Distinct(StringComparer.Ordinal).ToArray();
        var h=plan.Systems!.Heating.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!).ToArray();
        var d=plan.Systems.Dhw.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!).ToArray();
        if(buildings.Length!=1||string.IsNullOrWhiteSpace(buildings[0])||h.Length!=1||d.Length!=1)
            throw Hold("single explicit building and shared plant required for this tank binding");
        if(h[0].Storage is not {} outer||h[0].ResolvedHourlyStorage is not {} tank||tank.TankInTank is null||tank.DhwDemand is null)
            throw Hold("explicit frozen combined storage and draw contract required");
        if(d[0].Storage is not null||h[0].Dhw?.Storage is not null)throw Hold("competing separate potable storage");
        StorageIdentity.Validate(tank.PhysicalStorageId);
        tank.Validate();
        if(!double.IsFinite(outer.VolumeLitres)||Math.Abs(outer.VolumeLitres-tank.Physical.VolumeLitres)>1e-8)
            throw Hold("canonical storage volume mismatch");
        return new(service,buildings[0],h[0],d[0],tank);
    }

    public static Receipt Monthly(Declaration service,IReadOnlyList<EawScenarioResultData> scenarios)
    {
        var actual=scenarios.Where(x=>x.CoreScenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate).Select(x=>
        {
            var metrics=x.Metrics.Where(m=>m.Key.StartsWith("SYS.DHW.",StringComparison.Ordinal)).ToDictionary(m=>m.Key,m=>m.Value.Annual,StringComparer.Ordinal);
            double? Get(string name)=>metrics.TryGetValue("SYS.DHW."+name,out var value)?value:null;
            return new ActualNormativePosting(x.ScenarioId,Get("USEFUL"),Get("GENERATOR_FINAL"),Get("AUXILIARY"),new System.Collections.ObjectModel.ReadOnlyDictionary<string,double>(metrics));
        }).ToArray();
        var off=service.Mode=="NOT_INSTALLED";
        var missing=actual.Length!=2||actual.Any(x=>x.NormativeNeedKwh is null||x.NormativeGeneratorInputKwh is null||x.NormativeAuxiliaryKwh is null);
        var positive=actual.Any(x=>x.NormativeMetricsKwh.Values.Any(v=>Math.Abs(v)>1e-8));
        var status=off?(positive?"PHYSICAL_SERVICE_ABSENT_NORMATIVE_POSTINGS_HOLD":missing?"PHYSICAL_SERVICE_ABSENT_NORMATIVE_POSTINGS_UNRESOLVED":"PHYSICAL_SERVICE_ABSENT_NO_NORMATIVE_POSTINGS"):"SHARED_OWNER_MONTHLY_ONLY";
        return new(service,"AT_MONTHLY_ACTUAL_ONLY",status,Array.AsReadOnly(actual),off?0:null,off?0:null,
            "Physical zero is scoped to the explicitly absent DHW service, not a measured energy balance. Normative Actual metrics remain unchanged; Ref/Zul are not physical equipment claims. No invented hourly demand.");
    }

    public static Receipt HourlyAbsent(Declaration service)
    {
        if(service.Mode!="NOT_INSTALLED")throw Hold("shared hourly DHW requires an accepted joint dispatch");
        return new(service,"ISO52016_PHYSICAL_HEATING_ONLY","PHYSICAL_SERVICE_ABSENT",Array.Empty<ActualNormativePosting>(),0,0,
            "No installed potable service, no physical draw or purchased energy; normative demand is not evaluated by this receipt.");
    }

    public static Receipt HourlyShared(Declaration service,IReadOnlyList<SameHourPlantSource.HourReceipt> rows,int initializationHours)
    {
        if(service.Mode==IndependentDhwSystems.Mode)
        {
            var id=service.IndependentGeneratorIds?.Single()??throw Hold("missing independent generator identity");
            if(rows.Count==0||rows.Any(r=>r.Tank is not null||r.DirectDhw?.IndependentGeneratorId!=id||r.Generators.Count(g=>g.GeneratorId==id)!=1||r.Generators.Any(g=>g.GeneratorId==id?g.HeatingHeatKilowattHours!=0:g.DhwHeatKilowattHours!=0)))throw Hold("invalid independent accepted receipts");
            var hours=rows.Where(r=>r.PreparedHour>=initializationHours).ToArray();
            return new(service,"ISO52016_INDEPENDENT_ELECTRIC_DHW","INDEPENDENT_DIRECT_OUTLET_ACCEPTED",Array.Empty<ActualNormativePosting>(),hours.Sum(r=>r.DirectDhw!.DeliveredDhwKwh),hours.Sum(r=>r.Generators.Single(g=>g.GeneratorId==id).CarrierInputKilowattHours),"Separate electric generator identity and capacity; no inherited heating rating; physical direct outlet only; national monthly HOLD.");
        }
        if(service.Mode!="SHARED_HEATING_GENERATOR"||rows.Count==0)throw Hold("missing accepted shared receipt");
        var tank=rows.All(r=>r.Tank is not null&&r.DirectDhw is null);
        var direct=rows.All(r=>r.DirectDhw is not null&&r.Tank is null);
        if(!tank&&!direct)throw Hold("missing or competing accepted DHW receipt");
        var annual=rows.Where(r=>r.PreparedHour>=initializationHours).ToArray();
        var pipe=direct&&rows.All(r=>r.DirectDhw!.Pipe is not null);
        if(direct&&!pipe&&rows.Any(r=>r.DirectDhw!.Pipe is not null))throw Hold("potable pipe authority changed during year");
        var circulation=pipe&&rows.All(r=>r.DirectDhw!.Circulation is not null);
        if(!circulation&&rows.Any(r=>r.DirectDhw?.Circulation is not null))throw Hold("circulation authority changed during year");
        var recovery=direct&&rows.All(r=>r.DirectDhw!.Recovery is not null);
        if(!recovery&&rows.Any(r=>r.DirectDhw?.Recovery is not null))throw Hold("recovery authority changed during year");
        if(tank&&rows.All(r=>r.Tank!.Recovery is not null))return new(service,"ISO52016_CONDITIONED_TANK_OUTLET","SHARED_TANK_RECOVERED_HEAT_ACCEPTED",Array.Empty<ActualNormativePosting>(),annual.Sum(r=>r.Tank!.Result.DhwUsefulAtRequiredTemperatureKwh),null,"Signed tank heat exchange iterated with accepted heating load; ambient previous accepted zone air; no national storage mapping.");
        if(recovery)return new(service,"ISO52016_DIRECT_CONDITIONED_POTABLE_TAP","SHARED_DIRECT_RECOVERED_HEAT_ACCEPTED",Array.Empty<ActualNormativePosting>(),annual.Sum(r=>r.DirectDhw!.DeliveredDhwKwh),null,"Explicit zone recipient; previous accepted zone air temperature; actual branch, loop and motor heat enter the zone sensible balance once. No national recovery mapping or storage recovery.");
        return new(service,tank?"ISO52016_PHYSICAL_TANK_OUTLET":circulation?"ISO52016_DIRECT_EXTERNAL_CIRCULATION_TAP":pipe?"ISO52016_DIRECT_EXTERNAL_PIPE_TAP":"ISO52016_DIRECT_GENERATOR_OUTLET",tank?"SHARED_TANK_OUTLET_ACCEPTED":circulation?"SHARED_DIRECT_EXTERNAL_CIRCULATION_ACCEPTED":pipe?"SHARED_DIRECT_EXTERNAL_PIPE_ACCEPTED":"SHARED_DIRECT_OUTLET_ACCEPTED",Array.Empty<ActualNormativePosting>(),
            annual.Sum(r=>r.Tank?.Result.DhwUsefulAtRequiredTemperatureKwh??r.DirectDhw!.DeliveredDhwKwh),null,
            circulation?"Useful energy at tap with distinct external branch and circulation loop; pump purchased electricity recorded once separately from generator. No zone heat recovery, pipe inventory or national settlement.":pipe?"Useful energy at tap, steady external once-through pipe and equivalent served volume; shared carrier owned once. No pipe inventory, circulation, recovered gains or national settlement.":"Physical useful DHW at declared outlet only; shared purchased energy is owned once by the generator ledger, not allocated to DHW. Explicit or selected daily-profile draw, no circulation, potable distribution, stratification or national settlement.");
    }

    internal static EnergyAssessmentExecution AttachMonthly(EawModel model,EnergyAssessmentExecution execution)
    {
        if(model.PhysicalDhwService is not {} service||execution.Result.Data is not {} data||data.Scenarios.Count==0)return execution;
        var receipt=Monthly(service,data.Scenarios);
        var mismatch=receipt.Status is "PHYSICAL_SERVICE_ABSENT_NORMATIVE_POSTINGS_HOLD" or "PHYSICAL_SERVICE_ABSENT_NORMATIVE_POSTINGS_UNRESOLVED";
        var entry=mismatch?EawDiagnosticsFactory.Warning(DiagnosticCodes.PhysicalDhwSettlementHold,
            "DHW is explicitly Not installed. The retained normative Actual demand and service postings are not installed-device energy. Physical DHW is zero; physical/national reconciliation remains HOLD. Ref/Zul and all normative metrics are unchanged."):
            EawDiagnosticsFactory.Info(DiagnosticCodes.DhwOwnershipReceipt,receipt.Status+"; existing normative settlement retained; no new carrier posting.");
        var diagnostics=EawDiagnosticsFactory.Build("Calculate · REF15B3 DHW ownership",execution.Diagnostics.Entries.Append(entry),execution.Diagnostics.Provenance);
        var next=data with{PhysicalDhwServiceReceipt=receipt,Diagnostics=data.Diagnostics.Append(entry).ToArray()};
        if(mismatch)next=next with {IsComplete=false,Status=data.Status=="Completed"?"Partial":data.Status,
            SourceClosure=data.SourceClosure with{IsClosed=false,Status="Open",Note=data.SourceClosure.Note+"; REF15B3 physical DHW reconciliation HOLD"}};
        return execution with{Result=execution.Result with{Data=next},Diagnostics=diagnostics};
    }
    static InvalidOperationException Hold(string message)=>new("REF15B3-DHW-HOLD: "+message);
}
