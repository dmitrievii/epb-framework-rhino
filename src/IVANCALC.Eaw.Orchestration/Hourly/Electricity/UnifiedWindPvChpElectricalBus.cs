using System.Globalization;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Epb.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// A trusted input is the *frozen* turbine plus actual weather and bus binding;
/// never a user-authored annual generation value. The bus is NON-ADDITIVE to H5050.
/// EN 15316-4-10 produces electricity, not an Austrian PV legal credit.
/// </summary>
public sealed record WindElectricalCandidate(
    H5050ScenarioKind Scenario,
    En15316Part410FrozenWindContract FrozenTurbine,
    En15316Part410ElectricalBusBinding Binding,
    IReadOnlyList<En15316Part410MonthlyWindReceipt> Weather,
    string EvidenceReference);

/// <summary>Measured electrical boundary; no storage, grid charging, or curtailment implied.
/// Physical generation + grid import == demand + exported energy, in kWh/month.</summary>
public sealed record MeterMonth(
    string YearMonth, string BusId, double GridImportKilowattHours,
    double GridExportKilowattHours, string MeterEvidence);

/// <summary>One electrical bus with identified PV/CHP device owners. Aggregate PV/CHP energy
/// comes only from the H5056→H5050 result and can never be entered twice.</summary>
public sealed record ElectricalBusEvidence(
    H5050ScenarioKind Scenario, string ElectricalBusId,
    IReadOnlyList<string> PvDeviceIds, IReadOnlyList<string> ChpDeviceIds,
    IReadOnlyList<MeterMonth>? BoundaryMeterMonths,
    string SourceEvidence);

/// <summary>Native post-calculation adapter. It reads CHP/PV from the actual H5050
/// carrier ledger; wind from EN15316-4-10 numerical solver, and does not re-run CHP,
/// duplicate fuel, change OIB solar credit, or synthesize hourly coincidence.</summary>
public static class UnifiedWindPvChpElectricalBus
{
    private const double Tol = 1e-6;
    private static void Require(bool ok, string code, string message)
    {
        if (!ok) throw new InvalidOperationException($"EN410-6G3-{code}: {message}");
    }
    private static bool Has(string? s) => !string.IsNullOrWhiteSpace(s);
    private static void Nonnegative(double n, string code) =>
        Require(double.IsFinite(n) && n >= 0, code, "finite nonnegative energy required");
    private static string MonthKey(string key)
    {
        Require(DateTime.TryParseExact(key, "yyyy-MM", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var dt), "M01", "yyyy-MM key required");
        return dt.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    }

