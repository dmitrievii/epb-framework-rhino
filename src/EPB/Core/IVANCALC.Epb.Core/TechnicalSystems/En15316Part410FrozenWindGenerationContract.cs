using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>EN 15316-4-10:2017, Clause 5.4 Table 6. Categories are indicative, not hard equipment-sizing rules.</summary>
public enum En15316Part410TurbineCategory { Micro, XS, S, ProductDeclaredOther }
/// <summary>Clauses 5.5-5.8: fallback uses mean power coefficient; measured product classes are an independent route.</summary>
public enum En15316Part410PowerRoute { Clauses5_5To5_8Simplified, ProductDeclaredDiscretePowerCurve }
public enum En15316Part410EvidenceKind { ProductDeclaration, SiteMeasurement, NationalDataSheet, ExplicitInformativeAnnexB }
public enum En15316Part410WindDataOrigin { NationalWeatherService, SiteMeasurement, ExternalResearchWeather }
public enum En15316Part410AuxiliaryOwner { TurbineGeneration, SharedElectricalInfrastructure, OtherAlreadyAccounted }

/// <summary>Scalar with value, unit defined by field name and a persistent authoritative reference.</summary>
public sealed record En15316Part410SourcedValue(double Value, string SourceReference);

/// <summary>Explicit manufacturer-provided class power in W; no interpolation/extrapolation is invented.</summary>
public sealed record En15316Part410ProductPowerClass(
    double LowerWindSpeedMetresPerSecond, double UpperWindSpeedMetresPerSecond,
    double ElectricalPowerWatts, string ManufacturerDataReference);

/// <summary>Electricity ownership is attached to a physical device, never to a heat service or fictitious fuel carrier.</summary>
public sealed record En15316Part410AuxiliaryDevice(
    string DeviceId, En15316Part410AuxiliaryOwner Owner, string OwnershipEvidence);

/// <summary>
/// Authoring from Zone Manager. All device parameters are static; monthly weather, wind hours,
/// generation, PV/CHP dispatch and H5050 energy accounting must not be authored here.
/// </summary>
public sealed record En15316Part410WindAuthoring(
    string SystemSetId, string TurbineId, string ElectricalBusId, string GenerationOwnerId,
    string WindDataStationId, En15316Part410TurbineCategory Category,
    En15316Part410PowerRoute Route, En15316Part410EvidenceKind ParameterEvidence,
    string ZoneManagerSourceReference, string ApplicableNationalOrAnnexADataSheet,
    En15316Part410SourcedValue RotorAreaSquareMetres,
    En15316Part410SourcedValue RotorDiameterMetres,
    En15316Part410SourcedValue HubHeightMetres,
    En15316Part410SourcedValue CutInWindSpeedMetresPerSecond,
    En15316Part410SourcedValue CutOutWindSpeedMetresPerSecond,
    En15316Part410SourcedValue WeibullFormFactor,
    En15316Part410SourcedValue HeightExponent,
    En15316Part410SourcedValue? SimplifiedMeanPowerCoefficient,
    En15316Part410SourcedValue? DeclaredRatedElectricalPowerWatts,
    IReadOnlyList<En15316Part410ProductPowerClass> ProductPowerClasses,
    IReadOnlyList<En15316Part410AuxiliaryDevice> AuxiliaryDevices,
    bool ExplicitlyUseInformativeAnnexB = false,
    string? AnnexBSelectionReference = null);

/// <summary>Frozen snapshot: accepts no dynamically calculated power or H5050 posting.</summary>
public sealed record En15316Part410FrozenWindContract(
    En15316Part410WindAuthoring Authoring,
    string Boundary = En15316Part410FrozenWindValidator.FrozenBoundary);

/// <summary>Dynamic source data are separate receipts, supplied by the climate module at Calculate time.</summary>
public sealed record En15316Part410MonthlyWindReceipt(
    string TurbineId, string WindDataStationId, string ClimateScenarioId,
    string YearMonth, En15316Part410WindDataOrigin Origin,
    double MonthlyMeanReferenceWindSpeedMetresPerSecond,
    double ReferenceMeasurementHeightMetres, double MeanAirDensityKilogramsPerCubicMetre,
    int CalendarDays, string WindWeatherEvidenceReference);

