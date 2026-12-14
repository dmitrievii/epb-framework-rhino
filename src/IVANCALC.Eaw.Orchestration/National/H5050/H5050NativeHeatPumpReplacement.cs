using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Evidence-limited SAME-SCENARIO source candidate from already-dispatched hourly heat,
/// product-backed compressor electricity and (if bivalent) independently audited boiler fuel.
/// It is NOT an additional H5056 energy input and is never applied to reference scenarios.</summary>
public sealed record H5050NativeHeatPumpCandidate(
    H5050ScenarioKind Scenario, string SystemId, string HeatPumpGeneratorId,
    string? BackupGeneratorId, string ZoneId, H5050EnergyCarrier? BackupCarrier,
    MonthlyValues<EnergyKWh> HeatPumpUsefulKwh,
    MonthlyValues<EnergyKWh> BackupUsefulKwh,
    MonthlyValues<EnergyKWh> CompressorElectricityKwh,
    MonthlyValues<EnergyKWh> SourceExtractionKwh,
    MonthlyValues<EnergyKWh> BackupFuelKwh,
    MonthlyValues<EnergyKWh> GenerationAuxiliaryElectricityKwh,
    string Source);

/// <summary>Atomic replacement of existing, source-exact H5056 generation-carrier rows.
/// One HP and at most one backup, one zone, no DHW and no inferred allocations.
/// No additional carrier row, generator, system, compressor or auxiliary is created.
/// Source-open cases raise EN4-6B4-1xx for the materializer's explicit HOLD.</summary>
public static class H5050NativeHeatPumpReplacement
{
    private static void Require(bool condition, string code, string reason)
    {
        if (!condition) throw new InvalidOperationException($"EN4-6B4-{code}: {reason}");
    }
    private static bool Close(double a, double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b) <= 1e-7*Math.Max(1, Math.Max(Math.Abs(a),Math.Abs(b)));
    private static bool AllClose(MonthlyValues<EnergyKWh> a, MonthlyValues<EnergyKWh> b) =>
        Enumerable.Range(0,12).All(i=>Close(a[i],b[i]));

