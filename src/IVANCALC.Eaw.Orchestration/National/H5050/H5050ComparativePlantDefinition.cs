using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Independently authored comparison input, not a normative reference-plant selector.
/// No result vectors, climate overrides, external carrier flows or cached balance transfers are accepted.
/// The same physical input is evaluated independently in RK and SK.</summary>
public sealed record H5050ComparativePlantDefinition(
    string SourceId, EawProject Project,
    IReadOnlyList<H5056HeatingDhwDefinition> HeatingDhwDefinitions,
    IReadOnlyList<H5057RltDefinition> RltDefinitions,
    IReadOnlyList<H5058CoolingDefinition> CoolingDefinitions,
    IReadOnlyList<EawLightingSystemDefinition> LightingDefinitions,
    IReadOnlyList<OpaqueSolarGainInput> OpaqueSolarInputs)
{
    internal EawCalculationRequest Materialize(EawCalculationRequest actual, ClimateBasis climate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(SourceId);
        var a=actual.Project;
        if(ReferenceEquals(Project,a) || Project.Location!=a.Location || Project.RegulatoryContext!=a.RegulatoryContext ||
            Project.Building!=a.Building || Project.ExternalBalanceTransfers.ZoneTransfers.Count!=0 ||
            !Project.UseZones.Select(x=>(x.Id,x.ConditionedGrossFloorAreaSquareMetres,x.ConditionedGrossVolumeCubicMetres,x.ConditionedNetFloorAreaSquareMetres)).OrderBy(x=>x.Id.Value,StringComparer.Ordinal)
                .SequenceEqual(a.UseZones.Select(x=>(x.Id,x.ConditionedGrossFloorAreaSquareMetres,x.ConditionedGrossVolumeCubicMetres,x.ConditionedNetFloorAreaSquareMetres)).OrderBy(x=>x.Id.Value,StringComparer.Ordinal)) ||
            !Project.OpaqueElements.Select(x=>(x.Id,x.ZoneId,x.BoundaryType,x.AreaSquareMetres,x.AzimuthDegrees,x.TiltDegrees)).OrderBy(x=>x.Id.Value,StringComparer.Ordinal)
                .SequenceEqual(a.OpaqueElements.Select(x=>(x.Id,x.ZoneId,x.BoundaryType,x.AreaSquareMetres,x.AzimuthDegrees,x.TiltDegrees)).OrderBy(x=>x.Id.Value,StringComparer.Ordinal)) ||
            !Project.TransparentElements.Select(x=>(x.Id,x.ZoneId,x.BoundaryType,x.GrossAreaSquareMetres,x.AzimuthDegrees,x.TiltDegrees)).OrderBy(x=>x.Id.Value,StringComparer.Ordinal)
                .SequenceEqual(a.TransparentElements.Select(x=>(x.Id,x.ZoneId,x.BoundaryType,x.GrossAreaSquareMetres,x.AzimuthDegrees,x.TiltDegrees)).OrderBy(x=>x.Id.Value,StringComparer.Ordinal)))
            throw new InvalidOperationException("REF11I: independent benchmark input must retain the actual building geometry, site and zone identities, and must not carry precomputed gains.");
        if(Project.UseZones.Any(z=>z.IsHeated && HeatingDhwDefinitions.Count(d=>d.ZoneId==z.Id)!=1) ||
            Project.UseZones.Any(z=>z.IsCooled && CoolingDefinitions.Count(d=>d.ZoneIds.Contains(z.Id))!=1))
            throw new InvalidOperationException("REF11I: independently declared heating and cooling equipment required for conditioned services.");
        if(HeatingDhwDefinitions.Any(d=>d.UseOibReferenceBoilerCoefficients) ||
            RltDefinitions.Any(d=>d.IsCoupledNightCalendar || d.IsComparativeNightCalendar || d.MonthlyNightVentilationDays is not null || d.MonthlyProcessCharacteristics is not null))
            throw new InvalidOperationException("REF11I: benchmark comparison does not accept precomputed calendars, process characteristics or installed-reference coefficient overlays.");
        // Construct a fresh request, not a copy of the actual request. No inherited service
        // energy, conversion receipts, climate override, native plant candidates or useful demand.
        return new EawCalculationRequest(Project,climate,OpaqueSolarInputs,null,LightingDefinitions,
            HeatingDhwDefinitions,actual.Policies,12,rltDefinitions:RltDefinitions,coolingDefinitions:CoolingDefinitions)
            {EnableApEquivalentRltCoolingComparison=true};
    }
}
