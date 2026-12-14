using System.Drawing;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Parameters;
using IVANCALC.Eaw.Grasshopper.Runtime;
#if !GRASSHOPPER_STUBS
using Grasshopper.Kernel.Special;
using Rhino.Display;
using Rhino.Geometry;
#endif

namespace IVANCALC.Eaw.Grasshopper.Components;

public sealed record EawVisualizationValue(string Id, string ParentZoneId, string Class, double AreaSquareMetres, double Value, string Unit);

internal sealed record EawVisualizationSnapshot(
    string Mode,
    string Metric,
    string Period,
    string Normalization,
    IReadOnlyList<EawVisualizationValue> Values,
    double RangeMin,
    double RangeMax,
    IReadOnlyList<string> LegendLabels,
    IReadOnlyList<Color> LegendColors,
    string Unit,
    string Note)
{
    public static EawVisualizationSnapshot Empty { get; } = new("", "", "", "", Array.Empty<EawVisualizationValue>(), 0, 1, Array.Empty<string>(), Array.Empty<Color>(), "", "");
}

internal static class EawVisualizationMetricEngine
{
    private static readonly string[] Months = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

    public static EawVisualizationSnapshot Build(
        EawCalculationResultData result,
        string mode,
        string metric,
        string period,
        int monthNumber,
        string normalization,
        string rangeMode,
        double? manualMin,
        double? manualMax,
        string palette,
        int legendSteps,
        bool reverse)
    {
        var p = result.PhysicalAnalysis ?? throw new InvalidOperationException("This result does not contain physical-analysis data. Re-run Complete Calculation with the Phase 6.4 GHA.");
        var monthly = string.Equals(period, "Monthly", StringComparison.OrdinalIgnoreCase);
        var monthIndex = monthly ? ParseMonth(monthNumber) : -1;
        var surfaceMode = string.Equals(mode, "Surface", StringComparison.OrdinalIgnoreCase);
        var buildingMode = string.Equals(mode, "Building", StringComparison.OrdinalIgnoreCase);
        var rows = surfaceMode
            ? BuildSurfaceRows(p, metric, monthIndex, normalization)
            : buildingMode
                ? BuildBuildingRows(p, metric, monthIndex, normalization)
                : BuildZoneRows(p, metric, monthIndex, normalization);
        if (rows.Count == 0) throw new InvalidOperationException($"Metric '{metric}' produced no {mode.ToLowerInvariant()} values.");

        var autoMin = rows.Min(x => x.Value);
        var autoMax = rows.Max(x => x.Value);
        double min = string.Equals(rangeMode, "Manual", StringComparison.OrdinalIgnoreCase) && manualMin.HasValue ? manualMin.Value : autoMin;
        double max = string.Equals(rangeMode, "Manual", StringComparison.OrdinalIgnoreCase) && manualMax.HasValue ? manualMax.Value : autoMax;
        if (!double.IsFinite(min) || !double.IsFinite(max)) throw new InvalidOperationException("Legend range is not finite.");
        if (max < min) (min, max) = (max, min);
        if (Math.Abs(max - min) < 1e-12)
        {
            var pad = Math.Max(1.0, Math.Abs(max) * 0.05);
            min -= pad;
            max += pad;
        }

        legendSteps = Math.Clamp(legendSteps, 3, 12);
        var legendColors = Enumerable.Range(0, legendSteps).Select(i => EawColorScale.ColorAt(i / (double)(legendSteps - 1), palette, reverse)).ToArray();
        var unit = rows[0].Unit;
        var labels = Enumerable.Range(0, legendSteps)
            .Select(i => $"{(min + (max - min) * i / (legendSteps - 1)):0.###} {unit}")
            .ToArray();
        var periodLabel = monthly ? Months[monthIndex] : "Annual";
        return new EawVisualizationSnapshot(mode, metric, periodLabel, normalization, rows, min, max, labels, legendColors, unit,
            "Visualization reads the materialized EAW result only. It does not execute a second normative calculation path.");
    }

