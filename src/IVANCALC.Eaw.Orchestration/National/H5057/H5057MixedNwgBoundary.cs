using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Owner-keyed evidence at the original native RLT boundary. No source flag is promoted,
/// no calendar is applied and no energy is posted. Bridge demand/climate remain diagnostic.</summary>
public static class H5057MixedNwgBoundary
{
    public sealed record NightEvidence(string ZoneId,string VentilationId,string State,
        IReadOnlyList<double> CoolingDemand,IReadOnlyList<double> AvailableDays,IReadOnlyList<double> CalendarDays,
        H5057NightCalendarBoundary.Receipt Strict,H5057NightCalendarBoundary.ComparisonReceipt Comparison);
    public sealed record AirBranch(string ZoneId,string VentilationId,H5056AirHeatingCalculation Candidate);
    public sealed record Coil(string CircuitId,string AhuId,string GeneratorId,IReadOnlyList<string> ZoneIds,
        H5057SystemKind Kind,H5057CommonFanSettlement.Candidate? CommonFan,
        H5057CommonAirTreatmentSettlement.Candidate? CommonTreatment,IReadOnlyList<AirBranch> IndirectHeatingCandidates,
        IReadOnlyList<NightEvidence> Night,IReadOnlyList<string> Blockers);
    public sealed record Receipt(bool ClimateOverride,bool DemandOverride,IReadOnlyList<Coil> Coils)
    {
        public bool SourceInputsClosed=>false;
        public bool StatutoryAdmission=>false;
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5057MixedVvsCoupling.Receipt? CoupledVvs {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5057HistoricalValidationRecovery.Receipt? HistoricalRecovery {get;init;}
    }
    internal static bool IsDiagnosticScope(EawCalculationRequest r)
        =>r.GroupedNwgNetworkEvidence?.CommonDirectDhw is not null&&r.GroupedCanonicalGraph is not null&&
        r.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding&&r.StopAfterBuildingDemandStage==12&&
        r.RltDefinitions.Any(d=>d.SystemKind==H5057SystemKind.ConstantVolumeProcess&&d.SharedFanOwner is not null)&&
        r.RltDefinitions.Any(d=>d.SystemKind==H5057SystemKind.VariableVolumeProcess)&&
        r.ActualReferenceMethod is null&&r.ReferenceComparisonMethod is null&&r.SharedMonthlyPlan is null&&r.IndependentMonthlyPlantGroups is null&&
        r.InstalledPhysicalSelection is null&&r.InstalledCatalogInputs is null&&r.InstalledAirServiceSelection is null&&
        r.SharedHeatingPhysicalSource is null&&r.SharedHeatingInletSource is null&&r.SharedHeatingUpstreamSource is null&&
        r.CoupledNightCalendar==H5057NightCalendarMode.Disabled&&r.PreBalanceTransfers.RltAirChangeTransfers.Count==0;
    private static void Need(bool b,string msg){if(!b)throw new InvalidOperationException("EAW-HF11-RLT-OWNER: "+msg);}
    internal static Receipt Build(EawCalculationRequest request,EawOrchestrationResult run)
    {
        Need(IsDiagnosticScope(request),"mixed NWG diagnostic scope required");
        var graph=request.GroupedCanonicalGraph!;var rlt=run.H5057Rlt!;
        var bindings=H505xMonthlyGeneratorRequests.ResolveGraphConnections(graph,new[]{EawTechnicalService.AirHeating});
        var paths=bindings.Select(b=>b.Path).ToArray();
        // The existing mixed NWG scope still requires its common source. Bind it
        // to the physical graph rather than inferring a global source from the first zone.
        var common=request.HeatingDhwDefinitions.Select(d=>d.NativeGeneratorIdentity?.GeneratorId).Distinct().Single();
        Need(common is not null&&bindings.All(b=>b.Link.GeneratorId==common),"native common heating and physical AHU source mismatch");
        Need(paths.Length==request.RltDefinitions.Count&&paths.Select(p=>p.ZoneId).Distinct().Count()==paths.Length,"exact ventilation and coil roster required");
        var seen=new HashSet<VentilationId>();var coils=new List<Coil>();
        foreach(var g in paths.GroupBy(p=>p.CircuitIds.Single()).OrderBy(g=>g.Key,StringComparer.Ordinal))
        {
            var circuit=graph.Circuits.Single(c=>c.Id==g.Key);var ids=g.Select(p=>p.ZoneId.Value).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            var source=bindings.Where(b=>b.Path.CircuitIds.Single()==g.Key).Select(b=>(b.Link.OwnerId,b.Link.GeneratorId)).Distinct().Single();
            var ahu=source.OwnerId;var generator=source.GeneratorId;
            Need(circuit.ScopeReferenceId==ahu,"circuit and AHU owner mismatch");
            var key="RLT:AHU:"+Uri.EscapeDataString(ahu);
            var rows=g.Select(p=>{
                var v=request.Project.VentilationDefinitions.Single(v=>v.ZoneIds.Count==1&&v.ZoneIds[0]==p.ZoneId);
                var d=request.RltDefinitions.Single(d=>d.VentilationId==v.Id);
                Need(seen.Add(v.Id)&& (d.SharedFanOwner is {} owner?owner.OwnerKey==key&&owner.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(ids):ids.Length==1),"ventilation owner and coil differ");
                // The canonical projection uses explicit AHU/zone IDs for all branches.
                Need(v.Id.Value=="AHU:VENT:"+Uri.EscapeDataString(ahu)+":"+Uri.EscapeDataString(p.ZoneId.Value),"ventilation identity does not match coil");
                return (V:v,D:d,Z:rlt.Zones.Single(z=>z.ZoneId==p.ZoneId&&z.VentilationId==v.Id));
            }).OrderBy(x=>x.Z.ZoneId.Value,StringComparer.Ordinal).ToArray();
            var kind=rows[0].D.SystemKind;Need(rows.All(x=>x.D.SystemKind==kind),"one process kind per owner");
            var fan=rlt.SharedFanCandidates?.SingleOrDefault(c=>c.OwnerKey==key);
            var treatment=rlt.SharedTreatmentCandidates?.SingleOrDefault(c=>c.OwnerKey==key);
            var blockers=new List<string>{"STATUTORY_FAN_AND_TREATMENT_SOURCE_OPEN","AHU_HYDRAULIC_DISTRIBUTION_SOURCE_OPEN"};
            var nights=new List<NightEvidence>();var heat=new List<AirBranch>();
            foreach(var row in rows.Where(x=>x.V.NightVentilationAvailable))
            {
                var p=rlt.OperatingPeriods.Single(x=>x.ZoneId==row.Z.ZoneId);
                Need(p.SourceInputsClosed&&p.Months.Count==12&&p.Months.All(m=>m.RltHeatingDays.HasValue),"typed night operating periods required");
                var calendar=p.Months.Select(m=>m.CalendarDays).ToArray();var available=p.Months.Select(m=>m.CalendarDays-m.RltHeatingDays!.Value).ToArray();
                var q=run.MonthlyDemand!.Zones.Single(z=>z.ZoneId==row.Z.ZoneId).CoolingDemand.ToArray();
                var strict=H5057NightCalendarBoundary.Resolve(q,available,calendar);var comparison=H5057NightCalendarBoundary.Compare(q,available,calendar);
                nights.Add(new(row.Z.ZoneId.Value,row.V.Id.Value,strict.State,q,available,calendar,strict,comparison));
                blockers.Add("NIGHT_CALENDAR_NOT_APPLIED:"+strict.State);
            }
            if(kind==H5057SystemKind.VariableVolumeProcess)blockers.Add("VVS_LOAD_DEPENDENT_FLOW_EQ23_24_OPEN");
            if(rows.Length>1&&fan is null)blockers.Add("COMMON_FAN_CANDIDATE_UNAVAILABLE");
            if(treatment is null)blockers.Add("COMMON_TREATMENT_CANDIDATE_UNAVAILABLE");
            // Reuse the native non-posting indirect-air handoff for an existing common treatment.
            // It is not a production receipt, even if all monthly sums close.
            if(fan is not null&&treatment is not null)
            {
                Need(fan.Months.Select(m=>m.Index).SequenceEqual(Enumerable.Range(0,12))&&treatment.Months.Select(m=>m.Index).SequenceEqual(Enumerable.Range(0,12)),"12 common monthly receipts required");
                var ownerReceipt=(run.AhuMonthlyHandoff??throw new InvalidOperationException("Missing physical AHU handoff")).Owners.Single(x=>x.AhuId==ahu);
                foreach(var row in rows)
                {
                    var branch=ownerReceipt.Branches.Single(b=>b.VentilationId==row.V.Id.Value);
                    if(branch.AirHeating is {} candidate)
                    {
                        Need(!candidate.SourceClosed,"unexpected statutory candidate");
                        heat.Add(new(row.Z.ZoneId.Value,row.V.Id.Value,candidate));
                    }
                    else blockers.AddRange(branch.Blockers.Where(b=>b.StartsWith("INDIRECT_HEATING_CANDIDATE_HOLD:",StringComparison.Ordinal)));
                }
                if(heat.Count!=rows.Length)heat.Clear();
            }
            coils.Add(new(g.Key,ahu,generator,ids,kind,fan,treatment,heat.AsReadOnly(),nights.AsReadOnly(),blockers.AsReadOnly()));
        }
        Need(seen.Count==request.RltDefinitions.Count,"unconsumed ventilation definition");
        return new(request.ClimateOverride is not null,request.MonthlyEnergyNeedOverride is not null,coils.AsReadOnly());
    }
}
