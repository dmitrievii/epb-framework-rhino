using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage 6B.3 read-only physical source/bivalent reconciliation of the EXISTING
/// dispatch. Generator heat is never dispatched again. All H5056/H5050 postings
/// remain owned by the existing normative energy ledger.
/// </summary>
public static class En15316Part42BivalentHourlyRuntime
{
    public const string Boundary = "EN15316_4_2_STAGE6B3_EXISTING_HOURLY_DISPATCH_READ_ONLY; " +
        "HP compressor/source boundary separate from generation auxiliary devices; " +
        "backup retains dispatch carrier input and input/conversion losses; " +
        "storage charge attributed once; NO_H5056_H5050_POSTING; NO_SECOND_DISPATCH";

    public sealed record Hour(int Index, double RequestedGeneratorHeatKwh,
        double HeatPumpHeatKwh, double BackupHeatKwh, double UnmetGeneratorHeatKwh,
        double? HeatPumpCompressorElectricityKwh, double? HeatPumpSourceHeatKwh,
        double? HeatPumpAuxiliaryElectricityKwh, double BackupCarrierInputKwh,
        double BackupInputOrConversionLossKwh, double DispatchResidualKwh,
        double? StorageUsefulCircuitKwh, double? StorageAmbientExchangeKwh,
        double? StorageEnergyChangeKwh, double? StorageResidualKwh,
        string Status);

    public sealed record Plant(string SystemId, string HeatPumpGeneratorId,
        string? BackupGeneratorId, string Status, IReadOnlyList<Hour> Hours,
        double HeatPumpUsefulHeatKwh, double BackupUsefulHeatKwh,
        double UnmetGeneratorHeatKwh, double? HeatPumpCompressorElectricityKwh,
        double? HeatPumpSourceHeatKwh, double? HeatPumpAuxiliaryElectricityKwh,
        double BackupCarrierInputKwh, double BackupInputOrConversionLossKwh,
        double? StorageUsefulCircuitKwh, double? StorageAmbientExchangeKwh,
        double? StorageEnergyChangeKwh, string Boundary);

    public sealed record Result(string Status, IReadOnlyList<Plant> Plants,
        int VerifiedHours, int HeldHours, string Boundary);

    static void Require(bool condition, string code, string description)
    {
        if (!condition) throw new InvalidOperationException($"EN4-6B3-{code}: {description}");
    }
    static bool Nonnegative(double value) => double.IsFinite(value) && value >= 0;
    static bool Near(double a, double b) => Math.Abs(a - b) <=
        1e-8 * Math.Max(1, Math.Abs(a) + Math.Abs(b));

