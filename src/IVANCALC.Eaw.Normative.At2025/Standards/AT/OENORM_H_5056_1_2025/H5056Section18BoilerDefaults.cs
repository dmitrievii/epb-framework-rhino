namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public enum H5056Section18FuelClass { Gaseous, Liquid, Solid }
public enum H5056Section18BoilerFamily
{
    Standard,
    LowTemperature,
    Condensing,
    CombinationInstantaneous,
    SolidHandFed,
    PelletAutomatic,
    PelletCondensing,
    WoodChipAutomatic,
}

public sealed record H5056Section18BoilerSelector(
    H5056Section18FuelClass FuelClass,
    H5056Section18BoilerFamily BoilerFamily,
    int ConstructionYear,
    double NominalPowerKilowatts,
    bool? CombinationHasSmallStorage = null)
{
    public H5056Section18BoilerSelector Validate()
    {
        if (ConstructionYear < 1900 || ConstructionYear > 2200) throw new ArgumentOutOfRangeException(nameof(ConstructionYear));
        if (!double.IsFinite(NominalPowerKilowatts) || NominalPowerKilowatts <= 0.0) throw new ArgumentOutOfRangeException(nameof(NominalPowerKilowatts));
        if (BoilerFamily == H5056Section18BoilerFamily.CombinationInstantaneous && ConstructionYear >= 1994 && !CombinationHasSmallStorage.HasValue)
            throw new InvalidOperationException("EAW-H5056-S18-004: Table 65 combination boiler from 1994 requires an explicit small-storage yes/no selector.");
        return this;
    }
}

public sealed record H5056Section18DefaultRow(
    int Table,
    H5056Section18FuelClass FuelClass,
    H5056Section18BoilerFamily BoilerFamily,
    int? MinYear,
    int? MaxYear,
    bool? CombinationHasSmallStorage,
    double A,
    double B,
    double? C,
    double? D,
    double E,
    double F,
    string SourceRowId)
{
    public bool Matches(H5056Section18BoilerSelector s) =>
        FuelClass == s.FuelClass && BoilerFamily == s.BoilerFamily &&
        (!MinYear.HasValue || s.ConstructionYear >= MinYear.Value) &&
        (!MaxYear.HasValue || s.ConstructionYear <= MaxYear.Value) &&
        (!CombinationHasSmallStorage.HasValue || CombinationHasSmallStorage == s.CombinationHasSmallStorage);
}

public sealed record H5056Section18ResolvedDefaults(
    H5056Section18BoilerSelector Selector,
    H5056Section18DefaultRow Row,
    double EffectiveTablePowerKilowatts,
    double EfficiencyAtFullLoad,
    double? EfficiencyAtThirtyPercent,
    double StandbyLossFraction,
    bool SourceInputsClosed,
    string SourceNote);

/// <summary>Complete typed physical selector for H 5056-1:2025 §18 Tables 65-67 and Eq. (325)-(327).</summary>
public static class H5056Section18BoilerDefaultCatalog
{
    public const string ProfileId = "AT2025-H5056-SECTION18-TABLE65-67-v1";
    private static H5056Section18DefaultRow R(int table, H5056Section18FuelClass fuel, H5056Section18BoilerFamily family,
        int? min, int? max, double a, double b, double? c, double? d, double e, double f, string id, bool? small = null) =>
        new(table, fuel, family, min, max, small, a, b, c, d, e, f, id);

