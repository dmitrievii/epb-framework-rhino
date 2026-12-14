using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// WP21 R1 Stage B: an independently recomputed post-commit reconciliation for
/// physically executed, generator-specific HP and boiler carrier input. It reads
/// the ORIGINAL H5050 rows returned by the national runtime and never adds an
/// energy entry or changes EN15316/H505x source precedence. Unqualified pumps,
/// lighting and non-posted generators are explicit HOLDs, not implicit zeros.
/// </summary>
public static class NationalReadback
{
    public sealed record Receipt(string Family, string PhysicalDeviceId, string ScenarioId,
        H5050EnergyCarrier Carrier, H5050EnergyUse Use,
        double PhysicalAnnualKwh, double NationalAnnualKwh, string NationalRowPath);

    public sealed record Proof(string Status, int AnnualHours,
        IReadOnlyList<Receipt> VerifiedReceipts, IReadOnlyList<string> Holds,
        double CertifiedGenerationElectricityKwh, double CertifiedGeneratorFuelKwh,
        bool PumpsCertified, bool LightingCertified, bool WholeAcCertified)
    {
        // These are READ-BACK values from the existing national carrier ledger;
        // they are not another AC posting or proof of source completeness.
        public double OriginalH5050RealSiteAcKwh {get;init;}
        public bool NationalCarrierMonthAxisValid {get;init;}
    }

