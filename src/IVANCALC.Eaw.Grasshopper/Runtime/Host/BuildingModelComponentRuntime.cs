using System.Globalization;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using Gh = IVANCALC.Eaw.Grasshopper.Enums;

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Phase 4.3 functional authoring runtime. The adapter creates typed H 5056/H 5057/H 5058 and
/// renewable-system contracts. It never reimplements normative equations and never uses Part-2
/// output vectors as production inputs.
/// </summary>
public static class BuildingModelComponentRuntime
{
    private static readonly At2025ClimateDataRepository Repository = new();
    private static readonly At2025UsageProfileService UsageProfiles = new(Repository);
    private static readonly IReadOnlySet<string> Implemented = new HashSet<string>(StringComparer.Ordinal)
    {
        "eaw.renewable.solar-thermal", "eaw.renewable.photovoltaic", "eaw.renewable.battery", "eaw.renewable.chp-fuel-cell",
        "eaw.system.advanced.heat-emission", "eaw.system.advanced.heating-distribution", "eaw.system.advanced.heating-storage",
        "eaw.system.advanced.dhw-system", "eaw.system.advanced.boiler", "eaw.system.advanced.heat-pump",
        "eaw.system.advanced.district-heat", "eaw.system.advanced.electric-heating", "eaw.system.advanced.bivalent-generator",
        "eaw.system.advanced.heating-system", "eaw.system.advanced.rlt-unit", "eaw.system.advanced.cooling-distribution",
        "eaw.system.advanced.cooling-generator", "eaw.system.advanced.cooling-system",
    };

    public static IReadOnlySet<string> ImplementedContractIds => Implemented;

    public static bool TrySolve(string contractId, IGH_DataAccess da)
    {
        if (!Implemented.Contains(contractId)) return false;
        try
        {
            switch (contractId)
            {
                case "eaw.renewable.solar-thermal": SolveSolarThermal(da); break;
                case "eaw.renewable.photovoltaic": SolvePhotovoltaic(da); break;
                case "eaw.renewable.battery": SolveBattery(da); break;
                case "eaw.renewable.chp-fuel-cell": SolveChp(da); break;
                case "eaw.system.advanced.heat-emission": SolveHeatEmission(da); break;
                case "eaw.system.advanced.heating-distribution": SolveHeatingDistribution(da); break;
                case "eaw.system.advanced.heating-storage": SolveHeatingStorage(da); break;
                case "eaw.system.advanced.dhw-system": SolveDhwSystem(da); break;
                case "eaw.system.advanced.boiler": SolveBoiler(da); break;
                case "eaw.system.advanced.heat-pump": SolveHeatPump(da); break;
                case "eaw.system.advanced.district-heat": SolveDistrictHeat(da); break;
                case "eaw.system.advanced.electric-heating": SolveElectricHeating(da); break;
                case "eaw.system.advanced.bivalent-generator": SolveBivalentGenerator(da); break;
                case "eaw.system.advanced.heating-system": SolveHeatingSystem(da); break;
                case "eaw.system.advanced.rlt-unit": SolveRltUnit(da); break;
                case "eaw.system.advanced.cooling-distribution": SolveCoolingDistribution(da); break;
                case "eaw.system.advanced.cooling-generator": SolveCoolingGenerator(da); break;
                case "eaw.system.advanced.cooling-system": SolveCoolingSystem(da); break;
                default: return false;
            }
        }
        catch (Exception ex)
        {
            EmitFailure(contractId, da, ex);
        }
        return true;
    }

    public static BuildingModelDefinitions MaterializeModelDefinitions(
        EawBuildingSystems systems,
        IReadOnlyList<VentilationDefinition> ventilationDefinitions,
        IReadOnlyList<EawUseZone> zones,
        List<EawDiagnosticEntry> diagnostics,
        bool mixedRegulatoryUse = false)
    {
        // Repair4: Zone Manager is the sole owner of static materialization for its plans.
        // Legacy advanced callers without a Zone Manager plan retain this compatibility path.
        if (systems.ZoneManagerFinalDefinitions is { } frozen)
        {
            var contextSignature = StaticContextSignature(systems, ventilationDefinitions, zones, mixedRegulatoryUse);
            if (!string.Equals(contextSignature, systems.ZoneManagerFinalDefinitionsSignature, StringComparison.Ordinal))
                throw new InvalidOperationException("EAW-STATIC-FINAL-901: StageC/Calculate context differs from Zone Manager's immutable static definitions; no late fallback or rematerialization is permitted.");
            var declaredChp = systems.Chp.Where(x => !x.IsPlaceholder && x.Data is not null).Select(x => x.Data!);
            if (!declaredChp.SequenceEqual(frozen.Chp))
                throw new InvalidOperationException("EAW-STATIC-CHP-902: The CHP declaration differs from Zone Manager's frozen monthly service definitions. Bind it to heating/DHW, storage and backup dispatch before assembling EPB Model.");
            return frozen;
        }
        var heatingSystems = systems.Heating.Where(x => !x.IsPlaceholder && x.Data is not null).ToArray();
        var dhwSystems = systems.Dhw.Where(x => !x.IsPlaceholder && x.Data is not null).ToArray();
        // Advanced explicit Heating+DHW contracts also pass through this bridge even when
        // no Zone Manager Stage-D selection is attached (the previous route dropped DHW).
        var selections = systems.TechnicalSystemSelections ?? new EawSystemsSelectionSet(
            new EawSubsystemSelection("Heating", EawSubsystemAuthoringMode.Custom, null, null, null, "ADVANCED_HEATING"),
            new EawSubsystemSelection("Cooling", EawSubsystemAuthoringMode.NotInstalled, null, null, null, "ADVANCED"),
            new EawSubsystemSelection("Ventilation", EawSubsystemAuthoringMode.NotInstalled, null, null, null, "ADVANCED"),
            new EawSubsystemSelection("DHW", EawSubsystemAuthoringMode.Custom, null, null, null, "ADVANCED_DHW"));
        var heating = systems.TechnicalSystemSelections is null && dhwSystems.Length == 0
            ? heatingSystems.SelectMany(x => x.Data!.CoreDefinitions).ToList()
            : MaterializeHeatingDhw(heatingSystems, dhwSystems, selections, diagnostics);

        ApplyRenewableRoutes(heating, systems, zones, diagnostics, mixedRegulatoryUse);
        heating = heating
            .GroupBy(x => x.ZoneId)
            .Select(group =>
            {
                if (group.Count() > 1)
                    diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SYS-430", $"Zone '{group.Key.Value}' receives {group.Count()} heating/DHW definitions. Exactly one H 5056 definition per zone is permitted."));
                return group.Last();
            })
            .ToList();

        foreach(var item in systems.Rlt.Where(x=>!x.IsPlaceholder&&x.Data is not null)) ResidentialFanBinding.ValidateUsage(item.Data!,zones);
        var rlt = BindRltDefinitions(systems.Rlt, ventilationDefinitions, diagnostics);
        var cooling = systems.Cooling.Where(x => !x.IsPlaceholder && x.Data is not null).Select(x => x.Data!.CoreDefinition).ToList();
        // Preserve the authoring passport as the owner of physical identity. Only
        // the immutable normative definitions receive the monthly operator inputs.
        // No source-closed result is inferred by this projection.
        if (AhuSourceRegistry.Present(systems.PhysicalProfileSources))
        {
            try
            {
                rlt = BindCommonSteamCharacteristics(systems, ventilationDefinitions, zones, rlt);
                BindCommonCoolingPumpOwners(systems, cooling);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GROUPED-MONTHLY-SOURCE-HOLD", ex.Message));
            }
        }

        foreach (var zone in zones)
        {
            if (zone.IsHeated && heating.All(x => x.ZoneId != zone.Id))
            {
                if (ExplicitlyNotInstalled(systems, zone.Id.Value, "Heating"))
                    diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-SYS-436", $"Zone '{zone.Id.Value}' has a heating criterion/useful heating need but Heating is explicitly NOT_INSTALLED; H 5056 system materialization is intentionally skipped."));
                else
                    diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SYS-431", $"Heated zone '{zone.Id.Value}' has no H 5056 heating/DHW system assignment."));
            }
            if (zone.IsCooled && cooling.All(x => !x.ZoneIds.Contains(zone.Id)))
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SYS-432", $"Cooled zone '{zone.Id.Value}' has no H 5058 cooling-system assignment."));
            if (!zone.IsCooled && cooling.Any(x => x.ZoneIds.Contains(zone.Id)))
                diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-SYS-433", $"Zone '{zone.Id.Value}' is assigned to H 5058 but Cooling Active is false; B 8110 useful cooling will remain zero."));
        }

        var solar = systems.SolarThermal.Where(x => !x.IsPlaceholder && x.Data is not null).Select(x => x.Data!).ToArray();
        var pv = systems.Photovoltaic.Where(x => !x.IsPlaceholder && x.Data is not null).Select(x => x.Data!).ToArray();
        var battery = systems.Battery.Where(x => !x.IsPlaceholder && x.Data is not null).Select(x => x.Data!).ToArray();
        var chp = systems.Chp.Where(x => !x.IsPlaceholder && x.Data is not null).Select(x => x.Data!).ToArray();

        if (battery.Length > 0 && pv.Length == 0 && chp.Length == 0)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SYS-434", "Battery is present without PV or CHP/fuel-cell generation source."));
        if (battery.Length > 1)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SYS-435", "The current H 5056/H 5050 authoring boundary supports one aggregate electrical-storage definition."));

        return new BuildingModelDefinitions(heating, rlt, cooling, solar, pv, battery, chp);
    }

    /// <summary>Proof that the same static building/service context is consumed by StageC.
    /// No climate or annual demand enters this signature.</summary>
    public static string StaticContextSignature(EawBuildingSystems systems,
        IReadOnlyList<VentilationDefinition> ventilationDefinitions,
        IReadOnlyList<EawUseZone> zones, bool mixedRegulatoryUse) =>
        EawFingerprint.Of(new
        {
            systems.ValueFingerprint,
            Ventilation = ventilationDefinitions.OrderBy(x => x.Id.Value, StringComparer.Ordinal).ToArray(),
            Zones = zones.OrderBy(x => x.Id.Value, StringComparer.Ordinal).Select(x => new
                { x.Id, x.UsageProfileId, x.IsHeated, x.IsCooled }).ToArray(),
            mixedRegulatoryUse
        });

    private static bool ExplicitlyNotInstalled(EawBuildingSystems systems, string zoneId, string service)
    {
        var zone = systems.ZoneSubsystemSelections.FirstOrDefault(x => string.Equals(x.ZoneId, zoneId, StringComparison.Ordinal));
        var selection = service switch
        {
            "Heating" => zone?.Heating,
            "Cooling" => zone?.Cooling,
            "Ventilation" => zone?.Ventilation,
            _ => null,
        };
        if (selection is not null) return selection.IsExplicitNotInstalled;
        var fallback = service switch
        {
            "Heating" => systems.TechnicalSystemSelections?.Heating,
            "Cooling" => systems.TechnicalSystemSelections?.Cooling,
            "Ventilation" => systems.TechnicalSystemSelections?.Ventilation,
            _ => null,
        };
        return fallback?.IsExplicitNotInstalled == true;
    }