    public static IReadOnlyList<H5056Section18DefaultRow> Rows { get; } = new[]
    {
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Standard,null,1977,79,2,75,3,3.1,.8,"T65-GAS-STD-PRE1978"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Standard,1978,1994,82,2,77,3,2.7,.8,"T65-GAS-STD-1978-1994"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Standard,1995,2006,84,2,80,3,2.5,.8,"T65-GAS-STD-1995-2006"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Standard,2007,null,84,2,80,3,2.0,.8,"T65-GAS-STD-2007+"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.LowTemperature,null,1994,84.5,1.5,85,1.5,2.1,.55,"T65-GAS-LT-PRE1995"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.LowTemperature,1995,2006,87.5,1.5,87.5,1.5,1.75,.55,"T65-GAS-LT-1995-2006"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.LowTemperature,2007,null,91,1.5,91.5,1.5,1.6,.55,"T65-GAS-LT-2007+"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Condensing,null,1986,88,1,94,1,2.1,.55,"T65-GAS-COND-PRE1987"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Condensing,1987,1994,90,1,96.5,1,2.1,.55,"T65-GAS-COND-1987-1994"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Condensing,1995,2006,91,1,97,1,1.75,.55,"T65-GAS-COND-1995-2006"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Condensing,2007,2014,95,1,104,1,1.4,.5,"T65-GAS-COND-2007-2014"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Condensing,2015,null,100,1,106.7,1,1.2,.5,"T65-GAS-COND-2015+"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.CombinationInstantaneous,null,1987,86,1,84,1,3,0,"T65-GAS-COMB-PRE1988"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.CombinationInstantaneous,1988,1993,88,1,84,1,3,0,"T65-GAS-COMB-1988-1993"),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.CombinationInstantaneous,1994,null,89,1,84,1,2.2,0,"T65-GAS-COMB-1994+-SMALL",true),
        R(65,H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.CombinationInstantaneous,1994,null,89,1,84,1,1.8,0,"T65-GAS-COMB-1994+-NO-SMALL",false),

        R(66,H5056Section18FuelClass.Liquid,H5056Section18BoilerFamily.Standard,null,1977,79,2,75,3,3.1,.8,"T66-LIQ-STD-PRE1978"),
        R(66,H5056Section18FuelClass.Liquid,H5056Section18BoilerFamily.Standard,1978,1994,82,2,77,3,2.7,.8,"T66-LIQ-STD-1978-1994"),
        R(66,H5056Section18FuelClass.Liquid,H5056Section18BoilerFamily.Standard,1995,null,84,2,80,3,2.5,.8,"T66-LIQ-STD-1995+"),
        R(66,H5056Section18FuelClass.Liquid,H5056Section18BoilerFamily.LowTemperature,null,1994,84.5,1.5,85,1.5,2.1,.55,"T66-LIQ-LT-PRE1995"),
        R(66,H5056Section18FuelClass.Liquid,H5056Section18BoilerFamily.LowTemperature,1995,2006,87.5,1.5,87.5,1.5,1.75,.55,"T66-LIQ-LT-1995-2006"),
        R(66,H5056Section18FuelClass.Liquid,H5056Section18BoilerFamily.LowTemperature,2007,null,91,1.5,91.5,1.5,1.6,.55,"T66-LIQ-LT-2007+"),
        R(66,H5056Section18FuelClass.Liquid,H5056Section18BoilerFamily.Condensing,null,1986,88,1,94,1,2.1,.55,"T66-LIQ-COND-PRE1987"),
        R(66,H5056Section18FuelClass.Liquid,H5056Section18BoilerFamily.Condensing,1987,1994,90,1,96.5,1,2.1,.55,"T66-LIQ-COND-1987-1994"),
        R(66,H5056Section18FuelClass.Liquid,H5056Section18BoilerFamily.Condensing,1995,2006,91,1,97,1,1.75,.55,"T66-LIQ-COND-1995-2006"),
        R(66,H5056Section18FuelClass.Liquid,H5056Section18BoilerFamily.Condensing,2007,2014,92,1,98,1,1.4,.5,"T66-LIQ-COND-2007-2014"),
        R(66,H5056Section18FuelClass.Liquid,H5056Section18BoilerFamily.Condensing,2015,null,95.4,1,101.2,1,1.2,.5,"T66-LIQ-COND-2015+"),

        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.SolidHandFed,null,1977,60,7.7,null,null,5.7,1,"T67-SOLID-HAND-PRE1978"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.SolidHandFed,1978,1994,63,7.7,null,null,5.3,1,"T67-SOLID-HAND-1978-1994"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.SolidHandFed,1995,2012,65.3,7.7,null,null,5.0,1,"T67-SOLID-HAND-1995-2012"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.SolidHandFed,2013,2020,71.3,7.7,69.3,7.7,3.8,.8,"T67-SOLID-HAND-2013-2020"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.SolidHandFed,2021,null,88.8,1,87.3,1,1.9,.5,"T67-SOLID-HAND-2021+"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.PelletAutomatic,1995,2004,77.4,4.6,74.6,5.4,3.2,.8,"T67-PELLET-1995-2004"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.PelletAutomatic,2005,2020,84.4,3.6,77.6,4.4,3.0,.8,"T67-PELLET-2005-2020"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.PelletAutomatic,2021,null,87.2,1,85.7,1,1.8,.5,"T67-PELLET-2021+"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.PelletCondensing,2015,2020,100,1,98,1,1.2,.2,"T67-PELLET-COND-2015-2020"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.PelletCondensing,2021,null,102,1,102,1,1.0,.1,"T67-PELLET-COND-2021+"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.WoodChipAutomatic,null,1977,66,6.7,63,7.7,3.7,.8,"T67-CHIP-PRE1978"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.WoodChipAutomatic,1978,1994,69,6.7,66,7.7,3.4,.8,"T67-CHIP-1978-1994"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.WoodChipAutomatic,1995,2013,71.3,6.7,68.3,7.7,3.2,.8,"T67-CHIP-1995-2013"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.WoodChipAutomatic,2014,2020,72.3,7.7,70.3,7.7,3.0,.8,"T67-CHIP-2014-2020"),
        R(67,H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.WoodChipAutomatic,2021,null,90.4,1,88.9,1,1.8,.5,"T67-CHIP-2021+"),
    };

    public static H5056Section18ResolvedDefaults Resolve(H5056Section18BoilerSelector selector)
    {
        selector = selector.Validate();
        var matches = Rows.Where(r => r.Matches(selector)).ToArray();
        if (matches.Length != 1)
            throw new InvalidOperationException($"EAW-H5056-S18-001: Section-18 selector resolves {matches.Length} rows: {selector}.");
        var row = matches[0];
        var p = Math.Clamp(selector.NominalPowerKilowatts, 10.0, 400.0);
        var log = Math.Log10(p);
        var eta100 = (row.A + row.B * log) / 100.0;
        double? eta30 = row.C.HasValue && row.D.HasValue ? (row.C.Value + row.D.Value * log) / 100.0 : null;
        var qbb = (row.E - row.F * log) / 100.0;
        return new H5056Section18ResolvedDefaults(selector, row, p, eta100, eta30, qbb, eta30.HasValue,
            $"ÖNORM H 5056-1:2025 §18 Table {row.Table}, {row.SourceRowId}; Eq.(325)-(327); power clipped to 10..400 kW. " +
            (eta30.HasValue ? "η30 is printed." : "η30 is not printed for this Table-67 hand-fed row and remains unavailable."));
    }
}