    private static void Require(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException("WP21-R1-STAGEB-POSTCOMMIT-HOLD:"+detail);
    }
    private static bool Close(double a, double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    private static double[] Monthly(int[] annualMonths, IReadOnlyList<double> accepted)
    {
        Require(annualMonths.Length==accepted.Count,"SOURCE_HOUR_COUNT");
        var result=new double[12];
        for (int i=0;i<annualMonths.Length;i++)
        {
            Require(annualMonths[i] is >=1 and <=12 && double.IsFinite(accepted[i]) &&
                accepted[i]>=0,"INVALID_SOURCE_MONTH_OR_ENERGY");
            result[annualMonths[i]-1]+=accepted[i];
        }
        return result;
    }

    private static void CheckExactGeneratorRow(EawCarrierLedgerRowData row,
        string systemId, string generatorId, string zoneId,
        H5050EnergyCarrier carrier, H5050EnergyUse use, double[] sourceMonths)
    {
        Require(row.Carrier==carrier && row.Use==use && !row.IsExport &&
            row.Values.Count==12 && row.NativeGeneratorComponents.Count==1 &&
            row.NativeGeneratorComponents[0].SystemId==systemId &&
            row.NativeGeneratorComponents[0].GeneratorId==generatorId &&
            row.NativeGeneratorComponents[0].ZoneId==zoneId &&
            row.NativeGeneratorComponents[0].Carrier==carrier &&
            row.NativeGeneratorComponents[0].Service==use &&
            row.NativeGeneratorComponents[0].H5056NormativeSourceClosed &&
            Enumerable.Range(0,12).All(m=>Close(row.Values[m],sourceMonths[m]) &&
                Close(row.NativeGeneratorComponents[0].MonthlyKilowattHours[m],sourceMonths[m])),
            "GENERATOR_MONTHLY_OR_IDENTITY_MISMATCH");
    }

    /// <summary>Independent unit-testable physical hour -> ACTUAL native-row
    /// primitive. The production Stage-H post-commit path uses this same check.</summary>
    public static Receipt VerifyGeneratorHourToNationalRow(string family,
        string scenarioId, string systemId, string generatorId,string zoneId,
        H5050EnergyCarrier carrier,H5050EnergyUse use,
        IReadOnlyList<int> annualMonths,IReadOnlyList<double> actualPhysicalHours,
        EawCarrierLedgerRowData originalNationalRow)
    {
        ArgumentNullException.ThrowIfNull(annualMonths);
        ArgumentNullException.ThrowIfNull(actualPhysicalHours);
        ArgumentNullException.ThrowIfNull(originalNationalRow);
        Require(annualMonths.Count is 8760 or 8784,"SOURCE_HOUR_COUNT");
        var monthly=Monthly(annualMonths.ToArray(),actualPhysicalHours);
        CheckExactGeneratorRow(originalNationalRow,systemId,generatorId,zoneId,
            carrier,use,monthly);
        return new(family,generatorId,scenarioId,carrier,use,
            monthly.Sum(),originalNationalRow.Annual,originalNationalRow.Path);
    }

    private static EawCarrierLedgerRowData FindGeneratorRow(
        EawScenarioResultData scenario, string tag, string systemId, string generatorId,
        string zoneId, H5050EnergyCarrier carrier, H5050EnergyUse use,
        double[] physicalMonth, HashSet<string> claimedPaths)
    {
        var rows=scenario.CarrierLedger.Where(r=>!r.IsExport && r.Carrier==carrier &&
            r.Use==use && r.SourceId.Contains(tag,StringComparison.Ordinal) &&
            r.NativeGeneratorComponents.Any(c=>c.SystemId==systemId &&
                c.GeneratorId==generatorId && c.ZoneId==zoneId)).ToArray();
        Require(rows.Length==1,"MISSING_OR_DUPLICATE_NATIVE_GENERATOR_ROW:"+tag);
        var row=rows[0];
        Require(claimedPaths.Add(scenario.ScenarioId+"|"+row.Path),
            "NATIONAL_ROW_CLAIMED_TWICE:"+row.Path);
        CheckExactGeneratorRow(row,systemId,generatorId,zoneId,carrier,use,physicalMonth);
        Require(!scenario.CarrierLedger.Any(r=>!ReferenceEquals(r,row) &&
            r.NativeGeneratorComponents.Any(c=>c.SystemId==systemId &&
                c.GeneratorId==generatorId && c.ZoneId==zoneId)),
            "GENERATOR_REPOSTED_IN_ANOTHER_ROW:"+tag);
        return row;
    }

    private static void CheckGenerationAuxiliary(EawScenarioResultData scenario,
        string zoneId, double[] expected, string tag)
    {
        var key=$"H5056/{zoneId}/HEATING_GENERATION";
        var rows=scenario.CarrierLedger.Where(r=>!r.IsExport &&
            r.Carrier==H5050EnergyCarrier.Electricity &&
            r.Use==H5050EnergyUse.HeatingAuxiliary &&
            r.NativeAuxiliaryComponents.Any(c=>c.SourceComponentPath==key)).ToArray();
        // No invented zero auxiliary: absence can only be accepted if 8760 source hours
        // establish that physical generator auxiliary is exactly zero.
        if(rows.Length==0)
        {
            Require(expected.All(v=>Close(v,0)),"UNPOSTED_GENERATION_AUXILIARY:"+tag);
            return;
        }
        Require(rows.Length==1 && rows[0].Values.Count==12,"DUPLICATE_GENERATION_AUXILIARY:"+tag);
        var components=rows[0].NativeAuxiliaryComponents.Where(c=>c.SourceComponentPath==key).ToArray();
        Require(components.Length==1 && components[0].Owner=="GENERATION" &&
            Enumerable.Range(0,12).All(m=>Close(expected[m],components[0].MonthlyKilowattHours[m])),
            "GENERATION_AUXILIARY_HOUR_TO_H5050_MISMATCH:"+tag);
    }

    /// <summary>Validate accepted pump-device and native desk-lux electricity
    /// against the original monthly carrier ledger where source-bound mappings
    /// exist. A lighting-zone aggregate is NOT a luminaire/device proof.</summary>
    public static Proof VerifyAuxiliariesAndLighting(Proof generation,
        EawIso52016HourlyMaterialization materialization,
        EawBuildingSystems? systems,
        En15316Part2PhysicalCalculateRuntime.Projection? emitted,
        IReadOnlyList<IReadOnlyDictionary<string,EawIso52016GlobalNativeControls.LightingHour>>?
            acceptedLighting,
        IReadOnlyList<EawScenarioResultData> actualNationalScenarios)
    {
        ArgumentNullException.ThrowIfNull(generation);
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(actualNationalScenarios);
        var proof=actualNationalScenarios.SingleOrDefault(s=>s.CoreScenario==H5050ScenarioKind.RealSiteClimate);
        if(proof is null)return generation;
        Require(proof.CarrierLedger.All(r=>r.Values.Count==12 &&
            r.Values.All(v=>double.IsFinite(v) && v>=0)),
            "NATIONAL_CARRIER_12_MONTHS_INVALID");
        Require(proof.CarrierLedger.Select(r=>r.Path).Distinct(StringComparer.Ordinal)
            .Count()==proof.CarrierLedger.Count,"DUPLICATE_NATIONAL_CARRIER_ROW_PATH");
        var existingAc=proof.CarrierLedger.Where(r=>!r.IsExport &&
            r.Carrier==H5050EnergyCarrier.Electricity).Sum(r=>r.Annual);
        var source=materialization.InputsByZoneId.Values.First();
        int initial=source.InitializationHours, n=source.AnnualHours;
        var months=source.Boundary.MonthIndexOneBased?.Skip(initial).Take(n).ToArray();
        Require(months is not null && months.Length==n && n is 8760 or 8784,
            "ADDITIONAL_SOURCE_CALENDAR");
        var entries=generation.VerifiedReceipts.ToList();
        var holds=generation.Holds.Where(x=>!x.StartsWith("PUMPS:",StringComparison.Ordinal) &&
            !x.StartsWith("LIGHTING:",StringComparison.Ordinal)).ToList();
        bool pumpCert=false, lightingCert=false;
        var pumps=emitted?.Building.Devices.Where(d=>d.Owner=="DISTRIBUTION").ToArray() ??
            Array.Empty<En15316Part2BuildingLedger.DeviceTotal>();
        var frozen=systems?.PhysicalDeviceNodes.Where(d=>d.Owner=="DISTRIBUTION").ToArray() ??
            Array.Empty<EawERealDevice>();
        if(pumps.Length>0 && frozen.Length>0 && frozen.Length==pumps.Length &&
            pumps.Select(p=>p.DeviceId).ToHashSet(StringComparer.Ordinal)
                .SetEquals(frozen.Select(f=>f.DeviceId)) &&
            frozen.All(f=>f.UnitCount==1 && f.HasNativeBinding &&
                f.ScenarioId==proof.CoreScenario.ToString()))
        {
            foreach(var pump in pumps)
            {
                var owned=frozen.Single(f=>f.DeviceId==pump.DeviceId);
                Require(pump.HourlyKwh.Count==n,"PUMP_HOUR_COUNT:"+pump.DeviceId);
                var actual=Monthly(months!,pump.HourlyKwh);
                Require(Close(pump.TotalKwh,actual.Sum()),"PUMP_ANNUAL_SOURCE:"+pump.DeviceId);
                var matches=proof.CarrierLedger.SelectMany(row=>row.NativeAuxiliaryComponents
                    .Select(component=>(row,component))).Where(x=>
                        x.component.Owner=="DISTRIBUTION" &&
                        x.component.PhysicalDeviceId==pump.DeviceId &&
                        x.component.SourceComponentPath==owned.NormativeComponentPath).ToArray();
                Require(matches.Length==1,"PUMP_NATIVE_COMPONENT_MISSING_OR_DUPLICATE:"+pump.DeviceId);
                var (carrier,component)=matches[0];
                Require(!carrier.IsExport && carrier.Carrier==H5050EnergyCarrier.Electricity &&
                    carrier.Use==H5050EnergyUse.HeatingAuxiliary &&
                    component.IsSingleDeviceVerified &&
                    Enumerable.Range(0,12).All(m=>Close(component.MonthlyKilowattHours[m],actual[m])),
                    "PUMP_H5050_MONTHLY_OR_OWNER_MISMATCH:"+pump.DeviceId);
                Require(!proof.CarrierLedger.Any(row=>!ReferenceEquals(row,carrier) &&
                    row.NativeAuxiliaryComponents.Any(c=>c.PhysicalDeviceId==pump.DeviceId)),
                    "PUMP_DOUBLE_POSTING:"+pump.DeviceId);
                entries.Add(new("DISTRIBUTION_PUMP",pump.DeviceId,proof.ScenarioId,
                    H5050EnergyCarrier.Electricity,H5050EnergyUse.HeatingAuxiliary,
                    actual.Sum(),component.MonthlyKilowattHours.AnnualSum,carrier.Path));
            }
            var extraDistribution=proof.CarrierLedger.SelectMany(r=>r.NativeAuxiliaryComponents)
                .Where(c=>c.Owner=="DISTRIBUTION" &&
                    !pumps.Any(p=>p.DeviceId==c.PhysicalDeviceId)).ToArray();
            if(extraDistribution.Length==0) pumpCert=true;
            else holds.Add("PUMPS:UNATTRIBUTED_ADDITIONAL_DISTRIBUTION_AUXILIARIES");
        }
        else holds.Add(pumps.Length==0 && frozen.Length==0?
            "PUMPS:NO_ACCEPTED_PHYSICAL_DEVICE_ROSTER":
            "PUMPS:INCOMPLETE_FROZEN_DEVICE_TO_H5050_MAPPING");
        if(acceptedLighting is not null)
        {
            // A group-by-zone electricity trace is useful conservation evidence,
            // but cannot identify individual luminaires or certify H5059 rating.
            Require(acceptedLighting.Count==source.Boundary.Count,"LIGHTING_HOUR_CHRONOLOGY");
            var zones=acceptedLighting.SelectMany(h=>h.Keys).ToHashSet(StringComparer.Ordinal);
            var electric=new double[12];
            for(int h=initial;h<acceptedLighting.Count;h++)
            {
                Require(acceptedLighting[h].Keys.ToHashSet(StringComparer.Ordinal).SetEquals(zones),
                    "LIGHTING_CHANGING_ZONE_ROSTER");
                foreach(var x in acceptedLighting[h].Values)
                {
                    Require(double.IsFinite(x.EffectiveRatedInputWatts) && x.EffectiveRatedInputWatts>0 &&
                        double.IsFinite(x.ElectricPowerFraction) && x.ElectricPowerFraction>=0 &&
                        x.ElectricPowerFraction<=1,"LIGHTING_INVALID_ACCEPTED_POWER");
                    electric[months![h-initial]-1]+=x.EffectiveRatedInputWatts*x.ElectricPowerFraction*
                        source.Boundary.DurationSeconds[h]/3_600_000d;
                }
            }
            var rows=proof.CarrierLedger.Where(row=>!row.IsExport &&
                row.Carrier==H5050EnergyCarrier.Electricity &&
                row.Use==H5050EnergyUse.Lighting).ToArray();
            if(rows.Length>0 && rows.All(r=>r.Values.Count==12) &&
                Enumerable.Range(0,12).All(m=>Close(electric[m],rows.Sum(r=>r.Values[m]))))
            {
                entries.Add(new("LIGHTING_ZONE_AGGREGATE_NOT_DEVICE_CERTIFIED",
                    "GLOBAL_DESK_LUX",proof.ScenarioId,H5050EnergyCarrier.Electricity,
                    H5050EnergyUse.Lighting,electric.Sum(),rows.Sum(r=>r.Annual),
                    string.Join(";",rows.Select(r=>r.Path))));
                holds.Add("LIGHTING:MONTHLY_AGGREGATE_MATCH_ONLY_NO_LUMINAIRE_DEVICE_PROOF");
            }
            else holds.Add("LIGHTING:PHYSICAL_LUX_DIFFERS_FROM_OR_MISSING_IN_H5059_H5050");
        }
        else holds.Add("LIGHTING:NO_ACCEPTED_LUX_CONTROLLER_YEAR");
        return generation with { VerifiedReceipts=entries.AsReadOnly(), Holds=holds.AsReadOnly(),
            PumpsCertified=pumpCert, LightingCertified=lightingCert,
            WholeAcCertified=false, OriginalH5050RealSiteAcKwh=existingAc,
            NationalCarrierMonthAxisValid=true,
            Status="LIVE_GENERATION_AND_AUXILIARY_PARTITIONS_CHECKED; WHOLE_AC_HOLD" };
    }

    /// <summary>Call only after Stage-H has executed the ORIGINAL H5050 calculator;
    /// the returned proof is PARTITIONED. It does not claim a full national year
    /// when the temporary monthly bridge is still in use.</summary>
    public static Proof VerifyPostCommit(
        EawIso52016HourlyMaterialization materialization,
        En15316Part42BivalentHourlyRuntime.Result hpPhysical,
        En15316Part4BoilerPhysicalRuntime.Result boilerPhysical,
        IReadOnlyList<H5050NativeHeatPumpCandidate> hpProposals,
        IReadOnlyList<H5050NativeBoilerCandidate> boilerProposals,
        IReadOnlyList<EawScenarioResultData> actualNationalScenarios)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(hpPhysical);
        ArgumentNullException.ThrowIfNull(boilerPhysical);
        ArgumentNullException.ThrowIfNull(hpProposals);
        ArgumentNullException.ThrowIfNull(boilerProposals);
        ArgumentNullException.ThrowIfNull(actualNationalScenarios);
        var axes=materialization.InputsByZoneId.Values.ToArray();
        Require(axes.Length>0,"MISSING_ISO_SOURCE_CALENDAR");
        var first=axes[0];
        int initial=first.InitializationHours, count=first.AnnualHours;
        var calendar=first.Boundary.MonthIndexOneBased;
        Require(count is 8760 or 8784 && initial>=0 && calendar is not null &&
            calendar.Count==initial+count,"INCOMPLETE_ISO_YEAR");
        Require(axes.All(z=>z.InitializationHours==initial && z.AnnualHours==count &&
            z.Boundary.MonthIndexOneBased is { } ms && ms.SequenceEqual(calendar!)),
            "MULTIZONE_ISO_MONTH_AXIS_MISMATCH");
        var months=calendar!.Skip(initial).ToArray();
        Require(actualNationalScenarios.Select(s=>s.CoreScenario).Distinct().Count()==actualNationalScenarios.Count,
            "DUPLICATE_NATIONAL_SCENARIO");
        var output=new List<Receipt>();
        var holds=new List<string>();
        var claimed=new HashSet<string>(StringComparer.Ordinal);
        var hpPlantIds=hpPhysical.Plants.Select(p=>p.SystemId+"/"+p.HeatPumpGeneratorId).ToArray();
        var boilerPlantIds=boilerPhysical.Plants.Select(p=>p.SystemId+"/"+p.GeneratorId).ToArray();
        Require(hpPlantIds.Distinct(StringComparer.Ordinal).Count()==hpPlantIds.Length &&
            boilerPlantIds.Distinct(StringComparer.Ordinal).Count()==boilerPlantIds.Length,
            "DUPLICATE_PHYSICAL_GENERATOR");
        foreach(var physical in hpPhysical.Plants)
        {
            var identity=physical.SystemId+"/"+physical.HeatPumpGeneratorId;
            var proposals=hpProposals.Where(p=>p.SystemId==physical.SystemId &&
                p.HeatPumpGeneratorId==physical.HeatPumpGeneratorId).ToArray();
            if(proposals.Length==0) { holds.Add("HP:"+identity+":NOT_NATIONALLY_ADMITTED");continue; }
            Require(proposals.Length==1 && physical.Status=="COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY" &&
                physical.Hours.Count==count && physical.Hours.Select((h,i)=>h.Index==i).All(x=>x),
                "HP_SOURCE_CHRONOLOGY:"+identity);
            var c=proposals[0];
            Require(c.Scenario==H5050ScenarioKind.RealSiteClimate,
                "HP_SOURCE_SCENARIO_NOT_REAL_SITE:"+identity);
            var scenario=actualNationalScenarios.SingleOrDefault(s=>s.CoreScenario==c.Scenario);
            Require(scenario is not null,"HP_NATIONAL_SCENARIO_ABSENT:"+identity);
            var compressor=Monthly(months,physical.Hours.Select(h=>h.HeatPumpCompressorElectricityKwh ??
                double.NaN).ToArray());
            var aux=Monthly(months,physical.Hours.Select(h=>h.HeatPumpAuxiliaryElectricityKwh ??
                double.NaN).ToArray());
            var source=Monthly(months,physical.Hours.Select(h=>h.HeatPumpSourceHeatKwh ??
                double.NaN).ToArray());
            var heat=Monthly(months,physical.Hours.Select(h=>h.HeatPumpHeatKwh).ToArray());
            Require(Enumerable.Range(0,12).All(i=>Close(compressor[i],c.CompressorElectricityKwh[i]) &&
                (c.BackupGeneratorId is not null || Close(aux[i],c.GenerationAuxiliaryElectricityKwh[i])) &&
                Close(source[i],c.SourceExtractionKwh[i]) && Close(heat[i],c.HeatPumpUsefulKwh[i]) &&
                Close(heat[i],source[i]+compressor[i])),
                "HP_PROPOSAL_NOT_FROM_ACCEPTED_HOURS:"+identity);
            var row=FindGeneratorRow(scenario!,"EN15316-4-2:PHYSICAL_VERIFIED:",c.SystemId,
                c.HeatPumpGeneratorId,c.ZoneId,H5050EnergyCarrier.Electricity,
                H5050EnergyUse.SpaceHeating,compressor,claimed);
            if(c.BackupGeneratorId is null)
                CheckGenerationAuxiliary(scenario!,c.ZoneId,aux,identity);
            else
            {
                // A bivalent plant needs accepted physical backup fuel plus the
                // independently calculated boiler auxiliaries. Never assume zero.
                var backup=Monthly(months,physical.Hours.Select(h=>h.BackupCarrierInputKwh).ToArray());
                Require(c.BackupCarrier is not null &&
                    Enumerable.Range(0,12).All(i=>Close(backup[i],c.BackupFuelKwh[i])),
                    "HP_BACKUP_HOURLY_FUEL_MISMATCH:"+identity);
                var backupRow=FindGeneratorRow(scenario!,"EN15316-4-2:VERIFIED_BIVALENT_BACKUP:",
                    c.SystemId,c.BackupGeneratorId!,c.ZoneId,c.BackupCarrier!.Value,
                    H5050EnergyUse.SpaceHeating,backup,claimed);
                output.Add(new("BACKUP_FUEL",c.BackupGeneratorId!,scenario!.ScenarioId,
                    c.BackupCarrier!.Value,H5050EnergyUse.SpaceHeating,backup.Sum(),backupRow.Annual,backupRow.Path));
                holds.Add("HP:"+identity+":BIVALENT_GENERATION_AUXILIARY_REQUIRES_SEPARATE_DEVICE_SPLIT");
            }
            output.Add(new("HP_COMPRESSOR",c.HeatPumpGeneratorId,scenario!.ScenarioId,
                H5050EnergyCarrier.Electricity,H5050EnergyUse.SpaceHeating,
                compressor.Sum(),row.Annual,row.Path));
        }
        foreach(var physical in boilerPhysical.Plants)
        {
            var identity=physical.SystemId+"/"+physical.GeneratorId;
            var candidates=boilerProposals.Where(c=>c.SystemId==physical.SystemId &&
                c.GeneratorId==physical.GeneratorId).ToArray();
            if(candidates.Length==0) { holds.Add("BOILER:"+identity+":NOT_NATIONALLY_ADMITTED");continue; }
            Require(candidates.Length==1 && physical.Hours.Count==count &&
                physical.Hours.Select((h,i)=>h.HourIndex==i && !h.Status.StartsWith("HOLD_",StringComparison.Ordinal)).All(x=>x),
                "BOILER_SOURCE_CHRONOLOGY:"+identity);
            var c=candidates[0];
            Require(c.Scenario==H5050ScenarioKind.RealSiteClimate,"BOILER_SOURCE_SCENARIO_NOT_REAL_SITE:"+identity);
            var scenario=actualNationalScenarios.SingleOrDefault(s=>s.CoreScenario==c.Scenario);
            Require(scenario is not null,"BOILER_NATIONAL_SCENARIO_ABSENT:"+identity);
            var fuel=Monthly(months,physical.Hours.Select(h=>h.FuelInputKilowattHours ?? double.NaN).ToArray());
            var aux=Monthly(months,physical.Hours.Select(h=>h.AuxiliaryElectricityKilowattHours ?? double.NaN).ToArray());
            Require(Enumerable.Range(0,12).All(m=>Close(fuel[m],c.FuelKilowattHours[m]) &&
                Close(aux[m],c.GenerationAuxiliaryElectricityKilowattHours[m])),
                "BOILER_PROPOSAL_NOT_FROM_ACCEPTED_HOURS:"+identity);
            var row=FindGeneratorRow(scenario!,"EN15316-4-1:PHYSICAL_VERIFIED:",c.SystemId,
                c.GeneratorId,c.ZoneId,c.Carrier,H5050EnergyUse.SpaceHeating,fuel,claimed);
            CheckGenerationAuxiliary(scenario!,c.ZoneId,aux,identity);
            output.Add(new("BOILER_FUEL",c.GeneratorId,scenario!.ScenarioId,c.Carrier,
                H5050EnergyUse.SpaceHeating,fuel.Sum(),row.Annual,row.Path));
        }
        Require(hpProposals.All(c=>hpPlantIds.Contains(c.SystemId+"/"+c.HeatPumpGeneratorId)) &&
            boilerProposals.All(c=>boilerPlantIds.Contains(c.SystemId+"/"+c.GeneratorId)),
            "UNBACKED_NATIONAL_GENERATOR_PROPOSAL");
        // Exhaustive source evidence cannot be inferred from unclaimed national
        // aggregate rows: no fabricated global completeness or AC parity assertion.
        holds.Add("PUMPS:EXCLUSIVE_HOURLY_DEVICE_TO_H5056_AUX_READBACK_NOT_CLOSED");
        holds.Add("LIGHTING:ACCEPTED_LUX_TO_H5059_DEVICE_RATING_AND_ROW_NOT_CLOSED");
        holds.Add("AC:NON_GENERATOR_CARRIER_OWNERS_UNQUALIFIED");
        return new("GENERATION_PARTITION_POSTCOMMIT_CHECKED; FULL_H5050_AC_HOLD",count,
            output.AsReadOnly(),holds.AsReadOnly(),
            output.Where(r=>r.Carrier==H5050EnergyCarrier.Electricity).Sum(r=>r.PhysicalAnnualKwh),
            output.Where(r=>r.Carrier!=H5050EnergyCarrier.Electricity).Sum(r=>r.PhysicalAnnualKwh),
            false,false,false);
    }
}