    public static H5050UnifiedPhysicalBusResult Calculate(
        H5050ScenarioResult scenario,
        ElectricalBusEvidence bus,
        IReadOnlyList<WindElectricalCandidate> wind, bool trustedHourlyStorage = false)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(wind);
        Require(bus.Scenario == scenario.Scenario && Has(bus.ElectricalBusId) && Has(bus.SourceEvidence),
            "B01", "scenario, bus and source provenance must match");
        if (bus.PvDeviceIds is null || bus.ChpDeviceIds is null)
            throw new InvalidOperationException("EN410-6G3-B02: PV/CHP device rosters required");
        Require(wind.Count > 0, "W01", "one or more physically verified wind turbines required");
        Require(trustedHourlyStorage || !scenario.Ledger.PhotovoltaicElectricalStoragePresent,
            "B04", "battery SOC and grid charging/discharging cannot be inferred from monthly power generation");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in bus.PvDeviceIds.Concat(bus.ChpDeviceIds))
            Require(Has(id) && ids.Add(id), "B03", "PV/CHP physical IDs must be distinct");
        var original = scenario.OnSiteElectricityAllocation;
        Require(original is not null, "N01", "native CHP/PV H5050 §16 electrical ledger required");
        Require(original!.BuildingElectricityDemand.Count == 12 &&
            original.ChpGrossGeneration.Count == 12 && original.PhotovoltaicGrossGeneration.Count == 12,
            "N02", "complete twelve-month H5050 electrical receipt required");
        Require(original.ChpGrossGeneration.AnnualSum <= Tol || bus.ChpDeviceIds.Count > 0,
            "N03", "CHP amount exists without a uniquely identified CHP device roster");
        Require(original.PhotovoltaicGrossGeneration.AnnualSum <= Tol || bus.PvDeviceIds.Count > 0,
            "N04", "PV amount exists without a uniquely identified PV device roster");
        Require(original.ChpGrossGeneration.AnnualSum > Tol || bus.ChpDeviceIds.Count == 0,
            "N05", "CHP device claimed without corresponding H5056 ledger generation");
        Require(original.PhotovoltaicGrossGeneration.AnnualSum > Tol || bus.PvDeviceIds.Count == 0,
            "N06", "PV device claimed without corresponding H5056 ledger generation");
        var yearKeys = new string[12];
        var windTotals = new double[12];
        string? climateScenario = null;
        string? firstYear = null;
        foreach (var candidate in wind)
        {
            if (candidate is null) throw new InvalidOperationException("EN410-6G3-W02: null generator");
            Require(candidate.Scenario == scenario.Scenario && Has(candidate.EvidenceReference),
                "W02", "wind candidate must match scenario and carry calculation evidence");
            En15316Part410FrozenWindValidator.ValidateElectricalBinding(candidate.FrozenTurbine, candidate.Binding);
            var authoring = candidate.FrozenTurbine.Authoring;
            Require(authoring.AuxiliaryDevices.All(a => a.Owner == En15316Part410AuxiliaryOwner.OtherAlreadyAccounted),
                "W12", "turbine/shared-grid auxiliaries need a separately quantified physical electricity receipt");
            Require(authoring.ElectricalBusId == bus.ElectricalBusId && ids.Add(authoring.TurbineId),
                "W03", "wind turbine IDs must be unique and connected to one bus");
            Require(candidate.Binding.OtherGenerationDeviceIds.All(id =>
                bus.PvDeviceIds.Contains(id, StringComparer.Ordinal) ||
                bus.ChpDeviceIds.Contains(id, StringComparer.Ordinal) ||
                wind.Any(w => w.FrozenTurbine.Authoring.TurbineId == id &&
                    w.FrozenTurbine.Authoring.TurbineId != authoring.TurbineId)),
                "W04", "wind bus binding contains an unrecognized other generator");
            var requiredOthers = bus.PvDeviceIds.Concat(bus.ChpDeviceIds)
                .Concat(wind.Select(w => w.FrozenTurbine.Authoring.TurbineId)
                    .Where(id => id != authoring.TurbineId)).ToHashSet(StringComparer.Ordinal);
            Require(requiredOthers.SetEquals(candidate.Binding.OtherGenerationDeviceIds),
                "W05", "every physical PV/CHP/wind generator on the bus must be in the frozen roster");
            var values = En15316Part410NumericalWind.CalculateYear(candidate.FrozenTurbine, candidate.Weather);
            Require(values.Count == 12, "W06", "wind must have twelve months");
            for (int m = 0; m < 12; m++)
            {
                var receipt = values[m];
                Require(receipt.ElectricalBusId == bus.ElectricalBusId &&
                    receipt.TurbineId == authoring.TurbineId && receipt.GenerationOwnerId == authoring.GenerationOwnerId,
                    "W07", "recalculated wind receipt must match the frozen physical owner");
                var key = MonthKey(receipt.YearMonth);
                var year = key[..4];
                firstYear ??= year;
                climateScenario ??= receipt.ClimateScenarioId;
                Require(firstYear == year && climateScenario == receipt.ClimateScenarioId,
                    "W08", "all turbines must use one annual weather scenario and year");
                if (!string.IsNullOrEmpty(yearKeys[m])) Require(yearKeys[m] == key, "W09", "turbine monthly calendars differ");
                else yearKeys[m] = key;
                Nonnegative(receipt.GrossGeneratedKilowattHours, "W10");
                windTotals[m] += receipt.GrossGeneratedKilowattHours;
            }
        }
        Require(yearKeys.All(Has) && yearKeys.Select(x => x.Substring(5, 2))
            .SequenceEqual(Enumerable.Range(1, 12).Select(x => x.ToString("00",CultureInfo.InvariantCulture))),
            "W11", "only one complete calendar year in Jan-Dec order is accepted");

        Dictionary<string, MeterMonth>? meters = null;
        if (bus.BoundaryMeterMonths is not null)
        {
            Require(bus.BoundaryMeterMonths.Count == 12, "M02", "all twelve measured months required");
            meters = new Dictionary<string, MeterMonth>(StringComparer.Ordinal);
            foreach (var entry in bus.BoundaryMeterMonths)
            {
                if (entry is null) throw new InvalidOperationException("EN410-6G3-M03: null meter entry");
                Require(entry.BusId == bus.ElectricalBusId &&
                    entry.MeterEvidence?.StartsWith("METER:", StringComparison.Ordinal) == true,
                    "M03", "meter source reference and bus ID required");
                Nonnegative(entry.GridImportKilowattHours, "M04");
                Nonnegative(entry.GridExportKilowattHours, "M05");
                Require(meters.TryAdd(MonthKey(entry.YearMonth), entry), "M06", "duplicate metered month");
            }
        }
        var months = new List<H5050UnifiedPhysicalBusMonth>(12);
        for (int m = 0; m < 12; m++)
        {
            var demand = original.BuildingElectricityDemand[m];
            var pv = original.PhotovoltaicGrossGeneration[m];
            var chp = original.ChpGrossGeneration[m];
            Nonnegative(demand,"E01"); Nonnegative(pv,"E02"); Nonnegative(chp,"E03");
            var gross = windTotals[m] + pv + chp;
            var maxDirect = Math.Min(demand, gross);
            // With a battery, cross-month SOC invalidates no-storage monthly lower
            // bounds. Only the independently reconciled hourly result is authoritative.
            var minImport = trustedHourlyStorage ? 0 : Math.Max(0, demand - gross);
            var minExport = trustedHourlyStorage ? 0 : Math.Max(0, gross - demand);
            double? actualImport = null, actualExport = null, direct = null;
            if (meters is not null)
            {
                Require(meters.TryGetValue(yearKeys[m], out var meter), "M07", "missing metered period");
                actualImport = meter!.GridImportKilowattHours;
                actualExport = meter.GridExportKilowattHours;
                direct = gross - actualExport.Value;
                Require(direct >= -Tol && direct <= maxDirect + Tol &&
                    Math.Abs(gross + actualImport.Value - demand - actualExport.Value) <= Tol &&
                    Math.Abs(demand - actualImport.Value - direct.Value) <= Tol,
                    "M08", "measured generation + import must equal demand + export, with no storage/curtailment");
                Require(!(actualImport.Value > Tol && actualExport.Value > Tol && gross <= Tol),
                    "M09", "simultaneous import/export without generation requires a metered grid topology declaration");
            }
            months.Add(new H5050UnifiedPhysicalBusMonth(yearKeys[m], demand, windTotals[m], pv, chp, gross,
                direct, actualImport, actualExport, maxDirect, minImport, minExport));
        }
        return new H5050UnifiedPhysicalBusResult(bus.ElectricalBusId, scenario.Scenario,
            wind.Select(x => x.FrozenTurbine.Authoring.TurbineId).ToArray(),
            bus.PvDeviceIds.ToArray(), bus.ChpDeviceIds.ToArray(), months,
            meters is not null, false,
            meters is null
                ? (trustedHourlyStorage ? "PROVISIONAL_MONTHLY_GENERATION_ONLY; battery requires the separate verified hourly state; no monthly import/export inference; H5050 wind credit BLOCKED" : "PHYSICAL_MONTHLY_BOUNDS_ONLY; no hourly coincidence or measured import/export; H5050 wind credit BLOCKED")
                : "METERED_PHYSICAL_BALANCE_CLOSED; H5050 wind legal credit BLOCKED until an authorized national method is demonstrated");
    }

    /// <summary>One native Calculate activation. No H5050 input or national numerator
    /// is replaced. Real SITE and REFERENCE must be separate proven receipts.</summary>
    public static H5050Result Apply(
        H5050Result national,
        IReadOnlyList<WindElectricalCandidate> candidates,
        IReadOnlyList<ElectricalBusEvidence> buses,
        IReadOnlyList<HourlyBusInput>? hourlyDispatch = null)
    {
        ArgumentNullException.ThrowIfNull(national);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(buses);
        if (candidates.Count == 0 && buses.Count == 0)
        {
            Require(hourlyDispatch is null || hourlyDispatch.Count == 0, "R1_MISSING_WIND", "hourly dispatch requires an authorized monthly wind bus");
            return national;
        }
        if (hourlyDispatch is not null && hourlyDispatch.Count != 0)
        {
            Require(hourlyDispatch.Count == 2 && hourlyDispatch.Select(x => x.Scenario).Distinct().Count() == 2,
                "R1_CLIMATE", "one independent hourly bus input for each real climate is required");
            var hs = hourlyDispatch.Single(x => x.Scenario == H5050ScenarioKind.RealSiteClimate);
            var hr = hourlyDispatch.Single(x => x.Scenario == H5050ScenarioKind.RealReferenceClimate);
            Require(hs.BusId == hr.BusId && hs.CalendarYear == hr.CalendarYear &&
                System.Text.Json.JsonSerializer.Serialize(hs.Battery) == System.Text.Json.JsonSerializer.Serialize(hr.Battery) &&
                hs.Devices.Select(x => (x.DeviceId, x.Technology)).OrderBy(x => x.DeviceId)
                    .SequenceEqual(hr.Devices.Select(x => (x.DeviceId, x.Technology)).OrderBy(x => x.DeviceId)),
                "R1_FROZEN", "SITE and REFERENCE physical battery and generator roster must be identical");
        }
        Require(candidates.Count > 0 && buses.Count > 0, "A01", "wind and bus evidence must be supplied together");
        var realScenarios = new[] { H5050ScenarioKind.RealSiteClimate, H5050ScenarioKind.RealReferenceClimate };
        Require(candidates.All(x => realScenarios.Contains(x.Scenario)) &&
            buses.All(x => realScenarios.Contains(x.Scenario)), "A02", "only real SITE/REFERENCE may receive wind");
        Require(buses.Select(x => x.Scenario).Distinct().Count() == 2 && buses.Count == 2,
            "A03", "distinct physical bus evidence for both SITE and REFERENCE required");
        var site = candidates.Where(x => x.Scenario == H5050ScenarioKind.RealSiteClimate)
            .OrderBy(x => x.FrozenTurbine.Authoring.TurbineId, StringComparer.Ordinal).ToArray();
        var reference = candidates.Where(x => x.Scenario == H5050ScenarioKind.RealReferenceClimate)
            .OrderBy(x => x.FrozenTurbine.Authoring.TurbineId, StringComparer.Ordinal).ToArray();
        Require(site.Length > 0 && reference.Length == site.Length, "A06",
            "same physical turbines must be frozen for SITE and REFERENCE");
        for (var i = 0; i < site.Length; i++)
        {
            var a = site[i].FrozenTurbine.Authoring;
            var b = reference[i].FrozenTurbine.Authoring;
            // Compare the full static snapshot, not only a turbine ID or rated power.
            Require(System.Text.Json.JsonSerializer.Serialize(a) ==
                System.Text.Json.JsonSerializer.Serialize(b), "A07",
                "SITE/REFERENCE cannot use different frozen turbine parameters");
            Require(site[i].Binding.TurbineId == reference[i].Binding.TurbineId &&
                site[i].Binding.ElectricalBusId == reference[i].Binding.ElectricalBusId &&
                site[i].Binding.GenerationOwnerId == reference[i].Binding.GenerationOwnerId &&
                site[i].Binding.OtherGenerationDeviceIds.OrderBy(x => x, StringComparer.Ordinal)
                    .SequenceEqual(reference[i].Binding.OtherGenerationDeviceIds.OrderBy(x => x, StringComparer.Ordinal)),
                "A08", "SITE/REFERENCE frozen physical bus bindings differ");
        }
        var siteBus = buses.Single(x => x.Scenario == H5050ScenarioKind.RealSiteClimate);
        var referenceBus = buses.Single(x => x.Scenario == H5050ScenarioKind.RealReferenceClimate);
        Require(siteBus.ElectricalBusId == referenceBus.ElectricalBusId &&
            siteBus.PvDeviceIds.OrderBy(x => x, StringComparer.Ordinal)
                .SequenceEqual(referenceBus.PvDeviceIds.OrderBy(x => x, StringComparer.Ordinal)) &&
            siteBus.ChpDeviceIds.OrderBy(x => x, StringComparer.Ordinal)
                .SequenceEqual(referenceBus.ChpDeviceIds.OrderBy(x => x, StringComparer.Ordinal)),
            "A09", "SITE/REFERENCE must share one physical electric topology");
        var modified = new List<H5050ScenarioResult>(national.Scenarios.Count);
        foreach (var s in national.Scenarios)
        {
            if (!realScenarios.Contains(s.Scenario)) { modified.Add(s); continue; }
            var bus = buses.Single(x => x.Scenario == s.Scenario);
            var c = candidates.Where(x => x.Scenario == s.Scenario).ToArray();
            Require(c.Length > 0, "A04", "one or more turbines required for each real climate");
            // Once hourly evidence is supplied, meter reconciliation must happen AFTER storage
            // dispatch rather than via Stage6G3's storage-free monthly balance.
            var hourly = hourlyDispatch?.FirstOrDefault(x => x.Scenario == s.Scenario);
            var monthlyEvidence = hourly is null ? bus : bus with { BoundaryMeterMonths = null };
            var physicalMonthly = Calculate(s, monthlyEvidence, c, hourly?.Battery is not null);
            if (hourly is not null)
                HourlyElectricalDispatch.Calculate(physicalMonthly, hourly, bus.BoundaryMeterMonths);
            modified.Add(s with {
                UnifiedWindPvChpPhysicalBus = physicalMonthly,
                IsComplete = false,
                CompletenessNote = s.CompletenessNote + " EN410-6G3: physical wind receipt exists; Austrian wind H5050 credit unresolved."
            });
        }
        Require(modified.Count(x => x.UnifiedWindPvChpPhysicalBus is not null) == 2,
            "A05", "real SITE and REFERENCE H5050 scenarios must both exist");
        var diagnostics = national.Diagnostics.Concat(new[] {
            new Diagnostic("EAW-EN410-6G3-NATIONAL-WIND-HOLD", DiagnosticSeverity.Error,
                "Wind+PV+CHP physical bus is present, but EN15316-4-10 does not independently authorize an Austrian H5050 wind energy credit. National final/primary energy, CO2 and OIB photovoltaic partitions are unchanged; certification is held.")
        }).ToArray();
        return national with {
            Scenarios = modified,
            Diagnostics = diagnostics,
            SourceSurfaceClosed = false,
            H5050_2NumericallyAccepted = false
        };
    }
}
