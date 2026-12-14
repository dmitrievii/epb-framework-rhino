using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>One editable physical property and its required legacy mirrors. No default
/// inference or numerical calculation. Explicitly limited to the existing admitted local HP contract.</summary>
public static class PhysicalPropertyBinding
{
    public const string HpRoot="/climateAndAssessment/localHeatPumpEquipment/";
    private static bool IsElectrical(H5056InstalledPhysicalSelection? p)=>p?.Equipment.GeneratorKind is H5056GeneratorKind.HeatPump or H5056GeneratorKind.BivalentHeatPump;
    private static bool HasConsistentHp(H5056InstalledPhysicalSelection? p)
    {
        if(!IsElectrical(p)||p!.ClimateAndAssessment.LocalHeatPumpEquipment is not {} hp)return false;
        bool gw=p.Equipment.GeneratorKind==H5056GeneratorKind.HeatPump;
        return p.Overrides==new H5056SystemOverrides(NominalHeatingPowerKilowatts:hp.NominalHeatPumpKilowatts)&&
            p.HeatingDistribution is {DistributionLengthMetres:0,RiserLengthMetres:0}&&p.DhwTopology is {LossInput:{DistributionAndRiserApplicable:false}}&&
            p.DhwTopology.GeneratorConnection==(gw?H5056DhwGeneratorConnection.IndependentDirectElectric:H5056DhwGeneratorConnection.SharedHeatingGenerator)&&
            (gw?p.HeatingStorage is null:p.HeatingStorage is {TemperatureRoute:H5056HeatingStorageTemperatureRoute.HeatingBoiler,Location:H5056PipeLocation.Conditioned}&&p.HeatingStorage.ExplicitVolumeLitres==hp.HeatingBufferLitres&&p.DhwTopology.LossInput.StorageVolumeLitres==hp.DhwStorageLitres&&p.HeatingDistribution.BranchInsulation==H5056PipeInsulationRatio.EqualDiameterPre2025);
    }
    public static bool Editable(H5056InstalledPhysicalSelection? p,string path)=>HasConsistentHp(p)&&
        (path is HpRoot+"nominalHeatPumpKilowatts" or HpRoot+"fanPowerKilowatts" ||
            p!.Equipment.GeneratorKind==H5056GeneratorKind.BivalentHeatPump&&path is HpRoot+"heatingBufferLitres" or HpRoot+"dhwStorageLitres" or HpRoot+"backupBoilerKilowatts");
    public static string Synchronize(string text,IEnumerable<string> paths)
    {
        if(!paths.Any(k=>k.StartsWith(HpRoot,StringComparison.Ordinal)))return text;
        var p=InstalledEquipmentAuthoring.Parse(text);
        if(!IsElectrical(p)||p.ClimateAndAssessment.LocalHeatPumpEquipment is not {} hp)throw new ArgumentException("No explicit local heat pump equipment.");
        bool gw=p.Equipment.GeneratorKind==H5056GeneratorKind.HeatPump;
        hp.Validate(gw);
        p=p with{Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:hp.NominalHeatPumpKilowatts)};
        if(!gw)
        {
            var d=p.DhwTopology??throw new InvalidOperationException("Missing DHW service owner.");
            var h=p.HeatingStorage??throw new InvalidOperationException("Missing heating buffer owner.");
            p=p with{DhwTopology=d with{LossInput=d.LossInput with{StorageVolumeLitres=hp.DhwStorageLitres}},HeatingStorage=h with{ExplicitVolumeLitres=hp.HeatingBufferLitres}};
        }
        if(!HasConsistentHp(p))throw new InvalidOperationException("Physical HP service declarations are inconsistent.");
        H5056PhysicalOperatorResolution.ValidateBoundRows(p.Materialize());
        return InstalledEquipmentAuthoring.Serialize(p);
    }
}