/// <summary>Electrical ledger receipt reserved for a later numerical stage, not a Stage 6G.1 output.</summary>
public sealed record En15316Part410ElectricalBusBinding(
    string TurbineId, string ElectricalBusId, string GenerationOwnerId,
    IReadOnlyCollection<string> OtherGenerationDeviceIds,
    string BindingEvidence);

public static class En15316Part410FrozenWindValidator
{
    public const string FrozenBoundary = "EN15316-4-10:2017/STAGE6G1/FROZEN_INPUTS_ONLY/NO_NUMERICAL_YIELD/NO_H5050_POSTING";
    private static void Require(bool condition, string code, string message)
    {
        if (!condition) throw new InvalidOperationException("EN410-6G1-" + code + ": " + message);
    }
    private static bool Has(string? s) => !string.IsNullOrWhiteSpace(s);
    private static void Finite(double x, string code, bool strictlyPositive = false)
        => Require(double.IsFinite(x) && (strictlyPositive ? x > 0 : x >= 0), code,
            strictlyPositive ? "finite positive input required" : "finite nonnegative input required");
    private static void Value(En15316Part410SourcedValue? x, string code, bool positive, double max)
    {
        Require(x is not null && Has(x.SourceReference), code, "explicit sourced parameter is required");
        Finite(x!.Value, code, positive);
        Require(x.Value <= max, code, "outside the input domain of Table 4 or physical bounds");
    }

    public static En15316Part410FrozenWindContract Freeze(En15316Part410WindAuthoring authored)
    {
        ValidateAuthoring(authored);
        var immutable = authored with {
            ProductPowerClasses = new ReadOnlyCollection<En15316Part410ProductPowerClass>(authored.ProductPowerClasses.ToArray()),
            AuxiliaryDevices = new ReadOnlyCollection<En15316Part410AuxiliaryDevice>(authored.AuxiliaryDevices.ToArray())
        };
        return new En15316Part410FrozenWindContract(immutable);
    }

    public static void Validate(En15316Part410FrozenWindContract frozen)
    {
        ArgumentNullException.ThrowIfNull(frozen);
        Require(frozen.Boundary == FrozenBoundary, "B01", "stage is frozen input only, not numerical or national posting");
        ValidateAuthoring(frozen.Authoring);
        Require(frozen.Authoring.ProductPowerClasses is ReadOnlyCollection<En15316Part410ProductPowerClass>
            && frozen.Authoring.AuxiliaryDevices is ReadOnlyCollection<En15316Part410AuxiliaryDevice>,
            "B02", "frozen collections must be immutable snapshots");
    }

