using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Explicit local monthly service boundary: retain B8110 mechanical airflow/recovery,
/// but do not create an independent H5057 energy posting when the saved plant owns that boundary.</summary>
public static class LocalFanOwnership
{
    public const string Mode="LOCAL_MONTHLY_PLANT";
    public static bool IsLocal(EawRltSystemData d)=>d.FanDefinitionMode==Mode;
    public static bool ExcludesIndependentRlt(EawRltSystemData d,VentilationDefinition v)
    {
        if(!IsLocal(d))return false;
        if(v.Mode!=VentilationMode.Mechanical||v.MechanicalVentilatedVolumeFraction!=1||d.ZoneIds.Count!=1||!v.ZoneIds.SequenceEqual(d.ZoneIds)||
            d.SystemKind!=H5057SystemKind.AirRenewal||d.Conditioning!=H5057ConditioningKind.None||d.AirHeating is not null||d.FrostProtection is not null||
            d.Humidifier is {Kind:not H5057HumidifierKind.None}||!d.SourceInputsClosed||d.UseNormativeDefaultSfp||
            new[]{d.SupplySpecificFanPower,d.ExtractSpecificFanPower,d.SupplyPressureRisePascal,d.ExtractPressureRisePascal,d.SupplyFanEfficiency,d.ExtractFanEfficiency}.Any(x=>x.HasValue))
            throw new InvalidOperationException("REF14F8: local fan ownership requires source-closed full-coverage air renewal without independent fans or process equipment.");
        return true;
    }
    public static bool CompatiblePlant(EawZoneAssignmentPlan? plan)
    {
        if(plan is null||plan.IsPlaceholder||plan.Rows.Count!=1||plan.Rows[0].UseProfileId!="WG_1_2"||plan.SharedMonthlyPlan is not null||plan.IndependentMonthlyPlantGroups is not null||plan.HebStudy is not null||plan.InstalledCatalogInputs is not null)return false;
        var local=plan.InstalledPhysicalSelection;var t59=plan.InstalledT59ApSelection;
        if((local is null)==(t59 is null))return false;
        return local is not null ? local.ZoneId.Value==plan.Rows[0].ZoneId&&H5056ActualReferenceMethod.UsesLocalServiceCalendar(local.Materialize()) : t59!.ZoneId.Value==plan.Rows[0].ZoneId;
    }
    public static bool ValidatePlan(EawZoneAssignmentPlan? plan)
    {
        var rlt=plan?.Systems?.Rlt.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!).ToArray();
        if(rlt is null||!rlt.Any(IsLocal))return false;
        if(!CompatiblePlant(plan)||rlt.Length!=1)
            throw new InvalidOperationException("REF14F8: selected local monthly fan boundary requires one compatible saved EFH local HP/Solar or fuel-cell owner; no competing plant.");
        var ventilation=plan!.Systems!.Ventilation.Where(x=>!x.IsPlaceholder&&x.CoreVentilation is not null).Select(x=>x.CoreVentilation!).ToArray();
        if(ventilation.Length!=1||rlt[0].ZoneIds.Count!=1||rlt[0].ZoneIds.Single().Value!=plan.Rows[0].ZoneId||!ExcludesIndependentRlt(rlt[0],ventilation[0]))
            throw new InvalidOperationException("REF14F8: local monthly ventilation must belong to the same zone and plant.");
        return true;
    }
}