    public static H5050EnergyCarrierLedger Apply(H5050EnergyCarrierLedger ledger,
        IReadOnlyList<H5056ZoneHeatingDhwSystemResult> zones,
        IReadOnlyList<H5050NativeHeatPumpCandidate>? candidates,H5050ScenarioKind scenario)
    {
        if (candidates is null || candidates.Count==0) return ledger;
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(zones);
        var selected=candidates.Where(x=>x.Scenario==scenario).ToArray();
        if (selected.Length==0) return ledger;
        Require(selected.GroupBy(x=>x.ZoneId,StringComparer.Ordinal).All(g=>g.Count()==1),"100",
            "overlapping heat-pump ownership of the same H5056 zone");
        Require(selected.GroupBy(x=>(x.SystemId,x.HeatPumpGeneratorId)).All(g=>g.Count()==1),"101",
            "duplicate physical heat-pump identity");
        Require(selected.Select(x=>x.BackupGeneratorId).Where(x=>x is not null).Distinct().Count()==
            selected.Count(x=>x.BackupGeneratorId is not null),"102","backup generator shared without H5056 zone allocation");
        var rows=ledger.Flows.ToList();
        var used=new HashSet<int>();
        // Backward-compatible explicit single-zone H5056 carrier rows were
        // authored before the zone lineage field existed. Never permit this
        // legacy fallback with multiple zones or mixed explicit/blank zones.
        var legacySingleZone=zones.Count==1 && selected.Length==1 &&
            rows.All(r=>string.IsNullOrWhiteSpace(r.NativeSourceZoneId));
        foreach(var c in selected)
        {
            Require(c.Scenario==H5050ScenarioKind.RealSiteClimate &&
                c.Source.StartsWith("EN15316-4-2:PHYSICAL_VERIFIED:",StringComparison.Ordinal) &&
                !string.IsNullOrWhiteSpace(c.SystemId) && !string.IsNullOrWhiteSpace(c.HeatPumpGeneratorId) &&
                !string.IsNullOrWhiteSpace(c.ZoneId),"103","only verified real-site source candidates are admissible");
            var bivalent=c.BackupGeneratorId is not null;
            Require(!bivalent || (!string.IsNullOrWhiteSpace(c.BackupGeneratorId) &&
                c.BackupGeneratorId!=c.HeatPumpGeneratorId && c.BackupCarrier is
                    (H5050EnergyCarrier.GaseousFossil or H5050EnergyCarrier.LiquidFossil or H5050EnergyCarrier.SolidBiogenic)),
                "104","backup ownership must be a different, supported fuel generator");
            Require(bivalent || (c.BackupCarrier is null && Close(c.BackupFuelKwh.AnnualSum,0) &&
                Close(c.BackupUsefulKwh.AnnualSum,0)),"105","unclaimed backup energy is forbidden");
            foreach(var m in Enumerable.Range(0,12))
            {
                var v=new[]{c.HeatPumpUsefulKwh[m],c.BackupUsefulKwh[m],c.CompressorElectricityKwh[m],
                    c.SourceExtractionKwh[m],c.BackupFuelKwh[m],c.GenerationAuxiliaryElectricityKwh[m]};
                Require(v.All(x=>double.IsFinite(x)&&x>=0),"106","nonnegative finite physical monthly energy required");
                Require(Close(v[0],v[2]+v[3]),"107","HP heat must equal compressor input plus source heat each month");
                // Do not apply naive fuel >= useful heat here: EN15316-4-1 condensing
                // boilers may exceed 100% efficiency on LHV, and thermal storage may
                // transfer energy across months. Stage6B4's separate audited boiler
                // first-law/monthly identity is the admissible physical evidence.
            }
            var zoneRows=zones.Where(x=>x.ZoneId.Value==c.ZoneId).ToArray();
            Require(zoneRows.Length==1,"109","unique normative H5056 zone is required");
            var zone=zoneRows[0];
            Require(zone.Readiness.NormativelyClosed && zone.CompleteHeatingEnergyDemandCalculated &&
                (zone.RequiredHeatingGeneratorInletKilowattHours is not null || zone.HeatingGeneration is not null) &&
                zone.UsefulDhwHeatDemandKilowattHours.AnnualSum<=1e-9 &&
                zone.Ledger.GenerationFinalEnergyElectricityDhw.AnnualSum<=1e-9 &&
                zone.Ledger.GenerationFinalEnergyGaseousDhw.AnnualSum<=1e-9 &&
                zone.Ledger.GenerationFinalEnergySolidBiogenicDhw.AnnualSum<=1e-9 &&
                zone.Ledger.GenerationFinalEnergyLiquidFossilDhw.AnnualSum<=1e-9,
                "110","H5056 heating source must be closed, with DHW independently excluded");
            Require(Enumerable.Range(0,12).All(m=>Close(
                (zone.RequiredHeatingGeneratorInletKilowattHours ?? zone.HeatingGeneration!.RequiredHeatingEnergy)[m],
                c.HeatPumpUsefulKwh[m]+c.BackupUsefulKwh[m])),
                "111","same-scenario H5056 monthly generator inlet differs from committed HP+backup heat");
            Require(zone.AuxiliaryEnergy is null ||
                Enumerable.Range(0,12).All(m=>Close(zone.AuxiliaryEnergy.HeatPumpAuxiliary[m],0)),
                "121","legacy H5056 heat-pump auxiliary is separate from HEATING_GENERATION; physical source replacement would double-count it");
            // This route requires H5056's explicit per-carrier generation decomposition.
            // Mixed-preset useful-energy proxy splits, fallback electricity and external electric loads
            // are NOT admissible as generator-component evidence.
            var sourcePrefix="ÖNORM H 5056-1:2025-10 source-exact ";
            var electricity=rows.Select((r,i)=>(r,i)).Where(x=>x.r.Use==H5050EnergyUse.SpaceHeating &&
                x.r.Carrier==H5050EnergyCarrier.Electricity && !x.r.IsExport &&
                x.r.SourceId.StartsWith(sourcePrefix,StringComparison.Ordinal) &&
                (x.r.NativeSourceZoneId==c.ZoneId || (legacySingleZone && string.IsNullOrWhiteSpace(x.r.NativeSourceZoneId)))).ToArray();
            Require(electricity.Length==1 && used.Add(electricity[0].i) &&
                AllClose(electricity[0].r.EnergyKilowattHours,zone.Ledger.GenerationFinalEnergyElectricityHeating) &&
                electricity[0].r.NativeGeneratorComponents.Count==0,
                "112","one unclaimed explicit H5056 electric generator row required");
            var (electricRow,ei)=electricity[0];
            (H5050MonthlyEnergyFlow row,int index)? fuelRow=null;
            if(bivalent)
            {
                var candidate=rows.Select((r,i)=>(r,i)).Where(x=>x.r.Use==H5050EnergyUse.SpaceHeating &&
                    x.r.Carrier==c.BackupCarrier && !x.r.IsExport &&
                    x.r.SourceId.StartsWith(sourcePrefix,StringComparison.Ordinal) &&
                (x.r.NativeSourceZoneId==c.ZoneId || (legacySingleZone && string.IsNullOrWhiteSpace(x.r.NativeSourceZoneId)))).ToArray();
                Require(candidate.Length==1 && used.Add(candidate[0].i) &&
                    candidate[0].r.NativeGeneratorComponents.Count==0,"113",
                    "one unclaimed explicit H5056 backup carrier row required");
                var nativeFuel=c.BackupCarrier switch {
                    H5050EnergyCarrier.GaseousFossil => zone.Ledger.GenerationFinalEnergyGaseousHeating,
                    H5050EnergyCarrier.LiquidFossil => zone.Ledger.GenerationFinalEnergyLiquidFossilHeating,
                    H5050EnergyCarrier.SolidBiogenic => zone.Ledger.GenerationFinalEnergySolidBiogenicHeating,
                    _ => throw new InvalidOperationException("EN4-6B4-114: unsupported native backup carrier")
                };
                Require(AllClose(candidate[0].r.EnergyKilowattHours,nativeFuel),"115",
                    "native backup row disagrees with its H5056 carrier source");
                fuelRow=candidate[0];
            }
            // No other imported heating generator/carrier may escape attribution.
            Require(rows.Where(x=>(x.NativeSourceZoneId==c.ZoneId || (legacySingleZone && string.IsNullOrWhiteSpace(x.NativeSourceZoneId))) && x.Use==H5050EnergyUse.SpaceHeating && !x.IsExport)
                .Where(x=>x.EnergyKilowattHours.AnnualSum>1e-9)
                .All(x=>ReferenceEquals(x,electricRow) || fuelRow is { } f && ReferenceEquals(x,f.row)),
                "116","foreign heating fuel or mixed-source allocation is still present");
            rows[ei]=electricRow with {
                EnergyKilowattHours=c.CompressorElectricityKwh,
                SourceId=electricRow.SourceId+"; EN15316-4-2:PHYSICAL_VERIFIED:"+c.SystemId+"/"+c.HeatPumpGeneratorId,
                NativeGeneratorComponents=new[]{new H5050NativeGeneratorComponent(
                    $"H5056/{c.ZoneId}/HEATING/{c.SystemId}/{c.HeatPumpGeneratorId}",c.SystemId,
                    c.HeatPumpGeneratorId,c.ZoneId,H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,
                    c.CompressorElectricityKwh,c.Source,!bivalent,true)}
            };
            if(fuelRow is { } backup)
                rows[backup.index]=backup.row with {
                    EnergyKilowattHours=c.BackupFuelKwh,
                    SourceId=backup.row.SourceId+"; EN15316-4-2:VERIFIED_BIVALENT_BACKUP:"+c.SystemId+"/"+c.BackupGeneratorId,
                    NativeGeneratorComponents=new[]{new H5050NativeGeneratorComponent(
                        $"H5056/{c.ZoneId}/HEATING/{c.SystemId}/{c.BackupGeneratorId}",c.SystemId,
                        c.BackupGeneratorId!,c.ZoneId,H5050EnergyUse.SpaceHeating,c.BackupCarrier!.Value,
                        c.BackupFuelKwh,c.Source+"; EN15316-4-1 physically verified backup",false,true)}
                };
            var auxKey=$"H5056/{c.ZoneId}/HEATING_GENERATION";
            var aux=rows.Select((r,i)=>(r,i)).Where(x=>x.r.Use==H5050EnergyUse.HeatingAuxiliary &&
                x.r.Carrier==H5050EnergyCarrier.Electricity && !x.r.IsExport &&
                x.r.NativeAuxiliaryComponents.Any(a=>a.SourceComponentPath==auxKey)).ToArray();
            Require(aux.Length<=1,"117","ambiguous generation-only electrical auxiliary source component");
            if(aux.Length==0)
                Require(c.GenerationAuxiliaryElectricityKwh.AnnualSum<=1e-9,"118",
                    "generator auxiliary power exists, but its H5056 source component is unavailable");
            else
            {
                var (row,index)=aux[0];
                var components=row.NativeAuxiliaryComponents.Where(x=>x.SourceComponentPath==auxKey).ToArray();
                Require(components.Length==1,"119","generation auxiliary source component not unique");
                var old=components[0];
                var values=Enumerable.Range(0,12).Select(m=>row.EnergyKilowattHours[m]-old.MonthlyKilowattHours[m]
                    +c.GenerationAuxiliaryElectricityKwh[m]).ToArray();
                Require(values.All(x=>double.IsFinite(x)&&x>=-1e-7),"120","generation auxiliary replacement violates carrier conservation");
                var newComponents=row.NativeAuxiliaryComponents.Select(x=>x.SourceComponentPath==auxKey
                    ? x with {MonthlyKilowattHours=c.GenerationAuxiliaryElectricityKwh,
                        NormativeSource=x.NormativeSource+"; EN15316-4-2 verified generator-only auxiliary"}
                    : x).ToArray();
                var parent=new MonthlyValues<EnergyKWh>(values.Select(x=>Math.Max(0,x)));
                H5050NativeAuxiliaryProvenance.Validate(parent,newComponents);
                rows[index]=row with {EnergyKilowattHours=parent,
                    SourceId=row.SourceId+"; EN15316-4-2 verified generation auxiliary replacement",
                    NativeAuxiliaryComponents=newComponents};
            }
        }
        return new H5050EnergyCarrierLedger(rows.AsReadOnly()) {
            PhotovoltaicMaximumCoverageFraction=ledger.PhotovoltaicMaximumCoverageFraction,
            PhotovoltaicElectricalStoragePresent=ledger.PhotovoltaicElectricalStoragePresent,
            PhotovoltaicAllocationSourceClosed=ledger.PhotovoltaicAllocationSourceClosed,
            PhotovoltaicAllocationSourceNote=ledger.PhotovoltaicAllocationSourceNote
        };
    }
}
