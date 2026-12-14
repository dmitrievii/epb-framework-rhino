using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IVANCALC.Eaw.Grasshopper.Goo;

/// <summary>EN 15316-2:2017 Stage 4A AUTHORING-ONLY, never executable efficiency/loss model.
/// One static owner: Zone Manager. Runtime shall not infer normative Annex B values,
/// reclassify C.4 physical heat losses, or substitute missing M2-2 increasing output.</summary>
public sealed record EawEn15316Part2EmissionAuthoring
{
    public string Mode { get; init; } = "OFF"; // OFF | PREPARE | HEATING_MONTHLY
    public string Method { get; init; } = "UNDECLARED"; // MONTHLY_YEARLY | HOURLY
    public string Applicability { get; init; } = "UNDECLARED"; // LOW_HEIGHT | LARGE_ROOM
    public string DataBasis { get; init; } = "UNDECLARED"; // PRODUCT | NATIONAL_REGIONAL | ANNEX_B_INFORMATIVE
    public string AuthorityReference { get; init; } = ""; // full edition and identifying source / certificate
    public string Jurisdiction { get; init; } = ""; // required for national/regional basis
    public string EmitterCategory { get; init; } = "";
    public string ControllerCategory { get; init; } = "";
    public string AutomationCategory { get; init; } = "";
    public string HydraulicCategory { get; init; } = "";
    public string RoomHeightByZone { get; init; } = ""; // zoneId|metres;zoneId|metres; explicit physical height (not V/A)
    public string AuxiliaryOwnership { get; init; } = "UNDECLARED"; // EN15316_2 | EXTERNAL | NONE
    public string AuxiliaryDeviceId { get; init; } = "";
    public double? DeclaredTemperatureVariationK { get; init; }
    public string VariationSourceReference { get; init; } = "";
    /// <summary>Eight explicit, source-backed Clause 6.4 monthly heating variation components.
    /// Syntax: str=...;ctr=...;emb=...;rad=...;im_ctr=...;im_emit=...;hydr=...;aut=...
    /// Every key required; the user must explicitly declare zeros where physically justified.</summary>
    public string MonthlyHeatingComponentsK { get; init; } = "";
    /// <summary>Opt-in exact Annex B category selection. Empty retains Stage 4B.1 manually
    /// sourced coefficients. Only 2017 low-height radiator B.2 and embedded B.3 supported.
    /// Syntax cert=...;hyd_system=...;emitters=...;over=...;external=... (B.2),
    /// or system=...;laying=... and sourced supplements (B.3); or large-room
    /// B.7/B.8/B.9 with explicit one-height system, variant and sourced missing terms.</summary>
    public string AnnexBCategorySelection { get; init; } = "";
    /// <summary>Stage 4B.3 explicit emission-electricity declaration. Example: basis=B13;category=fan_coil_unit;count=2;hours=12 comma separated values;hours_source=PRODUCT:... . This is NOT an H5056 auxiliary.</summary>
    public string AuxiliaryConfiguration { get; init; } = "";

    [System.Text.Json.Serialization.JsonIgnore]
    public string Fingerprint => string.Concat(new[] {Mode,Method,Applicability,DataBasis,
        AuthorityReference,Jurisdiction,EmitterCategory,ControllerCategory,AutomationCategory,
        HydraulicCategory,RoomHeightByZone,AuxiliaryOwnership,AuxiliaryDeviceId,
        DeclaredTemperatureVariationK?.ToString("R",CultureInfo.InvariantCulture) ?? "NULL",
        VariationSourceReference,MonthlyHeatingComponentsK,AnnexBCategorySelection,AuxiliaryConfiguration}.Select(x=>x.Length.ToString(CultureInfo.InvariantCulture)+":"+x+";"));

