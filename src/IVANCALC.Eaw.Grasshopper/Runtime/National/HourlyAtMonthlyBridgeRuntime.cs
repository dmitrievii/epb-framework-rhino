using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Performance;
using IVANCALC.Epb.Iso52010;

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage-H temporary compatibility bridge for hourly thermal methods. The owning thermal method remains
/// authoritative for hourly useful heating/cooling need. The twelve calendar-month useful-energy rows replace
/// only QH/QC after the ordinary AT B 8110 monthly balance; the latter remains a temporary auxiliary spine for
/// H 5056/H 5057/H 5058/H 5059/H 5050 until native hourly EN system modules are integrated. This class
/// intentionally never labels ISO 52016 or legacy ISO 13790 as a native AT building-demand method.
/// </summary>
public static class HourlyAtMonthlyBridgeRuntime
{
    public const string ProfileId = "HOURLY-THERMAL-TO-AT2025-MONTHLY-SYSTEMS-BRIDGE-v2";
    public const string LegacyProfileId = "ISO13790-LEGACY5R1C-TO-AT2025-MONTHLY-SYSTEMS-BRIDGE-v1";
    public const string ClimateProfileId = "EPW-HOURLY-TO-AT2025-MONTHLY-CLIMATE-BRIDGE-v1";

    public sealed record Materialization(
        EawModel? AtSystemsModel,
        EawMonthlyEnergyNeedOverride? MonthlyEnergyNeed,
        ClimateResult? Climate,
        IReadOnlyList<EawDiagnosticEntry> Diagnostics,
        bool IsReady);

    /// <summary>
    /// Public, calculation-identical EPW-to-monthly aggregation used by Climate Reader and the
    /// MONTHLY + EPW calculation bridge. Keeping this contract here prevents the diagnostic
    /// reader from implementing a second, slightly different aggregation path.
    /// </summary>
    public sealed record MonthlyClimateAggregation(
        IReadOnlyList<double> OutdoorTemperatureCelsius,
        IReadOnlyList<double> HorizontalGlobalIrradiationKWhPerSquareMetre,
        IReadOnlyList<double> DailyTemperatureAmplitudeKelvin,
        IReadOnlyList<double> MonthlyTemperatureAmplitudeKelvin,
        IReadOnlyList<double> MonthHours,
        IReadOnlyList<int> MonthDayCounts,
        IReadOnlyList<int> MonthBySample,
        IReadOnlyList<double> SampleDurationsHours);

    public static MonthlyClimateAggregation AggregateMonthlyClimate(EpbClimateDataset epw)
    {
        ArgumentNullException.ThrowIfNull(epw);
        if(epw.Samples.Count<24)throw new InvalidOperationException("EPW monthly aggregation requires an hourly weather series with complete calendar coverage.");
        var durations=DurationsHours(epw.Samples);
        var month=epw.Samples.Select(s=>AggregationMonth(s.Timestamp,epw.Metadata?.TimestampMeaning)).ToArray();
        var missingMonths=Enumerable.Range(1,12).Where(m=>!month.Contains(m)).ToArray();
        if(missingMonths.Length>0)throw new InvalidOperationException($"EPW monthly aggregation requires weather coverage for all 12 calendar months. Missing months: {string.Join(',',missingMonths)}.");

        var temperatures=Enumerable.Range(1,12).Select(m=>
        {
            var indices=Enumerable.Range(0,epw.Samples.Count).Where(i=>month[i]==m).ToArray();
            var hours=indices.Sum(i=>durations[i]);
            return indices.Sum(i=>epw.Samples[i].DryBulbTemperatureC*durations[i])/hours;
        }).ToArray();
        var horizontal=Enumerable.Range(1,12).Select(m=>
            Enumerable.Range(0,epw.Samples.Count).Where(i=>month[i]==m).Sum(i=>Math.Max(0d,epw.Samples[i].GlobalHorizontalIrradianceWm2??0d)*durations[i])/1000d).ToArray();
        var monthlyAmplitude=Enumerable.Range(1,12).Select(m=>
        {
            var values=Enumerable.Range(0,epw.Samples.Count).Where(i=>month[i]==m).Select(i=>epw.Samples[i].DryBulbTemperatureC).ToArray();
            return 0.5d*(values.Max()-values.Min());
        }).ToArray();
        var dailyGroups=Enumerable.Range(1,12).Select(m=>
            Enumerable.Range(0,epw.Samples.Count).Where(i=>month[i]==m)
                .GroupBy(i=>epw.Samples[i].Timestamp.Date)
                .Select(g=>
                {
                    var values=g.Select(i=>epw.Samples[i].DryBulbTemperatureC).ToArray();
                    return 0.5d*(values.Max()-values.Min());
                }).ToArray()).ToArray();
        var monthlyDailyAmplitude=dailyGroups.Select(groups=>groups.Length==0?0d:groups.Average()).ToArray();
        var monthHours=Enumerable.Range(1,12).Select(m=>Enumerable.Range(0,epw.Samples.Count).Where(i=>month[i]==m).Sum(i=>durations[i])).ToArray();
        var monthDayCounts=dailyGroups.Select(x=>x.Length).ToArray();
        return new MonthlyClimateAggregation(temperatures,horizontal,monthlyDailyAmplitude,monthlyAmplitude,monthHours,monthDayCounts,month,durations);
    }

    public static IReadOnlyList<double> AggregateMonthlySurfaceIrradiation(EpbClimateDataset epw,double azimuthFromNorthClockwiseDegrees,double tiltFromHorizontalDegrees)
    {
        var aggregate=AggregateMonthlyClimate(epw);
        var solar=Iso52010Calculator.Calculate(epw,EpbSolarSurfaceOrientation.FromNorthClockwise(tiltFromHorizontalDegrees,azimuthFromNorthClockwiseDegrees),Iso52010ChoiceSet.AnnexBDefault).Hourly;
        if(solar.Count!=epw.Samples.Count)throw new InvalidOperationException($"ISO 52010 returned {solar.Count} samples; expected {epw.Samples.Count}.");
        return Enumerable.Range(1,12).Select(m=>Enumerable.Range(0,solar.Count)
            .Where(i=>aggregate.MonthBySample[i]==m)
            .Sum(i=>Math.Max(0d,solar[i].TotalHemisphericalIrradianceWm2)*aggregate.SampleDurationsHours[i])/1000d).ToArray();
    }

