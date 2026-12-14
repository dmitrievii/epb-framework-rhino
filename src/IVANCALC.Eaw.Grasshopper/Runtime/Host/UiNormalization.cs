using System.Reflection;
using Grasshopper.Kernel;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Phase 7.22 Stage-F presentation policy. This class owns palette names and conditional
/// input visibility only; it must never materialize physical or normative values.
/// </summary>
public static class UiNormalization
{
    public const string SystemsPanel = "04 Systems";
    public const string AdaptivePanel = "04 Adaptive";
    public const string ResultsPanel = "07 Results";
    public const string AuditPanel = "08 Audit";



    /// <summary>
    /// Stage-F palette consolidation. Grasshopper exposes Category → SubCategory only;
    /// functional subgroups inside one panel are therefore encoded as stable exposure bands.
    /// The frozen Phase-4 engineering contract remains untouched; this is presentation-only.
    /// </summary>
    public static string NormalizeContractSubcategory(string contractId, string frozenSubcategory)
    {
        if (string.Equals(contractId, "eaw.project.metadata", StringComparison.Ordinal))
            return "00 Workflow";
        if (contractId.StartsWith("eaw.system.advanced.", StringComparison.Ordinal) ||
            string.Equals(contractId, "eaw.utility.unpack", StringComparison.Ordinal))
            return SystemsPanel;
        return frozenSubcategory;
    }

    public static GH_Exposure NormalizeContractExposure(string contractId, GH_Exposure frozenExposure) =>
        contractId switch
        {
            // Systems · Core
            "eaw.utility.unpack" => GH_Exposure.primary,

            // Systems · Heating
            "eaw.system.advanced.heat-emission" => GH_Exposure.secondary,
            "eaw.system.advanced.heating-distribution" => GH_Exposure.secondary,
            "eaw.system.advanced.heating-storage" => GH_Exposure.secondary,

            // Systems · Heat generators
            "eaw.system.advanced.boiler" => GH_Exposure.tertiary,
            "eaw.system.advanced.heat-pump" => GH_Exposure.tertiary,
            "eaw.system.advanced.district-heat" => GH_Exposure.tertiary,
            "eaw.system.advanced.electric-heating" => GH_Exposure.tertiary,
            "eaw.system.advanced.bivalent-generator" => GH_Exposure.tertiary,

            // Systems · DHW / air systems
            "eaw.system.advanced.rlt-unit" => GH_Exposure.quarternary,

            // Systems · Cooling
            "eaw.system.advanced.cooling-distribution" => GH_Exposure.septenary,

            _ => frozenExposure,
        };

    public static void SetInputVisible(GH_Component component, int index, bool visible)
    {
        if (index < 0 || index >= component.Params.Input.Count) return;
        var parameter = component.Params.Input[index];
        // Conditional inputs are always optional at the GH boundary. Solver validation decides
        // whether a currently visible physical input is required for the selected mode.
        parameter.Optional = true;
#if !GRASSHOPPER_STUBS
        try
        {
            var property = parameter.GetType().GetProperty("Hidden", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property?.CanWrite == true) property.SetValue(parameter, !visible);
        }
        catch
        {
            // UI visibility must never change calculation semantics if a Grasshopper version
            // does not expose the Hidden property through the expected reflection surface.
        }
#endif
    }

    public static bool ClimateInputVisible(int slot, string mode)
    {
        var climateMode = Canonical(mode);
        var hourly = climateMode is "HOURLY_EPW" or "EPW" or "HOURLY";
        return slot switch
        {
            1 or 2 or 3 => !hourly, // AT place / KGNR / elevation
            4 => hourly,            // EPW is the only climate-data input in hourly mode
            _ => true,              // mode selector
        };
    }

    public static void ApplyClimateVisibility(GH_Component component, string mode)
    {
        foreach (var slot in Enumerable.Range(1, 4))
            SetInputVisible(component, slot, ClimateInputVisible(slot, mode));
    }

    public static bool GroundInputVisible(int slot, string groundType, string soil, string edgeInsulation)
    {
        var type = Canonical(groundType);
        var soilToken = Canonical(soil);
        var edge = Canonical(edgeInsulation);
        var basement = type is "HEATED_BASEMENT" or "UNHEATED_BASEMENT" or "PARTLY_HEATED_BASEMENT";
        var customSoil = soilToken == "CUSTOM";
        var edgeEnabled = edge is "HORIZONTAL" or "VERTICAL";
        return slot switch
        {
            2 => basement,      // Basement Wall Construction
            4 or 5 => customSoil, // custom lambda / volumetric heat capacity
            9 or 10 or 11 => edgeEnabled, // Annex-D edge geometry/property inputs
            _ => true,
        };
    }

    public static void ApplyGroundVisibility(GH_Component component, string groundType, string soil, string edgeInsulation)
    {
        foreach (var slot in new[] { 2, 4, 5, 9, 10, 11 })
            SetInputVisible(component, slot, GroundInputVisible(slot, groundType, soil, edgeInsulation));
    }

    public static bool ActiveFacadeInputVisible(int slot, string avfMode, string ventilationType)
    {
        var mode = Canonical(avfMode);
        var ventilation = Canonical(ventilationType);
        var circulation = mode is "AVF_II" or "AVF_EE";
        var natural = circulation && ventilation == "AVF_NAT";
        var mechanical = circulation && ventilation == "AVF_MECH";
        return slot switch
        {
            3 or 4 => natural || mechanical, // physical M2-8 system + position
            5 or 6 or 7 => natural,          // natural openings
            8 or 9 => mechanical,            // declared mechanical flow + SFP
            _ => true,
        };
    }

    public static void ApplyActiveFacadeVisibility(GH_Component component, string avfMode, string ventilationType)
    {
        foreach (var slot in Enumerable.Range(3, 7))
            SetInputVisible(component, slot, ActiveFacadeInputVisible(slot, avfMode, ventilationType));
    }


    public static bool DynamicPeriodInputVisible(int slot, string period) =>
        slot != 2 || Canonical(period) == "CUSTOM";

    public static void ApplyDynamicPeriodVisibility(GH_Component component, string period) =>
        SetInputVisible(component, 2, DynamicPeriodInputVisible(2, period));

    public static bool AdaptiveStrategyInputVisible(int slot, string spaceCategory)
    {
        var space = Canonical(spaceCategory);
        return slot switch
        {
            3 or 4 => space == "OFFICE", // heating/cooling only select office Table-C.1 context
            _ => true,
        };
    }

    public static void ApplyAdaptiveStrategyVisibility(GH_Component component, string spaceCategory)
    {
        SetInputVisible(component, 3, AdaptiveStrategyInputVisible(3, spaceCategory));
        SetInputVisible(component, 4, AdaptiveStrategyInputVisible(4, spaceCategory));
    }

    private static string Canonical(string? value) => (value ?? string.Empty).Trim().ToUpperInvariant();
}
