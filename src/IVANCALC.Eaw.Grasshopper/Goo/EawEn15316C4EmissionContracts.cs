using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Eaw.Grasshopper.Goo;

/// <summary>Stage 3A: immutable, explicitly authored and frozen Annex C.4 equipment data.
/// This is neither an H5056 normative emitter coefficient nor a running hourly simulation.
/// Room load, operating hours, room/source temperatures and generator capacity belong to
/// the Stage 3B runtime; none is calculated or guessed by this contract.</summary>
public sealed record EawC4DeclaredBranch(string ZoneId,double RatedEmitterPowerKw,double NonRecoverableUaWattsPerKelvin);

/// <summary>Zone Manager-owned branch graph: independent supply/return branches only.
/// Every listed branch has its OWN emitter rating and external UA; shared upstream
/// trunk losses are not silently divided. Outlet mixer is a separate tank-side device.</summary>
public sealed record EawFrozenC4HydraulicNetwork(
    IReadOnlyList<EawC4DeclaredBranch> Branches,
    string StorageOutletControl,
    string Source)
{
    public string DistributionPlacement { get; init; } = "UNDECLARED";
    public const string ReturnOnly="RETURN_ONLY_AFTER_EMITTER";
    public const string OutletMixer="THERMOSTATIC_MIXER_AT_TANK_OUTLET";
    public const string NoOutletMixer="UNDECLARED";
    public void Validate()
    {
        if(DistributionPlacement is not (ReturnOnly or "UNDECLARED"))
            throw new InvalidOperationException("EN15316-1-3B1-005: unrecognized distribution placement.");
        if(StorageOutletControl is not (OutletMixer or NoOutletMixer))
            throw new InvalidOperationException("EN15316-1-3B1-001: unsupported storage outlet control.");
        if(string.IsNullOrWhiteSpace(Source))throw new InvalidOperationException("EN15316-1-3B1-002: network provenance missing.");
        if(Branches.Any(b=>string.IsNullOrWhiteSpace(b.ZoneId)||!double.IsFinite(b.RatedEmitterPowerKw)||
                b.RatedEmitterPowerKw<=0||!double.IsFinite(b.NonRecoverableUaWattsPerKelvin)||b.NonRecoverableUaWattsPerKelvin<0)||
           Branches.Select(b=>b.ZoneId).Distinct(StringComparer.Ordinal).Count()!=Branches.Count)
            throw new InvalidOperationException("EN15316-1-3B1-003: branches require distinct IDs, positive rated power and nonnegative UA.");
    }
    public static EawFrozenC4HydraulicNetwork FromAuthoring(string? text,string? outlet,string source)
    {
        var branches=new List<EawC4DeclaredBranch>();
        if(!string.IsNullOrWhiteSpace(text))
        {
            foreach(var entry in text.Split(';',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
            {
                var parts=entry.Split('|',StringSplitOptions.TrimEntries);
                if(parts.Length!=3 || !double.TryParse(parts[1],System.Globalization.NumberStyles.Float,
                       System.Globalization.CultureInfo.InvariantCulture,out var power) ||
                   !double.TryParse(parts[2],System.Globalization.NumberStyles.Float,
                       System.Globalization.CultureInfo.InvariantCulture,out var ua))
                    throw new InvalidOperationException("EN15316-1-3B1-004: branch syntax must be zoneId|ratedKw|externalUaWperK;... (invariant decimals).");
                branches.Add(new EawC4DeclaredBranch(parts[0],power,ua));
            }
        }
        var frozen=new EawFrozenC4HydraulicNetwork(Array.AsReadOnly(branches.ToArray()),
            string.IsNullOrEmpty(outlet)?NoOutletMixer:outlet,source);
        frozen.Validate();return frozen;
    }
}

public sealed record EawFrozenEn15316C4Emission(
    double NominalEmitterPowerKw,
    double NominalMeanWaterToAirDeltaK,
    double NominalWaterDeltaK,
    double EmitterExponent,
    double WaterVolumetricHeatCapacityKwhPerM3K,
    double MaximumEmitterFlowTemperatureC,
    double DesiredOnDutyFraction,
    string HydraulicConnection,
    // POWER_PER_ZONE_IDENTICAL: rating for one emitter in EACH assigned zone.
    // SYSTEM_GROUP_TOTAL: rating for the entire set; Stage 3B must resolve zone allocation.
    string RatedPowerScope,
    string ControlMode,
    string Source)
{
    public EawFrozenC4HydraulicNetwork? Network { get; init; }
    public bool MixingValvePresent => HydraulicConnection == "MIXING_VALVE";

    public void Validate(double? declaredIndoorDesignTemperatureC = null)
    {
        foreach(var (key,v) in new [] {
            (nameof(NominalEmitterPowerKw),NominalEmitterPowerKw),
            (nameof(NominalMeanWaterToAirDeltaK),NominalMeanWaterToAirDeltaK),
            (nameof(NominalWaterDeltaK),NominalWaterDeltaK),
            (nameof(EmitterExponent),EmitterExponent),
            (nameof(WaterVolumetricHeatCapacityKwhPerM3K),WaterVolumetricHeatCapacityKwhPerM3K),
            (nameof(MaximumEmitterFlowTemperatureC),MaximumEmitterFlowTemperatureC),
            (nameof(DesiredOnDutyFraction),DesiredOnDutyFraction)})
            if(!double.IsFinite(v)) throw new InvalidOperationException($"EN15316-1-3A-001: {key} must be finite.");
        if(NominalEmitterPowerKw<=0 || NominalMeanWaterToAirDeltaK<=0 || NominalWaterDeltaK<=0 ||
           EmitterExponent<=0 || WaterVolumetricHeatCapacityKwhPerM3K<=0 || MaximumEmitterFlowTemperatureC<=0 ||
           DesiredOnDutyFraction<=0 || DesiredOnDutyFraction>1)
            throw new InvalidOperationException("EN15316-1-3A-002: invalid positive equipment parameter or ON duty fraction.");
        if(NominalMeanWaterToAirDeltaK <= NominalWaterDeltaK/2)
            throw new InvalidOperationException("EN15316-1-3A-003: nominal return temperature must exceed nominal room temperature.");
        if(HydraulicConnection is not ("DIRECT" or "MIXING_VALVE") ||
           RatedPowerScope is not ("POWER_PER_ZONE_IDENTICAL" or "SYSTEM_GROUP_TOTAL") ||
           ControlMode != "ON_OFF")
            throw new InvalidOperationException("EN15316-1-3A-004: unsupported hydraulic or control topology.");
        Network?.Validate();
        if(Network is { Branches.Count:>0 } layout)
        {
            if(RatedPowerScope=="SYSTEM_GROUP_TOTAL" &&
               Math.Abs(layout.Branches.Sum(x=>x.RatedEmitterPowerKw)-NominalEmitterPowerKw)>1e-8*Math.Max(1,NominalEmitterPowerKw))
                throw new InvalidOperationException("EN15316-1-3B1-013: all branch ratings must add to declared group total.");
            if(RatedPowerScope=="POWER_PER_ZONE_IDENTICAL" &&
               layout.Branches.Any(x=>Math.Abs(x.RatedEmitterPowerKw-NominalEmitterPowerKw)>1e-8*Math.Max(1,NominalEmitterPowerKw)))
                throw new InvalidOperationException("EN15316-1-3B1-014: individual branch rating differs from declared per-zone identical rating.");
        }
        if(string.IsNullOrWhiteSpace(Source))
            throw new InvalidOperationException("EN15316-1-3A-005: equipment provenance is required.");
        if(declaredIndoorDesignTemperatureC is { } room)
        {
            if(!double.IsFinite(room) || MaximumEmitterFlowTemperatureC<=room)
                throw new InvalidOperationException("EN15316-1-3A-006: maximum emitter flow must be above declared indoor design temperature.");
            // Nominal rating can legitimately refer to a different test condition than operating max.
            // Never infer rated test-room temperature from the current building zone.
        }
    }
}

/// <summary>Project authoring values. Null means UNDECLARED, never a numerical default.
/// OFF deliberately does not activate C.4 in Calculate; incomplete ON_OFF stays unresolved.</summary>
public sealed record EawEn15316C4EmissionAuthoring(
    string Mode,
    double? NominalEmitterPowerKw,
    double? NominalMeanWaterToAirDeltaK,
    double? NominalWaterDeltaK,
    double? EmitterExponent,
    double? WaterVolumetricHeatCapacityKwhPerM3K,
    double? MaximumEmitterFlowTemperatureC,
    double? DesiredOnDutyFraction,
    string? HydraulicConnection,
    string? RatedPowerScope,
    string Source)
{
    // Stage 3B.1 optional topology authoring. null/empty branch list keeps Stage 3B behavior.
    public string? BranchDefinition { get; init; }
    public string? StorageOutletControl { get; init; }
    public string? DistributionPlacement { get; init; }

    public IReadOnlyList<string> MissingFields()
    {
        if(Mode == "OFF")return Array.Empty<string>();
        if(Mode != "ON_OFF")throw new InvalidOperationException("EN15316-1-3A-007: unrecognized authoring mode.");
        var missing=new List<string>();
        if(!NominalEmitterPowerKw.HasValue)missing.Add(nameof(NominalEmitterPowerKw));
        if(!NominalMeanWaterToAirDeltaK.HasValue)missing.Add(nameof(NominalMeanWaterToAirDeltaK));
        if(!NominalWaterDeltaK.HasValue)missing.Add(nameof(NominalWaterDeltaK));
        if(!EmitterExponent.HasValue)missing.Add(nameof(EmitterExponent));
        if(!WaterVolumetricHeatCapacityKwhPerM3K.HasValue)missing.Add(nameof(WaterVolumetricHeatCapacityKwhPerM3K));
        if(!MaximumEmitterFlowTemperatureC.HasValue)missing.Add(nameof(MaximumEmitterFlowTemperatureC));
        if(!DesiredOnDutyFraction.HasValue)missing.Add(nameof(DesiredOnDutyFraction));
        if(string.IsNullOrEmpty(HydraulicConnection))missing.Add(nameof(HydraulicConnection));
        if(string.IsNullOrEmpty(RatedPowerScope))missing.Add(nameof(RatedPowerScope));
        return missing;
    }

    public EawFrozenEn15316C4Emission? Freeze(double? declaredIndoorDesignTemperatureC = null)
    {
        var missing=MissingFields();
        if(Mode == "OFF" || missing.Count>0)return null;
        var result=new EawFrozenEn15316C4Emission(
            NominalEmitterPowerKw!.Value,NominalMeanWaterToAirDeltaK!.Value,
            NominalWaterDeltaK!.Value,EmitterExponent!.Value,
            WaterVolumetricHeatCapacityKwhPerM3K!.Value,MaximumEmitterFlowTemperatureC!.Value,
            DesiredOnDutyFraction!.Value,HydraulicConnection!,RatedPowerScope!,"ON_OFF",Source);
        if(!string.IsNullOrWhiteSpace(BranchDefinition) ||
           StorageOutletControl==EawFrozenC4HydraulicNetwork.OutletMixer ||
           DistributionPlacement==EawFrozenC4HydraulicNetwork.ReturnOnly)
            result=result with { Network=EawFrozenC4HydraulicNetwork.FromAuthoring(
                BranchDefinition,StorageOutletControl,Source) with
                {DistributionPlacement=DistributionPlacement??"UNDECLARED"} };
        result.Validate(declaredIndoorDesignTemperatureC);
        return result;
    }
}

/// <summary>Explicit hourly source-to-terminal boundary, frozen by the system editor.
/// Upstream power is the VERIFIED INSTANTANEOUS heat available at the emitter INLET;
/// no implicit distribution/storage/generator efficiency or shared-plant allocation.
/// Each zone has an independent declared water branch; simultaneous shared plant
/// ceilings require a separate upstream dispatch and must not be replicated per zone.
/// FlowAvailableFraction limits declared pump flow, and AllowedOnFraction declares
/// maximum operating time inside each ISO hourly step. HEATING_ONLY means there
/// is no cooling terminal; it is NOT an assumed zero cooling demand.</summary>
public sealed record EawHourlyC4HydronicBoundary(
    string ZoneId, string Source, EawFrozenEn15316C4Emission Equipment,
    IReadOnlyList<double> SourceInletTemperatureC,
    IReadOnlyList<double> SourceAvailableOnPowerKw,
    IReadOnlyList<double> FlowAvailableFraction,
    IReadOnlyList<double> AllowedOnFraction,
    bool FlowModulationPermitted)
{
    public const string Service="HEATING_ONLY";
}