    public static EawVisualizationSnapshot BuildThermal(
        BuildingModelSnapshot model,
        EpbThermalBalanceResult result,
        string mode,
        string metric,
        string period,
        int monthNumber,
        string normalization,
        string rangeMode,
        double? manualMin,
        double? manualMax,
        string palette,
        int legendSteps,
        bool reverse)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(result);
        result.Validate();
        var monthly = string.Equals(period, "Monthly", StringComparison.OrdinalIgnoreCase);
        var monthIndex = monthly ? ParseMonth(monthNumber) : -1;
        var buildingMode = string.Equals(mode, "Building", StringComparison.OrdinalIgnoreCase);
        if (string.Equals(mode, "Surface", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Surface visualization is not available from EpbThermalBalanceResult because this result does not contain surface-resolved quantities. No synthetic surface allocation is performed.");

        var rows = buildingMode
            ? BuildThermalBuildingRows(model, result, metric, monthIndex, normalization)
            : BuildThermalZoneRows(model, result, metric, monthIndex, normalization);
        if (rows.Count == 0) throw new InvalidOperationException($"Metric '{metric}' produced no {mode.ToLowerInvariant()} values.");

        var autoMin = rows.Min(x => x.Value);
        var autoMax = rows.Max(x => x.Value);
        var min = string.Equals(rangeMode, "Manual", StringComparison.OrdinalIgnoreCase) && manualMin.HasValue ? manualMin.Value : autoMin;
        var max = string.Equals(rangeMode, "Manual", StringComparison.OrdinalIgnoreCase) && manualMax.HasValue ? manualMax.Value : autoMax;
        if (!double.IsFinite(min) || !double.IsFinite(max)) throw new InvalidOperationException("Legend range is not finite.");
        if (max < min) (min, max) = (max, min);
        if (Math.Abs(max - min) < 1e-12)
        {
            var pad = Math.Max(1.0, Math.Abs(max) * 0.05);
            min -= pad;
            max += pad;
        }

        legendSteps = Math.Clamp(legendSteps, 3, 12);
        var legendColors = Enumerable.Range(0, legendSteps).Select(i => EawColorScale.ColorAt(i / (double)(legendSteps - 1), palette, reverse)).ToArray();
        var unit = rows[0].Unit;
        var labels = Enumerable.Range(0, legendSteps)
            .Select(i => $"{(min + (max - min) * i / (legendSteps - 1)):0.###} {unit}")
            .ToArray();
        var periodLabel = monthly ? Months[monthIndex] : "Annual";
        return new EawVisualizationSnapshot(mode, metric, periodLabel, normalization, rows, min, max, labels, legendColors, unit,
            "Visualization reads typed EpbThermalBalanceResult reporting values only. Initialization samples are excluded from annual/monthly reporting; no second thermal calculation or synthetic spatial allocation is performed.");
    }

    private static IReadOnlyList<EawVisualizationValue> BuildThermalZoneRows(BuildingModelSnapshot model, EpbThermalBalanceResult result, string metric, int monthIndex, string normalization)
    {
        var modelZones = model.Zones.ToDictionary(x => x.ZoneId, StringComparer.Ordinal);
        var rows = new List<EawVisualizationValue>();
        foreach (var zone in result.Zones.OrderBy(x => x.ZoneId, StringComparer.Ordinal))
        {
            if (!modelZones.TryGetValue(zone.ZoneId, out var geometryZone))
                throw new InvalidOperationException($"Thermal result zone '{zone.ZoneId}' is not present in Building Model '{model.ModelId}'. Stable-ID visualization cannot continue.");
            var (raw, baseUnit, energyLike) = ThermalMetric(zone, metric, monthIndex, result);
            var (value, unit) = NormalizeThermal(raw, baseUnit, energyLike, geometryZone.FloorAreaM2, geometryZone.VolumeM3, normalization, monthIndex < 0);
            rows.Add(new EawVisualizationValue(zone.ZoneId, zone.ZoneId, "Zone", geometryZone.FloorAreaM2, value, unit));
        }
        return rows;
    }

    private static IReadOnlyList<EawVisualizationValue> BuildThermalBuildingRows(BuildingModelSnapshot model, EpbThermalBalanceResult result, string metric, int monthIndex, string normalization)
    {
        var quantity = ThermalQuantity(metric);
        var additive = quantity is EpbResultQuantity.HeatingNeed or EpbResultQuantity.CoolingNeed or EpbResultQuantity.SolarGain or EpbResultQuantity.HeatingLoad or EpbResultQuantity.CoolingLoad or EpbResultQuantity.HumidificationLoad or EpbResultQuantity.DehumidificationLoad;
        if (!additive && result.Zones.Count != 1)
            throw new InvalidOperationException($"Building-scope '{metric}' is not additive and cannot be silently averaged across {result.Zones.Count} zones. Select Zone display mode.");
        var zoneRows = BuildThermalZoneRows(model, result, metric, monthIndex, "Absolute");
        var raw = additive ? zoneRows.Sum(x => x.Value) : zoneRows.Single().Value;
        var baseUnit = zoneRows[0].Unit;
        var energyLike = baseUnit.StartsWith("kWh", StringComparison.Ordinal);
        var floor = result.Zones.Sum(z => model.Zones.Single(m => string.Equals(m.ZoneId, z.ZoneId, StringComparison.Ordinal)).FloorAreaM2);
        var volume = result.Zones.Sum(z => model.Zones.Single(m => string.Equals(m.ZoneId, z.ZoneId, StringComparison.Ordinal)).VolumeM3);
        var (value, unit) = NormalizeThermal(raw, baseUnit, energyLike, floor, volume, normalization, monthIndex < 0);
        return new[] { new EawVisualizationValue("Building", "Building", "Building", floor, value, unit) };
    }

    private static (double Value, string Unit, bool EnergyLike) ThermalMetric(EpbThermalBalanceZoneResult zone, string metric, int monthIndex, EpbThermalBalanceResult result)
    {
        var q = ThermalQuantity(metric);
        if (q == EpbResultQuantity.HeatingNeed)
            return (monthIndex < 0 ? zone.AnnualHeatingNeedKilowattHours : zone.Months.Single(x => x.Month == monthIndex + 1).HeatingNeedKilowattHours, monthIndex < 0 ? "kWh/a" : "kWh", true);
        if (q == EpbResultQuantity.CoolingNeed)
            return (monthIndex < 0 ? zone.AnnualCoolingNeedKilowattHours : zone.Months.Single(x => x.Month == monthIndex + 1).CoolingNeedKilowattHours, monthIndex < 0 ? "kWh/a" : "kWh", true);

        var series = EpbThermalBalanceSeriesReader.ReadZone(result, zone.ZoneId, q);
        if (EpbThermalBalanceSeriesReader.IsPowerQuantity(q))
        {
            var monthly = series.MonthlyAggregate(energyFromPower: true);
            return (monthIndex < 0 ? monthly.Sum() : monthly[monthIndex], monthIndex < 0 ? "kWh/a" : "kWh", true);
        }
        var means = series.MonthlyAggregate();
        var raw = monthIndex < 0 ? series.ReportingValues().Average() : means[monthIndex];
        return (raw, series.Unit, false);
    }

    private static EpbResultQuantity ThermalQuantity(string metric) => metric switch
    {
        "Heating demand" or "Heating need" => EpbResultQuantity.HeatingNeed,
        "Cooling demand" or "Cooling need" => EpbResultQuantity.CoolingNeed,
        "Heating load" => EpbResultQuantity.HeatingLoad,
        "Cooling load" => EpbResultQuantity.CoolingLoad,
        "Operative temperature" => EpbResultQuantity.OperativeTemperature,
        "Air temperature" => EpbResultQuantity.AirTemperature,
        "Mean radiant temperature" => EpbResultQuantity.MeanRadiantTemperature,
        "Free-floating operative temperature" => EpbResultQuantity.FreeFloatingOperativeTemperature,
        "Relative humidity" => EpbResultQuantity.RelativeHumidity,
        "Humidification load" => EpbResultQuantity.HumidificationLoad,
        "Dehumidification load" => EpbResultQuantity.DehumidificationLoad,
        "Solar gains" or "Solar gain" => EpbResultQuantity.SolarGain,
        _ => throw new InvalidOperationException($"Metric '{metric}' is not available from EpbThermalBalanceResult."),
    };

    private static (double Value, string Unit) NormalizeThermal(double raw, string baseUnit, bool energyLike, double floorArea, double volume, string normalization, bool annual)
    {
        if (!energyLike)
        {
            if (!string.Equals(normalization, "Absolute", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Normalization '{normalization}' is not valid for intensive quantity unit '{baseUnit}'. Use Absolute.");
            return (raw, baseUnit);
        }
        if (string.Equals(normalization, "Per floor area", StringComparison.OrdinalIgnoreCase))
        {
            if (!(floorArea > 0d)) throw new InvalidOperationException("Per-floor-area normalization requires positive Building Model zone floor area.");
            return (raw / floorArea, annual ? "kWh/(m²·a)" : "kWh/m²");
        }
        if (string.Equals(normalization, "Per volume", StringComparison.OrdinalIgnoreCase))
        {
            if (!(volume > 0d)) throw new InvalidOperationException("Per-volume normalization requires positive Building Model zone volume.");
            return (raw / volume, annual ? "kWh/(m³·a)" : "kWh/m³");
        }
        if (!string.Equals(normalization, "Absolute", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Normalization '{normalization}' is not supported for thermal-balance zone/building results.");
        return (raw, baseUnit);
    }

    public static IReadOnlyList<EawVisualizationValue> BuildSurfaceOverlay(EawCalculationResultData result, string metric, string period, int monthNumber, string normalization)
    {
        var p = result.PhysicalAnalysis ?? throw new InvalidOperationException("Physical-analysis data is missing.");
        var monthIndex = string.Equals(period, "Monthly", StringComparison.OrdinalIgnoreCase) ? ParseMonth(monthNumber) : -1;
        return BuildSurfaceRows(p, metric, monthIndex, normalization);
    }

    private static IReadOnlyList<EawVisualizationValue> BuildZoneRows(EawPhysicalAnalysisData p, string metric, int monthIndex, string normalization)
    {
        return p.Zones.Select(z =>
        {
            var values = ZoneMetric(z, metric);
            var raw = Pick(values, monthIndex);
            var (scaled, unit) = NormalizeZone(raw, z, normalization, monthIndex < 0);
            return new EawVisualizationValue(z.ZoneId, z.ZoneId, "Zone", z.GrossFloorAreaSquareMetres, scaled, unit);
        }).ToArray();
    }

    private static IReadOnlyList<EawVisualizationValue> BuildBuildingRows(EawPhysicalAnalysisData p, string metric, int monthIndex, string normalization)
    {
        if (p.Zones.Count == 0) return Array.Empty<EawVisualizationValue>();
        var raw = p.Zones.Sum(z => Pick(ZoneMetric(z, metric), monthIndex));
        var floorArea = p.Zones.Sum(z => z.GrossFloorAreaSquareMetres);
        var volume = p.Zones.Sum(z => z.VolumeCubicMetres);
        var annual = monthIndex < 0;
        double scaled;
        string unit;
        if (string.Equals(normalization, "Per floor area", StringComparison.OrdinalIgnoreCase))
        {
            scaled = floorArea > 0 ? raw / floorArea : 0.0;
            unit = annual ? "kWh/(m²·a)" : "kWh/m²";
        }
        else if (string.Equals(normalization, "Per volume", StringComparison.OrdinalIgnoreCase))
        {
            scaled = volume > 0 ? raw / volume : 0.0;
            unit = annual ? "kWh/(m³·a)" : "kWh/m³";
        }
        else
        {
            scaled = raw;
            unit = annual ? "kWh/a" : "kWh";
        }
        return new[] { new EawVisualizationValue("Building", "Building", "Building", floorArea, scaled, unit) };
    }

    private static IReadOnlyList<EawVisualizationValue> BuildSurfaceRows(EawPhysicalAnalysisData p, string metric, int monthIndex, string normalization)
    {
        if (p.Surfaces.Count == 0) throw new InvalidOperationException("This result has no Phase 6.4 surface-resolved visualization payload. Re-run Complete Calculation.");
        var rows = new List<EawVisualizationValue>();
        foreach (var s in p.Surfaces)
        {
            var values = SurfaceMetric(s, metric);
            if (values is null) continue;
            var raw = Pick(values, monthIndex);
            var (scaled, unit) = NormalizeSurface(raw, s, normalization, monthIndex < 0);
            rows.Add(new EawVisualizationValue(s.SurfaceElementId, s.ZoneId, s.SurfaceClass, s.AreaSquareMetres, scaled, unit));
        }
        if (rows.Count == 0)
            throw new InvalidOperationException($"Metric '{metric}' is not surface-resolved for the selected surface classes. No synthetic surface allocation is performed.");
        return rows;
    }

    private static IReadOnlyList<double> ZoneMetric(EawZonePhysicalBalanceData z, string metric) => metric switch
    {
        "Heating demand" => z.HeatingDemand,
        "Cooling demand" => z.CoolingDemand,
        "Internal gains — heating" => z.InternalGainsHeating,
        "Internal gains — cooling" => z.InternalGainsCooling,
        "Solar gains — heating" => z.SolarGainsHeating,
        "Solar gains — cooling" => z.SolarGainsCooling,
        "Transmission losses — heating" => SumAbs(z.WallTransmissionHeating,z.RoofTransmissionHeating,z.GroundTransmissionHeating,z.ExteriorFloorTransmissionHeating,z.TransparentTransmissionHeating,z.OtherOpaqueTransmissionHeating,z.ThermalBridgeTransmissionHeating),
        "Transmission losses — cooling" => SumAbs(z.WallTransmissionCooling,z.RoofTransmissionCooling,z.GroundTransmissionCooling,z.ExteriorFloorTransmissionCooling,z.TransparentTransmissionCooling,z.OtherOpaqueTransmissionCooling,z.ThermalBridgeTransmissionCooling),
        "Opaque transmission — heating" => SumAbs(z.WallTransmissionHeating,z.RoofTransmissionHeating,z.GroundTransmissionHeating,z.ExteriorFloorTransmissionHeating,z.OtherOpaqueTransmissionHeating),
        "Window transmission — heating" => Abs(z.TransparentTransmissionHeating),
        "Wall losses — heating" => Abs(z.WallTransmissionHeating),
        "Roof losses — heating" => Abs(z.RoofTransmissionHeating),
        "Ground losses — heating" => Abs(z.GroundTransmissionHeating),
        "Exterior floor losses — heating" => Abs(z.ExteriorFloorTransmissionHeating),
        "Thermal bridge losses — heating" => Abs(z.ThermalBridgeTransmissionHeating),
        "Ventilation losses — heating" => Abs(z.VentilationTransmissionHeating),
        "Ventilation losses — cooling" => Abs(z.VentilationTransmissionCooling),
        _ => throw new InvalidOperationException($"Metric '{metric}' is not zone-resolved in the current EAW result. No synthetic zone allocation is performed."),
    };

    private static IReadOnlyList<double>? SurfaceMetric(EawSurfacePhysicalBalanceData s, string metric) => metric switch
    {
        "Transmission losses — heating" => Abs(s.TransmissionHeating),
        "Transmission losses — cooling" => Abs(s.TransmissionCooling),
        "Opaque transmission — heating" when !string.Equals(s.SurfaceClass,"Window",StringComparison.OrdinalIgnoreCase) => Abs(s.TransmissionHeating),
        "Window transmission — heating" when string.Equals(s.SurfaceClass,"Window",StringComparison.OrdinalIgnoreCase) => Abs(s.TransmissionHeating),
        "Wall losses — heating" when string.Equals(s.SurfaceClass,"Wall",StringComparison.OrdinalIgnoreCase) => Abs(s.TransmissionHeating),
        "Roof losses — heating" when string.Equals(s.SurfaceClass,"Roof",StringComparison.OrdinalIgnoreCase) => Abs(s.TransmissionHeating),
        "Ground losses — heating" when string.Equals(s.SurfaceClass,"Ground / foundation",StringComparison.OrdinalIgnoreCase) => Abs(s.TransmissionHeating),
        "Exterior floor losses — heating" when string.Equals(s.SurfaceClass,"Floor over outdoor",StringComparison.OrdinalIgnoreCase) => Abs(s.TransmissionHeating),
        "Solar gains — heating" when string.Equals(s.SurfaceClass,"Window",StringComparison.OrdinalIgnoreCase) => s.SolarGainsHeating,
        "Solar gains — cooling" => s.SolarGainsCooling,
        _ => null,
    };

    private static (double Value,string Unit) NormalizeZone(double raw, EawZonePhysicalBalanceData z, string normalization, bool annual)
    {
        if (string.Equals(normalization,"Per floor area",StringComparison.OrdinalIgnoreCase))
            return (z.GrossFloorAreaSquareMetres > 0 ? raw/z.GrossFloorAreaSquareMetres : 0, annual ? "kWh/(m²·a)" : "kWh/m²");
        if (string.Equals(normalization,"Per volume",StringComparison.OrdinalIgnoreCase))
            return (z.VolumeCubicMetres > 0 ? raw/z.VolumeCubicMetres : 0, annual ? "kWh/(m³·a)" : "kWh/m³");
        return (raw, annual ? "kWh/a" : "kWh");
    }

    private static (double Value,string Unit) NormalizeSurface(double raw, EawSurfacePhysicalBalanceData s, string normalization, bool annual)
    {
        if (string.Equals(normalization,"Per surface area",StringComparison.OrdinalIgnoreCase))
            return (s.AreaSquareMetres > 0 ? raw/s.AreaSquareMetres : 0, annual ? "kWh/(m²·a)" : "kWh/m²");
        return (raw, annual ? "kWh/a" : "kWh");
    }

    private static double Pick(IReadOnlyList<double> values, int monthIndex) => monthIndex < 0 ? values.Sum() : values[monthIndex];
    private static double[] Abs(IReadOnlyList<double> a) => a.Select(Math.Abs).ToArray();
    private static double[] SumAbs(params IReadOnlyList<double>[] arrays) => Enumerable.Range(0,12).Select(i=>arrays.Sum(a=>Math.Abs(a[i]))).ToArray();
    private static int ParseMonth(int monthNumber)
    {
        if (monthNumber >= 1 && monthNumber <= 12) return monthNumber - 1;
        throw new InvalidOperationException($"Month must be an integer from 1 to 12; received {monthNumber}.");
    }
}

internal static class EawColorScale
{
    public static Color ColorAt(double t, string palette, bool reverse)
    {
        t = Math.Clamp(t, 0, 1);
        if (reverse) t = 1-t;
        var stops = palette switch
        {
            "Cool" => new[] { Color.FromArgb(30,70,150), Color.FromArgb(80,180,220), Color.FromArgb(235,250,250) },
            "Diverging" => new[] { Color.FromArgb(40,90,170), Color.FromArgb(245,245,245), Color.FromArgb(190,45,45) },
            "Viridis" => new[] { Color.FromArgb(68,1,84), Color.FromArgb(33,145,140), Color.FromArgb(253,231,37) },
            "Monochrome" => new[] { Color.FromArgb(245,245,245), Color.FromArgb(50,50,50) },
            _ => new[] { Color.FromArgb(45,110,190), Color.FromArgb(245,220,90), Color.FromArgb(190,45,45) },
        };
        if (stops.Length == 1) return stops[0];
        var x=t*(stops.Length-1); var i=Math.Min(stops.Length-2,(int)Math.Floor(x)); var f=x-i;
        return Blend(stops[i],stops[i+1],f);
    }
    private static Color Blend(Color a,Color b,double t)=>Color.FromArgb(
        (int)Math.Round(a.A+(b.A-a.A)*t),(int)Math.Round(a.R+(b.R-a.R)*t),(int)Math.Round(a.G+(b.G-a.G)*t),(int)Math.Round(a.B+(b.B-a.B)*t));
}

/// <summary>Viewport-native spatial visualization of exact zone/surface EAW result values.</summary>
public sealed class Energy3DViewerComponent : GH_Component
{
    private EawVisualizationSnapshot _snapshot = EawVisualizationSnapshot.Empty;
    private bool _showLegend = true, _showLabels = true, _preview = true;
    private double _transparency = 0.18;
#if !GRASSHOPPER_STUBS
    private readonly List<PreviewItem> _items = new();
    private BoundingBox _box = BoundingBox.Empty;
    private Point3d? _buildingLabelCenter;
    private EawVisualizationValue? _buildingLabelValue;
#endif

    public Energy3DViewerComponent() : base(
        "Energy 3D Viewer", "3D Viewer",
        "Visualizes Complete Calculation or typed Thermal Balance results on stable-ID Building Model geometry. Visualization settings are integrated directly into this component; the standalone View Settings component is legacy-only.",
        "EAW", "07 Results") { }
    public override Guid ComponentGuid => new("5E4712DA-9043-41A7-9BA6-6D2C954C4F64");
    public override GH_Exposure Exposure => GH_Exposure.primary;
#if !GRASSHOPPER_STUBS
    public override BoundingBox ClippingBox => _box;
#endif

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Building Model", "Model", "BuildingModelSnapshot from Zone Generator. Geometry is recovered by ModelId and stable ZoneId/SurfaceElementId from the viewport registry; no parallel lists are required.", GH_ParamAccess.item);
        p.AddGenericParameter("Result", "Result", "Complete Calculation Result or EpbThermalBalanceResult.", GH_ParamAccess.item);
        p.AddTextParameter("Display Mode", "Mode", "Building, Zone or Surface.", GH_ParamAccess.item);
        p.AddTextParameter("Metric", "Metric", "Metric to visualize.", GH_ParamAccess.item);
        p.AddTextParameter("Period", "Period", "Annual or Monthly.", GH_ParamAccess.item);
        p.AddIntegerParameter("Month", "Month", "Month number 1..12 when Period=Monthly.", GH_ParamAccess.item);
        p.AddTextParameter("Normalization", "Normalize", "Absolute, Per floor area, Per volume or Per surface area.", GH_ParamAccess.item);
        p.AddTextParameter("Range Mode", "Range", "Auto or Manual.", GH_ParamAccess.item);
        p.AddNumberParameter("Legend Minimum", "Min", "Manual minimum.", GH_ParamAccess.item);
        p.AddNumberParameter("Legend Maximum", "Max", "Manual maximum.", GH_ParamAccess.item);
        p.AddTextParameter("Palette", "Palette", "Thermal, Cool, Diverging, Viridis or Monochrome.", GH_ParamAccess.item);
        p.AddIntegerParameter("Legend Steps", "Steps", "Legend swatches, 3..12.", GH_ParamAccess.item);
        p.AddBooleanParameter("Reverse Palette", "Reverse", "Reverse low/high palette mapping.", GH_ParamAccess.item);
        p.AddNumberParameter("Transparency", "Alpha", "0 opaque .. 0.90 transparent.", GH_ParamAccess.item);
        p.AddBooleanParameter("Show Labels", "Labels", "Show stable IDs and values.", GH_ParamAccess.item);
        p.AddBooleanParameter("Show Legend", "Legend", "Show viewport legend.", GH_ParamAccess.item);
        p.AddBooleanParameter("Preview", "Preview", "Enable colored viewport preview.", GH_ParamAccess.item);
        for (var i = 2; i < 17; i++) p[i].Optional = true;
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, InputIndex("Display Mode"), "Display Mode", new[] { Item("Building", "Building", false), Item("Zones", "Zone", true), Item("Surfaces", "Surface", false) });
        EawCanvasControlFactory.ScheduleValueList(document, this, InputIndex("Metric"), "Metric", new[]
        {
            Item("Heating demand", "Heating demand", true), Item("Cooling demand", "Cooling demand", false),
            Item("Heating load", "Heating load", false), Item("Cooling load", "Cooling load", false),
            Item("Operative temperature", "Operative temperature", false), Item("Air temperature", "Air temperature", false),
            Item("Mean radiant temperature", "Mean radiant temperature", false), Item("Free-floating operative temperature", "Free-floating operative temperature", false),
            Item("Relative humidity", "Relative humidity", false), Item("Humidification load", "Humidification load", false), Item("Dehumidification load", "Dehumidification load", false), Item("Solar gains", "Solar gains", false),
            Item("Transmission losses — heating", "Transmission losses — heating", false), Item("Ventilation losses — heating", "Ventilation losses — heating", false),
        });
        EawCanvasControlFactory.ScheduleValueList(document, this, InputIndex("Period"), "Period", new[] { Item("Annual", "Annual", true), Item("Monthly", "Monthly", false) });
        EawCanvasControlFactory.ScheduleNumberSlider(document, this, InputIndex("Month"), "Month", 1, 12, 1, 0);
        EawCanvasControlFactory.ScheduleValueList(document, this, InputIndex("Normalization"), "Normalization", new[] { Item("Absolute", "Absolute", true), Item("Per floor area", "Per floor area", false), Item("Per volume", "Per volume", false), Item("Per surface area", "Per surface area", false) });
        EawCanvasControlFactory.ScheduleValueList(document, this, InputIndex("Range Mode"), "Range Mode", new[] { Item("Automatic", "Auto", true), Item("Manual", "Manual", false) });
        EawCanvasControlFactory.ScheduleValueList(document, this, InputIndex("Palette"), "Palette", new[] { Item("Thermal", "Thermal", true), Item("Cool", "Cool", false), Item("Diverging", "Diverging", false), Item("Viridis", "Viridis", false), Item("Monochrome", "Monochrome", false) });
        EawCanvasControlFactory.ScheduleNumberSlider(document, this, InputIndex("Legend Steps"), "Legend Steps", 3, 12, 7, 0);
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, InputIndex("Reverse Palette"), "Reverse Palette", false);
        EawCanvasControlFactory.ScheduleNumberSlider(document, this, InputIndex("Transparency"), "Transparency", 0, 0.90, 0.18, 2);
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, InputIndex("Show Labels"), "Show Labels", true);
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, InputIndex("Show Legend"), "Show Legend", true);
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, InputIndex("Preview"), "Preview", true);
    }

    private int InputIndex(string name)
    {
        var index = DynamicInputs.IndexOf(this, name);
        if (index < 0) throw new InvalidOperationException($"Energy 3D Viewer input '{name}' is unavailable.");
        return index;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddBrepParameter("Colored Geometry", "Geometry", "Geometry recovered from Building Model stable IDs and used by the viewer, in displayed order.", GH_ParamAccess.list);
        p.AddTextParameter("IDs", "IDs", "Building, zone or surface IDs in displayed order.", GH_ParamAccess.list);
        p.AddNumberParameter("Values", "Values", "Displayed metric values.", GH_ParamAccess.list);
        p.AddGenericParameter("Colors", "Colors", "System.Drawing.Color values corresponding to displayed geometry.", GH_ParamAccess.list);
        p.AddTextParameter("Legend Labels", "Legend Labels", "Legend labels from minimum to maximum.", GH_ParamAccess.list);
        p.AddGenericParameter("Legend Colors", "Legend Colors", "Legend color swatches.", GH_ParamAccess.list);
        p.AddNumberParameter("Range", "Range", "Legend minimum and maximum.", GH_ParamAccess.list);
        p.AddTextParameter("Report", "Report", "Visualization source, stable-ID geometry ownership, period, units and diagnostics.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
#if !GRASSHOPPER_STUBS
        _items.Clear(); _box = BoundingBox.Empty; _buildingLabelCenter = null; _buildingLabelValue = null;
#endif
        var model = Unwrap(EawDataAccess.Object(da, 0)) as BuildingModelSnapshot;
        if (model is null)
        {
            _snapshot = EawVisualizationSnapshot.Empty;
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Building Model must be a BuildingModelSnapshot from Zone Generator.");
            return;
        }
        var rawResult = Unwrap(EawDataAccess.Object(da, 1));
        var settings = new EawEnergyViewSettings(
            EawDataAccess.Text(da, InputIndex("Display Mode"), "Zone"), EawDataAccess.Text(da, InputIndex("Metric"), "Heating demand"), EawDataAccess.Text(da, InputIndex("Period"), "Annual"),
            EawDataAccess.Integer(da, InputIndex("Month"), 1), EawDataAccess.Text(da, InputIndex("Normalization"), "Absolute"), EawDataAccess.Text(da, InputIndex("Range Mode"), "Auto"),
            EawDataAccess.NullableNumber(da, InputIndex("Legend Minimum")), EawDataAccess.NullableNumber(da, InputIndex("Legend Maximum")), EawDataAccess.Text(da, InputIndex("Palette"), "Thermal"),
            EawDataAccess.Integer(da, InputIndex("Legend Steps"), 7), EawDataAccess.Boolean(da, InputIndex("Reverse Palette"), false), EawDataAccess.Number(da, InputIndex("Transparency"), 0.18),
            EawDataAccess.Boolean(da, InputIndex("Show Labels"), true), EawDataAccess.Boolean(da, InputIndex("Show Legend"), true), EawDataAccess.Boolean(da, InputIndex("Preview"), true)).Normalize();
        _transparency = settings.Transparency;
        _showLabels = settings.ShowLabels;
        _showLegend = settings.ShowLegend;
        _preview = settings.Preview;

        try
        {
            var complete = rawResult switch
            {
                EawResult r => r.Data,
                EawCalculationResultData d => d,
                _ => null,
            };
            var thermal = rawResult switch
            {
                EpbThermalBalanceResult t => t,
                EawResult r when r.Data?.ThermalBalance is not null => r.Data.ThermalBalance,
                EawCalculationResultData d when d.ThermalBalance is not null => d.ThermalBalance,
                _ => null,
            };
            var useThermal = rawResult is EpbThermalBalanceResult || (thermal is not null && (complete is null || complete.PhysicalAnalysis is null));
            if (complete is null && thermal is null)
                throw new InvalidOperationException("Result must be a Complete Calculation Result or EpbThermalBalanceResult.");

            _snapshot = useThermal
                ? EawVisualizationMetricEngine.BuildThermal(model, thermal!, settings.DisplayMode, settings.Metric, settings.Period, settings.Month, settings.Normalization, settings.RangeMode, settings.LegendMinimum, settings.LegendMaximum, settings.Palette, settings.LegendSteps, settings.ReversePalette)
                : EawVisualizationMetricEngine.Build(complete!, settings.DisplayMode, settings.Metric, settings.Period, settings.Month, settings.Normalization, settings.RangeMode, settings.LegendMinimum, settings.LegendMaximum, settings.Palette, settings.LegendSteps, settings.ReversePalette);

            var colorById = _snapshot.Values.ToDictionary(x => x.Id, x => ColorFor(x.Value, _snapshot.RangeMin, _snapshot.RangeMax, settings.Palette, settings.ReversePalette), StringComparer.Ordinal);
            var displayed = new List<EawVisualizationValue>();
#if !GRASSHOPPER_STUBS
            if (!EawModelGeometryRegistry.TryGet(model.ModelId, out var geometry))
                throw new InvalidOperationException($"No viewport geometry is registered for Building Model '{model.ModelId}'. Re-solve Zone Generator in this Rhino session; the viewer does not accept parallel geometry/ID lists as a fallback.");
            var surfaceMode = string.Equals(settings.DisplayMode, "Surface", StringComparison.OrdinalIgnoreCase);
            var buildingMode = string.Equals(settings.DisplayMode, "Building", StringComparison.OrdinalIgnoreCase);

            if (buildingMode)
            {
                var v = _snapshot.Values[0];
                var c = colorById[v.Id];
                double centroidWeight = 0d; var centroidSum = Vector3d.Zero;
                foreach (var zone in model.Zones.OrderBy(x => x.ZoneId, StringComparer.Ordinal))
                {
                    if (!geometry.Zones.TryGetValue(zone.ZoneId, out var brep) || !brep.IsValid) continue;
                    AddPreview(brep, v, c, false);
                    try
                    {
                        var vm = VolumeMassProperties.Compute(brep);
                        if (vm is not null && vm.Volume > 1e-12 && vm.Centroid.IsValid)
                        {
                            centroidSum += new Vector3d(vm.Centroid.X, vm.Centroid.Y, vm.Centroid.Z) * vm.Volume;
                            centroidWeight += vm.Volume;
                        }
                    }
                    catch { }
                }
                if (_items.Count == 0) throw new InvalidOperationException("Building Model has no registered zone Breps for building visualization.");
                _buildingLabelCenter = centroidWeight > 1e-12
                    ? new Point3d(centroidSum.X / centroidWeight, centroidSum.Y / centroidWeight, centroidSum.Z / centroidWeight)
                    : _box.IsValid ? _box.Center : null;
                _buildingLabelValue = v;
                displayed.Add(v);
            }
            else if (!surfaceMode)
            {
                var values = _snapshot.Values.ToDictionary(x => x.Id, StringComparer.Ordinal);
                foreach (var zone in model.Zones.OrderBy(x => x.ZoneId, StringComparer.Ordinal))
                    if (values.TryGetValue(zone.ZoneId, out var v) && geometry.Zones.TryGetValue(zone.ZoneId, out var brep) && brep.IsValid)
                    { AddPreview(brep, v, colorById[v.Id]); displayed.Add(v); }
            }
            else
            {
                var values = _snapshot.Values.ToDictionary(x => x.Id, StringComparer.Ordinal);
                foreach (var surface in model.SurfaceElements.OrderBy(x => x.SurfaceElementId, StringComparer.Ordinal))
                    if (values.TryGetValue(surface.SurfaceElementId, out var v) && geometry.Surfaces.TryGetValue(surface.SurfaceElementId, out var brep) && brep.IsValid)
                    { AddPreview(brep, v, colorById[v.Id]); displayed.Add(v); }
            }
            da.SetDataList(0, _items.Select(x => x.Geometry));
#else
            displayed.AddRange(_snapshot.Values);
#endif
            if (displayed.Count == 0)
                throw new InvalidOperationException($"No registered Building Model geometry matched the stable IDs in {_snapshot.Mode} result values.");
            da.SetDataList(1, displayed.Select(x => x.Id));
            da.SetDataList(2, displayed.Select(x => x.Value));
            da.SetDataList(3, displayed.Select(x => colorById.TryGetValue(x.Id, out var c) ? c : Color.Gray).Cast<object>());
            da.SetDataList(4, _snapshot.LegendLabels);
            da.SetDataList(5, _snapshot.LegendColors.Cast<object>());
            da.SetDataList(6, new[] { _snapshot.RangeMin, _snapshot.RangeMax });
            da.SetData(7, $"Energy 3D Viewer\nModelId: {model.ModelId}\nGeometry ownership: stable-ID viewport registry\nMode: {settings.DisplayMode}\nMetric: {settings.Metric}\nPeriod: {_snapshot.Period}\nNormalization: {settings.Normalization}\nRange: {_snapshot.RangeMin:0.###} .. {_snapshot.RangeMax:0.###} {_snapshot.Unit}\nItems: {displayed.Count}\n{_snapshot.Note}");
#if !GRASSHOPPER_STUBS
            Message = $"{settings.Metric}\n{_snapshot.Period}";
            ExpirePreview(true);
#endif
        }
        catch (Exception ex)
        {
            _snapshot = EawVisualizationSnapshot.Empty;
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
        }
    }

#if !GRASSHOPPER_STUBS
    public override void DrawViewportMeshes(IGH_PreviewArgs args)
    { if (!_preview || args?.Display is null) return; foreach (var x in _items) args.Display.DrawBrepShaded(x.Geometry, x.Material); }
    public override void DrawViewportWires(IGH_PreviewArgs args)
    {
        if (!_preview || args?.Display is null) return;
        foreach (var x in _items)
        {
            args.Display.DrawBrepWires(x.Geometry, Color.FromArgb(55, 55, 55), 1);
            if (_showLabels && x.ShowLabel) args.Display.Draw2dText($"{x.Value.Id}  {x.Value.Value:0.##} {_snapshot.Unit}", Color.FromArgb(30, 30, 30), x.Center, false, 12);
        }
        if (_showLabels && _buildingLabelCenter.HasValue && _buildingLabelValue is not null)
            args.Display.Draw2dText($"Building  {_buildingLabelValue.Value:0.##} {_snapshot.Unit}", Color.FromArgb(30, 30, 30), _buildingLabelCenter.Value, false, 14);
        if (_showLegend && _snapshot.LegendColors.Count > 0)
        {
            const int x0 = 28, y0 = 50, w = 22, h = 24;
            args.Display.Draw2dText($"{_snapshot.Metric} · {_snapshot.Period}", Color.FromArgb(25, 25, 25), new Point2d(x0, y0 - 20), false);
            for (var i = 0; i < _snapshot.LegendColors.Count; i++)
            {
                var y = y0 + (_snapshot.LegendColors.Count - 1 - i) * h;
                args.Display.Draw2dRectangle(new Rectangle(x0, y, w, h), Color.FromArgb(70, 70, 70), 1, _snapshot.LegendColors[i]);
                args.Display.Draw2dText(_snapshot.LegendLabels[i], Color.FromArgb(25, 25, 25), new Point2d(x0 + w + 8, y + h - 5), false);
            }
        }
    }
    private void AddPreview(Brep geometry, EawVisualizationValue value, Color color, bool showLabel = true, double? transparency = null)
    {
        var g = geometry.DuplicateBrep(); var bb = g.GetBoundingBox(false); var center = bb.Center;
        _items.Add(new PreviewItem(g, new DisplayMaterial(color) { Transparency = transparency ?? _transparency }, value, center, showLabel));
        _box = _box.IsValid ? BoundingBox.Union(_box, bb) : bb;
    }
    private sealed record PreviewItem(Brep Geometry, DisplayMaterial Material, EawVisualizationValue Value, Point3d Center, bool ShowLabel);
#endif

    private static Color ColorFor(double value, double min, double max, string palette, bool reverse) =>
        EawColorScale.ColorAt((value - min) / (max - min), palette, reverse);

    private static EawValueListItemSpec Item(string label, string value, bool selected) =>
        new(label, $"\"{value.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"", selected);

    private static object? Unwrap(object? value)
    {
        object? current = value;
        for (var i = 0; i < 6 && current is not null; i++)
        {
            if (current is IGH_Goo goo)
            {
                var next = goo.ScriptVariable();
                if (next is not null && !ReferenceEquals(next, current)) { current = next; continue; }
            }
            break;
        }
        return current;
    }
}