    /// <summary>
    /// Stage-D keeps Heating and DHW as independent authoring objects while the currently certified
    /// H 5056 execution boundary is still one combined per-zone H5056HeatingDhwDefinition.  This
    /// bridge therefore merges only combinations that are representable without inventing a second
    /// generator/service dispatch model. Unsupported independent combinations fail closed.
    /// </summary>
    internal static List<H5056HeatingDhwDefinition> MaterializeHeatingDhw(
        IReadOnlyList<EawHeatingSystem> heatingSystems,
        IReadOnlyList<EawDhwSystem> dhwSystems,
        EawSystemsSelectionSet selections,
        List<EawDiagnosticEntry> diagnostics)
    {
        // Repair10: a one-definition-per-zone H5056 execution boundary can consume
        // several DHW owners across one grouped Heating system without broadcasting
        // one DHW editor to every zone in the Heating group.
        heatingSystems = heatingSystems.Where(x => x.Data is not null)
            .SelectMany(system => system.Data!.CoreDefinitions.Select(def => system with
            {
                Data = system.Data! with
                {
                    ZoneIds = new[] { def.ZoneId },
                    CoreDefinitions = new[] { def }
                }
            })).ToArray();
        dhwSystems = dhwSystems.Where(x => x.Data is not null)
            .SelectMany(system => system.Data!.ZoneIds.Select(zone => system with
            {
                Data = system.Data! with { ZoneIds = new[] { zone } }
            })).ToArray();

        var heatingDefinitions = heatingSystems
            .Where(x => x.Data is not null)
            .SelectMany(x => x.Data!.CoreDefinitions)
            .ToList();

        if (selections.Heating.Mode == EawSubsystemAuthoringMode.PresetReference && heatingSystems.Count == 0)
            diagnostics.Add(EawDiagnosticsFactory.Error(
                DiagnosticCodes.H5056HeatingPresetUnresolved,
                $"Heating preset '{selections.Heating.PresetId}' has not yet been resolved to a typed H 5056 subsystem at this final-energy materialization boundary. Preset resolution must occur before H 5056 execution; no implicit fixture is selected here."));
        if (selections.Dhw.Mode == EawSubsystemAuthoringMode.PresetReference && dhwSystems.Count == 0)
            diagnostics.Add(EawDiagnosticsFactory.Error(
                DiagnosticCodes.H5056DhwPresetUnresolved,
                $"Independent DHW preset '{selections.Dhw.PresetId}' is not source-closed at the current H 5056 combined-system boundary. A typed DHW subsystem is required."));

        if (selections.Heating.IsExplicitNotInstalled && heatingSystems.Count > 0)
            diagnostics.Add(EawDiagnosticsFactory.Error(
                DiagnosticCodes.H5056HeatingNotInstalledConflict,
                "Heating is explicitly NOT_INSTALLED but a typed Heating subsystem is attached to the Stage-D Systems contract."));
        if (selections.Dhw.IsExplicitNotInstalled && dhwSystems.Count > 0)
            diagnostics.Add(EawDiagnosticsFactory.Error(
                DiagnosticCodes.H5056DhwNotInstalledConflict,
                "DHW is explicitly NOT_INSTALLED but a typed DHW subsystem is attached to the Stage-D Systems contract."));

        if (heatingSystems.Count == 0)
        {
            if (dhwSystems.Count > 0)
                diagnostics.Add(EawDiagnosticsFactory.Error(
                    DiagnosticCodes.H5056DhwOnlyTopologyHold,
                    "A DHW-only Stage-D system cannot yet be represented by the current combined H 5056 heating/DHW definition without also creating a space-heating route. The calculation is fail-closed rather than inventing a heating system."));
            return heatingDefinitions;
        }

        if (dhwSystems.Count == 0)
        {
            diagnostics.Add(EawDiagnosticsFactory.Error(
                DiagnosticCodes.H5056HeatingWithoutDhwHold,
                "Stage-D Heating is present but DHW is not materialized. The current H 5056 core uses a combined heating/DHW definition, so executing the Heating preset would otherwise silently create DHW service. Connect an independent typed DHW subsystem or keep this final-energy route unresolved."));
            return heatingDefinitions;
        }

        // Explicit local electric point-of-use equipment is a separate physical
        // service. The helper validates the exact gas-heating and DHW rosters;
        // it does not calculate energy or admit the monthly execution route.
        if (dhwSystems.Any(LocalElectricDhwAuthoring.IsDeclared))
        {
            if (selections.Heating.IsExplicitNotInstalled || selections.Dhw.IsExplicitNotInstalled)
                return heatingDefinitions; // existing conflict diagnostics above remain authoritative
            try
            {
                if (LocalElectricDhwAuthoring.TryBindDefinitions(heatingSystems, dhwSystems, out var localDefinitions))
                    return localDefinitions;
                throw new InvalidOperationException("Declared local electric DHW roster did not bind.");
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-LOCAL-ELECTRIC-DHW-HOLD", ex.Message));
                return heatingDefinitions;
            }
        }

        var usedDhw = new HashSet<EawDhwSystem>();
        var merged = new List<H5056HeatingDhwDefinition>();
        foreach (var heating in heatingSystems)
        {
            if (heating.Data is null) continue;
            var heatingZoneIds = heating.Data.ZoneIds.Select(x => x.Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var exact = dhwSystems.Where(d => d.Data is not null &&
                d.Data.ZoneIds.Select(x => x.Value).OrderBy(x => x, StringComparer.Ordinal)
                    .SequenceEqual(heatingZoneIds, StringComparer.Ordinal)).ToArray();
            if (exact.Length != 1)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(
                    DiagnosticCodes.H5056HeatingDhwZoneMismatch,
                    exact.Length == 0
                        ? $"Heating zone set [{string.Join(",", heatingZoneIds)}] has no exactly matching independent DHW zone set. Partial/overlapping service ownership is not mapped to the current one-definition-per-zone H 5056 boundary."
                        : $"Heating zone set [{string.Join(",", heatingZoneIds)}] matches {exact.Length} DHW systems; exactly one independent DHW owner is required."));
                merged.AddRange(heating.Data.CoreDefinitions);
                continue;
            }

            var dhw = exact[0];
            usedDhw.Add(dhw);
            var hd = heating.Data;
            var dd = dhw.Data!;
            var sameGenerator = GeneratorIdentity(hd.Generator).Equals(
                GeneratorIdentity(dd.Generator), StringComparison.Ordinal);
            if (sameGenerator && hd.Generator.PhysicalOwnerId is not null &&
                GeneratorSpecificationFingerprint(hd.Generator) != GeneratorSpecificationFingerprint(dd.Generator))
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.CombinedHeatingDhwGeneratorConflict, "One declared physical generator has conflicting heating and DHW characteristics."));
                merged.AddRange(hd.CoreDefinitions);
                continue;
            }
            var separateDirectElectric = !sameGenerator &&
                hd.Generator.GeneratorKind == H5056GeneratorKind.HeatPump &&
                dd.Generator.GeneratorKind == H5056GeneratorKind.DirectElectric;
            if (!sameGenerator && !separateDirectElectric)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(
                    DiagnosticCodes.H5056DistinctGeneratorTopologyHold,
                    $"Heating and DHW zones [{string.Join(",", heatingZoneIds)}] declare two physically distinct generators; only SharedHeatingGenerator and HeatPump + independent direct-electric DHW are source-connected. No implicit generator substitution."));
                merged.AddRange(hd.CoreDefinitions);
                continue;
            }
            // A selected independent DHW editor is converted into the SAME H5056 row
            // that feeds pre-balance and post-balance. A missing editor retains the
            // source-registered DHW service row, never an empty invented network.
            var dhwStorage = dd.Storage is null
                ? Array.Empty<H5056StorageTopologyDescriptor>()
                : new[]
                {
                    new H5056StorageTopologyDescriptor(
                        H5056StorageServiceRole.DomesticHotWater,
                        dd.Storage.StorageTypeId,
                        dd.Storage.VolumeLitres,
                        dd.Storage.LocationId,
                        "Stage D independent DHW storage")
                        .Validate()
                };

            foreach (var definition in hd.CoreDefinitions)
            {
                try
                {
                    var topology = definition.StorageTopology
                        .Where(x => x.ServiceRole != H5056StorageServiceRole.DomesticHotWater)
                        .Concat(dhwStorage)
                        .ToArray();
                    var dhwRow = dd.AuthoredLossInput ?? H5056DhwLossCatalog.Resolve(definition.Preset);
                    var authored = !dd.SourceNote.StartsWith("Stage-G DHW SAME_AS_HEATING", StringComparison.Ordinal);
                    // OIB RL6:2025 §8.2.6ff: a SHARED heat pump does not carry over
                    // the independent electric DHW tank of an H5056-2 test fixture.
                    // This source-aware substitution is deliberately NOT claimed as
                    // H5056-2 numerically certified heat-pump storage equivalence.
                    if (dd.AuthoredLossInput is null && sameGenerator && hd.Generator.GeneratorKind == H5056GeneratorKind.HeatPump &&
                        dhwRow.StorageType is (H5056DhwStorageType.DirectElectricPost1994 or
                            H5056DhwStorageType.DirectElectric1989To1993 or
                            H5056DhwStorageType.DirectElectricPre1989))
                        dhwRow = dhwRow with
                        {
                            StorageType = H5056DhwStorageType.IndirectPost1994,
                            StorageLocation = H5056PipeLocation.Unconditioned,
                            StorageConnectionsInsulated = true,
                            StorageHasElectricImmersionHeater = false,
                            SourceTranscribed = false,
                            Source = dhwRow.Source + "; OIB RL6:2025 §8.2 shared HP indirect post-1994 DHW storage; H5056-2 numerical acceptance pending"
                        };
                    if (authored && dd.AuthoredLossInput is null) dhwRow = dhwRow with { HasCirculation = dd.Circulation };
                    if (dd.Distribution is { } distribution)
                    {
                        var d = distribution.CoreDefinition ?? throw new InvalidOperationException(
                            "EAW-STAGED-H5056-DHW-012: declared DHW distribution lacks a typed H5056-1 pipe circuit.");
                        dhwRow = dhwRow with
                        {
                            DistributionLocation = d.DistributionLocation ?? dhwRow.DistributionLocation,
                            RiserLocation = d.RiserLocation ?? dhwRow.RiserLocation,
                            DistributionInsulation = d.DistributionInsulation ?? dhwRow.DistributionInsulation,
                            RiserInsulation = d.RiserInsulation ?? dhwRow.RiserInsulation,
                            DistributionFittingsInsulated = d.DistributionFittingsInsulated ?? dhwRow.DistributionFittingsInsulated,
                            RiserFittingsInsulated = d.RiserFittingsInsulated ?? dhwRow.RiserFittingsInsulated,
                            DistributionLengthMetres = d.DistributionLengthMetres,
                            RiserLengthMetres = d.RiserLengthMetres,
                            BranchLengthMetres = d.BranchLengthMetres,
                            Source = dhwRow.Source + "; project DHW distribution: " + d.SourceId
                        };
                    }
                    if (dd.Storage is { } store)
                    {
                        var location = store.CoreDefinition?.Location ?? throw new InvalidOperationException(
                            "EAW-STAGED-H5056-DHW-013: installed DHW storage lacks a typed physical location.");
                        // Generic DHW_STORAGE retains the selected standard's storage technology;
                        // explicitly INDIRECT selects the H5056-1 indirectly heated storage row.
                        var storageType = store.StorageTypeId.Trim().ToUpperInvariant() switch
                        {
                            "INDIRECT" => H5056DhwStorageType.IndirectPost1994,
                            "DHW_STORAGE" when dhwRow.StorageType != H5056DhwStorageType.None => dhwRow.StorageType,
                            _ => throw new InvalidOperationException(
                                $"EAW-STAGED-H5056-DHW-014: storage type '{store.StorageTypeId}' does not identify a certified DHW storage technology. Select INDIRECT or an explicit registered storage row.")
                        };
                        dhwRow = dhwRow with
                        {
                            StorageType = storageType,
                            StorageVolumeLitres = store.VolumeLitres,
                            StorageLocation = location,
                            StorageConnectionsInsulated = store.ConnectionsInsulated,
                            Source = dhwRow.Source + "; project DHW storage: " + store.SourceNote
                        };
                    }
                    var connection = sameGenerator
                        ? H5056DhwGeneratorConnection.SharedHeatingGenerator
                        : H5056DhwGeneratorConnection.IndependentDirectElectric;
                    var ownerId = GeneratorIdentity(dd.Generator);
                    var physicalDhw = new H5056DhwPhysicalTopology(dhwRow, connection, ownerId,
                        $"Stage-D explicit DHW service zones [{string.Join(",", heatingZoneIds)}]; {dd.SourceNote}").Validate();
                    merged.Add(definition with { StorageTopology = topology, DhwTopology = physicalDhw });
                }
                catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
                {
                    diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.H5056DhwMergeFailed, ex.Message));
                    merged.Add(definition);
                }
            }
            diagnostics.Add(EawDiagnosticsFactory.Info(
                DiagnosticCodes.H5056ServiceTopologyResolved,
                $"Heating + DHW service topology for zones [{string.Join(",", heatingZoneIds)}] resolved with an explicit generator owner and typed H5056 DHW emission/distribution/storage/circulation input; no second generator is fabricated."));
        }

        foreach (var orphan in dhwSystems.Where(x => !usedDhw.Contains(x)))
        {
            var ids = orphan.Data?.ZoneIds.Select(x => x.Value).OrderBy(x => x, StringComparer.Ordinal).ToArray() ?? Array.Empty<string>();
            diagnostics.Add(EawDiagnosticsFactory.Error(
                DiagnosticCodes.H5056DhwOwnerMissing,
                $"Independent DHW system for zones [{string.Join(",", ids)}] has no exactly matching Heating owner at the current H 5056 combined-system boundary."));
        }

        return merged;
    }

    internal static string GeneratorIdentity(EawHeatGeneratorData generator)
        => string.IsNullOrWhiteSpace(generator.PhysicalOwnerId) ? GeneratorSpecificationFingerprint(generator) : generator.PhysicalOwnerId;

    internal static string GeneratorSpecificationFingerprint(EawHeatGeneratorData generator)
    {
        return EawFingerprint.Of(new
        {
            generator.GeneratorKind,
            generator.EnergyCarrier,
            generator.RatedPowerKilowatts,
            generator.TypeId,
            generator.YearClassId,
            generator.LocationId,
            generator.NetworkId,
            generator.HeatSource,
            generator.HeatSink,
            generator.OperatingMode,
            generator.BivalencePointCelsius,
            generator.Overrides,
            generator.Section18BoilerSelector,
            Primary = generator.Primary is null ? null : GeneratorSpecificationFingerprint(generator.Primary),
            Secondary = generator.Secondary is null ? null : GeneratorSpecificationFingerprint(generator.Secondary),
        });
    }

    private static void SolveHeatEmission(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var zones = RequiredZones(da, 0, diagnostics);
        var emitter = RequiredText(da, 1, "Emitter Type ID", diagnostics, "EAW-GH-EMIT-001");
        var control = RequiredText(da, 2, "Control Type ID", diagnostics, "EAW-GH-EMIT-002");
        var flow = EawDataAccess.NullableNumber(da, 3);
        var ret = EawDataAccess.NullableNumber(da, 4);
        var heatedEnvelopeSurfaces = EawDataAccess.ContractList<EawOpaqueSurface>(da, 5)
            .Where(x => !x.IsPlaceholder && x.CoreElement is not null)
            .ToArray();
        if (flow.HasValue != ret.HasValue)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-EMIT-003", "Design supply and return temperatures must either both be supplied or both omitted."));
        if (flow.HasValue && ret.HasValue && (!double.IsFinite(flow.Value) || !double.IsFinite(ret.Value) || flow <= ret))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-EMIT-004", "Design supply temperature must be finite and greater than return temperature."));
        var recognized = Recognized(emitter, "RADIATOR", "LOW_TEMPERATURE_RADIATOR", "FLOOR_HEATING", "SURFACE_HEATING", "AIR_HEATING")
            && Recognized(control, "ROOM_CONTROL", "CENTRAL_CONTROL", "THERMOSTATIC", "INDIVIDUAL_ROOM_CONTROL");
        if (!recognized) diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-EMIT-010", "Emitter/control IDs are retained as declared project data; no dedicated H 5056 table-row resolver exists for this exact ID."));
        var isSurfaceHeating = Recognized(emitter, "FLOOR_HEATING", "SURFACE_HEATING");
        if (heatedEnvelopeSurfaces.Length > 0 && !isSurfaceHeating)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-EMIT-051", "Heated envelope surfaces are relevant to H 5056 Annex A only for a surface-heating emitter; associations are ignored for this emitter type."));
        var zoneIds = zones.Select(x => x.CoreZone!.Id).ToHashSet();
        foreach (var surface in heatedEnvelopeSurfaces.Where(x => !zoneIds.Contains(x.CoreElement!.ZoneId)))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-EMIT-052", $"Heated envelope surface '{surface.CoreElement!.Id.Value}' does not belong to a connected heating zone."));
        var associations = isSurfaceHeating
            ? heatedEnvelopeSurfaces.Where(x => zoneIds.Contains(x.CoreElement!.ZoneId))
                .GroupBy(x => x.CoreElement!.ZoneId)
                .Select(g => new H5056SurfaceHeatingEnvelopeAssociation(
                    g.Key,
                    g.Select(x => x.CoreElement!.Id.Value).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                    emitter,
                    "Grasshopper Phase 5.1 explicit heated-envelope-surface association for H 5056 Annex A"))
                .ToArray()
            : Array.Empty<H5056SurfaceHeatingEnvelopeAssociation>();
        if (isSurfaceHeating && associations.Length == 0)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-EMIT-053", "Surface heating is selected without explicit heated-envelope-surface associations. Annex A source-exact calculation remains fail-closed until affected envelope elements are identified."));
        var data = new EawHeatEmissionData(zones.Select(x => x.CoreZone!.Id).ToArray(), emitter, control, flow, ret, associations, recognized,
            recognized ? "Recognized H 5056 authoring topology; final losses remain resolved by the selected H 5056 preset. Annex-A surface associations are explicit when provided." : "Declared project-specific emission topology.");
        var value = new EawHeatEmission($"{emitter}/{control}; {(flow.HasValue ? $"{flow:0.#}/{ret:0.#} °C" : "preset temperatures")}; zones={zones.Count}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawHeatEmissionGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Heat Emission", diagnostics)));
    }

    private static void SolveHeatingDistribution(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var type = RequiredText(da, 0, "Distribution Type ID", diagnostics, "EAW-GH-HDIST-001");
        var location = RequiredText(da, 1, "Location ID", diagnostics, "EAW-GH-HDIST-002");
        var lengths = EawDataAccess.NumberList(da, 2);
        var insulation = EmptyToNull(EawDataAccess.Text(da, 3));
        var fittingsInsulated = EawDataAccess.Boolean(da, 4, false);
        if (lengths.Count > 3) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-HDIST-003", "Pipe Lengths accepts at most three values: distribution, riser and branch length [m]."));
        if (lengths.Any(x => !double.IsFinite(x) || x < 0)) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-HDIST-004", "Pipe lengths must be finite and >= 0 m."));

        var typeRecognized = Recognized(type, "CENTRAL_TWO_PIPE", "CENTRAL", "DECENTRALIZED", "TWO_PIPE", "FOUR_PIPE");
        var locationValue = ParseHeatingPipeLocation(location);
        var insulationValue = ParseHeatingPipeInsulation(insulation);
        if (!typeRecognized) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-HDIST-010", "Distribution Type ID is not mapped to the H 5056 hydronic-distribution topology contract."));
        if (locationValue is null) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-HDIST-011", "Location ID must resolve to CONDITIONED or UNCONDITIONED for the H 5056 Eq. (66)-(70) route."));
        if (insulation is not null && insulationValue is null) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-HDIST-012", "Insulation ID is not a H 5056 Table 27 insulation row."));

        H5056HeatingDistributionAuthoringDefinition? core = null;
        if (typeRecognized && locationValue is not null && (insulation is null || insulationValue is not null) && lengths.Count <= 3 && lengths.All(x => double.IsFinite(x) && x >= 0.0))
        {
            core = new H5056HeatingDistributionAuthoringDefinition(
                DistributionLocation: locationValue,
                RiserLocation: locationValue,
                DistributionInsulation: insulationValue,
                RiserInsulation: insulationValue,
                BranchInsulation: insulationValue,
                DistributionFittingsInsulated: fittingsInsulated,
                RiserFittingsInsulated: fittingsInsulated,
                BranchFittingsInsulated: fittingsInsulated,
                DistributionLengthMetres: lengths.Count > 0 ? lengths[0] : null,
                RiserLengthMetres: lengths.Count > 1 ? lengths[1] : null,
                BranchLengthMetres: lengths.Count > 2 ? lengths[2] : null,
                SharedTwoPipeDistribution: Recognized(type, "CENTRAL_TWO_PIPE", "TWO_PIPE"),
                SourceId: "Grasshopper Phase 5.2 physical heating-distribution authoring").Validate();
        }
        var sourceClosed = core is not null;
        var data = new EawHeatingDistributionData(type, location, lengths, insulation, fittingsInsulated, core, sourceClosed,
            sourceClosed ? "Physical H 5056 Tables 25-28 authoring; no declared-loss shortcut." : "Heating-distribution authoring is fail-closed until physical IDs are resolvable.");
        var value = new EawHeatingDistribution($"{type}; {location}; lengths={lengths.Sum():0.###} m", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawHeatingDistributionGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Heating Distribution", diagnostics)));
    }

    private static void SolveHeatingStorage(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var type = RequiredText(da, 0, "Storage Type ID", diagnostics, "EAW-GH-HSTORE-001");
        var volume = EawDataAccess.Number(da, 1, 0);
        var location = RequiredText(da, 2, "Location ID", diagnostics, "EAW-GH-HSTORE-002");
        var connectionsInsulated = EawDataAccess.Boolean(da, 3, false);
        ValidatePositive(volume, "Storage Volume", "EAW-GH-HSTORE-003", diagnostics);
        var typeRecognized = Recognized(type, "BUFFER", "DHW_STORAGE", "COMBINED_STORAGE", "LOAD_BALANCING", "INDIRECT");
        var locationValue = ParseHeatingPipeLocation(location);
        if (!typeRecognized) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-HSTORE-010", "Storage Type ID is not mapped to a physical H 5056 storage topology."));
        if (locationValue is null) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-HSTORE-011", "Storage location must resolve to CONDITIONED or UNCONDITIONED; OUTSIDE/MIXED is not a printed Eq. (72) location state."));
        H5056HeatingStorageAuthoringDefinition? core = null;
        if (typeRecognized && locationValue is not null && double.IsFinite(volume) && volume > 0.0)
        {
            core = new H5056HeatingStorageAuthoringDefinition(
                ExplicitVolumeLitres: volume,
                Location: locationValue,
                ConnectionsInsulated: connectionsInsulated,
                SourceId: "Grasshopper Phase 5.2 physical heating-storage authoring").Validate();
        }
        var sourceClosed = core is not null;
        var data = new EawHeatingStorageData(type, volume, location, connectionsInsulated, core, sourceClosed,
            sourceClosed ? "Physical H 5056 Eq. (71)-(72) storage authoring; no annual declared-loss shortcut." : "Heating-storage authoring is fail-closed until physical topology is resolvable.");
        var value = new EawHeatingStorage($"{type}; {volume:0.###} l; {location}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawHeatingStorageGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Heating Storage", diagnostics)));
    }

    private static void SolveDhwSystem(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var zones = RequiredZones(da, 0, diagnostics);
        EawDataAccess.Contract<EawHeatingDistribution>(da, 1, out var distribution);
        EawDataAccess.Contract<EawHeatingStorage>(da, 2, out var storage);
        if (!EawDataAccess.Contract<EawHeatGenerator>(da, 3, out var generator) || generator.Data is null)
            throw new ArgumentException("A valid EAW heat generator is required.");
        var circulation = EawDataAccess.Boolean(da, 4, false);
        var sourceClosed = generator.Data.SourceInputsClosed && (distribution?.Data?.SourceInputsClosed ?? true) && (storage?.Data?.SourceInputsClosed ?? true);
        var data = new EawDhwSystemData(zones.Select(x => x.CoreZone!.Id).ToArray(), distribution?.Data, storage?.Data, generator.Data, circulation, sourceClosed,
            "Typed H 5056 DHW authoring chain; final monthly losses are resolved by the selected H 5056 production route.");
        var value = new EawDhwSystem($"DHW; zones={zones.Count}; generator={generator.Data.GeneratorKind}; circulation={circulation}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawDhwSystemGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW DHW System", diagnostics)));
    }

    private static void SolveBoiler(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var ghFuel = EawDataAccess.EnumValue(da, 0, Gh.EnergyCarrier.NaturalGas);
        var boilerType = EawDataAccess.EnumValue(da, 1, Gh.BoilerType.Standard);
        var year = EawDataAccess.Integer(da, 2, 2025);
        var power = EawDataAccess.Number(da, 3, 0);
        var combined = EawDataAccess.Boolean(da, 4, false);
        var smallStorage = EawDataAccess.Boolean(da, 5, false);
        var location = EmptyToNull(EawDataAccess.Text(da, 6));
        ValidatePositive(power, "Rated Power", "EAW-GH-BOILER-002", diagnostics);

        var fuelClass = ghFuel switch
        {
            Gh.EnergyCarrier.NaturalGas => H5056Section18FuelClass.Gaseous,
            Gh.EnergyCarrier.HeatingOil => H5056Section18FuelClass.Liquid,
            Gh.EnergyCarrier.SolidBiogenic => H5056Section18FuelClass.Solid,
            _ => (H5056Section18FuelClass?)null
        };
        if (!fuelClass.HasValue)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BOILER-003", $"Carrier {ghFuel} is not a Table-65/66/67 boiler fuel."));

        var family = boilerType switch
        {
            Gh.BoilerType.Standard => H5056Section18BoilerFamily.Standard,
            Gh.BoilerType.LowTemperature => H5056Section18BoilerFamily.LowTemperature,
            Gh.BoilerType.Condensing => H5056Section18BoilerFamily.Condensing,
            Gh.BoilerType.CombinationInstantaneous => H5056Section18BoilerFamily.CombinationInstantaneous,
            Gh.BoilerType.SolidHandFed => H5056Section18BoilerFamily.SolidHandFed,
            Gh.BoilerType.PelletAutomatic => H5056Section18BoilerFamily.PelletAutomatic,
            Gh.BoilerType.PelletCondensing => H5056Section18BoilerFamily.PelletCondensing,
            Gh.BoilerType.WoodChipAutomatic => H5056Section18BoilerFamily.WoodChipAutomatic,
            _ => throw new ArgumentOutOfRangeException(nameof(boilerType))
        };
        var gaseousOnly = family == H5056Section18BoilerFamily.CombinationInstantaneous;
        var solidOnly = family is H5056Section18BoilerFamily.SolidHandFed or H5056Section18BoilerFamily.PelletAutomatic
            or H5056Section18BoilerFamily.PelletCondensing or H5056Section18BoilerFamily.WoodChipAutomatic;
        if (fuelClass.HasValue && gaseousOnly && fuelClass != H5056Section18FuelClass.Gaseous)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BOILER-004", "Combination/instantaneous boiler is a Table-65 gaseous-fuel family."));
        if (fuelClass.HasValue && solidOnly && fuelClass != H5056Section18FuelClass.Solid)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BOILER-005", $"{boilerType} is a Table-67 solid-fuel family."));
        if (fuelClass.HasValue && !solidOnly && !gaseousOnly && fuelClass == H5056Section18FuelClass.Solid)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BOILER-006", $"{boilerType} belongs to Table 65/66 and cannot use SolidBiogenic."));

        H5056Section18BoilerSelector? selector = null;
        H5056Section18ResolvedDefaults? resolved = null;
        if (fuelClass.HasValue && !diagnostics.Any(IsError))
        {
            selector = new H5056Section18BoilerSelector(fuelClass.Value, family, year, power,
                family == H5056Section18BoilerFamily.CombinationInstantaneous && year >= 1994 ? smallStorage : null);
            try
            {
                resolved = H5056Section18BoilerDefaultCatalog.Resolve(selector);
                if (!resolved.SourceInputsClosed)
                    diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BOILER-018", $"{resolved.Row.SourceRowId} has no printed C/D coefficients for Eq.(326); η30 is unavailable and generic execution is fail-closed."));
            }
            catch (Exception ex)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BOILER-007", ex.Message));
            }
        }

        var carrier = ghFuel switch
        {
            Gh.EnergyCarrier.NaturalGas => H5056EnergyCarrier.NaturalGas,
            Gh.EnergyCarrier.HeatingOil => H5056EnergyCarrier.HeatingOil,
            Gh.EnergyCarrier.SolidBiogenic when family == H5056Section18BoilerFamily.SolidHandFed => H5056EnergyCarrier.LogWood,
            Gh.EnergyCarrier.SolidBiogenic when family == H5056Section18BoilerFamily.WoodChipAutomatic => H5056EnergyCarrier.WoodChips,
            Gh.EnergyCarrier.SolidBiogenic => H5056EnergyCarrier.Biomass,
            _ => H5056EnergyCarrier.Mixed
        };
        var kind = family == H5056Section18BoilerFamily.Condensing || family == H5056Section18BoilerFamily.PelletCondensing
            ? H5056GeneratorKind.CondensingBoiler
            : family == H5056Section18BoilerFamily.CombinationInstantaneous
                ? H5056GeneratorKind.CombinationBoiler
                : H5056GeneratorKind.Boiler;
        var overrides = new H5056SystemOverrides(NominalHeatingPowerKilowatts: power, NominalDhwPowerKilowatts: combined ? power : null);
        var sourceClosed = resolved?.SourceInputsClosed == true && !diagnostics.Any(IsError);
        if (carrier == H5056EnergyCarrier.HeatingOil)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-BOILER-019", "Table-66 coefficients and the Table-18 oil factor are resolved exactly, but no generic oil heating/DHW topology is registered in the current H 5056 preset layer. EAW Heating System will therefore fail closed rather than map oil to a gas preset."));
        var data = new EawHeatGeneratorData(kind, carrier, power, combined, boilerType.ToString(), year.ToString(System.Globalization.CultureInfo.InvariantCulture), location,
            null, null, null, null, null, null, overrides, sourceClosed,
            resolved is null ? "Table-65/66/67 physical selector could not be resolved." : resolved.SourceNote)
        {
            Section18BoilerSelector = selector
        };
        var value = new EawHeatGenerator($"{boilerType}; {ghFuel}; year={year}; {power:0.###} kW; row={resolved?.Row.SourceRowId ?? "BLOCKED"}; combined DHW={combined}",
            EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawHeatGeneratorGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Boiler", diagnostics)));
    }

    private static void SolveHeatPump(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var source = EawDataAccess.EnumValue(da, 0, Gh.HeatSource.OutdoorAir);
        var sink = EawDataAccess.EnumValue(da, 1, Gh.HeatSink.Water35);
        var power = EawDataAccess.Number(da, 2, 0);
        var periodProvided = EawDataAccess.TryEnumValue<Gh.HeatPumpConstructionPeriod>(da, 3, out var constructionPeriod);
        if (!periodProvided)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-HP-004", "Construction Period is required to select an exact H 5056-1 Table 41 column. The H 5056-2 wording 'ab 2005' is not accepted as an implicit production default."));
        var mode = EawDataAccess.EnumValue(da, 4, Gh.HeatPumpOperatingMode.Monovalent);
        var bivalence = EawDataAccess.NullableNumber(da, 5);
        EawDataAccess.Contract<EawHeatingStorage>(da, 6, out var storage);
        var dhw = EawDataAccess.Boolean(da, 7, false);
        ValidatePositive(power, "Rated Power", "EAW-GH-HP-001", diagnostics);
        if (mode != Gh.HeatPumpOperatingMode.Monovalent && !bivalence.HasValue)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-HP-002", "A bivalence point is required for bivalent heat-pump operation."));
        if (mode == Gh.HeatPumpOperatingMode.Monovalent && bivalence.HasValue)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-HP-010", "Bivalence point is ignored for monovalent operation."));

        H5056HeatingDhwPreset? hint = source == Gh.HeatSource.Groundwater && mode == Gh.HeatPumpOperatingMode.Monovalent
            ? H5056HeatingDhwPreset.EfhGroundwaterHeatPump
            : source == Gh.HeatSource.OutdoorAir && mode == Gh.HeatPumpOperatingMode.BivalentAlternative
                ? H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler
                : null;

        var corePeriod = (H5056HeatPumpConstructionPeriod)(int)constructionPeriod;
        H5056HeatPumpSourceSinkFamily? family = source switch
        {
            Gh.HeatSource.OutdoorAir when sink != Gh.HeatSink.DomesticHotWater => H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,
            Gh.HeatSource.Groundwater => H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater,
            Gh.HeatSource.Ground => H5056HeatPumpSourceSinkFamily.GroundBrineToWater,
            Gh.HeatSource.Wastewater => H5056HeatPumpSourceSinkFamily.WastewaterWaterOrBrineToWater,
            Gh.HeatSource.ExhaustAir when sink == Gh.HeatSink.DomesticHotWater => H5056HeatPumpSourceSinkFamily.IndoorOrExhaustAirToDhw,
            _ => null,
        };
        var technologyExecutable = family.HasValue && H5056HeatPumpTechnologyRegistry.Resolve(family.Value).State == H5056HeatPumpTechnologyState.ImplementedSourceRoute;
        var exactTable41 = periodProvided && family.HasValue
            ? H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family.Value, corePeriod)
            : (double?)null;
        var sourceClosed = periodProvided
            && technologyExecutable
            && sink == Gh.HeatSink.Water35
            && hint == H5056HeatingDhwPreset.EfhGroundwaterHeatPump
            && mode == Gh.HeatPumpOperatingMode.Monovalent;

        if (!technologyExecutable)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-HP-011", "The selected source/sink family is not an integrated H 5056 Table 43/45 production route. It remains typed and visible but fails closed; no air/water or water/water fallback is used."));
        else if (!sourceClosed)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-HP-012", "The heat-pump technology and Table 41 period are typed, but this complete topology is not source-closed for generic production in Phase 5.4. Bivalent-alternative exact-Bp and combined RH/DHW semantics remain explicit reconciliations/blockers."));

        var overrides = new H5056SystemOverrides(NominalHeatingPowerKilowatts: power,
            HeatingFlowTemperatureCelsius: SinkFlow(sink), HeatingReturnTemperatureCelsius: SinkReturn(sink),
            HeatPumpBivalenceTemperatureCelsius: bivalence,
            HeatPumpConstructionPeriod: periodProvided ? corePeriod : null);
        var sourceNote = periodProvided && family.HasValue
            ? $"H 5056 heat-pump authoring contract; Table 41 period={corePeriod}, f0={exactTable41:0.###}. Table 43/45 and topology readiness remain fail-closed where not integrated."
            : "H 5056 heat-pump authoring contract; exact Table 41 construction period is missing.";
        var data = new EawHeatGeneratorData(mode == Gh.HeatPumpOperatingMode.Monovalent ? H5056GeneratorKind.HeatPump : H5056GeneratorKind.BivalentHeatPump,
            H5056EnergyCarrier.Electricity, power, dhw, "HEAT_PUMP", periodProvided ? corePeriod.ToString() : null, null, null, source.ToString(), sink.ToString(), mode.ToString(),
            bivalence, hint, overrides, sourceClosed, sourceNote, Primary: null, Secondary: null);
        if (storage?.Data is not null && storage.Data.VolumeLitres <= 0)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-HP-003", "Connected buffer storage has non-positive volume."));
        var value = new EawHeatGenerator($"{source}/{sink}; {(periodProvided ? constructionPeriod.ToString() : "MISSING-PERIOD")}; {mode}; {power:0.###} kW; DHW={dhw}", EawFingerprint.Of(new { data, Storage = storage?.Data }), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawHeatGeneratorGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Heat Pump", diagnostics)));
    }

    private static void SolveDistrictHeat(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var stage = EawDataAccess.EnumValue(da, 0, Gh.DistrictHeatStage.Secondary);
        var power = EawDataAccess.NullableNumber(da, 1);
        var combined = EawDataAccess.Boolean(da, 2, false);
        var network = EmptyToNull(EawDataAccess.Text(da, 3));
        ValidatePositiveOptional(power, "Rated Power", "EAW-GH-DH-001", diagnostics);
        var overrides = new H5056SystemOverrides(NominalHeatingPowerKilowatts: power, NominalDhwPowerKilowatts: combined ? power : null);
        var data = new EawHeatGeneratorData(H5056GeneratorKind.DistrictHeating, H5056EnergyCarrier.DistrictHeat, power, combined,
            $"DISTRICT_HEAT_{stage.ToString().ToUpperInvariant()}", null, null, network, null, null, stage.ToString(), null, null,
            overrides, true, "H 5056 district-heating authoring route; building-family preset is resolved at EAW Heating System.");
        var value = new EawHeatGenerator($"District heat {stage}; P={(power.HasValue ? power.Value.ToString("0.###") : "default")} kW; combined={combined}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawHeatGeneratorGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW District Heat", diagnostics)));
    }

    private static void SolveElectricHeating(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var type = RequiredText(da, 0, "Type ID", diagnostics, "EAW-GH-ELEC-001");
        var power = EawDataAccess.NullableNumber(da, 1);
        var dhw = EawDataAccess.Boolean(da, 2, false);
        ValidatePositiveOptional(power, "Rated Power", "EAW-GH-ELEC-002", diagnostics);
        var direct = Recognized(type, "DIRECT", "DIRECT_ELECTRIC", "ELECTRIC_BOILER", "ELECTRIC_STORAGE");
        if (!direct) diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-ELEC-010", "Electric-heating type is retained as declared data. Only the direct-electric H 5056 route with the associated PV authoring branch is source-registered in the certified core."));
        var overrides = new H5056SystemOverrides(NominalHeatingPowerKilowatts: power, NominalDhwPowerKilowatts: dhw ? power : null);
        var data = new EawHeatGeneratorData(H5056GeneratorKind.DirectElectric, H5056EnergyCarrier.Electricity, power, dhw, type,
            null, null, null, null, null, null, null, H5056HeatingDhwPreset.EfhPvDirectElectric, overrides, direct,
            "Direct-electric H 5056 route. A compatible PV system is required before model authoring is calculation-ready.");
        var value = new EawHeatGenerator($"{type}; P={(power.HasValue ? power.Value.ToString("0.###") : "default")} kW; DHW={dhw}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawHeatGeneratorGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Electric Heating", diagnostics)));
    }

    private static void SolveBivalentGenerator(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        if (!EawDataAccess.Contract<EawHeatGenerator>(da, 0, out var primary) || primary.Data is null)
            throw new ArgumentException("A valid primary heat generator is required.");
        if (!EawDataAccess.Contract<EawHeatGenerator>(da, 1, out var secondary) || secondary.Data is null)
            throw new ArgumentException("A valid secondary heat generator is required.");
        var mode = EawDataAccess.EnumValue(da, 2, Gh.BivalentOperatingMode.Alternative);
        var point = EawDataAccess.Number(da, 3, double.NaN);
        if (!double.IsFinite(point)) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BIV-001", "Bivalence point must be finite."));
        var exact = mode == Gh.BivalentOperatingMode.Alternative && primary.Data.GeneratorKind is H5056GeneratorKind.HeatPump or H5056GeneratorKind.BivalentHeatPump &&
                    string.Equals(primary.Data.HeatSource, Gh.HeatSource.OutdoorAir.ToString(), StringComparison.Ordinal) &&
                    secondary.Data.EnergyCarrier == H5056EnergyCarrier.LogWood;
        if (!exact) diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-BIV-010", "Only the source-registered air/water heat-pump + manually fed logwood-boiler alternative route is executable in the certified H 5056 core."));
        var overrides = primary.Data.Overrides with { HeatPumpBivalenceTemperatureCelsius = point };
        var data = new EawHeatGeneratorData(H5056GeneratorKind.BivalentHeatPump, H5056EnergyCarrier.Mixed,
            primary.Data.RatedPowerKilowatts, primary.Data.CombinedDhw || secondary.Data.CombinedDhw, "BIVALENT",
            null, null, null, primary.Data.HeatSource, primary.Data.HeatSink, mode.ToString(), point,
            exact ? H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler : null,
            overrides, exact && primary.Data.SourceInputsClosed && secondary.Data.SourceInputsClosed,
            "Typed bivalent H 5056 generator chain.", primary.Data, secondary.Data);
        var value = new EawHeatGenerator($"Bivalent {mode}; θbiv={point:0.##} °C; {primary.Data.GeneratorKind}+{secondary.Data.GeneratorKind}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawHeatGeneratorGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Bivalent Generator", diagnostics)));
    }

    private static void SolveHeatingSystem(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var zones = RequiredZones(da, 0, diagnostics);
        if (!EawDataAccess.Contract<EawHeatEmission>(da, 1, out var emission) || emission.Data is null)
            throw new ArgumentException("A valid EAW Heat Emission definition is required.");
        EawDataAccess.Contract<EawHeatingDistribution>(da, 2, out var distribution);
        EawDataAccess.Contract<EawHeatingStorage>(da, 3, out var storage);
        if (!EawDataAccess.Contract<EawHeatGenerator>(da, 4, out var generator) || generator.Data is null)
            throw new ArgumentException("A valid EAW heat generator is required.");
        EawDataAccess.Contract<EawDhwSystem>(da, 5, out var dhw);
        ValidateSameZoneSet(zones.Select(x => x.CoreZone!.Id), emission.Data.ZoneIds, "heat emission", diagnostics);
        if (dhw?.Data is not null) ValidateSameZoneSet(zones.Select(x => x.CoreZone!.Id), dhw.Data.ZoneIds, "DHW system", diagnostics);

        var preset = ResolveDetailedPreset(zones, generator.Data, diagnostics);
        var metadata = H5056HeatingDhwCatalog.Metadata(preset);
        ValidatePresetZoneFamily(metadata, zones, diagnostics);
        var overrides = generator.Data.Overrides with
        {
            HeatingFlowTemperatureCelsius = emission.Data.DesignSupplyTemperatureCelsius ?? generator.Data.Overrides.HeatingFlowTemperatureCelsius,
            HeatingReturnTemperatureCelsius = emission.Data.DesignReturnTemperatureCelsius ?? generator.Data.Overrides.HeatingReturnTemperatureCelsius,
        };
        var heatingStorageTopology = storage?.Data is null
            ? Array.Empty<H5056StorageTopologyDescriptor>()
            : new[] { new H5056StorageTopologyDescriptor(H5056StorageServiceRole.SpaceHeating, storage.Data.StorageTypeId, storage.Data.VolumeLitres, storage.Data.LocationId, "Grasshopper detailed heating storage") };
        var dhwStorageTopology = dhw?.Data?.Storage is null
            ? Array.Empty<H5056StorageTopologyDescriptor>()
            : new[] { new H5056StorageTopologyDescriptor(H5056StorageServiceRole.DomesticHotWater, dhw.Data.Storage.StorageTypeId, dhw.Data.Storage.VolumeLitres, dhw.Data.Storage.LocationId, "Grasshopper detailed DHW storage") };
        var storageTopology = heatingStorageTopology.Concat(dhwStorageTopology).Select(x => x.Validate()).ToArray();
        var generatorClassification = new H5056GeneratorClassification(
            generator.Data.GeneratorKind, generator.Data.EnergyCarrier, generator.Data.TypeId, generator.Data.YearClassId, generator.Data.RatedPowerKilowatts)
        {
            Section18BoilerSelector = generator.Data.Section18BoilerSelector,
            IndependentProductionGenerator = generator.Data.GeneratorKind == H5056GeneratorKind.HeatPump &&
                string.Equals(generator.Data.OperatingMode, "Monovalent", StringComparison.OrdinalIgnoreCase),
            HeatPumpSourceSinkFamily = generator.Data.HeatSource?.Trim().ToUpperInvariant() switch
            {
                "OUTDOORAIR" => H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,
                "GROUNDWATER" => H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater,
                "GROUND" => H5056HeatPumpSourceSinkFamily.GroundBrineToWater,
                "WASTEWATER" => H5056HeatPumpSourceSinkFamily.WastewaterWaterOrBrineToWater,
                "EXHAUSTAIR" => H5056HeatPumpSourceSinkFamily.IndoorOrExhaustAirToDhw,
                _ => null
            }
        };
        var definitions = zones.Select(z => new H5056HeatingDhwDefinition(z.CoreZone!.Id, preset, "Grasshopper Phase 5.2 detailed H 5056 authoring", overrides)
        {
            DwellingUnitContext = new H5056DwellingUnitContext(z.NumberOfDwellingUnits).Validate(),
            StorageTopology = storageTopology,
            SurfaceHeatingEnvelopeAssociations = emission.Data.SurfaceHeatingEnvelopeAssociations.Where(x => x.ZoneId == z.CoreZone.Id).ToArray(),
            GeneratorClassification = generatorClassification,
            HeatingDistributionAuthoring = distribution?.Data?.CoreDefinition,
            HeatingStorageAuthoring = storage?.Data?.CoreDefinition,
        }).ToArray();
        var defaults = H5056NormativeDefaults.Resolve(metadata);
        var sourceClosed = generator.Data.SourceInputsClosed && emission.Data.SourceInputsClosed &&
                           (distribution?.Data?.SourceInputsClosed ?? true) && (storage?.Data?.SourceInputsClosed ?? true) &&
                           (dhw?.Data?.SourceInputsClosed ?? true) && defaults.SourceInputsClosed;
        if (!sourceClosed) diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-HSYS-010", "The detailed chain is executable through a registered H 5056 production preset, but at least one authored subcomponent remains source-open or relies on a reconciled default row."));
        var data = new EawHeatingSystemData(zones.Select(x => x.CoreZone!.Id).ToArray(), emission.Data, distribution?.Data, storage?.Data, generator.Data,
            dhw?.Data, definitions, preset, sourceClosed, $"Resolved to {metadata.DisplayName}. {defaults.SourceNote}")
        { ResolvedGenerationPlant = UniversalGenerationRuntime.Resolve(generator.Data) };
        var value = new EawHeatingSystem($"{metadata.DisplayName}; zones={zones.Count}; source-closed={sourceClosed}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawHeatingSystemGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Heating System", diagnostics)));
    }

    private static void SolveRltUnit(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var zones = RequiredZones(da, 0, diagnostics);
        var kind = EawDataAccess.EnumValue(da, 1, Gh.RltSystemKind.AirRenewal);
        var conditioning = EawDataAccess.EnumValue(da, 2, Gh.RltConditioning.None);
        var airflow = EawDataAccess.Number(da, 3, 0);
        var recovery = EawDataAccess.EnumValue(da, 4, Gh.HeatRecoveryType.None);
        var supply = EawDataAccess.NullableNumber(da, 5);
        var extract = EawDataAccess.NullableNumber(da, 6);
        var operatingProfile = EmptyToNull(EawDataAccess.Text(da, 7));
        ValidatePositive(airflow, "Design Air Flow", "EAW-GH-RLT-001", diagnostics);
        ValidateNonNegativeOptional(supply, "Supply SFP", "EAW-GH-RLT-002", diagnostics);
        ValidateNonNegativeOptional(extract, "Extract SFP", "EAW-GH-RLT-003", diagnostics);
        var hr = recovery switch { Gh.HeatRecoveryType.Sensible => H5057HeatRecoveryKind.Heat, Gh.HeatRecoveryType.Enthalpy => H5057HeatRecoveryKind.HeatAndMoisture, _ => H5057HeatRecoveryKind.None };
        var h5057Kind = kind switch { Gh.RltSystemKind.ConstantVolumeProcess => H5057SystemKind.ConstantVolumeProcess, Gh.RltSystemKind.VariableVolumeProcess => H5057SystemKind.VariableVolumeProcess, _ => H5057SystemKind.AirRenewal };
        var h5057Condition = conditioning switch { Gh.RltConditioning.Heating => H5057ConditioningKind.Heating, Gh.RltConditioning.HeatingHumidificationCooling => H5057ConditioningKind.HeatingHumidificationCooling, _ => H5057ConditioningKind.None };

        var ghHumidity = EawDataAccess.EnumValue(da, 8, Gh.HumidityRequirement.None);
        var ghHumidifier = EawDataAccess.EnumValue(da, 9, Gh.HumidifierKind.None);
        var ghEvapType = EawDataAccess.EnumValue(da, 10, Gh.EvaporativeHumidifierType.RecirculatingSpray);
        var ghEvapControl = EawDataAccess.EnumValue(da, 11, Gh.EvaporativeControlKind.SpeedControlled);
        var humiditySetpoint = EawDataAccess.NullableNumber(da, 12);
        var ghSteam = EawDataAccess.EnumValue(da, 13, Gh.SteamHumidifierTechnology.ElectricElectrodeOrResistance);
        var heatRecoveryFraction = EawDataAccess.NullableNumber(da, 14);
        var moistureRecoveryFraction = EawDataAccess.NullableNumber(da, 15);
        var ghAirTopology = EawDataAccess.EnumValue(da, 16, Gh.AirHeatingTopology.None);
        var ghAirLoss = EawDataAccess.EnumValue(da, 17, Gh.AirDistributionLossKind.InsideConditionedZone);
        var externalDuctSurface = EawDataAccess.NullableNumber(da, 18);
        var emissionEfficiency = EawDataAccess.NullableNumber(da, 19) ?? 1.0;
        var transferEfficiency = EawDataAccess.NullableNumber(da, 20) ?? 0.95;
        var directSecondStageShare = EawDataAccess.NullableNumber(da, 21);
        var ghFrost = EawDataAccess.EnumValue(da, 22, Gh.FrostPreheaterControlKind.None);
        var frostAirLeakageEfficiency = EawDataAccess.NullableNumber(da, 23);
        var frostDesignOutdoorTemperature = EawDataAccess.NullableNumber(da, 24);
        var frostRuntimeHours = EawDataAccess.NullableNumber(da, 25);

        ValidateUnitIntervalOptional(heatRecoveryFraction, "Heat Recovery Efficiency", "EAW-GH-RLT-014", diagnostics);
        ValidateUnitIntervalOptional(moistureRecoveryFraction, "Moisture Recovery Efficiency", "EAW-GH-RLT-015", diagnostics);
        ValidateNonNegativeOptional(externalDuctSurface, "External Duct Surface", "EAW-GH-RLT-016", diagnostics);
        if (!double.IsFinite(emissionEfficiency) || emissionEfficiency <= 0 || emissionEfficiency > 1)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-RLT-017", "Air-heating emission efficiency must be within (0,1]."));
        if (!double.IsFinite(transferEfficiency) || transferEfficiency <= 0 || transferEfficiency > 1)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-RLT-018", "Air-heating transfer efficiency must be within (0,1]."));
        ValidateUnitIntervalOptional(directSecondStageShare, "Direct Second Stage Share", "EAW-GH-RLT-019", diagnostics);
        ValidateUnitIntervalOptional(frostAirLeakageEfficiency, "Frost eta_L", "EAW-GH-RLT-020", diagnostics);
        ValidateNonNegativeOptional(frostRuntimeHours, "Frost Runtime", "EAW-GH-RLT-021", diagnostics);

        var humidity = ghHumidity switch
        {
            Gh.HumidityRequirement.WithTolerance => H5057HumidityRequirement.WithTolerance,
            Gh.HumidityRequirement.WithoutTolerance => H5057HumidityRequirement.WithoutTolerance,
            _ => H5057HumidityRequirement.None,
        };
        var humidifierKind = ghHumidifier switch
        {
            Gh.HumidifierKind.Evaporative => H5057HumidifierKind.Evaporative,
            Gh.HumidifierKind.Steam => H5057HumidifierKind.Steam,
            _ => H5057HumidifierKind.None,
        };
        H5057HumidifierDefinition? humidifier = humidifierKind switch
        {
            H5057HumidifierKind.None => H5057HumidifierDefinition.None,
            H5057HumidifierKind.Evaporative => new H5057HumidifierDefinition(
                H5057HumidifierKind.Evaporative, humidity,
                (H5057EvaporativeHumidifierType)(int)ghEvapType, (H5057EvaporativeControlKind)(int)ghEvapControl,
                humiditySetpoint, null, false,
                "Grasshopper canonical H 5056-1 Table 61 topology; Eq. (258)/(260) is resolved in Phase 5.6."),
            H5057HumidifierKind.Steam => new H5057HumidifierDefinition(
                H5057HumidifierKind.Steam, humidity, SteamTechnology: (H5057SteamHumidifierTechnology)(int)ghSteam,
                SourceInputsClosed: true, SourceNote: "Grasshopper canonical H 5056-1 Table 62 technology/carrier selector; Eq. (259) is resolved in Phase 5.6."),
            _ => null,
        };
        try
        {
            humidifier?.Validate();
            if (humidifier?.Kind == H5057HumidifierKind.Evaporative)
            {
                _ = H5056HumidificationCatalog.ResolveTable61(humidifier.EvaporativeType!.Value, humidifier.EvaporativeControl!.Value, humidifier.HumiditySetpointGramsPerKilogram!.Value);
                humidifier = humidifier with { SourceInputsClosed = true, SourceNote = "Grasshopper source-exact H 5056-1 Table 61 row; Eq. (258)/(260) Phase 5.6 route." };
            }
        }
        catch (Exception ex) { diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-RLT-011", ex.Message)); }
        if (h5057Condition == H5057ConditioningKind.HeatingHumidificationCooling && humidifierKind == H5057HumidifierKind.None)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-RLT-012", "Heating/Humidification/Cooling conditioning requires an explicit humidifier topology."));
        if (h5057Condition != H5057ConditioningKind.HeatingHumidificationCooling && humidifierKind != H5057HumidifierKind.None && humidity == H5057HumidityRequirement.None)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-RLT-013", "A humidifier requires an explicit humidity requirement."));

        var airTopology = (H5057AirHeatingTopology)(int)ghAirTopology;
        var airLossKind = (H5057AirDistributionLossKind)(int)ghAirLoss;
        H5057AirHeatingDefinition? airHeating = airTopology == H5057AirHeatingTopology.None ? null : new H5057AirHeatingDefinition(
            airTopology, airLossKind, emissionEfficiency, transferEfficiency, externalDuctSurface, directSecondStageShare,
            SourceInputsClosed: true, SourceNote: "Grasshopper Phase 5.6 H 5056-1 §11 physical air-heating authoring.");
        try { airHeating?.Validate(); } catch (Exception ex) { diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-RLT-022", ex.Message)); if (airHeating is not null) airHeating = airHeating with { SourceInputsClosed = false }; }
        if (h5057Condition != H5057ConditioningKind.None && airHeating is null)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-RLT-023", "Conditioned RLT heating requires an explicit Air Heating Topology for H 5056 Eq. (178)-(189)."));
        if (h5057Condition == H5057ConditioningKind.None && airHeating is not null)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-RLT-024", "Air Heating Topology is declared while RLT Conditioning is None."));
        if (airTopology is H5057AirHeatingTopology.CentralOutdoorAirDirect or H5057AirHeatingTopology.CentralOutdoorAirCombined)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-H5056-AIR-028", "Direct/combined §11 Qcorr allocation is source-open (NAQ-H5056-017); authoring is preserved but H 5056 production remains fail-closed."));
        if (airTopology is H5057AirHeatingTopology.CentralMixedAir or H5057AirHeatingTopology.CentralRecirculation)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-H5056-AIR-029", "Central mixed-air/recirculation §11 calculation is explicitly outside the currently calculable source route; H 5056 production remains fail-closed."));

        var recoveryClosed = recovery switch
        {
            Gh.HeatRecoveryType.None => true,
            Gh.HeatRecoveryType.Sensible => heatRecoveryFraction.HasValue,
            Gh.HeatRecoveryType.Enthalpy => heatRecoveryFraction.HasValue && moistureRecoveryFraction.HasValue,
            _ => false,
        };
        if (!recoveryClosed)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-RLT-010", "Selected heat recovery requires explicit source-bound heat/moisture recovery efficiencies."));

        var frostControl = (H5057FrostPreheaterControlKind)(int)ghFrost;
        var residentialFlags = zones.Select(x => x.CoreZone!.ResolveUsageProfile(UsageProfiles).Group == UsageProfileGroup.Residential).Distinct().ToArray();
        if (frostControl != H5057FrostPreheaterControlKind.None && residentialFlags.Length != 1)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-RLT-025", "One frost-protection definition cannot span mixed residential/non-residential zone families."));
        H5057FrostProtectionDefinition? frost = null;
        if (frostControl != H5057FrostPreheaterControlKind.None)
        {
            var frostClosed = frostControl == H5057FrostPreheaterControlKind.Uncontrolled && heatRecoveryFraction.HasValue && frostAirLeakageEfficiency.HasValue && frostDesignOutdoorTemperature.HasValue && frostRuntimeHours.HasValue && airflow > 0 && residentialFlags.Length == 1;
            frost = new H5057FrostProtectionDefinition(
                frostControl, residentialFlags.Length == 1 && residentialFlags[0], heatRecoveryFraction, frostAirLeakageEfficiency,
                airflow > 0 ? airflow : null, frostDesignOutdoorTemperature,
                ExplicitUncontrolledRuntimeHours: frostControl == H5057FrostPreheaterControlKind.Uncontrolled ? frostRuntimeHours : null,
                MonthlyControlledIntervals: null,
                SourceInputsClosed: frostClosed,
                SourceNote: frostControl == H5057FrostPreheaterControlKind.Uncontrolled
                    ? "Grasshopper Phase 5.6 Eq. (190)-(195) explicit-runtime frost topology; runtime is source-bound, not inferred from the defective cross-reference."
                    : "Controlled Eq. (196) requires explicit monthly temperature-duration bins; flat GH authoring remains fail-closed.");
            try { frost.Validate(); }
            catch (Exception ex) { diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-H5056-AIR-030", ex.Message)); frost = frost with { SourceInputsClosed = false }; }
        }

        var sourceClosed = recoveryClosed && (humidifier?.SourceInputsClosed ?? true) && (airHeating?.SourceInputsClosed ?? true) && (frost?.SourceInputsClosed ?? true);
        var data = RltData(zones, "ADVANCED", h5057Kind, h5057Condition, airflow, hr, heatRecoveryFraction, moistureRecoveryFraction, humidifier,
            supply, extract, supply is null && extract is null, sourceClosed, "Advanced H 5057/H 5056 Phase 5.6 canonical RLT authoring route.", operatingProfile, airHeating, frost);
        var value = new EawRltSystem($"{kind}/{conditioning}; {airflow:0.###} m³/h; HR={recovery}; zones={zones.Count}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawRltSystemGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW RLT Unit", diagnostics)));
    }

    private static void SolveCoolingDistribution(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var type = RequiredText(da, 0, "Distribution Type ID", diagnostics, "EAW-GH-CDIST-001");
        var efficiency = EawDataAccess.NullableNumber(da, 1);
        var pumpId = EmptyToNull(EawDataAccess.Text(da, 2));
        var flow = EawDataAccess.NullableNumber(da, 3);
        var pressure = EawDataAccess.NullableNumber(da, 4);
        if (efficiency.HasValue && (!double.IsFinite(efficiency.Value) || efficiency is <= 0 or > 1)) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-CDIST-002", "Declared distribution efficiency must be within (0,1]."));
        ValidatePositiveOptional(flow, "Design Flow", "EAW-GH-CDIST-003", diagnostics);
        ValidatePositiveOptional(pressure, "Design Pressure", "EAW-GH-CDIST-004", diagnostics);
        var normalized = Normalize(type);
        H5058PumpCircuitDefinition? pump = normalized switch
        {
            "directexpansion" or "direct" or "decentralized" => null,
            "chilledwater" or "rltchilledwater" => new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator,
                H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.CentralAirCooler,
                DeclaredDesignPressurePascal: pressure, DeclaredDesignVolumeFlowCubicMetresPerSecond: flow,
                SourceNote: "Grasshopper Phase 4.3 declared chilled-water distribution"),
            "staticchilledwater" or "fancoil" or "coolingceiling" => new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator,
                H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.CoolingCeilingOrConvector,
                DeclaredDesignPressurePascal: pressure, DeclaredDesignVolumeFlowCubicMetresPerSecond: flow,
                SourceNote: "Grasshopper Phase 4.3 declared static chilled-water distribution"),
            _ => null,
        };
        var recognized = normalized is "directexpansion" or "direct" or "decentralized" or "chilledwater" or "rltchilledwater" or "staticchilledwater" or "fancoil" or "coolingceiling";
        if (!recognized) diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-CDIST-010", "Cooling distribution ID is retained but has no exact H 5058 pump-circuit mapping."));
        var data = new EawCoolingDistributionData(type, efficiency, pumpId, flow, pressure, pump, recognized,
            recognized ? "Mapped to typed H 5058 distribution/pump topology." : "Declared source-open cooling distribution.");
        var value = new EawCoolingDistribution($"{type}; η={(efficiency.HasValue ? efficiency.Value.ToString("0.###") : "default")}; pump={pumpId ?? "default"}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawCoolingDistributionGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Cooling Distribution", diagnostics)));
    }

    private static void SolveCoolingGenerator(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var type = EawDataAccess.EnumValue(da, 0, Gh.CoolingGeneratorType.CompressionAirCooled);
        var carrier = EawDataAccess.EnumValue(da, 1, Gh.EnergyCarrier.Electricity);
        var capacity = EawDataAccess.Number(da, 2, 0);
        var eer = EawDataAccess.NullableNumber(da, 3);
        var rejection = EmptyToNull(EawDataAccess.Text(da, 4));
        ValidatePositive(capacity, "Rated Capacity", "EAW-GH-CGEN-001", diagnostics);
        ValidatePositiveOptional(eer, "EER / COP Override", "EAW-GH-CGEN-002", diagnostics);
        if (type == Gh.CoolingGeneratorType.Passive)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-CGEN-003", "No source-closed passive-cooling final-energy route exists in the certified H 5058 core."));
        var kind = type switch
        {
            Gh.CoolingGeneratorType.CompressionAirCooled => H5058CoolingSystemKind.AirCooledRoomCompression,
            Gh.CoolingGeneratorType.CompressionWaterCooled => H5058CoolingSystemKind.WaterCooledCentralCompression,
            Gh.CoolingGeneratorType.Absorption => H5058CoolingSystemKind.AbsorptionActivatedSlab,
            Gh.CoolingGeneratorType.DistrictCooling => H5058CoolingSystemKind.DistrictCooling,
            _ => H5058CoolingSystemKind.None,
        };
        var finalCarrier = ToH5050Carrier(carrier);
        if ((type is Gh.CoolingGeneratorType.CompressionAirCooled or Gh.CoolingGeneratorType.CompressionWaterCooled) && finalCarrier != H5050EnergyCarrier.Electricity)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-CGEN-004", "Compression cooling requires Electricity as final-energy carrier."));
        var machine = new H5058GeneratorMachineDefinition("GH-CGEN-" + EawFingerprint.Short(new { type, capacity, eer, rejection }), capacity,
            kind, DeclaredEnergyEfficiencyRatio: type is Gh.CoolingGeneratorType.Absorption or Gh.CoolingGeneratorType.DistrictCooling ? null : eer,
            DeclaredAbsorptionThermalRatio: type == Gh.CoolingGeneratorType.Absorption ? eer : null,
            UseNormativeDefaults: !eer.HasValue);
        var sourceClosed = kind != H5058CoolingSystemKind.None && (eer.HasValue || type is Gh.CoolingGeneratorType.DistrictCooling);
        if (!eer.HasValue && type is not Gh.CoolingGeneratorType.DistrictCooling)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-CGEN-010", "No EER/COP override supplied; H 5058 normative generation defaults will be used where the selected topology supports them."));
        var data = new EawCoolingGeneratorData(kind, finalCarrier, capacity, eer, rejection, machine, sourceClosed,
            sourceClosed ? "Declared coefficient or source-registered district-cooling route." : "H 5058 normative generation-default route; source closure depends on the full topology.");
        var value = new EawCoolingGenerator($"{type}; {capacity:0.###} kW; carrier={carrier}; EER/COP={(eer.HasValue ? eer.Value.ToString("0.###") : "normative")}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawCoolingGeneratorGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Cooling Generator", diagnostics)));
    }

    private static void SolveCoolingSystem(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var zones = RequiredZones(da, 0, diagnostics);
        var emissionId = RequiredText(da, 1, "Emission Type ID", diagnostics, "EAW-GH-CSYS-001");
        EawDataAccess.Contract<EawCoolingDistribution>(da, 2, out var distribution);
        EawDataAccess.Contract<EawHeatingStorage>(da, 3, out var storage);
        if (!EawDataAccess.Contract<EawCoolingGenerator>(da, 4, out var generator) || generator.Data is null)
            throw new ArgumentException("A valid EAW Cooling Generator is required.");
        EawDataAccess.Contract<EawRltSystem>(da, 5, out var rlt);
        var definition = BuildCoolingDefinition(zones.Select(x => x.CoreZone!.Id).ToArray(), emissionId, distribution?.Data, storage?.Data, generator.Data, rlt?.Data, diagnostics);
        var sourceClosed = generator.Data.SourceInputsClosed && (distribution?.Data?.SourceInputsClosed ?? true) && (rlt?.Data?.SourceInputsClosed ?? true) && definition.SourceInputsClosed;
        var data = new EawCoolingSystemData(zones.Select(x => x.CoreZone!.Id).ToArray(), emissionId, distribution?.Data, storage?.Data, generator.Data, rlt?.Data, definition,
            sourceClosed, definition.SourceNote);
        var value = new EawCoolingSystem($"{definition.SystemKind}; emission={emissionId}; zones={zones.Count}; source-closed={sourceClosed}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawCoolingSystemGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Cooling System", diagnostics)));
    }

    private static void SolveSolarThermal(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var surfaces = ResolveSurfaces(EawDataAccess.ObjectList(da, 0), "collector", diagnostics);
        // Phase 6.2 public-contract rebaseline: do not expose a one-item collector selector.
        // The currently source-registered H 5056 route is the vacuum-tube validation topology;
        // the physical collector type remains explicit in evidence, not as a fake user choice.
        const string type = "VACUUM_TUBE";
        var service = EawDataAccess.EnumValue(da, 1, Gh.CollectorService.Combined);
        EawDataAccess.Contract<EawHeatingSystem>(da, 2, out var heating);
        var horizon = EawDataAccess.Number(da, 3, 0);
        var pipe = EawDataAccess.NullableNumber(da, 4);
        if (!double.IsFinite(horizon) || horizon is < 0 or > 80) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-ST-002", "Horizon angle must be within 0..80°."));
        ValidateNonNegativeOptional(pipe, "Pipe Length Override", "EAW-GH-ST-003", diagnostics);
        var area = surfaces.Sum(x => x.AreaSquareMetres);
        var exact = Normalize(type) is "vacuumtube" or "vacuumcollector" && Math.Abs(area - 6.25) <= 0.05 &&
                    surfaces.All(x => Math.Abs(x.TiltDegrees - 45) <= 1 && AngularDelta(x.AzimuthDegrees, 180) <= 5) && Math.Abs(horizon - 10) <= 0.5;
        if (!exact) diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-ST-010", "The collector is authoring-valid, but only the 6.25 m² vacuum-tube S45° / 10° horizon route is source-registered in the certified H 5056 core."));
        var data = new EawSolarThermalData(surfaces, type, service.ToString(), area, horizon, pipe, heating?.ValueFingerprint, exact,
            exact ? "H 5056-2 Table 49 / H 5056-1 Eq. (160)-(177) source-registered route." : "Declared solar-thermal project configuration; H 5056 source closure remains open.");
        var value = new EawSolarThermalSystem($"{type}; {area:0.###} m²; {service}; source-closed={exact}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawSolarThermalSystemGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Solar Thermal", diagnostics)));
    }

    private static void SolvePhotovoltaic(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var areaInput = EawDataAccess.Number(da, 0, 0.0);
        var surfaceObjects = EawDataAccess.ObjectList(da, 1);
        if (!double.IsFinite(areaInput) || areaInput < 0.0)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-PV-001", "PV Area must be a finite value >= 0 m²."));

        var hasArea = areaInput > 1e-12;
        var hasSurfaces = surfaceObjects.Count > 0;
        if (hasArea && hasSurfaces)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-PV-002", "Use either PV Area or PV Surfaces, not both."));

        IReadOnlyList<EawSurfaceGeometryDescriptor> surfaces;
        if (hasSurfaces)
        {
            surfaces = ResolveSurfaces(surfaceObjects, "PV", diagnostics);
        }
        else if (hasArea)
        {
            surfaces = new[]
            {
                new EawSurfaceGeometryDescriptor(
                    areaInput, 0.0, 0.0,
                    $"PV_HORIZONTAL_AREA_{areaInput:G17}",
                    new EawGeometryUnitContext("m", 1.0, "Phase 6.7 numeric-area input; horizontal roof assumption"))
            };
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PV-100",
                "Numeric PV Area is interpreted as active module area on a horizontal roof (tilt 0°; azimuth immaterial)."));
        }
        else
        {
            var disabled = new EawPhotovoltaicSystem("PV disabled; area=0 m²", EawFingerprint.Of(new { pv = "disabled" }), false);
            da.SetData(0, new EawPhotovoltaicSystemGoo(disabled));
            da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Photovoltaic", new[]
            {
                EawDiagnosticsFactory.Info("EAW-GH-PV-000", "PV is disabled. Enter PV Area > 0 or connect PV Surfaces to activate it.")
            })));
            return;
        }

        var area = surfaces.Sum(x => x.AreaSquareMetres);
        const double etaPvm = 0.150; // H 5056-1 Table 52, Monokristallines Silicium
        const double fPva = 0.80;    // H 5056-1 Table 53, Auf Dach aufgesetzte / mäßig belüftete PV-Module
        var peakPower = area * etaPvm * 1.0; // inverse Eq.(204), Iref=1 kW/m²
        var zeroLegalPartition = new H5056PhotovoltaicPeakPowerPartition(0.0, 0.0, 0.0);
        var sourceClosed = !diagnostics.Any(IsError) && surfaces.Count > 0;
        var data = new EawPhotovoltaicData(
            surfaces,
            "ROOF_MOUNTED_MODERATELY_VENTILATED",
            area,
            zeroLegalPartition,
            sourceClosed,
            "Phase 6.7 independent physical PV. H 5056-1 Eq.(200)/(204), Table 52 ηPVM=0.150 (monocrystalline silicon), Table 53 fPVA=0.80 (roof-mounted/moderately ventilated). Legal SolG/Komp/Opt classification is intentionally not inferred.",
            peakPower, etaPvm, fPva, "MONOCRYSTALLINE_SILICON", true);
        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PV-101",
            $"Default PV: monocrystalline silicon, roof-mounted/moderately ventilated; area={area:0.###} m²; derived peak power={peakPower:0.###} kWp; ηPVM=0.150; fPVA=0.80."));
        if (hasSurfaces)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PV-102",
                "PV surface area, tilt and azimuth are derived from the connected geometry and evaluated independently in the climate irradiation model."));

        var value = new EawPhotovoltaicSystem(
            $"PV monocrystalline; roof-mounted; area={area:0.###} m²; Ppeak={peakPower:0.###} kWp",
            EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawPhotovoltaicSystemGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Photovoltaic", diagnostics)));
    }

    private static void SolveBattery(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var capacity = EawDataAccess.Number(da, 0, 0);
        var etaC = EawDataAccess.Number(da, 1, 0);
        var etaD = EawDataAccess.Number(da, 2, 0);
        var pC = EawDataAccess.Number(da, 3, 0);
        var pD = EawDataAccess.Number(da, 4, 0);
        var strategy = EawDataAccess.EnumValue(da, 5, Gh.BatteryDispatchStrategy.SelfConsumptionPriority);
        var schedule = EawDataAccess.OptionalNumberSequence(da, 6);
        ValidatePositive(capacity, "Usable Capacity", "EAW-GH-BAT-001", diagnostics);
        ValidateFractionOpenClosed(etaC, "Charge Efficiency", "EAW-GH-BAT-002", diagnostics);
        ValidateFractionOpenClosed(etaD, "Discharge Efficiency", "EAW-GH-BAT-003", diagnostics);
        ValidatePositive(pC, "Maximum Charge Power", "EAW-GH-BAT-004", diagnostics);
        ValidatePositive(pD, "Maximum Discharge Power", "EAW-GH-BAT-005", diagnostics);
        if (strategy == Gh.BatteryDispatchStrategy.CustomDeclared && schedule is null)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BAT-006", "CustomDeclared dispatch requires a declared monthly schedule."));
        if (schedule is not null && schedule.Count != 12)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BAT-007", "Declared battery schedule must contain exactly 12 monthly values."));
        diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-BAT-010", "AT2025 validation data identifies electrical storage but does not define a complete normative capacity/power/efficiency/dispatch model. All battery parameters remain declared project data; no storage benefit is invented."));
        var data = new EawBatteryData(capacity, etaC, etaD, pC, pD, strategy.ToString(), schedule, false,
            "Declared battery engineering contract; normative dispatch source gap retained fail-visible.");
        var value = new EawBatterySystem($"Battery {capacity:0.###} kWh; ηrt={data.RoundTripEfficiency:0.###}; {strategy}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawBatterySystemGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Battery", diagnostics)));
    }

    private static void SolveChp(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var technology = EawDataAccess.EnumValue(da, 0, Gh.ChpTechnology.HydrogenFuelCell);
        var ghFuel = EawDataAccess.EnumValue(da, 1, Gh.EnergyCarrier.Hydrogen);
        var thermal = EawDataAccess.Number(da, 2, 0);
        var electrical = EawDataAccess.Number(da, 3, 0);
        EawDataAccess.Contract<EawHeatGenerator>(da, 4, out var backup);
        var loadControl = EawDataAccess.EnumValue(da, 5, Gh.ChpLoadControl.Modulating);
        var mode = EawDataAccess.EnumValue(da, 6, Gh.ChpOperatingMode.HeatLed);
        ValidatePositive(thermal, "Thermal Power", "EAW-GH-CHP-001", diagnostics);
        ValidatePositive(electrical, "Electrical Power", "EAW-GH-CHP-002", diagnostics);
        var fuel = ToH5056Carrier(ghFuel);
        if (technology == Gh.ChpTechnology.HydrogenFuelCell && fuel != H5056EnergyCarrier.Hydrogen)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-CHP-003", "Hydrogen fuel cell requires Hydrogen carrier."));
        var isTable58Identity = technology == Gh.ChpTechnology.HydrogenFuelCell && fuel == H5056EnergyCarrier.Hydrogen &&
                                Math.Abs(thermal - 1.20) <= 0.01 && mode == Gh.ChpOperatingMode.HeatLed;
        if (isTable58Identity && loadControl == Gh.ChpLoadControl.Modulating)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-CHP-044", "H 5056-2 Table 58 declares modulating operation, but H 5056-1 Table 68 has no fuel-cell C/D values for the 50%-load efficiencies required by Eq.(286)/(287),(309)/(310). Source closure is blocked; no target-derived coefficients are used."));
        else
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-CHP-010", "Declared CHP/fuel-cell authoring remains source-open until the complete H 5056 §15 efficiency, standby, auxiliary and operating-state contract is supplied."));
        var data = new EawChpData(technology.ToString(), fuel, thermal, electrical, backup?.Data, loadControl.ToString(), mode.ToString(), false,
            isTable58Identity ? "H 5056-2 Table 58 identity recognized, but source-exact execution is blocked by NAQ-H5056-022 / AUD-H5056-044." : "Declared CHP/fuel-cell configuration; H 5056 §15 source closure remains open.");
        var value = new EawChpSystem($"{technology}; {ghFuel}; {thermal:0.###} kWth/{electrical:0.###} kWel; {loadControl}; {mode}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawChpSystemGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW CHP / Fuel Cell", diagnostics)));
    }

    private static IReadOnlyList<H5057RltDefinition> BindRltDefinitions(
        IReadOnlyList<EawRltSystem> systems,
        IReadOnlyList<VentilationDefinition> ventilationDefinitions,
        List<EawDiagnosticEntry> diagnostics)
    {
        var result = new List<H5057RltDefinition>();
        foreach (var system in systems.Where(x => !x.IsPlaceholder && x.Data is not null))
        {
            var data = system.Data!;
            IReadOnlyList<VentilationSourceBinding.Branch> branches;
            try{branches=VentilationSourceBinding.Bind(data,ventilationDefinitions);}
            catch(InvalidOperationException ex){diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-RLT-430",ex.Message));continue;}
            foreach(var branch in branches)
            {
                var ventilation=branch.Ventilation;
                if(LocalFanOwnership.ExcludesIndependentRlt(data,ventilation))continue;
                result.Add(ResidentialFanBinding.Apply(data,ventilation,new H5057RltDefinition(
                    ventilation.Id, data.SystemKind, data.Conditioning, $"Grasshopper Phase 4.3 {data.PresetId}",
                    MaximumVolumeFlowCubicMetresPerHour: branch.DesignFlow,
                    SupplySpecificFanPowerWattsPerCubicMetrePerSecond: data.SupplySpecificFanPower,
                    ExtractSpecificFanPowerWattsPerCubicMetrePerSecond: data.ExtractSpecificFanPower,
                    SupplyPressureRisePascal: data.SupplyPressureRisePascal, ExtractPressureRisePascal: data.ExtractPressureRisePascal,
                    SupplyFanEfficiency: data.SupplyFanEfficiency, ExtractFanEfficiency: data.ExtractFanEfficiency,
                    HeatingSupplyTemperatureLimitCelsius: data.HeatingSupplyTemperatureLimitCelsius ?? 35.0,
                    CoolingSupplyTemperatureLimitCelsius: data.CoolingSupplyTemperatureLimitCelsius ?? 17.0,
                    GroundHeatExchangerHeatingEfficiency: data.GroundHeatExchangerEfficiencyHeating,
                    GroundHeatExchangerCoolingEfficiency: data.GroundHeatExchangerEfficiencyCooling,
                    SourceInputsClosed: data.SourceInputsClosed,
                    SourceNote: data.SourceNote,
                    Humidifier: data.Humidifier,
                    HeatRecoveryKind: data.HeatRecoveryKind,
                    HeatRecoveryFraction: data.HeatRecoveryFraction,
                    MoistureRecoveryFraction: data.MoistureRecoveryFraction,
                    SfpUsageClass: H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres,
                    UseNormativeDefaultSfp: data.UseNormativeDefaultSfp)
                {
                    AirHeating = data.AirHeating,
                    FrostProtection = data.FrostProtection,
                }));
            }
        }
        foreach (var group in result.GroupBy(x => x.VentilationId).Where(x => x.Count() > 1))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-RLT-432", $"Ventilation '{group.Key.Value}' is assigned to more than one H 5057 RLT definition."));
        return result;
    }

    /// <summary>Bind the installed common heating owner to the final, graph-bound
    /// request. The static per-zone service template is not the physical generator
    /// identity or nominal rating. No boiler installation facts or closure are inferred.</summary>
    public static IReadOnlyList<H5056HeatingDhwDefinition> BindDeclaredCommonHeatingOwner(
        EawBuildingSystems? systems,EawTechnicalSystemModel? graph,IReadOnlyList<H5056HeatingDhwDefinition> definitions)
    {
        var declarations=systems?.PhysicalProfileSources?.Air?.Where(a=>a.ActiveSections?.HeatingNetwork is not null)
            .Select(a=>a.ActiveSections!.HeatingNetwork!).ToArray();
        if(declarations is null || declarations.Length==0)return definitions;
        if(graph is null || systems is null)throw new InvalidOperationException("Common heating source requires the exact canonical graph");
        CanonicalGroupGraph.ValidateDeclaredCommonNetworks(graph,systems);
        var rows=definitions.ToArray();
        var seen=new HashSet<ZoneId>();
        foreach(var n in declarations)
        {
            var installed=systems.Heating.Where(h=>!h.IsPlaceholder&&h.Data?.ResolvedGenerationPlant?.Generators.Any(g=>g.Id==n.GeneratorId)==true).ToArray();
            if(installed.Length!=1 || installed[0].Data!.ResolvedGenerationPlant is not {Control.Mode:"Single",Generators.Count:1} plant)
                throw new InvalidOperationException("No unique physical common heating plant "+n.PlantId);
            var g=plant.Generators[0];
            var canonical=graph.GeneratorUnits.Single(x=>x.Id==n.GeneratorId);
            if(g.Kind!=H5056GeneratorKind.Boiler || g.Carrier!=H5056EnergyCarrier.NaturalGas || !g.ServesHeating || g.ServesDhw ||
                g.RatedThermalPowerKilowatts is not double kw || !double.IsFinite(kw) || kw<=0 ||
                canonical.Services!=(EawTechnicalService.SpaceHeating|EawTechnicalService.AirHeating) ||
                canonical.Capabilities.Count!=1 || canonical.Capabilities[0].NominalOutputKilowatts!=kw)
                throw new InvalidOperationException("Common heating-only gas owner rating/technology mismatch "+n.GeneratorId);
            foreach(var destination in n.Destinations)
            {
                var zone=new ZoneId(destination.ZoneId);
                var index=Array.FindIndex(rows,d=>d.ZoneId==zone);
                if(index<0 || rows.Count(d=>d.ZoneId==zone)!=1 || !seen.Add(zone))
                    throw new InvalidOperationException("Missing or repeated common heating definition "+zone.Value);
                var d=rows[index];
                var cls=d.GeneratorClassification;
                if(cls is not {GeneratorKind:H5056GeneratorKind.Boiler,Fuel:H5056EnergyCarrier.NaturalGas,IndependentProductionGenerator:true,Section18BoilerFamily:H5056Section18BoilerFamily.Standard} ||
                    (cls.NominalPowerKilowatts is double oldRating && oldRating!=kw && !cls.AutomaticNominalPower) ||
                    (d.Overrides?.NominalHeatingPowerKilowatts is double overrideRating && overrideRating!=kw))
                    throw new InvalidOperationException("Competing common gas heating classification "+zone.Value);
                var identity=new H5056NativeGeneratorIdentity(n.PlantId,n.GeneratorId,zone,g.Kind,g.Carrier,true,false,
                    "ZONE_MANAGER:COMMON_HEATING:"+n.PlantId);
                identity.Validate();
                if(d.NativeGeneratorIdentity is {} existing && (existing.SystemId!=identity.SystemId ||
                    existing.GeneratorId!=identity.GeneratorId || existing.ZoneId!=zone || existing.Kind!=identity.Kind ||
                    existing.Carrier!=identity.Carrier || !existing.ServesHeating || existing.ServesDhw))
                    throw new InvalidOperationException("Competing installed common heating identity "+zone.Value);
                var classification=cls with{NominalPowerKilowatts=kw,AutomaticNominalPower=false};
                if(n.BoilerInstallation is {} installation)
                {
                    if(cls.BoilerInstallation is not null&&cls.BoilerInstallation!=installation)
                        throw new InvalidOperationException("Competing common boiler installation "+zone.Value);
                    classification=classification with{BoilerInstallation=installation};
                    _=installation.Validate(classification);
                }
                var distribution=d.HeatingDistributionAuthoring;
                if(n.CircuitControlMode is {} mode)
                {
                    if(distribution is null||distribution.CircuitControlMode is {} oldMode&&oldMode!=mode)
                        throw new InvalidOperationException("Competing common heating circuit control "+zone.Value);
                    distribution=(distribution with{CircuitControlMode=mode}).Validate();
                }
                rows[index]=d with{NativeGeneratorIdentity=d.NativeGeneratorIdentity??identity,
                    GeneratorClassification=classification,HeatingDistributionAuthoring=distribution};
            }
        }
        return rows;
    }

    /// <summary>Transport the exact existing common network into the national
    /// request. Missing installed facts remain a HOLD, not a normative default.</summary>
    public static H5056CommonMonthlyHeatingSource? BindDeclaredCommonMonthlySource(
        EawBuildingSystems? systems,EawTechnicalSystemModel? graph,string modelFingerprint)
    {
        var declarations=systems?.PhysicalProfileSources?.Air?.Where(a=>a.ActiveSections?.HeatingNetwork is not null)
            .Select(a=>a.ActiveSections!.HeatingNetwork!).ToArray();
        if(declarations is null||declarations.Length==0)return null;
        if(systems is null||graph is null||declarations.Length!=1||string.IsNullOrWhiteSpace(modelFingerprint))
            throw new InvalidOperationException("One explicit common heating network and model identity required");
        CanonicalGroupGraph.ValidateDeclaredCommonNetworks(graph,systems);
        var n=declarations[0];
        if(n.BoilerInstallation is null||n.YearRoundAvailable!=true||n.CircuitControlMode!=H5056HeatingCircuitControlMode.Sliding||
            n.MainMetres<=0||n.RiserMetres<=0)
            throw new InvalidOperationException("Common monthly heating requires explicit boiler installation, year-round availability and sliding main/riser control");
        return new H5056CommonMonthlyHeatingSource(modelFingerprint,n.GeneratorId,n.PlantId,n.PumpId,n.PumpRatedKw,
            n.MainMetres,n.RiserMetres,n.Destinations.Select(d=>new H5056CommonMonthlyHeatingSource.Destination(
                new ZoneId(d.ZoneId),d.CircuitId,d.LocalBranchMetres,d.MainFraction,d.RiserFraction,d.PumpRecoveryFraction)).ToArray(),
            n.OperationAuthority,n.YearRoundAvailable.Value,"ZONE_MANAGER:COMMON_MONTHLY_HEATING:"+n.PlantId);
    }

    private static IReadOnlyList<H5057RltDefinition> BindCommonSteamCharacteristics(
        EawBuildingSystems systems, IReadOnlyList<VentilationDefinition> ventilation,
        IReadOnlyList<EawUseZone> zones, IReadOnlyList<H5057RltDefinition> definitions)
    {
        var air = systems.PhysicalProfileSources?.Air;
        if (air is null) return definitions;
        var rows = definitions.ToArray();
        foreach (var owner in air.Where(a => a.ActiveSections?.ElectricSteam is not null &&
                     a.NormativeCavCalendar is not null && a.NormativeAirHeating is not null))
        {
            // A mixed/VAV, night or different humidity class remains outside this
            // synchronized CAV source path. Do not select an unqualified equation.
            if (owner.Zones.Any(z => z.Vav is not null) || owner.NightPath is not null ||
                owner.Zones.Count < 2 || owner.MinimumOutdoorFraction != 1 ||
                owner.SensibleRecoveryEfficiency <= 0 || owner.MoistureRecoveryEfficiency != 0)
                continue;
            var ids = owner.Zones.Select(z => z.ZoneId).ToHashSet(StringComparer.Ordinal);
            var use = zones.Where(z => ids.Contains(z.Id.Value)).ToArray();
            if (use.Length != ids.Count || use.Any(z => z.ProfileOverrides is {HasAny:true} ||
                !string.Equals(Convert.ToString(z.ResolveUsageProfile(UsageProfiles).HumidityRequirement,
                    CultureInfo.InvariantCulture), "withTolerance", StringComparison.OrdinalIgnoreCase)))
                continue;
            var key = "RLT:AHU:" + Uri.EscapeDataString(owner.AhuId);
            var matched = rows.Select((row, i) => (row, i)).Where(x => x.row.SharedFanOwner?.OwnerKey == key).ToArray();
            if (matched.Length != ids.Count || matched.Any(x =>
                    x.row.SystemKind != H5057SystemKind.ConstantVolumeProcess ||
                    x.row.Conditioning != H5057ConditioningKind.HeatingHumidificationCooling ||
                    x.row.Humidifier is not {Kind:H5057HumidifierKind.Steam,Requirement:H5057HumidityRequirement.WithTolerance,
                        SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true} ||
                    x.row.AirHeating is not {Topology:H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true} ||
                    x.row.SharedFanOwner?.CommonCavCalendar is null))
                throw new InvalidOperationException("Incomplete common CAV steam characteristic owner " + owner.AhuId);
            var actual = matched.Select(x => ventilation.Single(v => v.Id == x.row.VentilationId)).ToArray();
            if (actual.Any(v => v.ZoneIds.Count != 1 || v.NightVentilationAvailable || v.SummerBypassAvailable) ||
                !actual.Select(v => v.ZoneIds[0].Value).ToHashSet(StringComparer.Ordinal).SetEquals(ids))
                throw new InvalidOperationException("Common CAV steam ventilation owner mismatch " + owner.AhuId);
            foreach (var (row, i) in matched)
                rows[i] = row with {UseLoadResolvedKvsCharacteristics=true,UseCatalogSiteClimateConversion=true};
        }
        return rows;
    }

    private static void BindCommonCoolingPumpOwners(EawBuildingSystems systems,List<H5058CoolingDefinition> cooling)
    {
        var air = systems.PhysicalProfileSources?.Air;
        if (air is null) return;
        var declared = air.Where(a => a.ActiveSections?.CoolingPump is not null)
            .Select(a => a.ActiveSections!.CoolingPump!).ToArray();
        if (declared.Length == 0) return;
        if (declared.Select(p=>p.GeneratorId).Distinct(StringComparer.Ordinal).Count()!=declared.Length ||
            declared.Select(p=>p.PumpId).Distinct(StringComparer.Ordinal).Count()!=declared.Length)
            throw new InvalidOperationException("Duplicate common cooling pump owner");
        foreach (var pump in declared)
        {
            var match = cooling.Select((d,i)=>(d,i)).Where(x =>
                x.d.GeneratorMachines is {Count:1} machines && machines[0].Id==pump.GeneratorId).ToArray();
            var served = air.Where(a => a.ActiveSections?.Cooling.GeneratorId==pump.GeneratorId).ToArray();
            if (match.Length!=1 || string.IsNullOrWhiteSpace(pump.PlantId) || string.IsNullOrWhiteSpace(pump.PumpId) ||
                served.Length==0 || served.Any(a=>a.ActiveSections!.Cooling.Hydraulics is not null))
                throw new InvalidOperationException("Missing physical common cooling owner or competing local pump " + pump.PumpId);
            var (d,index)=match[0];
            if (d.CoolingTopology!=H5058CoolingTopology.RltOnly || d.RltPumpCircuit is null ||
                d.StaticPumpCircuit is not null || d.IndependentPumps is {Count:>0} ||
                !served.SelectMany(a=>a.Zones.Select(z=>z.ZoneId)).ToHashSet(StringComparer.Ordinal)
                    .SetEquals(d.ZoneIds.Select(z=>z.Value)))
                throw new InvalidOperationException("Common cooling pump cannot be bound to exact RLT roster " + pump.PumpId);
            var bound = d with {RltPumpCircuit=null,IndependentPumps=new[]{new H5058IndependentPumpDefinition(pump.PumpId,null,d.RltPumpCircuit)}};
            _=H5058CoolingCalculator.ResolveCommonRltPump(bound);
            cooling[index]=bound;
        }
    }

    private static void ApplyRenewableRoutes(
        List<H5056HeatingDhwDefinition> definitions,
        EawBuildingSystems systems,
        IReadOnlyList<EawUseZone> zones,
        List<EawDiagnosticEntry> diagnostics,
        bool mixedRegulatoryUse)
    {
        var pvItems = systems.Photovoltaic.Where(x => !x.IsPlaceholder && x.Data is { IndependentTechnicalGeneration: false }).Select(x => x.Data!).ToArray();
        var batteryItems = systems.Battery.Where(x => !x.IsPlaceholder && x.Data is not null).Select(x => x.Data!).ToArray();
        var solarItems = systems.SolarThermal.Where(x => !x.IsPlaceholder && x.Data is not null).Select(x => x.Data!).ToArray();
        var chpItems = systems.Chp.Where(x => !x.IsPlaceholder && x.Data is not null).Select(x => x.Data!).ToArray();
        if (pvItems.Length > 1) diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.RenewableOwnershipMultiplePhotovoltaic, "Multiple legal-route PV definitions require explicit ownership/allocation and cannot be collapsed into one H 5056 zone route."));
        if (batteryItems.Length > 1) diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.RenewableOwnershipMultipleBatteries, "Multiple batteries require explicit ownership/allocation before H 5056 renewable routing."));
        if (solarItems.Length > 1) diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.RenewableOwnershipMultipleSolarThermal, "Multiple solar-thermal systems require explicit ownership/allocation before H 5056 renewable routing."));
        if (chpItems.Length > 1) diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.RenewableOwnershipMultipleChp, "Multiple CHP/fuel-cell systems require explicit ownership/allocation before H 5056 renewable routing."));

        var pv = pvItems.Length == 1 ? pvItems[0] : null;
        var battery = batteryItems.Length == 1 ? batteryItems[0] : null;
        var solar = solarItems.Length == 1 ? solarItems[0] : null;
        var chp = chpItems.Length == 1 ? chpItems[0] : null;

        if (mixedRegulatoryUse)
        {
            // Phase 7.23.11 ownership rule: electrical assets belong to one physical building bus,
            // not to WG/NWG regulatory partitions.  Independent technical PV therefore bypasses
            // this H5056 zone-routing seam entirely and is applied after partition aggregation.
            if (pv is not null)
                diagnostics.Add(EawDiagnosticsFactory.Error(
                    DiagnosticCodes.MixedUseLegalPvAllocationHold,
                    "Mixed-use legal-route PV (SolG/Komp/Opt) has no source-defined regulatory partition allocation. Use the Stage-D physical PV route for the shared building electrical bus, or provide an explicit future legal allocation contract. No legal PV credit is duplicated across WG/NWG partitions."));
            if (battery is not null)
                diagnostics.Add(EawDiagnosticsFactory.Info(
                    DiagnosticCodes.MixedUseBatteryBuildingOwnership,
                    "Battery ownership is building-electrical-bus scope. The current battery contract remains source-open for dispatch, so capacity is retained once at building level and no charge/discharge benefit is invented."));
            if (solar is not null && string.IsNullOrWhiteSpace(solar.ServedZoneId))
                diagnostics.Add(EawDiagnosticsFactory.Error(
                    DiagnosticCodes.MixedUseSolarThermalZoneRequired,
                    $"Solar thermal '{solar.CollectorTypeId}' requires an explicit Served Zone ID for mixed-use heating/DHW ownership. Regulatory use alone cannot determine the service owner."));
            if (chp is not null)
                diagnostics.Add(EawDiagnosticsFactory.Error(
                    DiagnosticCodes.MixedUseChpTopologyRequired,
                    "CHP/fuel-cell thermal dispatch must first be bound to an explicit Heating/DHW service topology before its electricity can be placed on the shared building electrical bus. WG/NWG ownership is not required, but operating hours/electrical yield are not invented from rated kW."));
            // Continue for an explicitly owned collector only. Independent PV is handled once
            // by the building electrical-bus aggregator, never as zone-level H5056 generation.
            // CHP remains fail-closed; no inferred thermal/electrical dispatch is produced.
            if (solar is null || string.IsNullOrWhiteSpace(solar.ServedZoneId)) return;
            if (chp is not null || pv is not null) return;
        }

        // A single physical solar collector must never be duplicated into multiple zone-level
        // H5056 definitions.  The current authoring contract has no normative zone-allocation rule.
        if (solar is not null)
        {
            var selectedOwner = solar.ServedZoneId;
            if (string.IsNullOrWhiteSpace(selectedOwner) && definitions.Count != 1)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalServedZoneRequired,
                    $"Solar Thermal is connected to {definitions.Count} H 5056 zone definitions without an explicit Served Zone ID. Automatic collector-area duplication is prohibited."));
                solar = null;
            }
            else if (!string.IsNullOrWhiteSpace(selectedOwner) &&
                     definitions.Count(x => string.Equals(x.ZoneId.Value, selectedOwner, StringComparison.Ordinal)) != 1)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalOwnerAmbiguous,
                    $"Solar Thermal owner '{selectedOwner}' must match exactly one H 5056 Heating/DHW zone definition; no inferred service allocation."));
                solar = null;
            }
            else if (!string.IsNullOrWhiteSpace(selectedOwner) &&
                     !zones.Any(x => string.Equals(x.Id.Value, selectedOwner, StringComparison.Ordinal)))
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalOwnerMissing,
                    $"Solar Thermal owner '{selectedOwner}' is not present in model zones."));
                solar = null;
            }
        }
        if(chp is {Technology:"OttoEngine",OperatingMode:"HeatLed",
            Fuel:H5056EnergyCarrier.NaturalGas,Plant:{} plant} && definitions.Count==1 &&
            (plant.UseDeclaredTwoPointControl
                ? chp.LoadControl=="Modulating" && plant.Unit.Half is not null
                : chp.LoadControl=="Fixed") &&
            !mixedRegulatoryUse && solarItems.Length+pvItems.Length+batteryItems.Length==0 &&
            definitions[0] is {DhwTopology:{GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,
                LossInput.StorageType:H5056DhwStorageType.IndirectPost1994} waterOwner} local &&
            local.ZoneId.Value==plant.ZoneId && waterOwner.LossInput.StorageVolumeLitres==plant.CylinderLitres &&
            waterOwner.GeneratorPhysicalId!=plant.Unit.GeneratorId && plant.Unit.NominalThermalKilowatts==chp.ThermalPowerKilowatts &&
            Math.Abs(plant.Unit.Full.ElectricalEfficiency*chp.ThermalPowerKilowatts-
                plant.Unit.Full.ThermalEfficiency*chp.ElectricalPowerKilowatts)<1e-9)
        {
            definitions[0]=local with {Cogeneration=plant};
            chp=null;
        }
        if (solar is { SourceInputsClosed:true, ServedService:"DHW_ONLY", CollectorTypeId:"HIGH_SELECTIVE",
                HorizonAngleDegrees:0, CollectorSurfaces.Count:1, DhwChargingLoop: { StorageDesignCoveragePercent: 20 or 30 or 40 or 50 } circuit }
            && !mixedRegulatoryUse && chpItems.Length==0 && pvItems.Length==0 && batteryItems.Length==0
            && circuit.ZoneId==solar.ServedZoneId && circuit.RegisterId is not null
            && circuit.RegisterId==circuit.CollectorReturnRegisterId && circuit.RegisterId!=circuit.CylinderId
            && solar.PipeLengthMetres==circuit.ConditionedPipeMetres+circuit.UnconditionedPipeMetres)
        {
            var index = definitions.FindIndex(d => d.ZoneId.Value==circuit.ZoneId);
            if (index>=0 && definitions[index] is { DhwTopology: { LossInput.StorageType:H5056DhwStorageType.IndirectPost1994 } water } owner
                && water.LossInput.StorageVolumeLitres==circuit.CylinderLitres)
            {
                var tanks = owner.StorageTopology.Where(t=>t.ServiceRole==H5056StorageServiceRole.DomesticHotWater).ToArray();
                var id = tanks.SingleOrDefault()?.PhysicalStorageId;
                if (string.IsNullOrEmpty(id)) id=H5056SolarDhwCircuit.CylinderFor(owner.ZoneId.Value);
                if (id==circuit.CylinderId && tanks.All(t=>t.VolumeLitres==circuit.CylinderLitres))
                {
                    var plane=solar.CollectorSurfaces[0];
                    definitions[index]=owner with
                    {
                        StorageTopology=owner.StorageTopology.Select(t=>t.ServiceRole==H5056StorageServiceRole.DomesticHotWater
                            ? t with {PhysicalStorageId=id} : t).ToArray(),
                        DhwTopology=water with { LossInput=water.LossInput with {StorageHasSolarRegister=true} },
                        SolarDhwCircuit=new(id,circuit.RegisterId,new(new ElementId("solar:"+circuit.ZoneId),
                            plane.AzimuthDegrees,plane.TiltDegrees),solar.CollectorAreaSquareMetres,circuit.CylinderLitres,
                            circuit.StorageDesignCoveragePercent.Value,circuit.ConditionedPipeMetres,circuit.UnconditionedPipeMetres,
                            circuit.PipeHeatLossWattsPerMetreKelvin,circuit.PumpWatts,circuit.ColdShutdownOnFullDisplacement)
                    };
                    solar=null;
                }
            }
        }
        if (solar is not null && (!solar.H5056ExecutionRouteSupported || !solar.SourceInputsClosed))
        {
            if (solar.DhwChargingLoop is { } loop)
            {
                var dhw = definitions.SingleOrDefault(d => d.ZoneId.Value == loop.ZoneId &&
                    d.ZoneId.Value == solar.ServedZoneId)?.DhwTopology;
                var message = dhw?.LossInput.StorageVolumeLitres == loop.CylinderLitres
                    ? $"Solar charging loop for cylinder '{loop.CylinderId}' matches volume but lacks a unique compatible cylinder, register, pipe or design binding."
                    : $"Solar charging loop cylinder '{loop.CylinderId}' does not match the served zone's installed DHW storage volume.";
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalExecutionHold, message));
            }
            else if (solar.ServedService == "DHW_ONLY" &&
                !definitions.Any(x => (string.IsNullOrWhiteSpace(solar.ServedZoneId) || x.ZoneId.Value == solar.ServedZoneId)
                    && x.DhwTopology?.LossInput is { StorageHasSolarRegister: true }))
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalExecutionHold,
                    "DHW solar delivery requires a declared solar register on the served cylinder. The zone connection and cylinder volume do not establish that physical connection."));
            diagnostics.Add(EawDiagnosticsFactory.Error(
                DiagnosticCodes.SolarThermalExecutionHold,
                $"Solar Thermal collector '{solar.CollectorTypeId}' / service '{solar.ServedService}' is source-backed for authoring but is not supported by the current certified H 5056 execution route. No Table-49 fixture substitution is permitted."));
            solar = null;
        }

        for (var i = 0; i < definitions.Count; i++)
        {
            var definition = definitions[i];
            var zone = zones.SingleOrDefault(x => x.Id == definition.ZoneId);
            if (zone is null) continue;
            var preset = definition.Preset;
            var overrides = definition.Overrides ?? new H5056SystemOverrides();
            var generatorClassification = definition.GeneratorClassification;
            var productionGeneratorRouteChanged = false;
            var renewableRouteApplied = false;

            if (chp is not null)
            {
                if (chp.Technology == Gh.ChpTechnology.HydrogenFuelCell.ToString() && chp.Fuel == H5056EnergyCarrier.Hydrogen &&
                    zone.ResolveUsageProfile(UsageProfiles).Group == UsageProfileGroup.Residential)
                {
                    preset = H5056HeatingDhwPreset.EfhHydrogenFuelCell;
                    overrides = overrides with { NominalHeatingPowerKilowatts = chp.ThermalPowerKilowatts };
                    productionGeneratorRouteChanged = true;
                    renewableRouteApplied = true;
                }
                else diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-REN-430", $"CHP/fuel-cell definition cannot be bound to zone '{zone.Id.Value}' through a source-registered H 5056 route."));
            }
            else if (solar is not null && (string.IsNullOrWhiteSpace(solar.ServedZoneId) ||
                string.Equals(solar.ServedZoneId, definition.ZoneId.Value, StringComparison.Ordinal)))
            {
                var metadata = H5056HeatingDhwCatalog.Metadata(preset);
                // The service-topology preset is not authoritative when a physical
                // generator classification has already been authored independently.
                // Never replace an electricity/heat-pump/district system with wood-chips
                // merely because the historical fixture preset happens to use biomass.
                var actualCarrier = generatorClassification?.Fuel ?? metadata.EnergyCarrier;
                if (actualCarrier is H5056EnergyCarrier.Biomass or H5056EnergyCarrier.WoodChips && zone.ResolveUsageProfile(UsageProfiles).Group == UsageProfileGroup.Residential)
                {
                    preset = H5056HeatingDhwPreset.EfhSolarThermalWoodChip;
                    overrides = overrides with { SolarCollectorAreaSquareMetres = solar.CollectorAreaSquareMetres };
                    productionGeneratorRouteChanged = true;
                    renewableRouteApplied = true;
                }
                else diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-REN-431", $"Solar thermal is currently source-closed only with the EFH wood-chip route; zone '{zone.Id.Value}' uses {metadata.DisplayName}."));
            }

            if (pv is not null && !pv.IndependentTechnicalGeneration)
            {
                var metadata = H5056HeatingDhwCatalog.Metadata(preset);
                // Preset may intentionally be only a service-topology fixture (Phase 6.8 standard
                // authoring). In that case the actual production generator is carried by the
                // independent classification and must drive renewable-route eligibility.
                var directElectric = generatorClassification?.GeneratorKind == H5056GeneratorKind.DirectElectric ||
                    metadata.GeneratorKind == H5056GeneratorKind.DirectElectric || preset is
                    H5056HeatingDhwPreset.EfhPvDirectElectric or H5056HeatingDhwPreset.EfhPvDirectElectricBattery or
                    H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate or H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion;
                if (!directElectric)
                {
                    diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-REN-432", $"PV is retained for H 5050 on-site generation, but the connected H 5056 heating preset '{preset}' is not the direct-electric PV validation route."));
                }
                else
                {
                    preset = battery is null
                        ? H5056HeatingDhwPreset.EfhPvDirectElectric
                        : pv.PeakPowerPartition.HasSolargebot
                            ? battery.DispatchStrategy == Gh.BatteryDispatchStrategy.SolargebotMonthlyBalance.ToString()
                                ? H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion
                                : H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate
                            : H5056HeatingDhwPreset.EfhPvDirectElectricBattery;
                    overrides = overrides with
                    {
                        ElectricalStorageCapacityKilowattHours = battery?.UsableCapacityKilowattHours,
                        ElectricalStorageRoundTripEfficiency = battery?.RoundTripEfficiency,
                    };
                    renewableRouteApplied = true;
                }
            }

            var finalMetadata = H5056HeatingDhwCatalog.Metadata(preset);
            // Critical routing invariant: a service-topology preset must never overwrite an
            // independently authored production generator. This was the reason DIRECT_ELECTRIC
            // and heat-pump systems were later reported/routed as district heat in H 5050.
            // Only a renewable route that genuinely replaces the production generator (CHP or
            // source-registered solar-thermal generator route) is allowed to replace the identity.
            if (productionGeneratorRouteChanged || generatorClassification is null)
            {
                generatorClassification = new H5056GeneratorClassification(
                    finalMetadata.GeneratorKind, finalMetadata.EnergyCarrier, preset.ToString(), null,
                    overrides.NominalHeatingPowerKilowatts);
            }

            definitions[i] = definition with
            {
                Preset = preset,
                Overrides = overrides,
                PhotovoltaicPeakPowerPartition = pv is { IndependentTechnicalGeneration: false } ? pv.PeakPowerPartition : definition.PhotovoltaicPeakPowerPartition,
                GeneratorClassification = generatorClassification,
                SourceId = renewableRouteApplied ? definition.SourceId + $"; renewable route {preset}" : definition.SourceId
            };
        }
    }

    internal static H5058CoolingDefinition BuildCoolingDefinition(
        IReadOnlyList<ZoneId> zoneIds,
        string emissionId,
        EawCoolingDistributionData? distribution,
        EawHeatingStorageData? storage,
        EawCoolingGeneratorData generator,
        EawRltSystemData? rlt,
        List<EawDiagnosticEntry> diagnostics)
    {
        if (generator.SystemKind == H5058CoolingSystemKind.None)
            throw new ArgumentException("Cooling generator has no executable H 5058 system kind.");
        var emission = Normalize(emissionId);
        var staticKind = emission switch
        {
            "directexpansion" or "roomunit" => H5058StaticCoolingSystemKind.DirectExpansion,
            "fancoil" => H5058StaticCoolingSystemKind.FanCoil8_14,
            "coolingceiling" => H5058StaticCoolingSystemKind.CoolingCeiling16_18,
            "activatedslab" => H5058StaticCoolingSystemKind.ActivatedSlab18_20,
            "induction" => H5058StaticCoolingSystemKind.Induction14_18,
            "rlt" or "air" => H5058StaticCoolingSystemKind.None,
            _ => H5058StaticCoolingSystemKind.None,
        };
        if (staticKind == H5058StaticCoolingSystemKind.None && emission is not ("rlt" or "air"))
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-CSYS-010", "Emission Type ID is not recognized; H 5058 topology is inferred from the generator and RLT link."));
        var hasRlt = rlt is not null;
        var topology = hasRlt && staticKind != H5058StaticCoolingSystemKind.None ? H5058CoolingTopology.CombinedRltAndStatic
            : hasRlt ? H5058CoolingTopology.RltOnly : H5058CoolingTopology.StaticOrDecentralOnly;
        if (generator.SystemKind == H5058CoolingSystemKind.RltPlusFanCoilCompression && !hasRlt)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-CSYS-002", "RLT-plus-fan-coil compression requires an RLT Link."));
        var rltMedium = hasRlt ? H5058RltCoolingMediumKind.ChilledWater6_12 : H5058RltCoolingMediumKind.None;
        var distributionEfficiency = distribution?.DeclaredEfficiency ?? 0.95;
        var useDefaults = !generator.DeclaredEerOrCop.HasValue;
        var sourceClosed = generator.SourceInputsClosed && (distribution?.SourceInputsClosed ?? true) && (rlt?.SourceInputsClosed ?? true);
        return new H5058CoolingDefinition(
            zoneIds, generator.SystemKind, "Grasshopper Phase 4.3 detailed H 5058 system",
            GenerationEnergyEfficiencyRatio: generator.DeclaredEerOrCop ?? 3.0,
            DistributionEfficiency: distributionEfficiency,
            EmissionEfficiency: 0.95,
            AbsorptionThermalCoefficientOfPerformance: generator.SystemKind == H5058CoolingSystemKind.AbsorptionActivatedSlab ? generator.DeclaredEerOrCop ?? 0.70 : 0.70,
            FinalEnergyCarrier: generator.FinalEnergyCarrier,
            SourceInputsClosed: sourceClosed,
            SourceNote: sourceClosed ? "Typed source-closed/declaration-closed H 5058 authoring route." : "Typed H 5058 route with one or more source-open authored inputs.",
            UseNormativeGenerationDefaults: useDefaults,
            Refrigerant: generator.Machine.Refrigerant,
            CompressorKind: generator.Machine.CompressorKind,
            CoolingWaterTemperatures: generator.Machine.CoolingWaterTemperatures,
            ChilledWaterTemperatures: generator.Machine.ChilledWaterTemperatures,
            RoomUnitKind: generator.Machine.RoomUnitKind,
            PartLoadControlKind: generator.Machine.PartLoadControlKind,
            HeatRejectionKind: RejectionKind(generator.RejectionSystemId, generator.SystemKind),
            CoolingTopology: topology,
            RltCoolingMedium: rltMedium,
            RltHumidityRequirement: hasRlt && rlt!.Conditioning == H5057ConditioningKind.HeatingHumidificationCooling ? H5058HumidityRequirement.WithTolerance : H5058HumidityRequirement.None,
            StaticCoolingSystem: staticKind,
            NominalCoolingCapacityKilowatts: generator.RatedCapacityKilowatts,
            GeneratorMachines: new[] { generator.Machine },
            StaticPumpCircuit: topology is H5058CoolingTopology.StaticOrDecentralOnly or H5058CoolingTopology.CombinedRltAndStatic ? distribution?.PumpCircuit : null,
            RltPumpCircuit: topology is H5058CoolingTopology.RltOnly or H5058CoolingTopology.CombinedRltAndStatic ? distribution?.PumpCircuit : null);
    }

    internal static EawCoolingGeneratorData GeneratorDataFromDefinition(H5058CoolingDefinition definition)
    {
        var machine = definition.GeneratorMachines?.FirstOrDefault() ?? new H5058GeneratorMachineDefinition(
            "PRESET", definition.NominalCoolingCapacityKilowatts, definition.SystemKind,
            definition.Refrigerant, definition.CompressorKind, definition.CoolingWaterTemperatures,
            definition.ChilledWaterTemperatures, definition.RoomUnitKind, definition.PartLoadControlKind,
            definition.CoolingWaterOperation, definition.BuildingUse, definition.RltHeatRecoveryPresent,
            definition.AbsorptionHeatingMediumInletTemperature, UseNormativeDefaults: definition.UseNormativeGenerationDefaults);
        return new EawCoolingGeneratorData(definition.SystemKind, definition.FinalEnergyCarrier, definition.NominalCoolingCapacityKilowatts,
            definition.UseNormativeGenerationDefaults ? null : definition.GenerationEnergyEfficiencyRatio,
            definition.HeatRejectionKind.ToString(), machine, definition.SourceInputsClosed, definition.SourceNote);
    }

    internal static H5058CoolingDefinition CoolingPreset(int variant, IReadOnlyList<ZoneId> zoneIds, double capacity) =>
        CoolingPreset(variant, zoneIds, capacity, H5058BuildingUseKind.Office);

    internal static H5058CoolingDefinition CoolingPreset(int variant, IReadOnlyList<ZoneId> zoneIds, double capacity, H5058BuildingUseKind buildingUse) => variant switch
    {
        1 => new H5058CoolingDefinition(zoneIds, H5058CoolingSystemKind.AirCooledRoomCompression,
            "H 5058-2:2025-10 Kühlvariante 1 physical equipment route", FinalEnergyCarrier: H5050EnergyCarrier.Electricity,
            SourceInputsClosed: true, UseNormativeGenerationDefaults: true,
            RoomUnitKind: H5058RoomUnitKind.MultiSplit, PartLoadControlKind: H5058PartLoadControlKind.OnOffSingleZoneD,
            RoomFanKind: H5058RoomFanKind.ChilledWaterFanCoil6C,
            CoolingTopology: H5058CoolingTopology.StaticOrDecentralOnly,
            StaticCoolingSystem: H5058StaticCoolingSystemKind.DirectExpansion,
            NominalCoolingCapacityKilowatts: capacity, BuildingUse: buildingUse),
        2 => new H5058CoolingDefinition(zoneIds, H5058CoolingSystemKind.WaterCooledCentralCompression,
            "H 5058-2:2025-10 Kühlvariante 2 physical equipment route", FinalEnergyCarrier: H5050EnergyCarrier.Electricity,
            SourceInputsClosed: true, UseNormativeGenerationDefaults: true,
            Refrigerant: H5058Refrigerant.R717, CompressorKind: H5058CompressorKind.Screw,
            CoolingWaterTemperatures: H5058CoolingWaterTemperaturePair.C27_33, ChilledWaterTemperatures: H5058ChilledWaterTemperaturePair.C6_0,
            PartLoadControlKind: H5058PartLoadControlKind.ScrewSlideSingleStageV,
            HeatRejectionKind: H5058HeatRejectionKind.EvaporativeClosed,
            CoolingTopology: H5058CoolingTopology.RltOnly,
            RltCoolingMedium: H5058RltCoolingMediumKind.ChilledWater6_12,
            RltHumidityRequirement: H5058HumidityRequirement.WithTolerance,
            NominalCoolingCapacityKilowatts: capacity, CoolingWaterOperation: H5058CoolingWaterOperationKind.VariableEvaporative,
            BuildingUse: buildingUse, RltHeatRecoveryPresent: true,
            RltPumpCircuit: new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator, H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.CentralAirCooler,
                SourceNote: "H 5058-2 Table 1 variant 2")),
        3 => new H5058CoolingDefinition(zoneIds, H5058CoolingSystemKind.RltPlusFanCoilCompression,
            "H 5058-2:2025-10 Kühlvariante 3 physical equipment route", FinalEnergyCarrier: H5050EnergyCarrier.Electricity,
            SourceInputsClosed: true, UseNormativeGenerationDefaults: true,
            Refrigerant: H5058Refrigerant.R407C, CompressorKind: H5058CompressorKind.PistonScroll,
            CoolingWaterTemperatures: H5058CoolingWaterTemperaturePair.C40_45, ChilledWaterTemperatures: H5058ChilledWaterTemperaturePair.C6_0,
            PartLoadControlKind: H5058PartLoadControlKind.PistonScrollMultistageII,
            HeatRejectionKind: H5058HeatRejectionKind.Dry,
            CoolingTopology: H5058CoolingTopology.CombinedRltAndStatic,
            RltCoolingMedium: H5058RltCoolingMediumKind.ChilledWater6_12,
            RltHumidityRequirement: H5058HumidityRequirement.WithTolerance,
            StaticCoolingSystem: H5058StaticCoolingSystemKind.ChilledWater6_12,
            NominalCoolingCapacityKilowatts: capacity, CoolingWaterOperation: H5058CoolingWaterOperationKind.VariableDry,
            BuildingUse: buildingUse, RltHeatRecoveryPresent: true,
            StaticPumpCircuit: new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator, H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.CoolingCeilingOrConvector,
                SourceNote: "H 5058-2 Table 1 variant 3 static"),
            RltPumpCircuit: new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator, H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.CentralAirCooler,
                SourceNote: "H 5058-2 Table 1 variant 3 RLT")),
        4 => new H5058CoolingDefinition(zoneIds, H5058CoolingSystemKind.AbsorptionActivatedSlab,
            "H 5058-2:2025-10 Kühlvariante 4 physical equipment route", FinalEnergyCarrier: H5050EnergyCarrier.DistrictHeatRenewable,
            SourceInputsClosed: true, UseNormativeGenerationDefaults: true,
            CoolingWaterTemperatures: H5058CoolingWaterTemperaturePair.C27_33, ChilledWaterTemperatures: H5058ChilledWaterTemperaturePair.C14_8,
            PartLoadControlKind: H5058PartLoadControlKind.LibrAbsorptionVII,
            HeatRejectionKind: H5058HeatRejectionKind.EvaporativeClosed,
            CoolingTopology: H5058CoolingTopology.StaticOrDecentralOnly,
            StaticCoolingSystem: H5058StaticCoolingSystemKind.ActivatedSlab18_20,
            NominalCoolingCapacityKilowatts: capacity, CoolingWaterOperation: H5058CoolingWaterOperationKind.VariableEvaporative,
            BuildingUse: buildingUse, AbsorptionHeatingMediumInletTemperature: H5058HeatingMediumInletTemperature.C80,
            StaticPumpCircuit: new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator, H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.None,
                SourceNote: "H 5058-2 Table 1 variant 4")),
        _ => throw new ArgumentOutOfRangeException(nameof(variant)),
    };

    /// <summary>
    /// Ordinary project cooling presets. Equipment coefficients remain explicit H 5058 source inputs,
    /// but nominal capacity is deliberately unresolved here and is owned by the H 5058-1 Annex-A
    /// capacity resolver at calculation time. The generic water-cooled central preset uses the static
    /// chilled-water branch and therefore does not inherit the H 5058-2 validation case's pure-RLT
    /// topology/source ambiguity.
    /// </summary>
    internal static H5058CoolingDefinition GenericCoolingPreset(int variant, IReadOnlyList<ZoneId> zoneIds, H5058BuildingUseKind buildingUse)
    {
        var basis = CoolingPreset(variant, zoneIds, 0d, buildingUse);
        var generic = basis with
        {
            SourceId = $"H 5058-1:2025 project preset; equipment archetype based on H 5058-2 cooling variant {variant}; capacity=AUTO Annex A",
            SourceNote = $"Project cooling preset using source-defined H 5058 equipment parameters; nominal capacity is resolved by informative H 5058-1 Annex A before generation/auxiliary calculation. It is not the fixed 200 kW H 5058-2 validation case {variant}.",
            NominalCoolingCapacityKilowatts = 0d,
            CapacityResolutionMode = H5058CoolingCapacityResolutionMode.AnnexAAuto,
            CapacityResolutionSource = "ONORM_H_5058_1_2025_ANNEX_A_AUTO",
        };
        if (variant == 2)
        {
            generic = generic with
            {
                CoolingTopology = H5058CoolingTopology.StaticOrDecentralOnly,
                StaticCoolingSystem = H5058StaticCoolingSystemKind.ChilledWater6_12,
                RltCoolingMedium = H5058RltCoolingMediumKind.None,
                RltHumidityRequirement = H5058HumidityRequirement.None,
                RltHeatRecoveryPresent = false,
                RltPumpCircuit = null,
                StaticPumpCircuit = new H5058PumpCircuitDefinition(
                    H5058PumpComponent.PlateEvaporator,
                    H5058PumpValveKind.ThrottleOnOff,
                    H5058PumpComponent.CoolingCeilingOrConvector,
                    SourceNote: "Generic water-cooled central project preset: source-defined H 5058 chilled-water static branch; not H 5058-2 Variant-2 RLT-only validation topology"),
                SourceNote = generic.SourceNote + " Generic WATER_COOLED_CENTRAL_COMPRESSION serves the static chilled-water branch; an AHU-only branch requires explicit project physical authoring.",
            };
        }
        return generic;
    }

    internal static H5058CoolingDefinition ValidationCoolingPreset(int variant, IReadOnlyList<ZoneId> zoneIds, H5058BuildingUseKind buildingUse)
    {
        var result = CoolingPreset(variant, zoneIds, 200d, buildingUse);
        return result with
        {
            CapacityResolutionMode = H5058CoolingCapacityResolutionMode.ValidationFixed,
            CapacityResolutionSource = "H5058_2_VALIDATION_FIXED_200KW",
            SourceNote = result.SourceNote + "; exact H 5058-2 validation configuration with fixed nominal cooling capacity 200 kW.",
        };
    }

    internal static EawRltSystemData RltData(
        IReadOnlyList<EawZone> zones, string preset, H5057SystemKind kind, H5057ConditioningKind conditioning,
        double? airflow, H5057HeatRecoveryKind recovery, double? recoveryFraction, double? moistureFraction,
        H5057HumidifierDefinition? humidifier, double? supply, double? extract,
        bool normativeSfp, bool sourceClosed, string note, string? operatingProfile = null,
        H5057AirHeatingDefinition? airHeating = null, H5057FrostProtectionDefinition? frostProtection = null) =>
        new(zones.Select(x => x.CoreZone!.Id).ToArray(), preset, kind, conditioning, airflow, recovery, recoveryFraction,
            moistureFraction, humidifier, airHeating, frostProtection, supply, extract, normativeSfp, operatingProfile, sourceClosed, note);

    internal static H5056HeatingDhwPreset ResolveDetailedPreset(IReadOnlyList<EawZone> zones, EawHeatGeneratorData generator, List<EawDiagnosticEntry> diagnostics)
    {
        if (generator.PresetHint.HasValue)
        {
            if (generator.PresetHint == H5056HeatingDhwPreset.EfhPvDirectElectric)
                return generator.PresetHint.Value;
            if (generator.PresetHint == H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler && generator.Secondary is null)
                diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-HSYS-011", "Bivalent heat-pump preset hint has no explicit secondary generator; use EAW Bivalent Generator for a source-closed chain."));
            return generator.PresetHint.Value;
        }
        var profile = zones.Select(x => x.CoreZone!.UsageProfileId.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var isOffice = profile.All(x => string.Equals(x, "OFFICE", StringComparison.OrdinalIgnoreCase));
        var isMfh = profile.All(x => string.Equals(x, "WG_10_PLUS", StringComparison.OrdinalIgnoreCase));
        return generator.GeneratorKind switch
        {
            H5056GeneratorKind.DistrictHeating when isOffice => H5056HeatingDhwPreset.NwgDistrictHeating60_35,
            H5056GeneratorKind.DistrictHeating when isMfh && Normalize(generator.TypeId).Contains("twopipe") => H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe,
            H5056GeneratorKind.DistrictHeating when isMfh && Normalize(generator.TypeId).Contains("tertiary") => H5056HeatingDhwPreset.MfhDistrictHeatingTertiary,
            H5056GeneratorKind.DistrictHeating when isMfh => H5056HeatingDhwPreset.MfhDistrictHeating,
            H5056GeneratorKind.DistrictHeating => H5056HeatingDhwPreset.EfhDistrictHeating70_55,
            H5056GeneratorKind.CondensingBoiler when generator.EnergyCarrier == H5056EnergyCarrier.Biomass && isMfh => H5056HeatingDhwPreset.MfhPelletCondensing70_55,
            H5056GeneratorKind.CondensingBoiler when generator.EnergyCarrier == H5056EnergyCarrier.NaturalGas && isMfh => H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,
            H5056GeneratorKind.CombinationBoiler when generator.EnergyCarrier == H5056EnergyCarrier.NaturalGas && isMfh => H5056HeatingDhwPreset.MfhGasCombinationPost1994,
            H5056GeneratorKind.CombinationBoiler when generator.EnergyCarrier == H5056EnergyCarrier.NaturalGas => H5056HeatingDhwPreset.EfhGasCombination70_55,
            H5056GeneratorKind.Boiler when generator.EnergyCarrier is H5056EnergyCarrier.Biomass or H5056EnergyCarrier.WoodChips => H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,
            _ => throw new InvalidOperationException($"No source-registered H 5056 production preset maps generator {generator.GeneratorKind}/{generator.EnergyCarrier} to zone profiles [{string.Join(",", profile)}]."),
        };
    }

    internal static H5056HeatingDhwPreset ResolvePreset(string text, List<EawDiagnosticEntry> diagnostics)
    {
        var normalized = Normalize(text);
        foreach (var value in Enum.GetValues<H5056HeatingDhwPreset>())
            if (Normalize(value.ToString()) == normalized) return value;
        diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-HPRESET-002", $"Unknown H 5056 preset ID '{text}'."));
        return H5056HeatingDhwPreset.EfhPelletLowTemperature70_55;
    }

    internal static void ValidatePresetZoneFamily(H5056PresetMetadata metadata, IReadOnlyList<EawZone> zones, List<EawDiagnosticEntry> diagnostics)
    {
        foreach (var zone in zones)
        {
            var core = zone.CoreZone ?? throw new InvalidOperationException("Heating preset validation requires a resolved core zone.");
            var profile = core.ResolveUsageProfile(UsageProfiles);
            if (profile.Group != metadata.IntendedUsageGroup)
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-HPRESET-003", $"Preset '{metadata.DisplayName}' is intended for {metadata.IntendedUsageGroup}, but zone '{core.Id.Value}' uses profile {core.UsageProfileId.Value} ({profile.Group})."));
            if (metadata.IntendedUsageProfileId.Value is "WG_1_2" or "WG_10_PLUS" && profile.Id != metadata.IntendedUsageProfileId)
                diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-HPRESET-010", $"Preset validation family {metadata.IntendedUsageProfileId.Value} differs from zone profile {profile.Id.Value}; calculation remains executable but not an exact H 5056-2 family replay."));
        }
    }

    private static IReadOnlyList<EawZone> RequiredZones(IGH_DataAccess da, int index, List<EawDiagnosticEntry> diagnostics)
    {
        var zones = EawDataAccess.ContractList<EawZone>(da, index).Where(x => !x.IsPlaceholder && x.CoreZone is not null).ToArray();
        if (zones.Length == 0) throw new ArgumentException("At least one valid EAW Zone is required.");
        foreach (var duplicate in zones.GroupBy(x => x.CoreZone!.Id).Where(x => x.Count() > 1))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SYS-400", $"Zone '{duplicate.Key.Value}' is connected more than once."));
        return zones;
    }

    private static IReadOnlyList<EawSurfaceGeometryDescriptor> ResolveSurfaces(IReadOnlyList<object> raw, string label, List<EawDiagnosticEntry> diagnostics)
    {
        if (raw.Count == 0) throw new ArgumentException($"At least one {label} surface is required.");
        var result = new List<EawSurfaceGeometryDescriptor>();
        foreach (var source in raw)
        {
            try { result.Add(EawGeometryAdapter.ResolveSurface(source)); }
            catch (Exception ex) { diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-REN-400", $"{label} surface could not be resolved: {ex.Message}")); }
        }
        if (result.Count == 0)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-REN-401", $"No valid {label} surface could be resolved; the renewable-system contract remains a visible placeholder instead of collapsing to a generic component exception."));
        return result;
    }

    private static H5056EnergyCarrier ToH5056Carrier(Gh.EnergyCarrier carrier) => carrier switch
    {
        Gh.EnergyCarrier.Electricity => H5056EnergyCarrier.Electricity,
        Gh.EnergyCarrier.NaturalGas => H5056EnergyCarrier.NaturalGas,
        Gh.EnergyCarrier.HeatingOil => H5056EnergyCarrier.HeatingOil,
        Gh.EnergyCarrier.SolidBiogenic => H5056EnergyCarrier.Biomass,
        Gh.EnergyCarrier.DistrictHeat => H5056EnergyCarrier.DistrictHeat,
        Gh.EnergyCarrier.Hydrogen => H5056EnergyCarrier.Hydrogen,
        _ => H5056EnergyCarrier.Mixed,
    };

    private static H5050EnergyCarrier ToH5050Carrier(Gh.EnergyCarrier carrier) => carrier switch
    {
        Gh.EnergyCarrier.Electricity => H5050EnergyCarrier.Electricity,
        Gh.EnergyCarrier.NaturalGas => H5050EnergyCarrier.GaseousFossil,
        Gh.EnergyCarrier.SolidBiogenic => H5050EnergyCarrier.SolidBiogenic,
        Gh.EnergyCarrier.DistrictHeat => H5050EnergyCarrier.DistrictHeatChp,
        Gh.EnergyCarrier.DistrictCooling => H5050EnergyCarrier.DistrictCoolingUnrated,
        Gh.EnergyCarrier.Hydrogen => H5050EnergyCarrier.Hydrogen,
        Gh.EnergyCarrier.HeatingOil => H5050EnergyCarrier.LiquidFossil,
        Gh.EnergyCarrier.Coal => H5050EnergyCarrier.SolidFossil,
        _ => H5050EnergyCarrier.Electricity,
    };

    private static H5058HeatRejectionKind RejectionKind(string? id, H5058CoolingSystemKind kind)
    {
        if (string.IsNullOrWhiteSpace(id)) return kind switch
        {
            H5058CoolingSystemKind.WaterCooledCentralCompression or H5058CoolingSystemKind.AbsorptionActivatedSlab => H5058HeatRejectionKind.EvaporativeClosed,
            H5058CoolingSystemKind.RltPlusFanCoilCompression => H5058HeatRejectionKind.Dry,
            _ => H5058HeatRejectionKind.None,
        };
        var n = Normalize(id);
        if (n.Contains("evaporativeopen")) return H5058HeatRejectionKind.EvaporativeOpen;
        if (n.Contains("evaporative")) return H5058HeatRejectionKind.EvaporativeClosed;
        if (n.Contains("dry")) return H5058HeatRejectionKind.Dry;
        return H5058HeatRejectionKind.None;
    }

    private static double? SinkFlow(Gh.HeatSink sink) => sink switch
    {
        Gh.HeatSink.Water35 => 40.0,
        Gh.HeatSink.Water45 => 45.0,
        Gh.HeatSink.Water55 => 55.0,
        Gh.HeatSink.Water65 => 65.0,
        Gh.HeatSink.DomesticHotWater => 55.0,
        _ => null,
    };

    private static double? SinkReturn(Gh.HeatSink sink) => sink switch
    {
        Gh.HeatSink.Water35 => 30.0,
        Gh.HeatSink.Water45 => 35.0,
        Gh.HeatSink.Water55 => 45.0,
        Gh.HeatSink.Water65 => 55.0,
        Gh.HeatSink.DomesticHotWater => 45.0,
        _ => null,
    };

    internal static void ValidateSameZoneSet(IEnumerable<ZoneId> expected, IEnumerable<ZoneId> actual, string subject, List<EawDiagnosticEntry> diagnostics)
    {
        var e = expected.Select(x => x.Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var a = actual.Select(x => x.Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (!e.SequenceEqual(a, StringComparer.Ordinal)) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SYS-401", $"Connected {subject} zone assignment does not match the heating-system zone set."));
    }

    private static string RequiredText(IGH_DataAccess da, int index, string label, List<EawDiagnosticEntry> diagnostics, string code)
    {
        var value = EawDataAccess.Text(da, index);
        if (string.IsNullOrWhiteSpace(value)) diagnostics.Add(EawDiagnosticsFactory.Error(code, $"{label} is required."));
        return value;
    }

    private static H5056PipeLocation? ParseHeatingPipeLocation(string? value)
    {
        if (Recognized(value ?? string.Empty, "CONDITIONED", "HEATED", "BEHEIZT")) return H5056PipeLocation.Conditioned;
        if (Recognized(value ?? string.Empty, "UNCONDITIONED", "UNHEATED", "UNBEHEIZT")) return H5056PipeLocation.Unconditioned;
        return null;
    }

    private static H5056PipeInsulationRatio? ParseHeatingPipeInsulation(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (Recognized(value, "DOUBLE_DIAMETER", "2D", "2_1")) return H5056PipeInsulationRatio.DoubleDiameter;
        if (Recognized(value, "EQUAL_DIAMETER_2025", "THREE_THIRDS", "3_3", "1D_2025")) return H5056PipeInsulationRatio.ThreeThirds;
        if (Recognized(value, "HALF_DIAMETER_2025", "ONE_HALF", "1_2")) return H5056PipeInsulationRatio.OneHalf;
        if (Recognized(value, "UNDER_PLASTER", "UNTERPUTZ")) return H5056PipeInsulationRatio.UnderPlaster;
        if (Recognized(value, "ONE_AND_HALF_DIAMETER_PRE2025", "1_5D_PRE2025")) return H5056PipeInsulationRatio.OneAndHalfDiameterPre2025;
        if (Recognized(value, "EQUAL_DIAMETER_PRE2025", "1D_PRE2025")) return H5056PipeInsulationRatio.EqualDiameterPre2025;
        if (Recognized(value, "TWO_THIRDS", "2_3")) return H5056PipeInsulationRatio.TwoThirds;
        if (Recognized(value, "ONE_THIRD", "1_3")) return H5056PipeInsulationRatio.OneThird;
        if (Recognized(value, "NONE", "UNINSULATED", "0")) return H5056PipeInsulationRatio.None;
        return null;
    }

    private static bool Recognized(string value, params string[] ids)
    {
        var normalized = Normalize(value);
        return ids.Any(x => Normalize(x) == normalized);
    }

    internal static string Normalize(string? value) => new((value ?? string.Empty).Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    private static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    internal static bool IsError(EawDiagnosticEntry entry) => string.Equals(entry.Severity, "Error", StringComparison.OrdinalIgnoreCase);
    private static double AngularDelta(double a, double b) { var d = Math.Abs(a - b) % 360.0; return d > 180.0 ? 360.0 - d : d; }

    private static void ValidatePositive(double value, string label, string code, List<EawDiagnosticEntry> diagnostics)
    {
        if (!double.IsFinite(value) || value <= 0) diagnostics.Add(EawDiagnosticsFactory.Error(code, $"{label} must be finite and > 0."));
    }
    private static void ValidatePositiveOptional(double? value, string label, string code, List<EawDiagnosticEntry> diagnostics)
    {
        if (value.HasValue) ValidatePositive(value.Value, label, code, diagnostics);
    }
    private static void ValidateNonNegativeOptional(double? value, string label, string code, List<EawDiagnosticEntry> diagnostics)
    {
        if (value.HasValue && (!double.IsFinite(value.Value) || value.Value < 0)) diagnostics.Add(EawDiagnosticsFactory.Error(code, $"{label} must be finite and >= 0."));
    }
    private static void ValidateUnitIntervalOptional(double? value, string label, string code, List<EawDiagnosticEntry> diagnostics)
    {
        if (value.HasValue && (!double.IsFinite(value.Value) || value.Value < 0 || value.Value > 1)) diagnostics.Add(EawDiagnosticsFactory.Error(code, $"{label} must be within [0,1]."));
    }
    private static void ValidateFractionOpenClosed(double value, string label, string code, List<EawDiagnosticEntry> diagnostics)
    {
        if (!double.IsFinite(value) || value is <= 0 or > 1) diagnostics.Add(EawDiagnosticsFactory.Error(code, $"{label} must be within (0,1]."));
    }

    private static void EmitFailure(string contractId, IGH_DataAccess da, Exception ex)
    {
        var contract = EawContractRuntime.Component(contractId);
        var diagnosticsIndex = contract.Outputs.ToList().FindIndex(x => x.GooTypeId == "eaw.gh.diagnostics");
        if (diagnosticsIndex >= 0)
        {
            var diagnostics = EawDiagnosticsFactory.Build(contractId, new[]
            {
                EawDiagnosticsFactory.Error("EAW-GH-P43-EXCEPTION", ex.Message, path: ex.GetType().Name),
            });
            da.SetData(diagnosticsIndex, new EawDiagnosticsGoo(diagnostics));
        }
    }
}

public sealed record BuildingModelDefinitions(
    IReadOnlyList<H5056HeatingDhwDefinition> HeatingDhw,
    IReadOnlyList<H5057RltDefinition> Rlt,
    IReadOnlyList<H5058CoolingDefinition> Cooling,
    IReadOnlyList<EawSolarThermalData> SolarThermal,
    IReadOnlyList<EawPhotovoltaicData> Photovoltaic,
    IReadOnlyList<EawBatteryData> Battery,
    IReadOnlyList<EawChpData> Chp);
