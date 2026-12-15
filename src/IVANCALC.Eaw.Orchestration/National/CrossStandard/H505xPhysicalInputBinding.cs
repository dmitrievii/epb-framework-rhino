using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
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
