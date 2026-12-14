using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage 5C evidence-only boundary between the committed hourly physical ledger and the
/// independently calculated H5050 monthly carrier ledger. It NEVER adds physical joules
/// to an H5050 carrier row or changes any national calculation. Device-level equivalence
/// requires an explicit immutable identity mapping AND a single-device source token in
/// the original national row. Aggregate H5050 service labels are not device evidence.
/// </summary>
public static class UnifiedH505xEnergyOwnershipRuntime
{
    public const string Boundary = "STAGE5C_SINGLE_SOURCE_EVIDENCE_NONADDITIVE; NO_H505X_REPOST; H505X_BASELINE_THERMAL_BASIS_INDEPENDENT";

    public sealed record DeviceEvidence(string ScenarioId,string DeviceId,string PhysicalOwner,
        H5050EnergyUse NormativeUse,string CarrierPath, double PhysicalAnnualKwh,
        double NormativeAnnualKwh, IReadOnlyList<double> PhysicalMonthlyKwh,
        IReadOnlyList<double> NormativeMonthlyKwh, string EvidenceSource);

    public sealed record ThermalEvidence(string AssetId, string Owner, string Receiver,
        double AnnualKwh, double FullAxisKwh, string AccountingBoundary);

    public sealed record ScenarioAudit(string ScenarioId, string Status,
        IReadOnlyList<DeviceEvidence> ProvenDevices,
        IReadOnlyList<string> UnresolvedPhysicalDeviceIds,
        IReadOnlyList<string> UnattributedNationalAuxiliaryRowPaths,
        double NationalAuxiliaryAggregateKwh,
        double ProvenDeviceElectricityKwh,
        bool NationalThermalBasisIdenticalToPhysical,
        string Explanation);

    public sealed record Result(string Status, IReadOnlyList<ScenarioAudit> Scenarios,
        IReadOnlyList<string> PhysicalDeviceIds, double PhysicalAnnualAuxiliaryKwh,
        double PhysicalPipeHeatToConditionedKwh, double PhysicalPumpHeatToConditionedKwh,
        double MaximumPhysicalPlantFirstLawResidualKwh, bool NoAdditionalNationalPosting,
        string Boundary)
    {
        /// <summary>Once-only, source-owned pipe/pump thermal transfers, partitioned by sink.
        /// Annual excludes ISO warm-up; full-axis values include warm-up for ISO input audit.</summary>
        public IReadOnlyList<ThermalEvidence> ThermalTransfers { get; init; }=Array.Empty<ThermalEvidence>();
        public double AnnualConditionedSystemGainsKwh => ThermalTransfers
            .Where(x=>x.Receiver=="CONDITIONED_ROOM").Sum(x=>x.AnnualKwh);
    }

    private static void Require(bool ok,string id,string message)
    {
        if(!ok)throw new InvalidOperationException($"EN3-5C-{id}: {message}");
    }
    private static bool Close(double a,double b) => double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static bool AuxiliaryUse(H5050EnergyUse x) => x is
        H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.Ventilation or H5050EnergyUse.OperationalElectricity;

