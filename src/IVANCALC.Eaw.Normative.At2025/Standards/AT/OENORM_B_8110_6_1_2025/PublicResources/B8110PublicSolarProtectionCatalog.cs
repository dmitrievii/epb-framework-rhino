namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;

public sealed record B8110SolarProtectionDefault(
    string TypeId,
    double TotalSolarEnergyTransmittance,
    string SourceReference)
{
    public string? Note { get; init; }
}

/// <summary>
/// Source-backed public solar-protection defaults from ÖNORM B 8110-6-1:2025-10 Tables 19–21.
/// External closures require the table dimensions that actually select a row/column: window U class,
/// reflection class and closure state/product family. Between-glazing closures have no B 8110 table default
/// and remain calculation/test/declared-value routes.
/// </summary>
public static class B8110PublicSolarProtectionCatalog
{
    public static bool TryResolve(string typeId, double glazingG, out B8110SolarProtectionDefault value, out string? reason)
        => TryResolve(typeId, glazingG, null, null, null, out value, out reason);

    public static bool TryResolve(
        string typeId,
        double glazingG,
        double? windowThermalTransmittance,
        int? reflectionClass,
        string? closureState,
        out B8110SolarProtectionDefault value,
        out string? reason)
    {
        var type = (typeId ?? string.Empty).Trim().ToUpperInvariant();
        var solarControlGlazing = glazingG < 0.45;
        reason = null;
        switch (type)
        {
            case "NONE":
                value = new(type, glazingG, "No solar protection");
                return true;
            case "INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3":
                value = new(type, solarControlGlazing ? 0.25 : 0.30, "ÖNORM B 8110-6-1:2025-10 Table 21");
                return true;
            case "INTERNAL_SLAT_CLASS1_TEXTILE_CLASS2_OR_FILM_TV_6_18":
                if (solarControlGlazing)
                {
                    value = default!;
                    reason = "B 8110-6-1 Table 21 marks this combination with solar-control glazing as glare protection only; no thermal g_tot default is available.";
                    return false;
                }
                value = new(type, 0.40, "ÖNORM B 8110-6-1:2025-10 Table 21");
                return true;
            case "INTERNAL_ALUMINIZED_TEXTILE":
                if (solarControlGlazing)
                {
                    value = default!;
                    reason = "B 8110-6-1 Table 21 marks this combination with solar-control glazing as glare protection only; no thermal g_tot default is available.";
                    return false;
                }
                value = new(type, 0.45, "ÖNORM B 8110-6-1:2025-10 Table 21");
                return true;
            case "EXTERNAL_BLIND":
            case "EXTERNAL_BLIND_CUSTOM":
                return TryExternal(type, windowThermalTransmittance, reflectionClass, closureState ?? ActiveConfigurationForType(type), ExternalBlind, out value, out reason);
            case "EXTERNAL_SHUTTER":
            case "EXTERNAL_SHUTTER_CUSTOM":
                return TryExternal(type, windowThermalTransmittance, reflectionClass, closureState ?? ActiveConfigurationForType(type), ExternalShutter, out value, out reason);
            case "EXTERNAL_AWNING_ALUMINIZED_LE5":
            case "EXTERNAL_AWNING_UNCOATED_LE5":
            case "EXTERNAL_AWNING_PERFORATION_LT15":
            case "EXTERNAL_AWNING_ACRYLIC_DENSE":
                return TryExternal(type, windowThermalTransmittance, reflectionClass, closureState ?? ActiveConfigurationForType(type), ExternalAwning, out value, out reason);
            case "EXTERNAL_AWNING":
            case "EXTERNAL_AWNING_CUSTOM":
                value = default!;
                reason = "External awning Table 19/20 resolution requires the product family. Select an explicit awning type (aluminized ≤5%, uncoated ≤5%, perforation <15%, or dense acrylic), or connect declared/calculable product optical data.";
                return false;
            case "BETWEEN_GLASS_CUSTOM":
            case "BETWEEN_GLAZING":
                value = default!;
                reason = "B 8110-6-1 §9.4.2.3 provides no tabulated g_tot default for a closure inside the glazing construction. Resolve g_tot by calculation/test (e.g. EN ISO 52022) or connect declared product gTot.";
                return false;
            default:
                value = default!;
                reason = "No source-backed automatic g_tot is materialized for this public type. Use a B 8110 table-backed preset selection or declared/calculated product gTot.";
                return false;
        }
    }


    /// <summary>Source-backed active cooling configuration owned by an ordinary public preset. Runtime OPEN/ACTIVE control remains a separate temporal concern.</summary>
    public static string? ActiveConfigurationForType(string typeId) => (typeId ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "EXTERNAL_BLIND" or "EXTERNAL_BLIND_CUSTOM" => "FAST_CLOSED",
        "EXTERNAL_SHUTTER" or "EXTERNAL_SHUTTER_CUSTOM" => "CLOSED",
        "EXTERNAL_AWNING_ALUMINIZED_LE5" => "ALUMINIZED_LE5",
        "EXTERNAL_AWNING_UNCOATED_LE5" => "UNCOATED_LE5",
        "EXTERNAL_AWNING_PERFORATION_LT15" => "PERFORATION_LT15",
        "EXTERNAL_AWNING_ACRYLIC_DENSE" => "ACRYLIC_DENSE",
        _ => null,
    };