    public static void ValidateAuthoring(En15316Part410WindAuthoring a)
    {
        ArgumentNullException.ThrowIfNull(a);
        var ids = new[] { a.SystemSetId, a.TurbineId, a.ElectricalBusId, a.GenerationOwnerId, a.WindDataStationId };
        Require(ids.All(Has) && ids.Distinct(StringComparer.Ordinal).Count() == ids.Length,
            "001", "distinct physical system, turbine, bus, owner, station IDs required");
        Require(Enum.IsDefined(a.Category) && Enum.IsDefined(a.Route) && Enum.IsDefined(a.ParameterEvidence),
            "002", "recognized device category, route and provenance required");
        Require(a.ZoneManagerSourceReference?.StartsWith("ZONE_MANAGER:", StringComparison.Ordinal) == true,
            "003", "only Zone Manager may freeze static turbine parameters");
        Require(a.ApplicableNationalOrAnnexADataSheet?.StartsWith("NATIONAL:", StringComparison.Ordinal) == true ||
            a.ApplicableNationalOrAnnexADataSheet?.StartsWith("STANDARD:EN15316-4-10:2017/ANNEX_A/", StringComparison.Ordinal) == true,
            "004", "method/default choices need a traceable Annex A or national source");
        Value(a.RotorAreaSquareMetres, "005", true, 200);
        Value(a.RotorDiameterMetres, "006", true, 16);
        Value(a.HubHeightMetres, "007", true, 50);
        // Table 4 ranges are input-domain limits. Do not force Table 6's indicative category sizes.
        Value(a.CutInWindSpeedMetresPerSecond, "008", false, double.MaxValue);
        Value(a.CutOutWindSpeedMetresPerSecond, "009", true, double.MaxValue);
        Require(a.CutInWindSpeedMetresPerSecond.Value < a.CutOutWindSpeedMetresPerSecond.Value,
            "010", "cut-in must be below cut-out; zero-length interval is invalid");
        Value(a.WeibullFormFactor, "011", true, double.MaxValue);
        Value(a.HeightExponent, "012", false, double.MaxValue);
        if (a.DeclaredRatedElectricalPowerWatts is not null)
            Value(a.DeclaredRatedElectricalPowerWatts, "013", true, 75000);
        Require(a.ProductPowerClasses is not null && a.AuxiliaryDevices is not null,
            "014", "explicit class and auxiliary lists are required even when empty");
        if (a.Route == En15316Part410PowerRoute.Clauses5_5To5_8Simplified)
        {
            Require(a.ProductPowerClasses!.Count == 0, "015", "fallback route must not mix with manufacturer power classes");
            Value(a.SimplifiedMeanPowerCoefficient, "016", true, 1);
            Require(a.CutInWindSpeedMetresPerSecond.Value == 4 && a.CutOutWindSpeedMetresPerSecond.Value == 16,
                "017", "Clause 5.5 prescribes 4..16 m/s without product data");
        }
        else
        {
            Require(a.SimplifiedMeanPowerCoefficient is null, "018", "do not multiply product capacities by fallback coefficient");
            Require(a.ProductPowerClasses!.Count > 0, "019", "product curve requires explicit manufacturer capacity classes");
            var ordered = a.ProductPowerClasses!.OrderBy(x => x.LowerWindSpeedMetresPerSecond).ToArray();
            for (int i = 0; i < ordered.Length; i++)
            {
                var c = ordered[i];
                Require(c is not null && (c.ManufacturerDataReference?.StartsWith("PRODUCT:", StringComparison.Ordinal)==true || c.ManufacturerDataReference?.StartsWith("MEASUREMENT:",StringComparison.Ordinal)==true), "020", "authoritative product or measurement reference required for each class");
                Finite(c!.LowerWindSpeedMetresPerSecond, "021");
                Finite(c.UpperWindSpeedMetresPerSecond, "022", true);
                Finite(c.ElectricalPowerWatts, "023");
                Require(c.ElectricalPowerWatts <= 75000, "023A", "EN 15316-4-10 scope is wind generation up to 75 kW");
                Require(c.LowerWindSpeedMetresPerSecond < c.UpperWindSpeedMetresPerSecond,
                    "024", "class bounds must be increasing");
                if (i > 0) Require(Math.Abs(ordered[i-1].UpperWindSpeedMetresPerSecond - c.LowerWindSpeedMetresPerSecond) < 1e-9,
                    "025", "no unaccounted or overlapping class intervals");
                if (a.DeclaredRatedElectricalPowerWatts is not null)
                    Require(c.ElectricalPowerWatts <= a.DeclaredRatedElectricalPowerWatts.Value + 1e-7,
                        "026", "product class must not exceed declared electrical rating");
            }
            Require(Math.Abs(ordered[0].LowerWindSpeedMetresPerSecond-a.CutInWindSpeedMetresPerSecond.Value)<1e-9
                && Math.Abs(ordered[^1].UpperWindSpeedMetresPerSecond-a.CutOutWindSpeedMetresPerSecond.Value)<1e-9,
                "027", "the measured class curve must cover the entire selected generating interval");
        }
        if (a.ExplicitlyUseInformativeAnnexB || a.ParameterEvidence == En15316Part410EvidenceKind.ExplicitInformativeAnnexB)
        {
            Require(a.ExplicitlyUseInformativeAnnexB &&
                a.AnnexBSelectionReference?.StartsWith("STANDARD:EN15316-4-10:2017/ANNEX_B/TABLE_B.1", StringComparison.Ordinal)==true,
                "028", "Annex B defaults require an explicit data-source selection");
            Require(a.ParameterEvidence == En15316Part410EvidenceKind.ExplicitInformativeAnnexB,
                "029", "do not silently mix explicit Annex B and unrelated parameter evidence");
            Require(Math.Abs(a.HeightExponent.Value-0.14)<1e-12 && Math.Abs(a.WeibullFormFactor.Value-2)<1e-12,
                "030", "Annex B values must match the original informative table");
            if (a.Route == En15316Part410PowerRoute.Clauses5_5To5_8Simplified)
                Require(Math.Abs(a.SimplifiedMeanPowerCoefficient!.Value-0.2)<1e-12,
                    "031", "Annex B fallback coefficient is 0.2 only when explicitly selected");
        }
        else Require(!Has(a.AnnexBSelectionReference), "032", "unselected Annex B reference cannot imply silent defaults");
        var seen = new HashSet<string>(ids, StringComparer.Ordinal);
        foreach (var x in a.AuxiliaryDevices!)
        {
            Require(x is not null && Has(x.DeviceId) && Has(x.OwnershipEvidence) && Enum.IsDefined(x.Owner),
                "033", "each electrical auxiliary requires device ID, one owner and evidence");
            Require(seen.Add(x!.DeviceId), "034", "auxiliary/other physical IDs must be unique");
        }
    }