    /// <summary>
    /// Reconciles already dispatched heat, source extraction, compressor electricity,
    /// backup carrier energy, and optional storage. A held HP hour never counts as
    /// proven annual electricity. The dispatch is immutable and not recalculated.
    /// </summary>
    public static Plant AuditPlant(EawUniversalGenerationPlant frozenPlant,
        HourlyGenerationProductionRuntime.PlantRun dispatched,
        En15316Part42HeatPumpNumericalRuntime.SeriesResult hpPerformance)
    {
        ArgumentNullException.ThrowIfNull(frozenPlant);
        ArgumentNullException.ThrowIfNull(dispatched);
        ArgumentNullException.ThrowIfNull(hpPerformance);
        var heatPumps = frozenPlant.Generators.Where(g => g.En15316Part42HeatPump is not null).ToArray();
        Require(heatPumps.Length == 1, "001", "one frozen canonical heat pump per system required");
        var heatPumpId = heatPumps[0].Id;
        Require(heatPumpId == hpPerformance.GeneratorId, "002", "heat pump identity mismatch");
        var backups = frozenPlant.Generators.Where(g => g.Id != heatPumpId).ToArray();
        Require(backups.Length <= 1, "003", "undifferentiated multi-backup topology is not supported");
        var backupId = backups.SingleOrDefault()?.Id;
        Require(dispatched.Hours.Count == hpPerformance.Points.Count && dispatched.Hours.Count > 0,
            "004", "HP point count must match same original dispatched annual hours");
        Require(dispatched.StorageHours is null || dispatched.StorageHours.Count == dispatched.Hours.Count,
            "005", "storage hour vector must be aligned with one existing dispatcher");
        Require(dispatched.HeatingCircuitHours is null || dispatched.HeatingCircuitHours.Count == dispatched.Hours.Count,
            "006", "circuit hour vector must be aligned with one existing dispatcher");
        var results = new List<Hour>(dispatched.Hours.Count);
        for (var i = 0; i < dispatched.Hours.Count; i++)
        {
            var h = dispatched.Hours[i];
            var point = hpPerformance.Points[i];
            Require(point.GeneratorId == heatPumpId && point.IntervalIndex == i, "007",
                "HP diagnostic hour identity mismatch");
            Require(Nonnegative(h.HeatingDemandKilowattHours) &&
                Nonnegative(h.UnmetHeatingKilowattHours), "008", "invalid original generator demand");
            Require(h.ByGenerator.Select(g => g.GeneratorId).Distinct(StringComparer.Ordinal).Count() == h.ByGenerator.Count,
                "009", "duplicate generator rows in existing dispatch");
            Require(h.ByGenerator.All(g => g.GeneratorId == heatPumpId || g.GeneratorId == backupId),
                "010", "dispatch uses a generator absent from frozen plant");
            Require(h.ByGenerator.Count(g => g.GeneratorId == heatPumpId) == 1, "011",
                "original HP generator row missing");
            Require(h.ByGenerator.All(g => Nonnegative(g.HeatingHeatKilowattHours) &&
                Nonnegative(g.DhwHeatKilowattHours) && Nonnegative(g.CarrierInputKilowattHours) &&
                Nonnegative(g.InputOrConversionLossKilowattHours)), "012", "invalid generator energy");
            Require(h.ByGenerator.All(g => g.DhwHeatKilowattHours == 0), "013",
                "DHW is not decomposed by independently validated sink temperature");
            var hp = h.ByGenerator.Single(g => g.GeneratorId == heatPumpId);
            var backup = backupId is null ? null : h.ByGenerator.SingleOrDefault(g => g.GeneratorId == backupId);
            var backupHeat = backup?.HeatingHeatKilowattHours ?? 0;
            var residual = h.HeatingDemandKilowattHours - hp.HeatingHeatKilowattHours -
                backupHeat - h.UnmetHeatingKilowattHours;
            Require(Near(residual, 0), "014", "original bivalent dispatch does not conserve thermal request");
            Require(Near(point.RequiredHeatKilowattHours, hp.HeatingHeatKilowattHours), "015",
                "HP numerical performance must use exactly existing dispatched HP heat");
            var pointValid = point.Status.StartsWith("CALCULATED_", StringComparison.Ordinal);
            if (pointValid)
            {
                Require(point.CompressorElectricityKilowattHours is { } power && Nonnegative(power) &&
                    point.SourceHeatKilowattHours is { } source && Nonnegative(source) &&
                    point.GeneratorAuxiliaryElectricityKilowattHours is { } aux && Nonnegative(aux),
                    "016", "completed HP point requires full finite energy components");
                Require(Near(point.SourceHeatKilowattHours!.Value +
                    point.CompressorElectricityKilowattHours!.Value, hp.HeatingHeatKilowattHours), "017",
                    "heat pump source/compressor first-law residual");
            }
            double? useful = null, ambient = null, delta = null, tankResidual = null;
            if (dispatched.StorageHours is { } stored)
            {
                var tank = stored[i];
                var charged = hp.HeatingHeatKilowattHours + backupHeat;
                var accepted = tank.Tank.AcceptedChargeKilowattHours;
                Require(Near(charged, accepted), "018", "one charged source energy must equal tank accepted heat");
                useful = tank.Tank.DeliveredUsefulKilowattHours;
                ambient = tank.Tank.AmbientExchangeKilowattHours;
                delta = tank.Tank.DeltaStoredEnergyKilowattHours;
                tankResidual = charged - useful - ambient - delta;
                Require(Near(tankResidual.Value, 0), "019", "storage must conserve energy without duplicate generator charge");
                Require(Near(tank.CoupledEnergyResidualKilowattHours, 0), "020",
                    "original coupled storage ledger must be closed");
            }
            results.Add(new Hour(i, h.HeatingDemandKilowattHours,
                hp.HeatingHeatKilowattHours, backupHeat, h.UnmetHeatingKilowattHours,
                pointValid ? point.CompressorElectricityKilowattHours : null,
                pointValid ? point.SourceHeatKilowattHours : null,
                pointValid ? point.GeneratorAuxiliaryElectricityKilowattHours : null,
                backup?.CarrierInputKilowattHours ?? 0,
                backup?.InputOrConversionLossKilowattHours ?? 0, residual,
                useful, ambient, delta, tankResidual,
                pointValid ? "VERIFIED_PHYSICAL_BALANCES_ONLY" : point.Status));
        }
        var complete = results.All(x => x.Status == "VERIFIED_PHYSICAL_BALANCES_ONLY") &&
            hpPerformance.Status == "COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY";
        return new Plant(dispatched.SystemId, heatPumpId, backupId,
            complete ? "COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY" : "HOLD_INCOMPLETE_HP_PERFORMANCE",
            results.AsReadOnly(), results.Sum(x => x.HeatPumpHeatKwh),
            results.Sum(x => x.BackupHeatKwh), results.Sum(x => x.UnmetGeneratorHeatKwh),
            complete ? results.Sum(x => x.HeatPumpCompressorElectricityKwh!.Value) : null,
            complete ? results.Sum(x => x.HeatPumpSourceHeatKwh!.Value) : null,
            complete ? results.Sum(x => x.HeatPumpAuxiliaryElectricityKwh!.Value) : null,
            results.Sum(x => x.BackupCarrierInputKwh),
            results.Sum(x => x.BackupInputOrConversionLossKwh),
            dispatched.StorageHours is null ? null : results.Sum(x => x.StorageUsefulCircuitKwh!.Value),
            dispatched.StorageHours is null ? null : results.Sum(x => x.StorageAmbientExchangeKwh!.Value),
            dispatched.StorageHours is null ? null : results.Sum(x => x.StorageEnergyChangeKwh!.Value),
            Boundary);
    }