    private delegate bool ExternalResolver(bool lowU,int reflectionClass,string state,out double gtot,out string canonicalState,out string? note);

    private static bool TryExternal(
        string type,
        double? uw,
        int? reflectionClass,
        string? state,
        ExternalResolver resolver,
        out B8110SolarProtectionDefault value,
        out string? reason)
    {
        value=default!;
        if (uw is null || !(uw.Value > 0d) || !double.IsFinite(uw.Value))
        {
            reason="External B 8110 Table 19/20 resolution requires the effective window U-value to select U ≤ 1.5 or U > 1.5 W/(m²K).";
            return false;
        }
        if (reflectionClass is not (>=1 and <=4))
        {
            reason="External B 8110 Table 19/20 resolution requires Reflection Class 1, 2, 3 or 4.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(state))
        {
            reason="External B 8110 Table 19/20 resolution requires a closure State matching the selected external device family.";
            return false;
        }
        var lowU=uw.Value<=1.5d+1e-12;
        if(!resolver(lowU,reflectionClass.Value,Normalize(state),out var gtot,out var canonical,out var note))
        {
            reason=$"State '{state}' is not valid for Solar Protection type '{type}'.";
            return false;
        }
        value=new(type,gtot,$"ÖNORM B 8110-6-1:2025-10 Table {(lowU?19:20)}; reflection class {reflectionClass.Value}; state {canonical}"){Note=note};
        reason=null;
        return true;
    }

    private static bool ExternalBlind(bool lowU,int rc,string state,out double g,out string canonical,out string? note)
    {
        canonical=state;note=null;
        double[][] table=lowU
            ? new[]{new[]{.07,.07,.07,.07},new[]{.12,.10,.09,.07},new[]{.24,.19,.15,.09}}
            : new[]{new[]{.10,.10,.14,.14},new[]{.15,.13,.15,.15},new[]{.30,.25,.22,.18}};
        var row=state switch
        {
            "CLOSED" or "FAST_CLOSED" or "ALMOST_CLOSED"=>0,
            "HALF_OPEN" or "HALF_OPEN_45" or "SEMI_OPEN_45"=>1,
            "OPEN" or "OPEN_90"=>2,
            _=>-1,
        };
        if(row<0){g=0;return false;}
        canonical=row switch{0=>"FAST_CLOSED",1=>"HALF_OPEN_45",_=>"OPEN_90"};
        if(row>0)note="B 8110 Table 19/20 permits half-open/open lamella states only for high solar altitudes with lamella self-shading; use FAST_CLOSED for an unconditional cooling-protection state.";
        g=table[row][rc-1];return true;
    }

    private static bool ExternalShutter(bool lowU,int rc,string state,out double g,out string canonical,out string? note)
    {
        canonical=state;note=null;
        double[][] table=lowU
            ? new[]{new[]{.05,.05,.06,.06},new[]{.06,.06,.07,.07},new[]{.20,.20,.22,.22}}
            : new[]{new[]{.08,.08,.12,.12},new[]{.10,.10,.14,.14},new[]{.25,.26,.27,.30}};
        var row=state switch
        {
            "CLOSED" or "DENSE_CLOSED"=>0,
            "SLOTS_OPEN" or "LIGHT_SLOTS_OPEN"=>1,
            "LOWER_25_UNSHADED" or "LOWER_25_PERCENT_UNSHADED"=>2,
            _=>-1,
        };
        if(row<0){g=0;return false;}
        canonical=row switch{0=>"CLOSED",1=>"SLOTS_OPEN",_=>"LOWER_25_UNSHADED"};
        g=table[row][rc-1];return true;
    }

    private static bool ExternalAwning(bool lowU,int rc,string state,out double g,out string canonical,out string? note)
    {
        canonical=state;note=null;
        double[][] table=lowU
            ? new[]{new[]{.10,.10,.10,.10},new[]{.17,.13,.11,.10},new[]{.25,.17,.17,.17},new[]{.23,.15,.12,.10}}
            : new[]{new[]{.14,.14,.14,.14},new[]{.20,.16,.14,.17},new[]{.30,.25,.25,.25},new[]{.29,.21,.17,.14}};
        var row=state switch
        {
            "ALUMINIZED_LE5" or "ALUMINIZED_PERFORATION_LE5"=>0,
            "UNCOATED_LE5" or "UNCOATED_PERFORATION_LE5"=>1,
            "PERFORATION_LT15" or "PERFORATED_LT15"=>2,
            "ACRYLIC_DENSE" or "DENSE_ACRYLIC"=>3,
            _=>-1,
        };
        if(row<0){g=0;return false;}
        canonical=row switch{0=>"ALUMINIZED_LE5",1=>"UNCOATED_LE5",2=>"PERFORATION_LT15",_=>"ACRYLIC_DENSE"};
        g=table[row][rc-1];return true;
    }

    private static string Normalize(string value)=>value.Trim().ToUpperInvariant().Replace(' ','_').Replace('-','_').Replace("%","PERCENT");
}
