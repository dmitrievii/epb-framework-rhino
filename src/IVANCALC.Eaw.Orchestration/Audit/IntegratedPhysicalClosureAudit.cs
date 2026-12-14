using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Stage 7: non-additive, source-exact system audit. This is a validator
/// of executed physical ledgers, not a new EN 15316 solver or a legal wind credit.
/// Missing evidence is reported explicitly and never treated as zero demand.</summary>
public sealed record IntegratedPhysicalAuditResult(
    int PhysicalStorageScenarios, int DistinctStorageDevices,
    int CompleteHourlyElectricalScenarios,
    double AnnualHeatToSpaceKwh, double AnnualHeatToDhwKwh,
    double AnnualElectricalDemandKwh, double AnnualElectricalGenerationKwh,
    bool PhysicalLedgersValidated, bool NationalServiceAllocationClosed,
    IReadOnlyList<string> OutstandingSourceBlockers)
{
    public bool SharedServicePhysicalLedgerValidated {get;init;}
    public bool SharedServiceIsoFeedbackIndependentlyVerified {get;init;}
    public bool AustrianServicePostingReconciled {get;init;}
    public IReadOnlyDictionary<ClimateBasis,SharedThermalServiceLedger.Result> ThermalScenarios {get;init;}
        = new Dictionary<ClimateBasis,SharedThermalServiceLedger.Result>();
}

public static class IntegratedPhysicalClosureAudit
{
    private static void Require(bool condition, string key)
    {
        if (!condition) throw new InvalidOperationException("EN15316-STAGE7-" + key);
    }
    private static bool Near(double a, double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b) <= 1e-8*Math.Max(1, Math.Max(Math.Abs(a),Math.Abs(b)));