    public IReadOnlyList<string> MissingFields(IReadOnlyList<string> zoneIds)
    {
        if(Mode=="OFF")return Array.Empty<string>();
        if(Mode is not ("PREPARE" or "HEATING_MONTHLY" or "HOURLY_PERFORMANCE"))throw new InvalidOperationException("EN15316-2-4A-001: unsupported mode.");
        if(zoneIds is null || zoneIds.Count==0)throw new InvalidOperationException("EN15316-2-4A-002: empty zone assignment.");
        var missing=new List<string>();
        if(Mode=="HOURLY_PERFORMANCE" && Method!="HOURLY")missing.Add("HOURLY_PERFORMANCE requires Method=HOURLY");
        if(Mode=="HOURLY_PERFORMANCE" && !DeclaredTemperatureVariationK.HasValue && string.IsNullOrWhiteSpace(AnnexBCategorySelection))missing.Add("sourced signed temperature shift OR supported Annex B.11 selection");
        if(Mode=="HOURLY_PERFORMANCE" && string.IsNullOrWhiteSpace(VariationSourceReference) && string.IsNullOrWhiteSpace(AnnexBCategorySelection))missing.Add(nameof(VariationSourceReference));
        if(Method=="UNDECLARED")missing.Add(nameof(Method));
        if(Applicability=="UNDECLARED")missing.Add(nameof(Applicability));
        if(DataBasis=="UNDECLARED")missing.Add(nameof(DataBasis));
        if(string.IsNullOrWhiteSpace(AuthorityReference))missing.Add(nameof(AuthorityReference));
        if(DataBasis=="NATIONAL_REGIONAL" && string.IsNullOrWhiteSpace(Jurisdiction))missing.Add(nameof(Jurisdiction));
        if(string.IsNullOrWhiteSpace(EmitterCategory))missing.Add(nameof(EmitterCategory));
        if(string.IsNullOrWhiteSpace(ControllerCategory))missing.Add(nameof(ControllerCategory));
        if(string.IsNullOrWhiteSpace(AutomationCategory))missing.Add(nameof(AutomationCategory));
        if(string.IsNullOrWhiteSpace(HydraulicCategory))missing.Add(nameof(HydraulicCategory));
        if(AuxiliaryOwnership=="UNDECLARED")missing.Add(nameof(AuxiliaryOwnership));
        if(AuxiliaryOwnership=="EN15316_2" && string.IsNullOrWhiteSpace(AuxiliaryDeviceId))missing.Add(nameof(AuxiliaryDeviceId));
        if(DeclaredTemperatureVariationK.HasValue && string.IsNullOrWhiteSpace(VariationSourceReference) &&
            string.IsNullOrWhiteSpace(AnnexBCategorySelection))missing.Add(nameof(VariationSourceReference));
        if(Mode=="HEATING_MONTHLY" && string.IsNullOrWhiteSpace(MonthlyHeatingComponentsK) &&
            string.IsNullOrWhiteSpace(AnnexBCategorySelection))missing.Add(nameof(MonthlyHeatingComponentsK)+" or "+nameof(AnnexBCategorySelection));
        if(Method=="MONTHLY_YEARLY" && !string.IsNullOrWhiteSpace(MonthlyHeatingComponentsK) && string.IsNullOrWhiteSpace(VariationSourceReference))
            missing.Add(nameof(VariationSourceReference));
        var heights=ParseHeights(RoomHeightByZone);
        foreach(var zoneId in zoneIds.Distinct(StringComparer.Ordinal))
            if(!heights.ContainsKey(zoneId))missing.Add("RoomHeightByZone["+zoneId+"]");
        if(heights.Keys.Except(zoneIds,StringComparer.Ordinal).Any())
            throw new InvalidOperationException("EN15316-2-4A-003: height map has zones outside the frozen system assignment.");
        return missing;
    }