    public static Materialization Materialize(EawModel source, EpbThermalBalanceResult thermal)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(thermal);
        var diagnostics = new List<EawDiagnosticEntry>();
        try
        {
            var resolved = source.ResolvedEpbModel ?? throw new InvalidOperationException("Stage-H bridge requires a resolved Stage-C EPB Model.");
            if (!resolved.IsResolved) throw new InvalidOperationException("Stage-H bridge cannot materialize an unresolved Stage-C EPB Model.");
            if (source.Systems is null)
                throw new InvalidOperationException("Stage-H downstream AT systems bridge requires typed EawBuildingSystems. Direct EawHourlySystemOwnershipSet input is sufficient for ISO 52016 M2 only; connect the canonical Systems component to EPB Model for H505x final-energy calculation.");
            if (thermal.Method is not (EpbThermalBalanceMethod.Hourly or EpbThermalBalanceMethod.Legacy5R1C))
                throw new InvalidOperationException($"Stage-H bridge expects an hourly thermal result (ISO 52016 Hourly or ISO 13790 Legacy5R1C), received {thermal.Method}.");
            if (thermal.Zones.Any(z => z.Hourly is null))
                throw new InvalidOperationException($"Stage-H bridge requires hourly vectors for every zone; method {thermal.Method} did not provide them.");

            thermal.Validate();
            var bridgeProfile = ProfileFor(thermal);
            var monthlyNeed = BuildMonthlyNeed(resolved, thermal, bridgeProfile);
            var atModel = BuildAtSystemsModel(source, resolved, diagnostics, bridgeProfile);
            var climate = BuildBridgeClimate(resolved.Climate, atModel, diagnostics, resolved);
            atModel = atModel with
            {
                CalculationClimateOverride = climate,
                MonthlyEnergyNeedOverride = monthlyNeed,
                ValueFingerprint = EawFingerprint.Of(new
                {
                    atModel.ValueFingerprint,
                    BridgeProfile = bridgeProfile,
                    ClimateProfileId,
                    MonthlyNeed = monthlyNeed.Zones.Select(z => new { z.ZoneId, H = z.HeatingDemand.ToArray(), C = z.CoolingDemand.ToArray() }).ToArray(),
                    Climate = climate.Provenance.DatasetIds.Select(x => x.Value).ToArray(),
                }),
            };

            diagnostics.Add(EawDiagnosticsFactory.Warning(
                DiagnosticCodes.HourlyUsefulDemandMonthlyBridge,
                $"Temporary Stage-H bridge active: {thermal.MethodOwner} ({thermal.Method}) useful heating/cooling need is aggregated to 12 calendar months and replaces only QH/QC after the AT B 8110 monthly balance. H5056/H5057/H5058/H5059/H5050 then run on that monthly useful need. This is an operational compatibility route, not a native hourly H505x method and not a native AT B 8110 building-demand certificate."));
            diagnostics.Add(EawDiagnosticsFactory.Warning(
                DiagnosticCodes.HourlyClimateMonthlyReferenceBridge,
                "AT system-spine climate is aggregated from the connected hourly EPW dataset and exposed as Reference basis only to keep the existing H5057 monthly route executable. It is explicitly bridge climate, not an Austrian B 8110-5 reference-climate dataset."));
            diagnostics.Add(EawDiagnosticsFactory.Warning(
                DiagnosticCodes.TemporaryAssessmentContextBridge,
                "The generic Stage-C EPB Model has no dedicated AT assessment-context input. The temporary H505x bridge uses AssessmentType=NewBuilding and derives residential/non-residential regulatory partitions from the assigned use profiles; compliance checks must therefore be treated as non-certifying bridge evidence."));

            var ready = !diagnostics.Any(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase));
            return new Materialization(atModel, monthlyNeed, climate, diagnostics, ready);
        }
        catch (Exception ex)
        {
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.HourlyMonthlyBridgeFailed, ex.Message));
            return new Materialization(null, null, null, diagnostics, false);
        }
    }


    /// <summary>
    /// Materializes the ordinary AT monthly calculation spine from a resolved hourly EPW model while
    /// replacing climate only. Useful heating/cooling demand is NOT overridden: B 8110 monthly demand
    /// is recalculated from the EPW-derived monthly climate and ISO 52010 incident-plane irradiation.
    /// </summary>
    public static Materialization MaterializeMonthlyClimate(EawModel source, EawIncidentSolarField? incidentSolarField = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        var diagnostics=new List<EawDiagnosticEntry>();
        try
        {
            var resolved=source.ResolvedEpbModel??throw new InvalidOperationException("MONTHLY + EPW requires a resolved Stage-C EPB Model.");
            if(!resolved.MonthlyAtBridgeReady) throw new InvalidOperationException("MONTHLY + EPW cannot materialize this Stage-C EPB Model because its geometry/use/system/construction monthly prerequisites are not resolved. Hourly operating profiles are not required for this route.");
            if(source.Systems is null) throw new InvalidOperationException("MONTHLY + EPW requires the canonical Systems ownership so the AT monthly H505x spine can be materialized.");
            EawModel atModel;
            using(var phase=EpbExecutionProfiler.Measure("EPW.MonthlyBridge.BuildAtSystemsModel"))
                atModel=BuildAtSystemsModel(source,resolved,diagnostics,"MONTHLY-EPW-TO-AT2025-SYSTEMS-SPINE-v1",incidentSolarField);
            ClimateResult climate;
            using(var phase=EpbExecutionProfiler.Measure("EPW.MonthlyBridge.BuildBridgeClimate"))
                climate=BuildBridgeClimate(resolved.Climate,atModel,diagnostics,resolved,incidentSolarField);
            atModel=atModel with
            {
                CalculationClimateOverride=climate,
                MonthlyEnergyNeedOverride=null,
                ClimateBasis=ClimateBasis.Reference,
                ValueFingerprint=EawFingerprint.Of(new
                {
                    atModel.ValueFingerprint,
                    Mode="MONTHLY_EPW_CLIMATE",
                    ClimateProfileId,
                    Climate=BridgeClimateValueFingerprint(climate),
                    ExternalGeometry=incidentSolarField?.GeometryFingerprint,
                    ExternalFixedShading=incidentSolarField?.FixedShadingGeometryIncluded,
                }),
            };
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.HourlyMonthlyBridgeClimateAuthority,incidentSolarField is null
                ? "MONTHLY calculation uses the connected EPW: hourly weather is aggregated to monthly temperature/climate quantities and ISO 52010 resolves incident irradiation for the actual envelope orientations. B 8110 monthly useful demand is recalculated; no hourly useful-demand override is used."
                : "MONTHLY calculation uses the connected EPW for monthly temperature/time basis and the manifest-mapped external hourly incident-solar field for EPB envelope surfaces. External irradiance is integrated to calendar-month kWh/m² before the ordinary B 8110 monthly demand calculation; no hourly useful-demand override is used."));
            return new Materialization(atModel,null,climate,diagnostics,!diagnostics.Any(x=>string.Equals(x.Severity,"Error",StringComparison.OrdinalIgnoreCase)));
        }
        catch(Exception ex)
        {
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.HourlyMonthlyBridgeEpwMonthlyFailed,ex.Message));
            return new Materialization(null,null,null,diagnostics,false);
        }
    }

    public static string ProfileFor(EpbThermalBalanceResult thermal) => thermal.Method == EpbThermalBalanceMethod.Legacy5R1C ? LegacyProfileId : ProfileId;

    private static EawMonthlyEnergyNeedOverride BuildMonthlyNeed(EawResolvedEpbModel resolved, EpbThermalBalanceResult thermal, string bridgeProfile)
    {
        var expected = resolved.BuildingModel.Zones.Select(x => x.ZoneId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var actual = thermal.Zones.Select(x => x.ZoneId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (!expected.SequenceEqual(actual, StringComparer.Ordinal))
            throw new InvalidOperationException($"Hourly thermal result does not exactly cover Building Model zones. Expected=[{string.Join(',', expected)}]; actual=[{string.Join(',', actual)}].");

        var rows = thermal.Zones.OrderBy(x => x.ZoneId, StringComparer.Ordinal).Select(z =>
        {
            var months = z.Months.OrderBy(x => x.Month).ToArray();
            return new EawMonthlyZoneEnergyNeedOverride(
                new ZoneId(z.ZoneId),
                new MonthlyValues<EnergyKWh>(months.Select(x => x.HeatingNeedKilowattHours)),
                new MonthlyValues<EnergyKWh>(months.Select(x => x.CoolingNeedKilowattHours)));
        }).ToArray();
        return new EawMonthlyEnergyNeedOverride(
            bridgeProfile,
            rows,
            $"{thermal.MethodOwner} ({thermal.Method}) thermal balance aggregated by calendar month; no H505x coefficient is distributed to hourly steps.",
            IsNormativeBuildingDemand: false).Validate(rows.Select(x => x.ZoneId).ToArray());
    }

    private static EawModel BuildAtSystemsModel(EawModel source, EawResolvedEpbModel resolved, List<EawDiagnosticEntry> diagnostics, string bridgeProfile, EawIncidentSolarField? incidentSolarField = null)
    {
        var buildingModel = resolved.BuildingModel;
        var construction = resolved.ConstructionContext;
        var systems = source.Systems!;
        var zones = BuildZones(resolved);
        var zoneIds = zones.Select(x => x.Id.Value).ToHashSet(StringComparer.Ordinal);
        var opaque = BuildOpaque(resolved, diagnostics);
        var windows = BuildWindows(resolved, diagnostics, incidentSolarField);
        // EPW and AT use the same immutable BuildingCreator geometry. Reconstruct the
        // diagnostic local-normal ownership from the canonical BuildingModelSnapshot, not
        // from climate or the one-azimuth B8110 envelope approximation. Stable
        // BoundaryId/OpeningId are retained by BuildOpaque/BuildWindows.
        var opaqueClasses = buildingModel.Boundaries
            .Where(x => x.NetOpaqueAreaM2 > 1e-9)
            .ToDictionary(x => x.BoundaryId, At2025AuthoringRuntime.SurfaceClass, StringComparer.Ordinal);
        var orientationAreas = At2025AuthoringRuntime.BuildEnvelopeOrientationAreas(buildingModel);
        var (horizontalUpArea, horizontalDownArea) = At2025AuthoringRuntime.BuildExactHorizontalEnvelopeAreas(buildingModel);
        diagnostics.Add(EawDiagnosticsFactory.Info(
            DiagnosticCodes.BridgeExactEnvelopeOrientation,
            $"Retained BuildingCreator exact orientation for {orientationAreas.Count} envelope elements and semantic classes for {opaqueClasses.Count} opaque elements; horizontal up={horizontalUpArea:0.###} m², down={horizontalDownArea:0.###} m². Same geometry provenance as AT climate."));
        var (linear, point) = BuildThermalBridges(resolved, diagnostics);
        var ventilation = systems.Ventilation.Where(x => !x.IsPlaceholder && x.CoreVentilation is not null).Select(x => x.CoreVentilation!).ToArray();
        var air = systems.Ventilation.Where(x => !x.IsPlaceholder && x.AirTightness is not null).Select(x => x.AirTightness!).ToArray();
        if (ventilation.Length == 0 || air.Length == 0)
            throw new InvalidOperationException("Stage-H H505x bridge requires the canonical Systems component to expose B 8110 ventilation and air-tightness definitions.");
        if (ventilation.SelectMany(x => x.ZoneIds).Select(x => x.Value).Any(x => !zoneIds.Contains(x)) ||
            air.SelectMany(x => x.ZoneIds).Select(x => x.Value).Any(x => !zoneIds.Contains(x)))
            throw new InvalidOperationException("Stage-H ventilation/air-tightness ownership references a zone outside the resolved Building Model.");

        var groups = resolved.UseByZoneId.Values.Select(x => x.Profile?.Group).Where(x => x.HasValue).Select(x => x!.Value).Distinct().OrderBy(x => x).ToArray();
        if (groups.Length == 0)
            throw new InvalidOperationException("Stage-H bridge requires resolved B 8110 use-profile group evidence for every zone.");
        var inferredDwellings = InferDwellingUnits(resolved.UseByZoneId.Values.Select(x => x.ProfileId));
        var category = groups.Contains(UsageProfileGroup.NonResidential)
            ? BuildingCategory.NonResidentialBuilding
            : inferredDwellings is > 1 ? BuildingCategory.MultiFamilyHouse : BuildingCategory.SingleFamilyHouse;
        var gfa = zones.Sum(x => x.ConditionedGrossFloorAreaSquareMetres);
        var volume = zones.Sum(x => x.ConditionedGrossVolumeCubicMetres);
        var envelopeArea = opaque.Where(x => x.BoundaryType is not BoundaryType.ConditionedAdjacentZone and not BoundaryType.ConditionedAdjacentBuilding).Sum(x => x.AreaSquareMetres)
            + windows.Where(x => x.BoundaryType is not BoundaryType.ConditionedAdjacentZone and not BoundaryType.ConditionedAdjacentBuilding).Sum(x => x.GrossAreaSquareMetres);
        var storeys = Math.Max(1, buildingModel.Storeys.Select(x => x.StoreyId).Distinct(StringComparer.Ordinal).Count());
        var building = new BuildingDefinition(
            $"{buildingModel.ModelId} [Stage-H bridge]", gfa, volume, Math.Max(envelopeArea, 1e-9), storeys,
            Provenance(EvidenceType.DesignValue, "StageH/BuildingCreator geometry"), ReferenceFloorAreaBasis.GrossFloorAreaFactor,
            null, inferredDwellings);
        var climateLocation = new ClimateLocation(
            resolved.Climate.Metadata?.StationName ?? resolved.Climate.Id,
            null,
            resolved.Climate.ElevationM,
            ClimateRegion.AlpineCentral,
            null,
            resolved.Climate.LatitudeDeg,
            resolved.Climate.LongitudeDeg);
        var project = new EawProject(
            EawProjectSchema.Current,
            new ProjectId("STAGEH-" + EawFingerprint.Short(new { resolved.ModelId, resolved.Climate.Id, zones = zones.Select(x => x.Id.Value).ToArray() })),
            new ProjectMetadata($"{buildingModel.ModelId} Stage-H bridge", null, "IVANCALC Stage-H", new DateTimeOffset(2025, 10, 15, 0, 0, 0, TimeSpan.Zero), notes: $"Temporary {bridgeProfile} -> AT-monthly-system bridge."),
            new RegulatoryContext("AT", "EPW_BRIDGE", At2025NormativeProfile.Id, "2025-10", new DateOnly(2025, 10, 15), AssessmentType.NewBuilding, category),
            climateLocation,
            building,
            zones,
            opaque,
            windows,
            linear,
            point,
            air,
            ventilation,
            ExternalBalanceTransfers.Empty);

        var canonicalAdapter = source.CanonicalH505xNumericalAdapter;
        var lighting = (canonicalAdapter?.LightingProviderBound == true
            ? canonicalAdapter.FinalLightingDefinitions ?? canonicalAdapter.LightingDefinitions
            : systems.Lighting.Where(x => !x.IsPlaceholder && x.Definition is not null).Select(x => x.Definition!).ToArray()).ToArray();
        var systemDefinitions = BuildingModelComponentRuntime.MaterializeModelDefinitions(systems, ventilation, zones, diagnostics, groups.Length > 1);
        if (canonicalAdapter is not null)
        {
            if (!canonicalAdapter.IsCalculationReady)
                throw new InvalidOperationException("Stage-H H505x calculation blocked: canonical numerical adapter is not ready.");
            systemDefinitions = systemDefinitions with
            {
                // Repair: the pre-StageC canonical arrays are ownership evidence only.
                // The frozen final arrays contain the actual Zone Manager static overrides.
                HeatingDhw = canonicalAdapter.FinalHeatingDhwDefinitions ?? canonicalAdapter.HeatingDhwDefinitions,
                Rlt = canonicalAdapter.FinalRltDefinitions ?? canonicalAdapter.RltDefinitions,
                Cooling = canonicalAdapter.FinalCoolingDefinitions ?? canonicalAdapter.CoolingDefinitions,
            };
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.HourlyMonthlyBridgeFrozenSystemInputs, "Stage-H H5056/H5057/H5058 inputs are supplied by the frozen final Zone Manager H505x payload; pre-final canonical arrays remain ownership evidence only."));
        }
        var opaqueSolar = BuildOpaqueSolarInputs(opaque, construction, buildingModel, diagnostics);
        var partitions = ConstructionComponentRuntime.BuildRegulatoryPartitions(
            project, groups, opaqueSolar, lighting, systemDefinitions.HeatingDhw, systemDefinitions.Rlt, systemDefinitions.Cooling, diagnostics);

        var partitionByZone = new Dictionary<string, EawRegulatoryPartition>(StringComparer.Ordinal);
        foreach (var partition in partitions)
            foreach (var id in partition.ZoneIds)
                if (!partitionByZone.TryAdd(id, partition))
                    throw new InvalidOperationException($"Stage-H regulatory partition overlap for zone '{id}'.");
        if (partitionByZone.Count != zones.Count)
            throw new InvalidOperationException("Stage-H regulatory partitions do not cover all zones exactly once.");
        var ownership = zones.ToDictionary(
            z => z.Id.Value,
            z =>
            {
                var use = resolved.UseByZoneId[z.Id.Value];
                var partition = partitionByZone[z.Id.Value];
                return new EawZoneUseOwnershipData(z.Id.Value, z.UsageProfileId.Value, use.Profile?.Group.ToString() ?? "Unspecified", partition.PartitionId, partition.BuildingCategory.ToString());
            },
            StringComparer.Ordinal);

        var hasExplicitBridges = linear.Count > 0 || point.Count > 0;
        var bridgeMethod = systems.RequestedThermalBridgePolicy switch
        {
            EawThermalBridgePolicy.Detailed => ThermalBridgeCalculationMethod.ExplicitValues,
            EawThermalBridgePolicy.NormativeSimplified => ThermalBridgeCalculationMethod.TemporaryPercentageDefault,
            _ => hasExplicitBridges ? ThermalBridgeCalculationMethod.ExplicitValues : ThermalBridgeCalculationMethod.TemporaryPercentageDefault,
        };
        return new EawModel(
            $"Stage-H AT systems spine for {resolved.ModelId}; zones={zones.Count}; partitions={partitions.Count}",
            EawFingerprint.Of(new
            {
                resolved.ModelId,
                project.ProjectId,
                systems.ValueFingerprint,
                // Native AHU device receipts are dynamic model inputs. Cache keys must
                // distinguish exact frozen device/month ownership, even when geometry,
                // systems and the thermal load are unchanged.
                NativeJ3AhuElectricalPostings = source.NativeJ3AhuElectricalPostings,
                NativeJ4UnifiedVentilationPostings = source.NativeJ4UnifiedVentilationPostings,
                BridgeProfile = bridgeProfile,
                // Cache identity must include the materialized monthly envelope, not only stable ModelId.
                // Otherwise a Window Override / Solar Protection / Overhang / Side Fin change can reuse a
                // previous MONTHLY+EPW result even though the generated B 8110 inputs are different.
                Opaque = opaque,
                Windows = windows,
                LinearBridges = linear,
                PointBridges = point,
                OpaqueSolar = opaqueSolar,
                OrientationClasses = opaqueClasses.OrderBy(x=>x.Key,StringComparer.Ordinal).ToArray(),
                OrientationAreas = orientationAreas.OrderBy(x=>x.Key,StringComparer.Ordinal)
                    .Select(x=>new {x.Key, Areas=x.Value.OrderBy(y=>y.Key,StringComparer.Ordinal).ToArray()}).ToArray(),
                horizontalUpArea,
                horizontalDownArea,
                Partitions = partitions.Select(x=>x.PartitionId).OrderBy(x=>x,StringComparer.Ordinal).ToArray(),
            }),
            false)
        {
            CoreProject = project,
            Systems = systems,
            ClimateBasis = ClimateBasis.Reference,
            OpaqueSolarInputs = opaqueSolar,
            LightingDefinitions = lighting,
            HeatingDhwDefinitions = systemDefinitions.HeatingDhw,
            RltDefinitions = systemDefinitions.Rlt,
            CoolingDefinitions = systemDefinitions.Cooling,
            CanonicalH505xNumericalAdapter = canonicalAdapter,
            SolarThermalDefinitions = systemDefinitions.SolarThermal,
            PhotovoltaicDefinitions = systemDefinitions.Photovoltaic,
            BatteryDefinitions = systemDefinitions.Battery,
            ChpDefinitions = systemDefinitions.Chp,
            ThermalBridgeMethod = bridgeMethod,
            SystemPresetManifest = systems.PresetManifest is null ? null : systems.PresetManifest with { ThermalBridgeMethod = bridgeMethod },
            OpaqueSurfaceClasses = opaqueClasses,
            EnvelopeOrientationAreasM2ByElementId = orientationAreas,
            EnvelopeHorizontalUpAreaSquareMetres = horizontalUpArea,
            EnvelopeHorizontalDownAreaSquareMetres = horizontalDownArea,
            RegulatoryPartitions = partitions,
            UseOwnershipByZoneId = ownership,
            AuthoringDiagnostics = diagnostics.ToArray(),
            NativeJ3AhuElectricalPostings = source.NativeJ3AhuElectricalPostings,
                NativeJ4UnifiedVentilationPostings = source.NativeJ4UnifiedVentilationPostings,
        };
    }

    private static IReadOnlyList<EawUseZone> BuildZones(EawResolvedEpbModel resolved)
    {
        var result = new List<EawUseZone>();
        foreach (var zone in resolved.BuildingModel.Zones.OrderBy(x => x.ZoneId, StringComparer.Ordinal))
        {
            if (!resolved.UseByZoneId.TryGetValue(zone.ZoneId, out var use))
                throw new InvalidOperationException($"No use owner exists for zone '{zone.ZoneId}'.");
            if (!resolved.SystemOwnership.ByZoneId.TryGetValue(zone.ZoneId, out var system))
                throw new InvalidOperationException($"No system owner exists for zone '{zone.ZoneId}'.");
            if (!resolved.ZoneThermalCapacityByZoneId.TryGetValue(zone.ZoneId, out var capacity) || !(capacity.OpaqueEffectiveHeatCapacityJoulesPerKelvin > 0d))
                throw new InvalidOperationException($"Zone '{zone.ZoneId}' has no positive resolved effective heat capacity for the AT monthly auxiliary spine.");
            var name = !string.IsNullOrWhiteSpace(zone.ExternalKey) ? zone.ExternalKey : !string.IsNullOrWhiteSpace(zone.SourceGroup) ? $"{zone.SourceGroup} {zone.ComponentIndex + 1}" : zone.ZoneId;
            result.Add(new EawUseZone(
                new ZoneId(zone.ZoneId),
                name,
                new UsageProfileId(use.ProfileId),
                zone.FloorAreaM2,
                zone.VolumeM3,
                ConstructionMassClass.ExplicitHeatCapacity,
                capacity.OpaqueEffectiveHeatCapacityJoulesPerKelvin / 1000d,
                IsHeated: true,
                IsCooled: system.CoolingSystemInstalled,
                Provenance: Provenance(EvidenceType.DesignValue, "StageH/ResolvedEPBModel"))
            {
                ResidentialCoolingInternalGainsWattsPerSquareMetre=use.ResidentialCoolingInternalGainsWattsPerSquareMetre,
            });
        }
        return result;
    }

    private static IReadOnlyList<OpaqueEnvelopeElement> BuildOpaque(EawResolvedEpbModel resolved, List<EawDiagnosticEntry> diagnostics)
    {
        var result = new List<OpaqueEnvelopeElement>();
        foreach (var boundary in resolved.BuildingModel.Boundaries.OrderBy(x => x.BoundaryId, StringComparer.Ordinal))
        {
            if (!(boundary.NetOpaqueAreaM2 > 1e-9)) continue;
            if (boundary.Condition is BoundaryConditionKind.AdjacentZone or BoundaryConditionKind.AdjacentBuilding or BoundaryConditionKind.InteriorUnmodelledSpace) continue;
            if (boundary.Condition == BoundaryConditionKind.Unresolved)
                throw new InvalidOperationException($"Boundary '{boundary.BoundaryId}' remains unresolved and cannot enter the Stage-H monthly auxiliary spine.");
            if (boundary.Condition is not (BoundaryConditionKind.Outdoors or BoundaryConditionKind.Ground))
                continue;
            var role = EawResolvedEpbModelMaterializer.ResolveRole(boundary);
            var assigned = resolved.ConstructionContext.ResolveOpaque(role, boundary.BoundaryId);
            var u = assigned.ThermalPerformance.For(ConstructionAssignmentMaterializer.DirectionFor(role)).ThermalTransmittanceWattsPerSquareMetreKelvin;
            var type = boundary.Condition == BoundaryConditionKind.Ground ? BoundaryType.Ground : BoundaryType.OutdoorAir;
            var fH = 1d; var fC = 1d; double? cap = null;
            if (type == BoundaryType.Ground)
            {
                var correction = B8110GroundTemperatureCorrectionCatalog.Resolve(role == EawConstructionRole.GroundWall, boundary.MinimumElevationM, boundary.MaximumElevationM, resolved.BuildingModel.GroundElevationM);
                fH = correction.HeatingFactor; fC = correction.CoolingFactor; cap = correction.MaximumCorrectedTransmittanceWattsPerSquareMetreKelvin;
            }
            result.Add(new OpaqueEnvelopeElement(
                new ElementId(boundary.BoundaryId),
                new ZoneId(boundary.ZoneId),
                boundary.BoundaryId,
                type,
                boundary.NetOpaqueAreaM2,
                u,
                fH,
                fC,
                SurfaceOrientation.NormalizeAzimuth(boundary.AzimuthDegrees),
                Math.Clamp(boundary.TiltDegrees, 0d, 90d),
                Provenance(EvidenceType.DesignValue, $"StageH/{assigned.ShortName}/{assigned.ThermalPerformance.StandardId}"),
                cap,
                cap) { SolarAbsorptance=assigned.SolarAbsorptance });
        }
        if (result.Count == 0)
            diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.HourlyMonthlyBridgeOpaqueEnvelopeMissing, "Stage-H monthly auxiliary spine contains no opaque external/ground elements."));
        return result;
    }

    private static IReadOnlyList<TransparentEnvelopeElement> BuildWindows(EawResolvedEpbModel resolved, List<EawDiagnosticEntry> diagnostics, EawIncidentSolarField? incidentSolarField = null)
    {
        var byBoundary = resolved.BuildingModel.Boundaries.ToDictionary(x => x.BoundaryId, StringComparer.Ordinal);
        var result = new List<TransparentEnvelopeElement>();
        foreach (var opening in resolved.BuildingModel.Openings.OrderBy(x => x.OpeningId, StringComparer.Ordinal))
        {
            if (!(opening.AreaM2 > 1e-9)) continue;
            if (!byBoundary.TryGetValue(opening.HostBoundaryId, out var host))
                throw new InvalidOperationException($"Opening '{opening.OpeningId}' references missing host boundary '{opening.HostBoundaryId}'.");
            if (host.Condition != BoundaryConditionKind.Outdoors)
            {
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.HourlyMonthlyBridgeNonOutdoorOpeningExcluded, $"Opening '{opening.OpeningId}' is not outdoors and is excluded from the AT monthly external-envelope spine.", opening.OpeningId));
                continue;
            }
            var window = resolved.ConstructionContext.ResolveWindow(opening.OpeningId);
            var ov = resolved.ConstructionContext.WindowOverride(opening.OpeningId);
            var fixedShading = FixedShadingMonthlyRuntime.Resolve(resolved.BuildingModel, opening, ov);
            var externalOwnsFixedShading = incidentSolarField?.FixedShadingGeometryIncluded == true;
            var fsH = externalOwnsFixedShading ? 1d : fixedShading.HeatingFactor;
            var fsC = externalOwnsFixedShading ? 1d : fixedShading.CoolingFactor;
            if(externalOwnsFixedShading && (Math.Abs(fixedShading.HeatingFactor-1d)>1e-12 || Math.Abs(fixedShading.CoolingFactor-1d)>1e-12))
                diagnostics.Add(EawDiagnosticsFactory.Info("EAW-EXTERNAL-SOLAR-FIXED-SHADING-OWNERSHIP", $"Opening '{opening.OpeningId}': monthly fixed-shading factors are set to 1.0 because the connected external raytracing field declares fixed shading as geometry owner. Parametric Fs,h/Fs,c are not applied a second time.", opening.OpeningId));
            if (fixedShading.ReMaterialized)
                diagnostics.Add(EawDiagnosticsFactory.Info("EAW-FIXED-SHADING-REMATERIALIZED", $"Opening '{opening.OpeningId}': monthly Fs,h/Fs,c were restored from retained parametric fixed-shading geometry ({fixedShading.Source}).", opening.OpeningId));
            var gTot = ov?.ActivatedSolarEnergyTransmittance;
            var control = ResolveShadingControl(ov?.SolarProtectionControl, gTot);
            result.Add(new TransparentEnvelopeElement(
                new ElementId(opening.OpeningId),
                new ZoneId(opening.ZoneId),
                opening.OpeningId,
                BoundaryType.OutdoorAir,
                opening.AreaM2,
                window.EffectiveGlazingFraction,
                window.ThermalPerformance.ThermalTransmittanceWattsPerSquareMetreKelvin,
                window.SolarEnergyTransmittance,
                SurfaceOrientation.NormalizeAzimuth(opening.AzimuthDegrees),
                Math.Clamp(opening.TiltDegrees, 0d, 90d),
                new SolarShadingDefinition(control, fsH, fsC, gTot, null, string.IsNullOrWhiteSpace(ov?.SolarProtectionLowGtotJustification)?null:ov.SolarProtectionLowGtotJustification),
                Provenance(EvidenceType.DesignValue, $"StageH/{window.ShortName}/{window.ThermalPerformance.StandardId}; override={ov?.Source ?? "none"}")));
        }
        return result;
    }

    private static ShadingControlMode ResolveShadingControl(string? control, double? activatedG)
    {
        if (!activatedG.HasValue) return ShadingControlMode.None;
        var key = (control ?? string.Empty).Trim().ToUpperInvariant();
        if (key is "PRECAUTIONARY_MANUAL" or "NORMATIVEPRECAUTIONARYMANUAL") return ShadingControlMode.NormativePrecautionaryManual;
        if (key.Contains("AUTO", StringComparison.Ordinal) || key.Contains("IRRADIANCE", StringComparison.Ordinal) || key.Contains("TEMP", StringComparison.Ordinal)) return ShadingControlMode.NormativeAutomatic;
        if (key.Contains("MANUAL", StringComparison.Ordinal)) return ShadingControlMode.NormativeReactiveManual;
        return ShadingControlMode.NormativeAutomatic;
    }

    private static (IReadOnlyList<LinearThermalBridge> Linear, IReadOnlyList<PointThermalBridge> Point) BuildThermalBridges(
        EawResolvedEpbModel resolved,
        List<EawDiagnosticEntry> diagnostics)
    {
        var zones = resolved.BuildingModel.Zones.Select(x => x.ZoneId).ToHashSet(StringComparer.Ordinal);
        var linear = new List<LinearThermalBridge>();
        var point = new List<PointThermalBridge>();
        foreach (var b in resolved.ConstructionContext.LinearThermalBridges)
        {
            var allocations = Allocations(b.ResolvedZoneAllocations, b.ResolvedZoneIds, b.Performance.ConductanceWattsPerKelvin, zones);
            foreach (var a in allocations)
                linear.Add(new LinearThermalBridge(
                    new ElementId($"TB-L-{b.JunctionId ?? b.Performance.BridgeId}-{a.ZoneId}"),
                    new ZoneId(a.ZoneId),
                    b.JunctionId ?? b.Performance.BridgeId,
                    1d,
                    a.ConductanceWattsPerKelvin,
                    Provenance(EvidenceType.DesignValue, "StageH/stable-zone conductance allocation")));
        }
        foreach (var b in resolved.ConstructionContext.PointThermalBridges)
        {
            var allocations = Allocations(b.ResolvedZoneAllocations, b.ResolvedZoneIds, b.Performance.PointThermalTransmittanceWattsPerKelvin, zones);
            foreach (var a in allocations)
                point.Add(new PointThermalBridge(
                    new ElementId($"TB-P-{b.Performance.BridgeId}-{a.ZoneId}"),
                    new ZoneId(a.ZoneId),
                    b.Performance.BridgeId,
                    1,
                    a.ConductanceWattsPerKelvin,
                    Provenance(EvidenceType.DesignValue, "StageH/stable-zone conductance allocation")));
        }
        if (linear.Count + point.Count > 0)
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.HourlyMonthlyBridgeBridgesAllocated, $"Stage-H monthly auxiliary spine retained {linear.Count} linear and {point.Count} point stable-zone thermal-bridge conductance allocations."));
        return (linear, point);

        static IReadOnlyList<EawThermalBridgeZoneAllocation> Allocations(
            IReadOnlyList<EawThermalBridgeZoneAllocation> explicitAllocations,
            IReadOnlyList<string> declared,
            double conductance,
            IReadOnlySet<string> known)
        {
            if (explicitAllocations.Count > 0) return explicitAllocations;
            if (declared.Count == 1 && known.Contains(declared[0])) return new[] { new EawThermalBridgeZoneAllocation(declared[0], conductance) };
            if (declared.Count == 0 && known.Count == 1) return new[] { new EawThermalBridgeZoneAllocation(known.Single(), conductance) };
            throw new InvalidOperationException("A thermal bridge with multi-zone or absent ownership requires explicit ZoneAllocations before Stage-H monthly aggregation.");
        }
    }

    private static IReadOnlyList<OpaqueSolarGainInput> BuildOpaqueSolarInputs(
        IReadOnlyList<OpaqueEnvelopeElement> opaque,
        EawConstructionAssignment construction,
        BuildingModelSnapshot model,
        List<EawDiagnosticEntry> diagnostics)
    {
        var catalog = new B8110SolarFactorCatalog();
        var boundaries = model.Boundaries.ToDictionary(x => x.BoundaryId, StringComparer.Ordinal);
        var result = new List<OpaqueSolarGainInput>();
        foreach (var element in opaque.Where(x => x.BoundaryType == BoundaryType.OutdoorAir))
        {
            try
            {
                if (!boundaries.TryGetValue(element.Id.Value, out var boundary)) continue;
                var role = EawResolvedEpbModelMaterializer.ResolveRole(boundary);
                var assigned = construction.ResolveOpaque(role, boundary.BoundaryId);
                var colour = assigned.SurfaceColourClass switch
                {
                    EawSurfaceColourClass.Light => OpaqueSurfaceColour.White,
                    EawSurfaceColourClass.Dark => OpaqueSurfaceColour.Black,
                    _ => OpaqueSurfaceColour.Grey,
                };
                var category = element.TiltDegrees switch
                {
                    <= 15d => OpaqueSurfaceSolarCategory.HorizontalOrLowSlope,
                    >= 75d => OpaqueSurfaceSolarCategory.VerticalOrNearVertical,
                    _ => OpaqueSurfaceSolarCategory.Inclined,
                };
                double zon;
                string table16Provenance;
                try
                {
                    zon = catalog.ResolveOpaqueOrientationTiltFactorExact(element.TiltDegrees, element.AzimuthDegrees);
                    table16Provenance = "Table16Exact";
                }
                catch (ArgumentException)
                {
                    zon = catalog.ResolveOpaqueOrientationTiltFactorPrepared(element.TiltDegrees, element.AzimuthDegrees);
                    table16Provenance = "Table16PreparedInterpolated";
                    diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.HourlyMonthlyBridgeOpaqueSolarInterpolated, $"Opaque monthly solar term for '{element.Id.Value}' uses documented Table 16 interpolation.", element.Id.Value));
                }
                result.Add(new OpaqueSolarGainInput(
                    element.Id, zon,
                    catalog.ResolveOpaqueIrradiationCorrectionExact(category, colour),
                    $"StageH/B8110-6-1/{table16Provenance}-Table17/{category}/{colour}"));
            }
            catch (Exception ex)
            {
                diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.HourlyMonthlyBridgeOpaqueSolarUnavailable, $"Opaque monthly solar term for '{element.Id.Value}' could not be prepared from B 8110-6-1 Tables 16-17: {ex.Message}", element.Id.Value));
            }
        }
        return result;
    }

    private static ClimateResult BuildBridgeClimate(EpbClimateDataset epw, EawModel model, List<EawDiagnosticEntry> diagnostics, EawResolvedEpbModel resolvedModel, EawIncidentSolarField? incidentSolarField = null)
    {
        if (epw.Samples.Count < 24) throw new InvalidOperationException("Stage-H bridge climate requires an hourly weather series.");
        if(incidentSolarField is not null)
        {
            if(!incidentSolarField.IsReady) throw new InvalidOperationException("External incident solar field is not ready for MONTHLY aggregation: "+string.Join("; ",incidentSolarField.Diagnostics));
            if(incidentSolarField.AnnualSampleCount!=epw.Samples.Count) throw new InvalidOperationException($"External incident solar field has {incidentSolarField.AnnualSampleCount} samples but connected EPW has {epw.Samples.Count}.");
            var expectedClimateFingerprint=EawExternalSolarIrradianceImporter.ClimateFingerprint(epw);
            if(!string.Equals(incidentSolarField.ClimateFingerprint,expectedClimateFingerprint,StringComparison.Ordinal)) throw new InvalidOperationException("External incident solar field climate fingerprint does not match the connected EPW time basis.");
            if(!string.Equals(incidentSolarField.ModelId,resolvedModel.ModelId,StringComparison.Ordinal)) throw new InvalidOperationException($"External incident solar field ModelId '{incidentSolarField.ModelId}' does not match resolved EPB ModelId '{resolvedModel.ModelId}'.");
        }
        var aggregate=AggregateMonthlyClimate(epw);
        var durations=aggregate.SampleDurationsHours;
        var month=aggregate.MonthBySample;
        var temperatures=aggregate.OutdoorTemperatureCelsius.ToArray();
        var horizontal=aggregate.HorizontalGlobalIrradiationKWhPerSquareMetre.ToArray();
        // H 5056 heat-pump frequency logic needs temperature-amplitude evidence. For the temporary
        // hourly bridge these amplitudes are derived directly from the connected EPW rather than
        // looking up an Austrian cadastral Annex-C row. They are engineering bridge evidence only.
        var monthlyAmplitude=aggregate.MonthlyTemperatureAmplitudeKelvin.ToArray();
        var monthlyDailyAmplitude=aggregate.DailyTemperatureAmplitudeKelvin.ToArray();

        // Index immutable geometry once. The previous per-element FirstOrDefault/Where
        // scans produced quadratic preprocessing cost for large multi-zone models.
        var openingById = resolvedModel.BuildingModel.Openings
            .GroupBy(x => x.OpeningId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var opaqueById = model.CoreProject!.OpaqueElements
            .ToDictionary(x => x.Id, x => x);
        var physicalSurfaceIdsByBoundary = resolvedModel.BuildingModel.SurfaceElements
            .Where(x => x.Condition == BoundaryConditionKind.Outdoors && x.AreaM2 > 1e-9
                && x.Kind is SurfaceElementKind.OpaqueWall or SurfaceElementKind.OpaqueRoof or SurfaceElementKind.OpaqueFloor)
            .GroupBy(x => x.ParentBoundaryId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key,
                g => (IReadOnlyList<string>)g.Select(x => x.SurfaceElementId)
                    .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                StringComparer.Ordinal);
        var requested = new Dictionary<string, SurfaceOrientation>(StringComparer.Ordinal);
        // The monthly AT spine identifies transparent elements by OpeningId and opaque elements by BoundaryId,
        // whereas the external-radiation exchange is deliberately keyed by stable SurfaceElementId. Keep the
        // two identity domains explicit and aggregate all physical opaque sub-surfaces back to their monthly boundary.
        var externalSurfaceIdsByMonthlyId = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var w in model.CoreProject!.TransparentElements.Where(x => x.BoundaryType == BoundaryType.OutdoorAir))
        {
            requested[w.Id.Value] = new SurfaceOrientation(w.Id, w.AzimuthDegrees, w.TiltDegrees);
            openingById.TryGetValue(w.Id.Value, out var opening);
            var externalId = opening is not null && !string.IsNullOrWhiteSpace(opening.SurfaceElementId) ? opening.SurfaceElementId : w.Id.Value;
            externalSurfaceIdsByMonthlyId[w.Id.Value] = new[] { externalId };
        }
        foreach (var o in model.OpaqueSolarInputs)
        {
            if (!opaqueById.TryGetValue(o.ElementId, out var e))
                throw new InvalidOperationException($"Opaque monthly solar input references missing element '{o.ElementId.Value}'.");
            requested[e.Id.Value] = new SurfaceOrientation(e.Id, e.AzimuthDegrees, e.TiltDegrees);
            externalSurfaceIdsByMonthlyId[e.Id.Value] = physicalSurfaceIdsByBoundary.TryGetValue(e.Id.Value, out var physicalIds)
                && physicalIds.Count > 0 ? physicalIds : new[] { e.Id.Value };
        }
        requested[H5056RenewableSpecialRoutes.South45SurfaceId.Value] = H5056RenewableSpecialRoutes.South45Surface;
        foreach (var pv in MaterializePhotovoltaicDefinitions(model).SelectMany(x => x.Surfaces))
        {
            if (pv.TiltDegrees is < 0d or > 90d)
                throw new InvalidOperationException($"PV surface '{pv.SurfaceId.Value}' has tilt {pv.TiltDegrees:0.###}°. The current AT climate surface contract accepts upward-facing 0..90° surfaces only.");
            requested[pv.SurfaceId.Value] = new SurfaceOrientation(pv.SurfaceId, pv.AzimuthDegrees, pv.TiltDegrees);
        }

        var envelopeIds = externalSurfaceIdsByMonthlyId.Keys.ToHashSet(StringComparer.Ordinal);
        // An orientation is a sufficient cache key within THIS invocation: the EPW,
        // ISO 52010 choices and time basis are identical for all requested elements.
        // Use the original binary doubles to avoid approximate-angle merging.
        // No static cache: a changed EPW or shading input can never reuse stale output.
        var isoMonthlyByOrientation = new Dictionary<(long Az, long Tilt), double[]>();
        // Batch only the unshaded ISO 52010 orientations. An external incident-solar
        // field keeps its own surface-mapped path; no approximate azimuth grouping.
        var uniqueIsoOrientations = new List<EpbSolarSurfaceOrientation>();
        var uniqueIsoKeys = new List<(long Az, long Tilt)>();
        var seenIsoKeys = new HashSet<(long Az, long Tilt)>();
        foreach (var orientation in requested.Values.OrderBy(x => x.SurfaceId.Value, StringComparer.Ordinal))
        {
            if (incidentSolarField is not null && envelopeIds.Contains(orientation.SurfaceId.Value))
                continue;
            var key = (BitConverter.DoubleToInt64Bits(orientation.AzimuthFromNorthClockwiseDegrees),
                BitConverter.DoubleToInt64Bits(orientation.TiltFromHorizontalDegrees));
            if (!seenIsoKeys.Add(key)) continue;
            uniqueIsoKeys.Add(key);
            uniqueIsoOrientations.Add(EpbSolarSurfaceOrientation.FromNorthClockwise(
                orientation.TiltFromHorizontalDegrees, orientation.AzimuthFromNorthClockwiseDegrees));
        }
        if (uniqueIsoOrientations.Count > 0)
        {
            double[][] vectors;
            using (EpbExecutionProfiler.Measure("EPW.MonthlyBridge.ISO52010SharedSkyBatch"))
                vectors = Iso52010Calculator.CalculateMonthlySharedSky(epw, uniqueIsoOrientations,
                    month, durations);
            for (var i = 0; i < uniqueIsoKeys.Count; ++i)
                isoMonthlyByOrientation.Add(uniqueIsoKeys[i], vectors[i]);
        }
        EpbExecutionProfiler.Gauge("bridge.iso52010_shared_sky_orientations", uniqueIsoKeys.Count);
        var externalCount=0;var isoCount=0;
        var surfaces = requested.Values.OrderBy(x => x.SurfaceId.Value, StringComparer.Ordinal).Select(orientation =>
        {
            double[] monthly;string datasetId;
            if(incidentSolarField is not null && envelopeIds.Contains(orientation.SurfaceId.Value))
            {
                var externalIds=externalSurfaceIdsByMonthlyId[orientation.SurfaceId.Value];
                var members=new List<EawIncidentSolarElementSeries>(externalIds.Count);
                foreach(var externalId in externalIds)
                {
                    if(!incidentSolarField.BySurfaceElementId.TryGetValue(externalId,out var external))
                        throw new InvalidOperationException($"External incident solar field is missing required SurfaceElementId '{externalId}' for monthly element '{orientation.SurfaceId.Value}'.");
                    if(external.TotalIncidentWattsPerSquareMetre.Count!=epw.Samples.Count)
                        throw new InvalidOperationException($"External incident solar series for '{externalId}' has {external.TotalIncidentWattsPerSquareMetre.Count} samples; expected {epw.Samples.Count}.");
                    members.Add(external);
                }
                var totalArea=members.Sum(x=>x.AreaM2);
                if(!(totalArea>1e-9) || !double.IsFinite(totalArea))
                    throw new InvalidOperationException($"External incident solar aggregation for monthly element '{orientation.SurfaceId.Value}' has no positive physical target area.");
                monthly=Enumerable.Range(1,12).Select(m=>
                    Enumerable.Range(0,epw.Samples.Count).Where(i=>month[i]==m)
                        .Sum(i=>members.Sum(x=>Math.Max(0d,x.TotalIncidentWattsPerSquareMetre[i])*x.AreaM2)*durations[i])
                    / totalArea / 1000d).ToArray();
                datasetId="EXTERNAL_RAYTRACING_MONTHLY";externalCount++;
            }
            else
            {
                var orientationKey = (BitConverter.DoubleToInt64Bits(orientation.AzimuthFromNorthClockwiseDegrees),
                    BitConverter.DoubleToInt64Bits(orientation.TiltFromHorizontalDegrees));
                if (!isoMonthlyByOrientation.TryGetValue(orientationKey, out monthly!))
                    throw new InvalidOperationException($"ISO 52010 shared-sky batch omitted required orientation '{orientation.SurfaceId.Value}'.");
                datasetId=ClimateProfileId;isoCount++;
            }
            return new SurfaceIrradiationResult(
                orientation,
                new MonthlyValues<IrradiationKWhPerSquareMetre>(monthly),
                new SurfaceInterpolationTrace(datasetId, orientation.AbsoluteAzimuthFromSouthDegrees, orientation.AbsoluteAzimuthFromSouthDegrees, orientation.AbsoluteAzimuthFromSouthDegrees, 0d, orientation.TiltFromHorizontalDegrees, orientation.TiltFromHorizontalDegrees, 0d, null));
        }).ToArray();

        EpbExecutionProfiler.Count("bridge.unique_iso52010_orientations",isoMonthlyByOrientation.Count);
        EpbExecutionProfiler.Gauge("bridge.monthly_surface_count",surfaces.Length);
        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.HourlyMonthlyBridgeClimateAggregated, incidentSolarField is null
            ? $"EPW bridge climate aggregated {epw.Samples.Count} hourly samples to 12 monthly outdoor-temperature/GHI/amplitude rows and {surfaces.Length} incident-plane surface series; {isoMonthlyByOrientation.Count} unique ISO 52010 orientation calculations (identical angles reused)."
            : $"EPW bridge climate aggregated {epw.Samples.Count} hourly samples to 12 monthly outdoor-temperature/GHI/amplitude rows; {externalCount} envelope surface series come from external raytracing and {isoCount} auxiliary/non-envelope series use ISO 52010."));
        return new ClimateResult(
            ClimateBasis.Reference,
            new MonthlyValues<TemperatureCelsius>(temperatures),
            new MonthlyValues<IrradiationKWhPerSquareMetre>(horizontal),
            new MonthlyValues<TemperatureDifferenceKelvin>(monthlyDailyAmplitude),
            new MonthlyValues<TemperatureDifferenceKelvin>(monthlyAmplitude),
            epw.Samples.Min(x => x.DryBulbTemperatureC),
            epw.Samples.Max(x => x.DryBulbTemperatureC),
            "EPW_BRIDGE",
            new ResolvedClimateLocation(null, epw.Metadata?.StationName, "EPW_BRIDGE", epw.ElevationM, null, null),
            surfaces,
            new ClimateDatasetProvenance(At2025NormativeProfile.Id, ClimateProfileId, new[] { new DatasetId($"EPW:{epw.Id}") }));
    }

    private static IReadOnlyList<EawPhotovoltaicDefinition> MaterializePhotovoltaicDefinitions(EawModel model) =>
        model.PhotovoltaicDefinitions
            .Where(x => x.IndependentTechnicalGeneration && x.SourceInputsClosed && x.TotalAreaSquareMetres > 0.0)
            .Select((pv, pvIndex) => new EawPhotovoltaicDefinition(
                pv.PvSurfaces.Select((surface, surfaceIndex) => new EawPhotovoltaicSurfaceDefinition(
                    new ElementId($"PV_PHASE67_{pvIndex:D3}_{surfaceIndex:D3}_{EawFingerprint.Of(new { surface.GeometrySignature, surface.AreaSquareMetres, surface.AzimuthDegrees, surface.TiltDegrees, surface.ActiveNormalX, surface.ActiveNormalY, surface.ActiveNormalZ })[..12]}"),
                    surface.AreaSquareMetres, surface.AzimuthDegrees, surface.TiltDegrees)).ToArray(),
                pv.TechnologyId, pv.InstallationType, pv.ModuleEfficiency, pv.SystemPerformanceFactor,
                pv.SourceInputsClosed, pv.SourceNote, pv.PhysicalPeakPowerKilowatts)).ToArray();

    private static string BridgeClimateValueFingerprint(ClimateResult climate) => EawFingerprint.Of(new
    {
        Basis=climate.Basis.ToString(),
        Outdoor=climate.MonthlyOutdoorTemperatureCelsius.ToArray(),
        Horizontal=climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre.ToArray(),
        DailyAmplitude=climate.MonthlyDailyTemperatureAmplitudeKelvin?.ToArray(),
        MonthlyAmplitude=climate.MonthlyTemperatureAmplitudeKelvin?.ToArray(),
        Surfaces=climate.SurfaceIrradiation.OrderBy(x=>x.Orientation.SurfaceId.Value,StringComparer.Ordinal).Select(x=>new
        {
            Id=x.Orientation.SurfaceId.Value,
            x.Orientation.AzimuthFromNorthClockwiseDegrees,
            x.Orientation.TiltFromHorizontalDegrees,
            Monthly=x.MonthlyIrradiationKWhPerSquareMetre.ToArray(),
            Method=x.InterpolationTrace.Method,
        }).ToArray(),
    });

    private static double[] DurationsHours(IReadOnlyList<EpbWeatherSample> samples)
    {
        var result = new double[samples.Count];
        var valid = new List<double>();
        for (var i = 0; i < samples.Count - 1; i++)
        {
            var h = (samples[i + 1].Timestamp - samples[i].Timestamp).TotalHours;
            if (double.IsFinite(h) && h > 0d && h <= 6d) valid.Add(h);
        }
        var fallback = valid.Count == 0 ? 1d : valid.OrderBy(x => x).ElementAt(valid.Count / 2);
        for (var i = 0; i < samples.Count; i++)
        {
            var h = i < samples.Count - 1 ? (samples[i + 1].Timestamp - samples[i].Timestamp).TotalHours : fallback;
            result[i] = double.IsFinite(h) && h > 0d && h <= 6d ? h : fallback;
        }
        return result;
    }

    private static int AggregationMonth(DateTimeOffset timestamp, EpbWeatherTimestampMeaning? meaning) =>
        meaning is EpbWeatherTimestampMeaning.IntervalEnd or EpbWeatherTimestampMeaning.HourNumberEnd ? timestamp.AddTicks(-1).Month : timestamp.Month;

    private static int? InferDwellingUnits(IEnumerable<string> profileIds)
    {
        var ids = profileIds.Select(x => (x ?? string.Empty).Trim().ToUpperInvariant()).ToArray();
        if (ids.Any(x => x == "WG_10_PLUS")) return 10;
        if (ids.Any(x => x == "WG_3_9")) return 3;
        if (ids.Any(x => x == "WG_1_2")) return 1;
        return null;
    }

    private static ValueProvenance Provenance(EvidenceType evidence, string source) => new(evidence, source);
}