    public static IntegratedPhysicalAuditResult Audit(
        IReadOnlyDictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>> storage,
        IReadOnlyList<HourlyDispatchResult> electrical,
        IReadOnlyDictionary<ClimateBasis,SharedThermalServiceLedger.Plan>? thermalPlans = null)
    {
        ArgumentNullException.ThrowIfNull(storage); ArgumentNullException.ThrowIfNull(electrical);
        var observed = new List<EawUnifiedStoragePhysicalEvidence>();
        foreach(var (climate, zones) in storage)
        {
            Require(zones is not null && zones.Count>0,"STORAGE_EMPTY_CLIMATE");
            var owners=new HashSet<string>(StringComparer.Ordinal);
            foreach(var (zone, ledger) in zones!)
            {
                Require(ledger is not null && zone==ledger.ZoneId && ledger.ClimateBasis==climate,
                    "STORAGE_ZONE_OR_CLIMATE");
                ledger!.Validate();
                // A storage tank may serve multiple zones only through one shared
                // plant transaction, never through multiple independently owned tanks.
                Require(owners.Add(ledger.PhysicalStorageId), "DUPLICATE_PHYSICAL_STORAGE");
                observed.Add(ledger);
            }
        }
        if(storage.Count>0)
        {
            Require(storage.ContainsKey(ClimateBasis.Site) && storage.ContainsKey(ClimateBasis.Reference),
                "MISSING_SECOND_CLIMATE");
            var site=storage[ClimateBasis.Site];var reference=storage[ClimateBasis.Reference];
            Require(site.Keys.ToHashSet().SetEquals(reference.Keys), "CLIMATE_ZONE_ROSTER");
            foreach(var (id, a) in site)
            {
                var b=reference[id];
                Require(a.PhysicalStorageId==b.PhysicalStorageId && a.Year==b.Year &&
                    a.FrozenSourceEvidence==b.FrozenSourceEvidence, "CLIMATE_FROZEN_TOPOLOGY");
            }
        }
        var physicalByScenario=new HashSet<H5050ScenarioKind>();
        double demand=0,generation=0;
        foreach(var ledger in electrical)
        {
            if (ledger is null) throw new InvalidOperationException("EN15316-STAGE7-ELECTRICAL_NULL");
            Require(physicalByScenario.Add(ledger.Scenario) &&
                ledger.Scenario is H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.RealReferenceClimate &&
                !string.IsNullOrWhiteSpace(ledger.BusId) && ledger.DeviceMonthlyLedgerReconciled &&
                !ledger.H5050WindCreditAuthorized,"ELECTRICAL_OWNERSHIP");
            var hours=ledger.Hours;
            Require(hours is not null && (hours.Count==8760 || hours.Count==8784) &&
                ledger.Months is {Count:12},"ELECTRICAL_CALENDAR");
            var first=hours![0].UtcHourStart;
            Require(first.Kind==DateTimeKind.Utc && first.Month==1 && first.Day==1 && first.Hour==0 &&
                hours.Count==(DateTime.IsLeapYear(first.Year)?8784:8760),"ELECTRICAL_YEAR");
            double initial=ledger.InitialBatteryKilowattHours,prev=initial;
            for(int i=0;i<hours.Count;i++)
            {
                var h=hours[i];
                Require(h.UtcHourStart==first.AddHours(i),"ELECTRICAL_SEQUENCE");
                var q=new[]{h.DemandKilowattHours,h.WindKilowattHours,h.PvKilowattHours,
                    h.ChpKilowattHours,h.GridImportKilowattHours,h.GridExportKilowattHours,
                    h.BatteryChargeAcKilowattHours,h.BatteryDischargeAcKilowattHours,
                    h.BatteryLossKilowattHours,h.StoredKilowattHours,h.DirectUseKilowattHours};
                Require(q.All(x=>double.IsFinite(x)&&x>=-1e-9),"ELECTRICAL_NONNEGATIVE");
                Require(Near(h.WindKilowattHours+h.PvKilowattHours+h.ChpKilowattHours+
                    h.GridImportKilowattHours+h.BatteryDischargeAcKilowattHours,
                    h.DemandKilowattHours+h.GridExportKilowattHours+h.BatteryChargeAcKilowattHours),
                    "ELECTRICAL_HOURLY_FIRST_LAW");
                Require(Near(prev+h.BatteryChargeAcKilowattHours-h.BatteryDischargeAcKilowattHours-
                    h.BatteryLossKilowattHours,h.StoredKilowattHours), "BATTERY_HOURLY_FIRST_LAW");
                Require(!(h.BatteryChargeAcKilowattHours>1e-9 && h.BatteryDischargeAcKilowattHours>1e-9),
                    "BATTERY_SIMULTANEOUS");
                prev=h.StoredKilowattHours;
            }
            Require(Near(prev,ledger.FinalBatteryKilowattHours),"BATTERY_FINAL");
            for(int m=0;m<12;m++)
            {
                var month=ledger.Months[m];
                var group=hours.Where(h=>h.UtcHourStart.Month==m+1);
                Require(month.YearMonth==$"{first.Year}-{m+1:00}" &&
                    Near(month.Demand,group.Sum(h=>h.DemandKilowattHours)) &&
                    Near(month.Wind,group.Sum(h=>h.WindKilowattHours)) &&
                    Near(month.Pv,group.Sum(h=>h.PvKilowattHours)) &&
                    Near(month.Chp,group.Sum(h=>h.ChpKilowattHours)) &&
                    Near(month.GridImport,group.Sum(h=>h.GridImportKilowattHours)) &&
                    Near(month.GridExport,group.Sum(h=>h.GridExportKilowattHours)),
                    "ELECTRICAL_MONTHLY_FIRST_LAW");
            }
            demand+=hours.Sum(h=>h.DemandKilowattHours);
            generation+=hours.Sum(h=>h.WindKilowattHours+h.PvKilowattHours+h.ChpKilowattHours);
            if(storage.Count>0)
            {
                var basis=ledger.Scenario==H5050ScenarioKind.RealSiteClimate?ClimateBasis.Site:ClimateBasis.Reference;
                Require(storage[basis].Values.All(s=>s.Year==first.Year),"CROSS_DOMAIN_CALENDAR");
            }
        }
        if(electrical.Count>0)
            Require(physicalByScenario.SetEquals(new[]{H5050ScenarioKind.RealSiteClimate,H5050ScenarioKind.RealReferenceClimate}),
                "ELECTRICAL_CLIMATE_PAIR");
        var thermalResults=new Dictionary<ClimateBasis,SharedThermalServiceLedger.Result>();
        var thermalClosed=false;
        var isoClosed=false;
        if(thermalPlans is { Count: > 0 })
        {
            Require(thermalPlans.Count==2 &&
                thermalPlans.ContainsKey(ClimateBasis.Site) &&
                thermalPlans.ContainsKey(ClimateBasis.Reference),"THERMAL_CLIMATE_PAIR");
            var results=thermalResults;
            foreach(var (basis,plan) in thermalPlans)
            {
                if(plan is null)throw new InvalidOperationException("EN15316-STAGE7-THERMAL_CLIMATE_IDENTITY");
                Require(plan.Climate==basis,"THERMAL_CLIMATE_IDENTITY");
                storage.TryGetValue(basis,out var tanks);
                results.Add(basis,SharedThermalServiceLedger.Audit(plan,tanks));
            }
            var sitePlan=thermalPlans[ClimateBasis.Site];
            var refPlan=thermalPlans[ClimateBasis.Reference];
            Require(sitePlan.Year==refPlan.Year &&
                sitePlan.FrozenTopologyEvidence==refPlan.FrozenTopologyEvidence &&
                sitePlan.Circuits.Select(x=>(x.CircuitId,x.Service,x.TerminalZoneId,
                    x.DistributionZoneId,x.PumpId,x.PhysicalStorageId)).Distinct().OrderBy(x=>x.CircuitId)
                    .SequenceEqual(refPlan.Circuits.Select(x=>(x.CircuitId,x.Service,x.TerminalZoneId,
                    x.DistributionZoneId,x.PumpId,x.PhysicalStorageId)).Distinct().OrderBy(x=>x.CircuitId)),
                "THERMAL_FROZEN_PAIR");
            Require((sitePlan.PhysicalPumpHours is null)==(refPlan.PhysicalPumpHours is null),
                "PUMP_PHYSICAL_MODE_PAIR");
            if(sitePlan.PhysicalPumpHours is not null)
                Require(sitePlan.PhysicalPumpHours.Select(x=>(x.PumpId,x.PhysicalEvidence))
                    .Distinct().OrderBy(x=>x.PumpId)
                    .SequenceEqual(refPlan.PhysicalPumpHours!.Select(x=>(x.PumpId,x.PhysicalEvidence))
                        .Distinct().OrderBy(x=>x.PumpId)),"PUMP_FROZEN_PAIR");
            thermalClosed=true;
            isoClosed=results.Values.All(x=>x.IndependentlyVerifiedIsoFeedback);
        }
        var blockers=new List<string>();
        if(!thermalClosed)blockers.Add("HEATING_COOLING_DHW_DISTRIBUTION_EVIDENCE_ABSENT");
        else if(!isoClosed)blockers.Add("ISO_52016_INDEPENDENT_ZONE_RECEIPTS_MISSING");
        if(thermalClosed)blockers.Add("UNIFIED_EN15316_H505X_EFFECTIVE_RULE_RECONCILIATION_UNPROVEN");
        if(storage.Count==0)blockers.Add("STORAGE_EVIDENCE_ABSENT");
        if(electrical.Count==0)blockers.Add("HOURLY_ELECTRICAL_EVIDENCE_ABSENT");
        if(observed.Any(s=>s.HasMultipleHeatSources &&
            s.Months.Any(m=>m.HeatingDeliveredKwh>1e-9) &&
            s.Months.Any(m=>m.DhwDeliveredKwh>1e-9)))
            blockers.Add("SHARED_HEATING_DHW_CARRIER_ALLOCATION_UNPROVEN");
        if(electrical.Count>0)
        {
            blockers.Add("AUSTRIAN_WIND_H5050_CREDIT_NOT_AUTHORIZED");
            blockers.Add("PV_CHP_NATIVE_DEVICE_LINEAGE_NOT_AUTHENTICATED");
        }
        blockers.Add("NATIVE_WINDOWS_RHINO8_ACCEPTANCE_NOT_EXECUTED");
        // Sum SITE only. REFERENCE is an alternative climate simulation, not
        // physically additive annual energy to the real building.
        var siteHeat=observed.Where(s=>s.ClimateBasis==ClimateBasis.Site).ToArray();
        var siteElectrical=electrical.Where(s=>s.Scenario==H5050ScenarioKind.RealSiteClimate).ToArray();
        return new(observed.Count,siteHeat.Select(s=>s.PhysicalStorageId).Distinct().Count(),electrical.Count,
            siteHeat.Sum(s=>s.Months.Sum(m=>m.HeatingDeliveredKwh)),
            siteHeat.Sum(s=>s.Months.Sum(m=>m.DhwDeliveredKwh)),
            siteElectrical.Sum(s=>s.Hours.Sum(h=>h.DemandKilowattHours)),
            siteElectrical.Sum(s=>s.Hours.Sum(h=>h.WindKilowattHours+h.PvKilowattHours+h.ChpKilowattHours)),
            storage.Count>0 && electrical.Count>0,
            false,blockers.AsReadOnly())
        {
            SharedServicePhysicalLedgerValidated=thermalClosed,
            SharedServiceIsoFeedbackIndependentlyVerified=isoClosed,
            AustrianServicePostingReconciled=false,
            ThermalScenarios=thermalResults
        };
    }
}
