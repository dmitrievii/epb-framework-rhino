using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using Limit=IVANCALC.Eaw.Orchestration.H5050ApEquivalentServiceSettlement.NwgAnnualCoolingLimit;
using Annual=IVANCALC.Eaw.Orchestration.H5050ApEquivalentServiceSettlement.NwgAnnualEq84;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Single H5050 Table 3 / Eq82 / Eq84 arithmetic owner.
/// Generalizes the retained OFFICE convention to a homogeneous zone roster.
/// A mixed usage or mixed cooling technology needs its own demonstrated
/// normative aggregation rule; never choose one technology from the case ID.
/// Neither annual arithmetic nor the number of zones authorizes a plant.</summary>
public static class H5050AnnualOfficeRequirement
{
    private const string Source="H5050-1:2025 section 8 Table 3 / Eq.82; annual RK only";
    public static Limit? ResolveCoolingLimit(EawProject project,IReadOnlyList<H5058CoolingDefinition> cooling)
    {
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var zones=project.UseZones;
        if(zones.Count==0||zones.Select(z=>z.Id).Distinct().Count()!=zones.Count||
            zones.Any(z=>z.ResolveUsageProfile(profiles).Id!=new UsageProfileId("OFFICE")))return null;
        if(cooling.Count==0&&zones.All(z=>!z.IsCooled))return new(50,0,0,Source);
        // Keep the previously qualified single-definition path unchanged.
        // On a general zone roster, verify disjoint complete service coverage
        // before selecting the common Table 3 technology factor.
        if(cooling.Count==0)return null;
        if(zones.Count>1||cooling.Any(d=>d.GeneratorMachines is {Count:>0}))
        {
            var ids=cooling.SelectMany(d=>d.ZoneIds).ToArray();
            if(zones.Any(z=>!z.IsCooled)||ids.Length!=zones.Count||
                ids.Distinct().Count()!=ids.Length||!ids.ToHashSet().SetEquals(zones.Select(z=>z.Id))||
                cooling.Any(d=>d.GeneratorMachines is {Count:>1}))return null;
        }
        OibReferenceCoolingType? Technology(H5058CoolingSystemKind kind)=>kind switch
        {
            H5058CoolingSystemKind.None=>OibReferenceCoolingType.None,
            H5058CoolingSystemKind.AirCooledRoomCompression or H5058CoolingSystemKind.WaterCooledCentralCompression or
                H5058CoolingSystemKind.RltPlusFanCoilCompression=>OibReferenceCoolingType.Compression,
            H5058CoolingSystemKind.AbsorptionActivatedSlab=>OibReferenceCoolingType.Absorption,
            _=>null
        };
        var types=cooling.Select(d=>Technology(d.SystemKind)).Distinct().ToArray();
        if(types.Length!=1||types[0] is not {} type)return null;
        var factor=OibRl6_2025Requirements.ReferenceCoolingEnergyRatio(type);
        return new(50,factor,50*1.33*factor,Source);
    }

    // Independent verification of the annual RK Eq82/84 quantity. The
    // calculated monthly cooling energy is NOT an annual normative limit.
    // This verifies arithmetic and input selection, not plant admission.
    internal static bool Verify(EawProject project,IReadOnlyList<H5058CoolingDefinition> cooling,
        H5050ScenarioResult allowableRk,Annual annual)
    {
        var area=project.Building.ConditionedGrossFloorAreaSquareMetres;
        if(!double.IsFinite(area)||area<=0||allowableRk.Scenario!=H5050ScenarioKind.AllowableReferenceClimate||
            ResolveCoolingLimit(project,cooling) is not {} limit)return false;
        bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&a>=0&&b>=0&&
            Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var lighting=project.UseZones.Sum(z=>OibRl6_2025Requirements.NonResidentialLightingRequirementFactor*
            IVANCALC.Eaw.Normative.At2025.H5059_1.H5059LightingCatalog.BenchmarkBelEb(z.ResolveUsageProfile(profiles).Id)*
            z.ConditionedGrossFloorAreaSquareMetres)/area;
        var bsb=new H5050OperationalElectricityCalculator().Calculate(project,profiles).AnnualSum/area;
        var heat=allowableRk.HeatingEnergyDemand.AnnualSum/area;
        return Near(area,allowableRk.GrossFloorAreaSquareMetres)&&Near(annual.HeatingIncludingHeatingFan,heat)&&
            Near(annual.AnnualCoolingLimit,limit.SpecificAnnualLimit)&&Near(annual.LightingBenchmarkComponent,lighting)&&
            Near(annual.OperationalElectricity,bsb)&&Near(annual.AnnualAllowableEeb,heat+limit.SpecificAnnualLimit+lighting+bsb);
    }

    public static Annual Calculate(double heating,Limit cooling,double lighting,double operational,string source)
    {
        ArgumentNullException.ThrowIfNull(cooling);
        if(new[]{heating,cooling.SpecificAnnualLimit,lighting,operational}.Any(v=>!double.IsFinite(v)||v<0)||
            string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("H5050 Eq84 requires finite nonnegative independent annual RK inputs and provenance.");
        return new(heating,cooling.SpecificAnnualLimit,lighting,operational,
            heating+cooling.SpecificAnnualLimit+lighting+operational,source);
    }
}
