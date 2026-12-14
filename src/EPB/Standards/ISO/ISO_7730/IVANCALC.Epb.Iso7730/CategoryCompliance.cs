using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Ivancalc.Epb.Iso7730;

/// <summary>Clause 7 and Annex A category checks. Missing required inputs are INCOMPLETE, never PASS.</summary>
public static class CategoryCompliance
{
    private static CriterionCheckResult StrictLess(string id, string source, double? value, double? limit, bool required, string unit)
    {
        if (limit is null)
            return new(id, source, value, "not_applicable", null, null, false,
                "No criterion is specified for this category in the referenced table.");
        if (value is null)
            return new(id, source, null, "<", limit.Value.ToString("G17"), null, required,
                $"Input value is missing; criterion requires value < {limit.Value:g} {unit}.");
        Iso7730Calculator.Finite(id, value.Value);
        return new(id, source, value, "<", limit.Value.ToString("G17"), value.Value < limit.Value, required,
            $"Evaluated as {value.Value:g} {unit} < {limit.Value:g} {unit}.");
    }
    private static CriterionCheckResult OpenRange(string id, string source, double value, double min, double max, string unit)
    {
        Iso7730Calculator.Finite(id, value);
        return new(id, source, value, "open_range", $"{min:g} < value < {max:g}", min < value && value < max, true,
            $"Evaluated as {min:g} {unit} < {value:g} {unit} < {max:g} {unit}.");
    }
    private static CriterionCheckResult ClosedRange(string id, string source, double? value, double? min, double? max, bool required, string unit)
    {
        if (min is null || max is null)
            return new(id, source, value, "not_applicable", null, null, false,
                "No criterion is specified for this category in the referenced table.");
        if (value is null)
            return new(id, source, null, "closed_range", $"{min.Value:g} to {max.Value:g}", null, required,
                $"Input value is missing; criterion requires {min.Value:g} {unit} to {max.Value:g} {unit}.");
        Iso7730Calculator.Finite(id, value.Value);
        return new(id, source, value, "closed_range", $"{min.Value:g} to {max.Value:g}",
            min.Value <= value.Value && value.Value <= max.Value, required,
            $"Evaluated as {min.Value:g} {unit} <= {value.Value:g} {unit} <= {max.Value:g} {unit}.");
    }
    private static double? OptionalNumber(JsonElement obj, string property)
    {
        var e = obj.GetProperty(property);
        return e.ValueKind == JsonValueKind.Null ? null : e.GetDouble();
    }
    private static double LimitForAsymmetry(JsonElement criteria, string type) => type switch
    {
        "warm_ceiling" => criteria.GetProperty("warm_ceiling_limit_k").GetDouble(),
        "cool_wall" => criteria.GetProperty("cool_wall_limit_k").GetDouble(),
        "cool_ceiling" => criteria.GetProperty("cool_ceiling_limit_k").GetDouble(),
        "warm_wall" => criteria.GetProperty("warm_wall_limit_k").GetDouble(),
        _ => throw new ArgumentException($"Unknown radiant asymmetry type {type}.", nameof(type))
    };