    public static void ValidateMonthlyWind(En15316Part410FrozenWindContract frozen, En15316Part410MonthlyWindReceipt w)
    {
        Validate(frozen);
        ArgumentNullException.ThrowIfNull(w);
        Require(w.TurbineId == frozen.Authoring.TurbineId && w.WindDataStationId == frozen.Authoring.WindDataStationId,
            "W01", "weather station and turbine must match frozen source IDs");
        Require(Enum.IsDefined(w.Origin) && Has(w.ClimateScenarioId) && Has(w.WindWeatherEvidenceReference),
            "W02", "typed weather origin, scenario and data provenance required");
        Require(DateTime.TryParseExact(w.YearMonth, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date),
            "W03", "monthly weather receipt needs yyyy-MM");
        Require(w.CalendarDays == DateTime.DaysInMonth(date.Year,date.Month),
            "W04", "calendar duration must match the actual specified month");
        Finite(w.MonthlyMeanReferenceWindSpeedMetresPerSecond, "W05");
        Finite(w.ReferenceMeasurementHeightMetres, "W06", true);
        Finite(w.MeanAirDensityKilogramsPerCubicMetre, "W07", true);
        Require(w.WindWeatherEvidenceReference.StartsWith("WEATHER:",StringComparison.Ordinal) ||
            w.WindWeatherEvidenceReference.StartsWith("MEASUREMENT:",StringComparison.Ordinal),
            "W08", "weather cannot be fabricated from a Zone Manager static preset");
    }

    public static void ValidateElectricalBinding(En15316Part410FrozenWindContract frozen, En15316Part410ElectricalBusBinding binding)
    {
        Validate(frozen);
        ArgumentNullException.ThrowIfNull(binding);
        Require(binding.TurbineId == frozen.Authoring.TurbineId &&
            binding.ElectricalBusId == frozen.Authoring.ElectricalBusId &&
            binding.GenerationOwnerId == frozen.Authoring.GenerationOwnerId, "E01", "electrical output owner must match frozen turbine");
        Require(Has(binding.BindingEvidence) && binding.OtherGenerationDeviceIds is not null,
            "E02", "explicit bus / PV / CHP ownership ledger required");
        Require(binding.OtherGenerationDeviceIds!.All(Has) &&
            binding.OtherGenerationDeviceIds!.Distinct(StringComparer.Ordinal).Count()==binding.OtherGenerationDeviceIds!.Count &&
            !binding.OtherGenerationDeviceIds!.Contains(binding.TurbineId, StringComparer.Ordinal),
            "E03", "other electrical producers must be unique, never counted again as this turbine");
    }
}
