using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Bind the existing physical provider definitions to the project zone and
/// ventilation roster before monthly materialization. No second equipment registry,
/// invented generator identity, energy allocation, preset selection or admission.
/// Multiple zone circuits and cooling paths remain legal at this structural boundary;
/// the numerical operator separately owns allocation and technology applicability.</summary>
internal static class H505xPhysicalInputBinding
{
    // One assessment mapping shared by declared heating, ordinary gas and air-service materialization.
    internal static H5050AllowableHwbDiagnostic.DesignBenchmark? ResolveAssessmentBenchmark(EawProject project)
        =>project.RegulatoryContext.AssessmentType switch
        {
            AssessmentType.NewBuilding=>H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,
            AssessmentType.MajorRenovation=>H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,
            _=>null
        };

    /// <summary>Resolve the existing typed physical input without selecting a validation case.
    /// The caller's climate/assessment input is explicit and must agree with the project.
    /// This does not promote a comparative operator to ValidatedProduction.</summary>
    internal static EawCalculationRequest MaterializeLocalHeating(EawCalculationRequest request,H5056InstalledPhysicalSelection source)
    {
        if(request.InstalledCatalogInputs is not null || request.SiteDesignTemperature is not null ||
            request.Project.UseZones.Count!=1 || request.StopAfterBuildingDemandStage!=12)
            throw new InvalidOperationException("REF12E: exclusive single-zone physical selection and climate owner required.");
        var frozen=source.Freeze();
        var zone=request.Project.UseZones.Single();
        if(zone.Id!=frozen.ZoneId || zone.UsageProfileId.Value!=frozen.Equipment.UsageProfileId)
            throw new InvalidOperationException("REF12E: physical equipment zone or usage profile mismatch.");
        var benchmark=ResolveAssessmentBenchmark(request.Project);
        if(benchmark is null || benchmark!=frozen.ClimateAndAssessment.DesignBenchmark)
            throw new InvalidOperationException("REF12E: physical selection benchmark does not match project assessment.");
        var definition=frozen.Materialize();
        if(request.HeatingDhwDefinitions.Count!=0 && (request.HeatingDhwDefinitions.Count!=1 ||
            System.Text.Json.JsonSerializer.Serialize(request.HeatingDhwDefinitions.Single())!=System.Text.Json.JsonSerializer.Serialize(definition)))
            throw new InvalidOperationException("REF12E: conflicting installed equipment definitions.");
        // The existing catalog adapter retains all its own exclusivity, topology and
        // climate guards. No numerical fallback or independent source is manufactured.
        // The qualified batch convention uses the already tested calendar-month gain basis.
        // It is scoped to the existing exact physical operator, not a global policy change.
        var policies=(H5050BatchValidatedProductionAdmission.IsCandidate(frozen,definition)||H5050BatchValidatedProductionAdmission.IsActualPairCandidate(frozen,request,definition)||H5050BatchValidatedProductionAdmission.IsCapacityHeldActualCandidate(frozen,request,definition)||H5050BatchValidatedProductionAdmission.IsApEquivalentLocalCandidate(frozen,request,definition))
            ? request.Policies with {InternalGainTimeBasis=IVANCALC.Eaw.Core.Calculation.MonthlyTimeBasisPolicy.CalendarMonthHours}
            : request.Policies;
        H5056PhysicalOperatorResolution.ValidateBoundRows(definition);
        var bound=request with {InstalledPhysicalSelection=null,
            HeatingDhwDefinitions=Array.AsReadOnly(new[]{definition}),Policies=policies};
        _=RequireLocalHeating(bound,frozen.ZoneId);
        return bound;
    }

    internal static void ValidateServiceBindings(EawProject project,
        IReadOnlyList<H5056HeatingDhwDefinition> heating,
        IReadOnlyList<H5057RltDefinition> rlt,
        IReadOnlyList<H5058CoolingDefinition> cooling)
    {
        var zones=project.UseZones.Select(z=>z.Id).ToHashSet();
        if(zones.Count!=project.UseZones.Count||heating.Any(d=>!zones.Contains(d.ZoneId))||
            heating.Select(d=>d.ZoneId).Distinct().Count()!=heating.Count)
            throw new InvalidOperationException("Physical heating definitions must bind uniquely to the declared zone roster.");
        var ventilation=project.VentilationDefinitions.Select(v=>v.Id).ToHashSet();
        if(ventilation.Count!=project.VentilationDefinitions.Count||
            rlt.Select(d=>d.VentilationId).Distinct().Count()!=rlt.Count||
            rlt.Any(d=>!ventilation.Contains(d.VentilationId))||
            project.VentilationDefinitions.Any(v=>v.ZoneIds.Any(z=>!zones.Contains(z))))
            throw new InvalidOperationException("Physical air-service definitions must bind to the declared ventilation and zone roster.");
        if(cooling.Any(d=>d.ZoneIds.Count==0||d.ZoneIds.Distinct().Count()!=d.ZoneIds.Count||
            d.ZoneIds.Any(z=>!zones.Contains(z))))
            throw new InvalidOperationException("Physical cooling definitions must bind to declared zones without duplicate destinations.");
    }

    // Existing local numerical scopes require exactly one heating definition;
    // this is not a restriction on the general building equipment graph.
    internal static H5056HeatingDhwDefinition RequireLocalHeating(EawCalculationRequest request,ZoneId? expectedZone=null)
    {
        ValidateServiceBindings(request.Project,request.HeatingDhwDefinitions,request.RltDefinitions,request.CoolingDefinitions);
        if(request.Project.UseZones.Count!=1||request.HeatingDhwDefinitions.Count!=1||
            expectedZone is {} owner&&request.Project.UseZones[0].Id!=owner)
            throw new InvalidOperationException("Local monthly equipment requires the matching single physical zone and heating definition.");
        return request.HeatingDhwDefinitions[0];
    }
}