    public EawFrozenEn15316Part2Emission? Freeze(string service,IReadOnlyList<string> zoneIds,string source)
    {
        if(Mode=="HEATING_MONTHLY" && !string.IsNullOrWhiteSpace(AnnexBCategorySelection) &&
            !string.IsNullOrWhiteSpace(MonthlyHeatingComponentsK))
            throw new InvalidOperationException("EN2-4B2-008: Annex B category selection and manually authored eight variations cannot coexist.");
        if(Mode=="HOURLY_PERFORMANCE" && Method!="HOURLY")throw new InvalidOperationException("EN2-4C-001: hourly opt-in requires HOURLY method.");
        if(Mode=="HOURLY_PERFORMANCE" && !string.IsNullOrWhiteSpace(MonthlyHeatingComponentsK))
            throw new InvalidOperationException("EN2-4C-005: monthly eight-term decomposition cannot be used as the hourly signed M2-2 shift.");
        if(Mode=="HOURLY_PERFORMANCE" && AuxiliaryOwnership=="EN15316_2")
            throw new InvalidOperationException("EN2-4C-006: emission-owned auxiliary electricity needs an independent hourly electric ledger; neither zero nor H505x generator electricity is assumed.");
        if(Mode=="HOURLY_PERFORMANCE" && !string.IsNullOrWhiteSpace(AnnexBCategorySelection) &&
            (DataBasis!="ANNEX_B_INFORMATIVE" || !AuthorityReference.Contains("INFORMATIVE",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("EN2-4C-007: exact Annex B selector must declare INFORMATIVE source authority and data basis.");
        var missing=MissingFields(zoneIds);
        if(Mode=="OFF" || missing.Count>0)return null;
        if(Mode=="HEATING_MONTHLY" && (service!="HEATING" || Method!="MONTHLY_YEARLY"))
            throw new InvalidOperationException("EN15316-2-4B1-040: numerical opt-in is heating monthly only.");
        if(Mode=="HOURLY_PERFORMANCE" && Method!="HOURLY")throw new InvalidOperationException("EN2-4C-001: hourly opt-in requires HOURLY method.");
        if(service is not ("HEATING" or "COOLING"))throw new InvalidOperationException("EN15316-2-4A-004: service must be heating or cooling.");
        if(Method is not ("MONTHLY_YEARLY" or "HOURLY") || Applicability is not ("LOW_HEIGHT" or "LARGE_ROOM") ||
            DataBasis is not ("PRODUCT" or "NATIONAL_REGIONAL" or "ANNEX_B_INFORMATIVE") ||
            AuxiliaryOwnership is not ("EN15316_2" or "EXTERNAL" or "NONE"))
            throw new InvalidOperationException("EN15316-2-4A-005: unsupported declared method, family, basis or auxiliary ownership.");
        if(DeclaredTemperatureVariationK is { } variation && (!double.IsFinite(variation)|| (Mode!="HOURLY_PERFORMANCE" && variation<0) || (Mode=="HOURLY_PERFORMANCE" && service=="HEATING" && variation<0) || (Mode=="HOURLY_PERFORMANCE" && service=="COOLING" && variation>0)))
            throw new InvalidOperationException("EN15316-2-4A-006: declared variation must be finite and nonnegative; cooling sign remains unresolved.");
        var heights=ParseHeights(RoomHeightByZone);
        foreach(var (zone,h) in heights)
        {
            if(Applicability=="LOW_HEIGHT" && h>4.0 || Applicability=="LARGE_ROOM" && h<4.0)
                throw new InvalidOperationException("EN15316-2-4A-007: explicit room-height applicability mismatch for "+zone);
        }
        var coolingB11=Mode=="HOURLY_PERFORMANCE" && service=="COOLING" && !string.IsNullOrWhiteSpace(AnnexBCategorySelection)
            ? IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2HourlyRuntime.ResolveB11(AnnexBCategorySelection) : null;
        var heatingB56=Mode=="HOURLY_PERFORMANCE" && service=="HEATING" && !string.IsNullOrWhiteSpace(AnnexBCategorySelection)
            ? IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2HourlyRuntime.ResolveB56(AnnexBCategorySelection) : null;
        if((coolingB11 is not null || heatingB56 is not null) && DeclaredTemperatureVariationK.HasValue)
            throw new InvalidOperationException("EN2-4C-003: B.11 category and manual shift cannot coexist.");
        if(Mode=="HOURLY_PERFORMANCE" && Applicability!="LOW_HEIGHT")
            throw new InvalidOperationException("EN2-4C-004: hourly research setpoint coupling is limited to LOW_HEIGHT zones.");
        // Explicit Annex B selection is resolved ONLY while freezing a complete Zone Manager
        // assignment. The source string + values become immutable and need no late lookup.
        IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2AnnexBResolver.Resolution? annex=null;
        if(Mode=="HEATING_MONTHLY" && !string.IsNullOrWhiteSpace(AnnexBCategorySelection))
            annex=IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2AnnexBResolver.Resolve(this,zoneIds);
        // Auxiliary electricity is a distinct, equipment-ID keyed accounting scope.
        // Missing configuration may preserve the thermal-only result, but electricity
        // stays UNRESOLVED; it must never be numerically assumed to be zero.
        IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2AuxiliaryRuntime.FrozenAuxiliary? aux=null;
        if(Mode=="HEATING_MONTHLY" && AuxiliaryOwnership=="EN15316_2" &&
            !string.IsNullOrWhiteSpace(AuxiliaryConfiguration))
            aux=IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2AuxiliaryRuntime.Freeze(
                AuxiliaryDeviceId,AuxiliaryConfiguration,Applicability,DataBasis,AuthorityReference);
        if(Mode=="HEATING_MONTHLY" && AuxiliaryOwnership!="EN15316_2" &&
            !string.IsNullOrWhiteSpace(AuxiliaryConfiguration))
            throw new InvalidOperationException("EN2-4B3-AUX-001: auxiliary configuration is present but EN15316_2 does not own the device.");
        // Stage 4B.1: any supplied monthly variation declaration is validated now, before the
        // immutable assignment plan is accepted. No implicit numeric Annex B classification.
        if(!string.IsNullOrWhiteSpace(MonthlyHeatingComponentsK))
        {
            var components=IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2MonthlyHeatingRuntime.ParseComponents(MonthlyHeatingComponentsK);
            if(DeclaredTemperatureVariationK is { } claimed &&
                Math.Abs(components.TotalK-claimed)>1e-9*Math.Max(1,Math.Abs(claimed)))
                throw new InvalidOperationException("EN15316-2-4B1-004: declared aggregate variation does not match the eight authored components.");
        }
        if(DataBasis=="ANNEX_B_INFORMATIVE" && !AuthorityReference.Contains("INFORMATIVE",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("EN15316-2-4A-008: Annex B must be explicitly acknowledged as informative, not national certification.");
        if(string.IsNullOrWhiteSpace(source))throw new InvalidOperationException("EN15316-2-4A-009: provenance missing.");
        var zones=Array.AsReadOnly(zoneIds.Select(z=>new EawEn15316Part2ZoneHeight(z,heights[z])).ToArray());
        // Readiness is STATIC_FROZEN_ONLY: dynamic M2-2 upstream and sign adjudication
        // intentionally unavailable. No numerical energy result can be produced in Stage 4A.
        return new EawFrozenEn15316Part2Emission(service,Method,Applicability,DataBasis,
            AuthorityReference,Jurisdiction,EmitterCategory,ControllerCategory,AutomationCategory,
            HydraulicCategory,zones,AuxiliaryOwnership,AuxiliaryDeviceId,coolingB11?.ShiftK ?? heatingB56?.ShiftK ?? DeclaredTemperatureVariationK,
            coolingB11?.Source ?? heatingB56?.Source ?? annex?.Provenance ?? VariationSourceReference,source) {
                MonthlyHeatingComponentsK=annex?.ComponentsK ?? MonthlyHeatingComponentsK,
                ExecutionMode=Mode, AnnexBResolutionProvenance=annex?.Provenance ?? "MANUAL_SOURCE_DECLARATION",
                Auxiliary=aux };
    }

    public static IReadOnlyDictionary<string,double> ParseHeights(string? declaration)
    {
        var heights=new Dictionary<string,double>(StringComparer.Ordinal);
        if(string.IsNullOrWhiteSpace(declaration))return heights;
        foreach(var entry in declaration.Split(';',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
        {
            var pair=entry.Split('|',StringSplitOptions.TrimEntries);
            if(pair.Length!=2 || string.IsNullOrWhiteSpace(pair[0]) ||
                !double.TryParse(pair[1],NumberStyles.Float,CultureInfo.InvariantCulture,out var height) ||
                !double.IsFinite(height) || height<=0 || !heights.TryAdd(pair[0],height))
                throw new InvalidOperationException("EN15316-2-4A-010: heights must be distinct zoneId|heightMetres separated by ';' (invariant decimals).");
        }
        return heights;
    }
}

public sealed record EawEn15316Part2ZoneHeight(string ZoneId,double HeightMetres);

/// <summary>Immutable Stage 4A static snapshot. NOT proof of a calculable or certified EN 15316-2 result.
/// No executable EN2 energy loss, efficiency, cooling-sign or supplementary heating/cooling terms.</summary>
public sealed record EawFrozenEn15316Part2Emission(
    string Service,string Method,string Applicability,string DataBasis,string AuthorityReference,
    string Jurisdiction,string EmitterCategory,string ControllerCategory,string AutomationCategory,
    string HydraulicCategory,IReadOnlyList<EawEn15316Part2ZoneHeight> ZoneHeights,
    string AuxiliaryOwnership,string AuxiliaryDeviceId,double? DeclaredTemperatureVariationK,
    string VariationSourceReference,string Source)
{
    public string MonthlyHeatingComponentsK { get; init; } = "";
    public IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2AuxiliaryRuntime.FrozenAuxiliary? Auxiliary { get; init; }
    public string AnnexBResolutionProvenance { get; init; } = "";
    public string ExecutionMode { get; init; } = "PREPARE";
    public string MonthlyHeatingNumericReadiness => Service=="HEATING" && Method=="MONTHLY_YEARLY" &&
        !string.IsNullOrWhiteSpace(MonthlyHeatingComponentsK) && !string.IsNullOrWhiteSpace(VariationSourceReference)
        ? "EIGHT_VARIATIONS_FROZEN_REQUIRES_DYNAMIC_MONTHLY_INPUTS" : "NOT_NUMERICALLY_RESOLVED";
    public string Readiness => ExecutionMode=="HOURLY_PERFORMANCE"?"SOURCE_FROZEN_SIGNED_SETPOINT_RESEARCH_ONLY_M2_2_NUMERICAL_BOUNDARY_OPEN":"STATIC_FROZEN_ONLY_M2_2_AND_NUMERICAL_SEAM_UNRESOLVED";
    public string CoolingSignStatus => Service=="COOLING" ? (ExecutionMode=="HOURLY_PERFORMANCE" ? "SIGNED_SETPOINT_RESEARCH_TWO_PASS_NO_DIRECT_ENERGY_ADDITION" : "UNRESOLVED_NO_EXECUTABLE_COOLING_FORMULA") : "NOT_APPLICABLE";
    public string PhysicalEnergyLedgerOwnership => "EN15316_1_STAGE3C_UNCHANGED";
    public string NormativeEnergyLedgerOwnership => ExecutionMode=="HOURLY_PERFORMANCE"?"EN15316_2_STAGE4C_RESEARCH_ONLY_NOT_ADDITIVE_TO_STAGE3C":"EN15316_2_STAGE4B_NOT_EXECUTABLE";
}