    public static CategoryComplianceResult Evaluate(string category, CategoryInputs input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        string cat = category.ToUpperInvariant();
        var criteria = Iso7730Tables.Get("environment_category_table_a1", cat);
        double pmvMin = criteria.GetProperty("pmv_lower_limit").GetDouble();
        double pmvMax = criteria.GetProperty("pmv_upper_limit").GetDouble();
        var checks = new List<CriterionCheckResult>
        {
            OpenRange("whole_body_pmv_range", "Table A.1", input.Pmv, pmvMin, pmvMax, "PMV"),
            StrictLess("whole_body_ppd_percent", "Table A.1", input.PpdPercent,
                criteria.GetProperty("ppd_limit_percent").GetDouble(), true, "%")
        };
        bool localRequired = cat is "I" or "II" or "III";
        checks.Add(StrictLess("draught_rate_percent", "Table A.1", input.DraughtRatePercent,
            OptionalNumber(criteria, "draught_rate_limit_percent"), localRequired, "%"));
        checks.Add(StrictLess("vertical_temperature_difference_pd_percent", "Table A.1", input.VerticalTemperatureDifferencePdPercent,
            OptionalNumber(criteria, "vertical_temperature_difference_pd_limit_percent"), localRequired, "%"));
        checks.Add(StrictLess("floor_temperature_pd_percent", "Table A.1", input.FloorTemperaturePdPercent,
            OptionalNumber(criteria, "floor_temperature_pd_limit_percent"), localRequired, "%"));
        checks.Add(StrictLess("radiant_asymmetry_pd_percent", "Table A.1", input.RadiantAsymmetryPdPercent,
            OptionalNumber(criteria, "radiant_asymmetry_pd_limit_percent"), localRequired, "%"));
        if (localRequired)
        {
            var vertical = Iso7730Tables.Get("vertical_limits_table_a2", cat);
            var floor = Iso7730Tables.Get("floor_temperature_table_a3", cat);
            var radiant = Iso7730Tables.Get("radiant_asymmetry_category_table_a4", cat);
            checks.Add(StrictLess("vertical_temperature_difference_physical_limit", "Table A.2", input.VerticalAirTemperatureDifferenceC,
                vertical.GetProperty("maximum_vertical_temperature_difference_c").GetDouble(), true, "K"));
            checks.Add(ClosedRange("floor_temperature_physical_range", "Table A.3", input.FloorTemperatureC,
                floor.GetProperty("minimum_floor_temperature_c").GetDouble(),
                floor.GetProperty("maximum_floor_temperature_c").GetDouble(), true, "°C"));
            // Fail-closed integration guard: a missing pair (asymmetry delta, type) is incomplete,
            // not "not applicable". This intentionally tightens a partial-input case not covered
            // by the upstream Python category tests; full-input numeric parity is preserved.
            if (input.RadiantTemperatureAsymmetryK is null || input.AsymmetryType is null)
                checks.Add(new("radiant_asymmetry_physical_limit", "Table A.4", input.RadiantTemperatureAsymmetryK,
                    "missing_input", null, null, true, "Radiant asymmetry delta and type are required for a complete local-comfort check."));
            else
                checks.Add(StrictLess("radiant_asymmetry_physical_limit", "Table A.4", input.RadiantTemperatureAsymmetryK,
                    LimitForAsymmetry(radiant, input.AsymmetryType), true, "K"));
        }
        else
        {
            checks.Add(new("vertical_temperature_difference_physical_limit", "Table A.2",
                input.VerticalAirTemperatureDifferenceC, "not_applicable", null, null, false, "Table A.2 provides category I to III limits only."));
            checks.Add(new("floor_temperature_physical_range", "Table A.3", input.FloorTemperatureC,
                "not_applicable", null, null, false, "Table A.3 provides category I to III limits only."));
            checks.Add(new("radiant_asymmetry_physical_limit", "Table A.4", input.RadiantTemperatureAsymmetryK,
                "not_applicable", null, null, false, "Table A.4 provides category I to III limits only."));
        }
        var required = checks.Where(x => x.RequiredForCompleteCategory).ToArray();
        bool complete = required.All(x => x.Passed.HasValue);
        bool wholeBodyPassed = checks.Where(x => x.CriterionId.StartsWith("whole_body_", StringComparison.Ordinal))
            .All(x => x.Passed == true);
        bool localEvaluated = checks.Any(x => !x.CriterionId.StartsWith("whole_body_", StringComparison.Ordinal) && x.Passed.HasValue);
        bool evaluatedPass = checks.Where(x => x.Passed.HasValue).All(x => x.Passed == true);
        bool? categoryPass = complete ? required.All(x => x.Passed == true) : null;
        var notes = new List<string>
        {
            "Local discomfort percentages are evaluated independently and are not added.",
            "A category_passed_if_complete value of None means at least one required criterion was not evaluated."
        };
        if (cat == "IV") notes.Add("Table A.1 specifies whole-body criteria for Category IV but no local-discomfort limits.");
        return new CategoryComplianceResult(cat, wholeBodyPassed, localEvaluated, evaluatedPass,
            complete, categoryPass, checks, notes);
    }

    public static IReadOnlyList<CategoryComplianceResult> EvaluateAll(CategoryInputs input, params string[] categories)
    {
        var keys = categories.Length == 0 ? new[] { "I", "II", "III", "IV" } : categories;
        return keys.Select(k => Evaluate(k, input)).ToArray();
    }
}