    public static Result Audit(
        EawIso52016HourlyMaterialization materialization,
        En15316Part2PhysicalCalculateRuntime.Projection? physical,
        IReadOnlyList<EawScenarioResultData> nationalScenarios,
        IReadOnlyList<EawCDeviceH5050Binding> frozenBindings,
        bool nationalUsesPhysicalHeatNeed=false)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(nationalScenarios);
        ArgumentNullException.ThrowIfNull(frozenBindings);
        Require(!nationalUsesPhysicalHeatNeed||physical is not null,"040",
            "national physical-heat-need status requires actual coupled ISO thermal result");
        Require(materialization.InputsByZoneId.Count>0,"001","ISO time axis is missing");
        var axis=materialization.InputsByZoneId.Values.First();
        int start=axis.InitializationHours, count=axis.AnnualHours;
        Require(start>=0 && count>0 && materialization.PreparedWeatherSamples.Count>=start+count,"002",
            "annual calendar cannot be resolved from the source weather axis");
        Require(frozenBindings.All(b=>b is not null),"003","null source identity binding");
        foreach(var b in frozenBindings) b.Validate();
        Require(frozenBindings.Select(b=>(b.ScenarioId,b.DeviceId)).Distinct().Count()==frozenBindings.Count,
            "004","a physical device has multiple national owners within one scenario");
        Require(frozenBindings.Select(b=>(b.ScenarioId,b.NormativeRowPath)).Distinct().Count()==frozenBindings.Count,
            "005","multiple physical devices claim one normative carrier row");
        var devices=physical?.Building.Devices.OrderBy(x=>x.DeviceId,StringComparer.Ordinal).ToArray()
            ?? Array.Empty<En15316Part2BuildingLedger.DeviceTotal>();
        Require(devices.Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).Count()==devices.Length,
            "006","hourly physical device IDs are not unique");
        foreach(var d in devices)
        {
            Require(d.HourlyKwh.Count==count && d.HourlyKwh.All(x=>double.IsFinite(x)&&x>=0),
                "007","hourly physical device energy must be nonnegative on annual reporting axis");
            Require(Close(d.HourlyKwh.Sum(),d.TotalKwh),"008","annual physical energy and device hourly series differ");
        }
        double residual=0;
        if(physical?.SourceChain is { } source)
        {
            foreach(var plant in source.Plants)
                foreach(var hour in plant.Hours)
                {
                    Require(double.IsFinite(hour.FirstLawResidualKwh),"009","nonfinite physical source energy residual");
                    residual=Math.Max(residual,Math.Abs(hour.FirstLawResidualKwh));
                    Require(Math.Abs(hour.FirstLawResidualKwh)<=1e-5,"010","source first law does not close");
                }
            if(physical.DistributionThermalFeedback is { } feedback)
            {
                Require(Math.Abs(feedback.PipeAndPumpEnergyResidualKwh)<=1e-7,
                    "011","pipe and pump heat is not a conserved partition");
                var physicalPumps=source.Plants.Where(x=>x.PumpDeviceId is not null).ToArray();
                Require(physicalPumps.All(p=>devices.Count(d=>d.DeviceId==p.PumpDeviceId && d.Owner=="DISTRIBUTION")==1),
                    "012","a physical pump has no unique distribution electricity owner");
                var yearPump=physicalPumps.Sum(p=>p.AnnualPumpElectricityKwh(start));
                Require(Close(yearPump,physicalPumps.Sum(p=>devices.Single(d=>d.DeviceId==p.PumpDeviceId).TotalKwh)),
                    "013","committed pump electric energy differs from unique physical ledger");
            }
        }
        var thermalTransfers=new List<ThermalEvidence>();
        if(physical?.SourceChain is { } chain && physical.DistributionThermalFeedback is { } feedback5B)
        {
            var uniquePipeOwners=new HashSet<string>(StringComparer.Ordinal);
            var uniquePumpOwners=new HashSet<string>(StringComparer.Ordinal);
            foreach(var plant in chain.Plants)
            {
                if(plant.PipeThermalHours is null || plant.PumpThermalAudits is null)continue;
                Require(plant.PipeThermalHours.Count==count+start &&
                    plant.PumpThermalAudits.Count==count+start,"026","physical thermal transfer axis incomplete");
                foreach(var group in plant.PipeThermalHours.SelectMany((hour,i)=>
                    hour.Sections.Select(section=>(i,section))).GroupBy(x=>x.section.Id,StringComparer.Ordinal))
                {
                    Require(uniquePipeOwners.Add(group.Key) && group.Count()==count+start,
                        "027","each pipe section must have one physical owner and one entry per hour");
                    foreach(var receiver in new[]{"CONDITIONED_ROOM","EXTERNAL"})
                    {
                        double Heat((int i,En15316Part3PhysicalRuntime.PipeResult section) x)=>
                            receiver=="CONDITIONED_ROOM" ? x.section.HeatWaterToConditionedZoneKwh : x.section.HeatWaterToExternalKwh;
                        thermalTransfers.Add(new ThermalEvidence(group.Key,"DISTRIBUTION",receiver,
                            group.Where(x=>x.i>=start).Sum(Heat),group.Sum(Heat),"WATER_TO_PIPE_TO_SURROUNDING"));
                    }
                }
                Require(!string.IsNullOrWhiteSpace(plant.PumpDeviceId) && uniquePumpOwners.Add(plant.PumpDeviceId),
                    "028","pump heat must be assigned to exactly one physical electrical device");
                foreach(var receiver in new[]{"WATER","CONDITIONED_ROOM","EXTERNAL"})
                {
                    double Heat(En15316Part3PhysicalRuntime.PumpResult p)=>receiver switch{
                        "WATER"=>p.ToWaterKwh,"CONDITIONED_ROOM"=>p.ToConditionedZoneKwh,_=>p.ToExternalKwh};
                    thermalTransfers.Add(new ThermalEvidence(plant.PumpDeviceId!,"DISTRIBUTION",receiver,
                        plant.PumpThermalAudits.Skip(start).Sum(Heat),plant.PumpThermalAudits.Sum(Heat),
                        "SAME_ELECTRIC_PUMP_DEVICE_HEAT_PARTITION"));
                }
            }
            Require(Close(thermalTransfers.Where(x=>x.Owner=="DISTRIBUTION" &&
                     x.AccountingBoundary=="WATER_TO_PIPE_TO_SURROUNDING" &&
                     x.Receiver=="CONDITIONED_ROOM").Sum(x=>x.FullAxisKwh),
                     feedback5B.PipeHeatToConditionedKwh),"029","conditioned pipe heat differs from ISO source");
            Require(Close(thermalTransfers.Where(x=>x.AccountingBoundary=="SAME_ELECTRIC_PUMP_DEVICE_HEAT_PARTITION" &&
                     x.Receiver=="CONDITIONED_ROOM").Sum(x=>x.FullAxisKwh),
                     feedback5B.PumpHeatToConditionedKwh),"031","room pump heat differs from ISO source");
            Require(Close(thermalTransfers.Where(x=>x.AccountingBoundary=="SAME_ELECTRIC_PUMP_DEVICE_HEAT_PARTITION")
                     .Sum(x=>x.FullAxisKwh),feedback5B.PumpElectricityKwh),
                     "032","pump electricity has not been partitioned exactly once");
            double isoSystemHeat=0;
            foreach(var input in materialization.InputsByZoneId.Values)
            {
                // The original baseline has no system gains. Stage5B supplies this vector to
                // a new immutable thermal materialization; audit its actual sourced vectors.
                var id=input.Zone.ZoneId;
                if(!feedback5B.ConvectiveWattsByZone.TryGetValue(id,out var conv)||
                   !feedback5B.RadiantWattsByZone.TryGetValue(id,out var rad))
                    throw new InvalidOperationException("EN3-5C-033: missing ISO room heat source recipient");
                Require(conv.Count==start+count && rad.Count==start+count,"034","ISO room input axis mismatch");
                for(int i=0;i<conv.Count;i++)
                    isoSystemHeat+=(conv[i]+rad[i])*input.Boundary.DurationSeconds[i]/3600000d;
            }
            Require(Close(isoSystemHeat,
                    feedback5B.PipeHeatToConditionedKwh+feedback5B.PumpHeatToConditionedKwh),
                "035","ISO thermal recipient gains do not equal physical sources once");
        }
        Require(nationalScenarios.Select(x=>x.ScenarioId).Distinct(StringComparer.Ordinal).Count()==nationalScenarios.Count,
            "014","duplicate H5050 scenarios");
        if(physical is null)
            Require(frozenBindings.Count==0,"015","national identity mappings require the committed physical ledger");
        // Reuse ISO52016's already resolved calendar ownership: EPW/TMY samples can
        // be interval-END timestamps. Timestamp.Month would move midnight boundary
        // hours to the next month and could falsely certify a monthly H5050 match.
        var calendar=axis.Boundary.MonthIndexOneBased;
        Require(calendar is not null && calendar.Count==count+start &&
            calendar.All(m=>m>=1 && m<=12),"037",
            "source-resolved ISO monthly calendar is missing or invalid");
        Require(materialization.InputsByZoneId.Values.All(z=>
            z.Boundary.MonthIndexOneBased is { } c && c.SequenceEqual(calendar!)),
            "038","all zones must share identical source-resolved monthly ownership");
        var months=calendar!.Skip(start).Take(count).Select(m=>m-1).ToArray();
        var audit=new List<ScenarioAudit>();
        foreach(var scenario in nationalScenarios)
        {
            var nationalRows=scenario.CarrierLedger.ToArray();
            Require(nationalRows.Select(x=>x.Path).Distinct(StringComparer.Ordinal).Count()==nationalRows.Length,
                "016","national source row paths are not unique");
            Require(nationalRows.Where(x=>x.SourceId.StartsWith("DEVICE:",StringComparison.Ordinal))
                .GroupBy(x=>x.SourceId,StringComparer.Ordinal).All(g=>g.Count()==1),
                "036","a single DEVICE source is charged more than once by the national carrier ledger");
            var relevantRows=nationalRows.Where(r=>r.Carrier==H5050EnergyCarrier.Electricity &&
                !r.IsExport && AuxiliaryUse(r.Use)).ToArray();
            foreach(var r in relevantRows)
                Require(r.Values.Count==12 && r.Values.All(x=>double.IsFinite(x)&&x>=0),
                    "017","national monthly auxiliary energy is invalid");
            var mappings=frozenBindings.Where(x=>x.ScenarioId==scenario.ScenarioId).ToArray();
            var evidence=new List<DeviceEvidence>();
            foreach(var b in mappings)
            {
                var device=devices.SingleOrDefault(x=>x.DeviceId==b.DeviceId);
                Require(device is not null,"018","bound physical device does not exist: "+b.DeviceId);
                Require(device!.Owner==b.Owner,"019","physical owner differs from frozen national identity: "+b.DeviceId);
                var row=nationalRows.SingleOrDefault(x=>x.Path==b.NormativeRowPath);
                Require(row is not null,"020","frozen national row path is absent: "+b.NormativeRowPath);
                Require(row!.SourceId==b.NormativeRowSourceId && row.Carrier==H5050EnergyCarrier.Electricity &&
                    !row.IsExport && row.Use==b.NormativeUse && AuxiliaryUse(row.Use),
                    "021","national carrier/use/provenance is not the same immutable source row");
                // An aggregated monthly service row is not evidence of one device. The national
                // calculation must itself identify the *exclusive* physical device in source.
                Require(row.SourceId=="DEVICE:"+b.DeviceId &&
                    nationalRows.Count(x=>x.SourceId==row.SourceId)==1,
                    "022","H5050 row lacks an exclusive DEVICE:<id> provenance or repeats the same device");
                Require(row.Values.Count==12 && row.Values.All(x=>double.IsFinite(x)&&x>=0),
                    "023","national mapped monthly series must contain 12 nonnegative kWh values");
                var physicalMonths=new double[12];
                for(int i=0;i<count;i++)physicalMonths[months[i]]+=device.HourlyKwh[i];
                for(int m=0;m<12;m++)Require(Close(physicalMonths[m],row.Values[m]),
                    "024",$"same device has different physical/national electricity: {b.DeviceId} month {m+1}");
                evidence.Add(new DeviceEvidence(scenario.ScenarioId,b.DeviceId,device.Owner,b.NormativeUse,
                    b.NormativeRowPath,device.TotalKwh,row.Annual,Array.AsReadOnly(physicalMonths),
                    Array.AsReadOnly(row.Values.ToArray()),b.Source));
            }
            var proven=evidence.Select(x=>x.DeviceId).ToHashSet(StringComparer.Ordinal);
            var mappedRows=evidence.Select(x=>x.CarrierPath).ToHashSet(StringComparer.Ordinal);
            var unresolved=devices.Where(x=>!proven.Contains(x.DeviceId)).Select(x=>x.DeviceId).ToArray();
            var unmatched=relevantRows.Where(r=>!mappedRows.Contains(r.Path)).Select(r=>r.Path).ToArray();
            // Stage H national final energy is based on the baseline ISO calculation, not on
            // the source-constrained, pipe/pump-feedback physical re-solve. Never call the
            // combined result a physically consistent normative certificate.
            var all=physical is not null&&unresolved.Length==0&&unmatched.Length==0;
            string status=physical is null ? "NATIONAL_ONLY_NO_PHYSICAL_LEDGER" :
                all ? (nationalUsesPhysicalHeatNeed?
                    "DEVICE_ELECTRICITY_MATCHED_ON_PHYSICAL_HEAT_NEED_BASIS":
                    "DEVICE_ELECTRICITY_MATCHED_BUT_THERMAL_BASIS_INDEPENDENT") :
                "UNRESOLVED_DEVICE_PROVENANCE_OR_AGGREGATE_NATIONAL_ROWS";
            audit.Add(new ScenarioAudit(scenario.ScenarioId,status,Array.AsReadOnly(evidence.ToArray()),
                unresolved,unmatched,relevantRows.Sum(x=>x.Annual),evidence.Sum(x=>x.PhysicalAnnualKwh),
                nationalUsesPhysicalHeatNeed,
                nationalUsesPhysicalHeatNeed?
                    "Stage5E: H505x monthly useful thermal need was sourced from physical ISO52016 after no-unmet gate. Normative equipment methods remain monthly and non-certifying; device electricity is not re-posted.":
                    "H505x final-energy remains an independent national calculation. Matched DEVICE source rows are verification, not additional postings. ISO 52016 source-constrained feedback is not re-posted to H505x."));
        }
        Require(frozenBindings.All(x=>nationalScenarios.Any(s=>s.ScenarioId==x.ScenarioId)),
            "025","a frozen mapping refers to a national scenario that was not calculated");
        var statusOverall=nationalScenarios.Count==0 ? (physical is null?"NO_PHYSICAL_OR_NATIONAL_LEDGER":"PHYSICAL_ONLY_NO_H505X") :
            audit.All(x=>x.Status is "DEVICE_ELECTRICITY_MATCHED_BUT_THERMAL_BASIS_INDEPENDENT" or "DEVICE_ELECTRICITY_MATCHED_ON_PHYSICAL_HEAT_NEED_BASIS")?
                "DEVICE_ELECTRICITY_MATCHED_H505X_THERMAL_REBASE_REQUIRED":"H505X_IDENTITIES_UNRESOLVED_NO_POSTING";
        return new Result(statusOverall,Array.AsReadOnly(audit.ToArray()),
            devices.Select(x=>x.DeviceId).ToArray(),devices.Sum(x=>x.TotalKwh),
            physical?.DistributionThermalFeedback?.PipeHeatToConditionedKwh??0,
            physical?.DistributionThermalFeedback?.PumpHeatToConditionedKwh??0,
            residual,true,nationalUsesPhysicalHeatNeed?
                "STAGE5C_SINGLE_SOURCE_NONADDITIVE; STAGE5E_PHYSICAL_USEFUL_HEAT_NEED_BRIDGE_NON_CERTIFYING":Boundary)
            { ThermalTransfers=Array.AsReadOnly(thermalTransfers.ToArray()) };
    }
}
