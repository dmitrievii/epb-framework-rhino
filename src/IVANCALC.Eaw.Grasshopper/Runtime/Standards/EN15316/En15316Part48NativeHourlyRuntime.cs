using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Actual Stage-C ISO52016 hourly execution adapter. Never runs a second
/// thermal model; all frozen heater contracts originate in Zone Manager.</summary>

/// <summary>Binary-compatible legacy facade for existing EPB Rhino integrations.
/// The domain implementation is the single calculation authority.
/// Keep this name and signature for saved projects and external callers.</summary>
public static class En15316Part48NativeHourlyRuntime
{
    public static IReadOnlyList<En48NativeHourlyGenerationLedger> FromCalculate(
        EawModel model,EpbThermalBalanceResult thermal)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Coupling.En15316Part48HourlyGenerationAdapter.FromCalculate(model, thermal);
}