    public static Result FromCalculate(EawBuildingSystems? systems,
        HourlyGenerationProductionRuntime.Projection original,
        En15316Part42HeatPumpNumericalRuntime.Result performance)
    {
        if (systems is null) return new("NO_SYSTEMS", Array.Empty<Plant>(), 0, 0, Boundary);
        var rows = new List<Plant>();
        for (var i = 0; i < systems.Heating.Count; i++)
        {
            var frozen = systems.Heating[i].Data?.ResolvedGenerationPlant;
            if (frozen is null || frozen.Generators.All(g => g.En15316Part42HeatPump is null)) continue;
            var id = $"HeatingSystem-{i+1}";
            var legacy = $"HEATING:{i}";
            var candidates = original.Plants.Where(p => p.SystemId == id || p.SystemId == legacy).ToArray();
            var performanceCandidates = performance.Plants.Where(p => p.GeneratorId ==
                frozen.Generators.Single(g => g.En15316Part42HeatPump is not null).Id &&
                (p.SystemId == id || p.SystemId == legacy)).ToArray();
            if (candidates.Length != 1 || performanceCandidates.Length != 1 ||
                performanceCandidates[0].Performance is null)
                continue; // No fabricated physical or carrier amount for absent evidence.
            rows.Add(AuditPlant(frozen, candidates[0], performanceCandidates[0].Performance!));
        }
        var verified = rows.Sum(p => p.Hours.Count(x => x.Status == "VERIFIED_PHYSICAL_BALANCES_ONLY"));
        var held = rows.Sum(p => p.Hours.Count) - verified;
        // Missing plants must not turn into a complete result.
        var frozenCount = systems.Heating.Count(s => s.Data?.ResolvedGenerationPlant?.Generators
            .Any(g => g.En15316Part42HeatPump is not null) == true);
        var complete = frozenCount > 0 && frozenCount == rows.Count &&
            rows.All(p => p.Status == "COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY");
        return new(complete ? "COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY" :
            frozenCount == 0 ? "NO_FROZEN_HP" : "HOLD_INCOMPLETE_BIVALENT_LEDGER",
            rows.AsReadOnly(), verified, held, Boundary);
    }
}
