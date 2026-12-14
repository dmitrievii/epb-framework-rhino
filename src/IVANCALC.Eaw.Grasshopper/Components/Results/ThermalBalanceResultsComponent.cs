using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Typed, scope-safe reader for the common EPB thermal-balance result with explicit temporal aggregation.</summary>
public sealed class ThermalBalanceResultsComponent : GH_Component
{
    private static readonly int[] CanonicalMonthHours = { 744, 672, 744, 720, 744, 720, 744, 744, 720, 744, 720, 744 };

    public ThermalBalanceResultsComponent() : base(
        "Thermal Balance Reader", "Thermal Reader",
        "Reads a unified thermal-balance quantity with explicit HOURLY/MONTHLY/ANNUAL aggregation and MEAN/SUM semantics. Heating/cooling need is not a separate quantity: SUM integrates heating/cooling load to useful energy.",
        "EAW", "07 Results") { }

    public override Guid ComponentGuid => new("E9831715-35BD-593B-8D96-46794653988E");
    public override GH_Exposure Exposure => GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Thermal Balance", "Balance", "EpbThermalBalanceResult or Calculate Result containing a thermal balance.", GH_ParamAccess.item);
        p.AddTextParameter("Scope", "Scope", "Building or Zone.", GH_ParamAccess.item);
        p.AddTextParameter("Zone ID", "Zone", "Stable ZoneId when Scope=Zone.", GH_ParamAccess.item);
        p.AddTextParameter("Quantity", "Quantity", "Physical thermal quantity. Heating/Cooling use the hourly load when available; SUM is the useful-energy aggregation.", GH_ParamAccess.item);
        p.AddTextParameter("Aggregation", "Aggregation", "HOURLY, MONTHLY or ANNUAL.", GH_ParamAccess.item);
        p.AddTextParameter("Aggregation Type", "Type", "MEAN or SUM. SUM integrates power quantities to energy [kWh]; non-additive temperatures/RH support MEAN only.", GH_ParamAccess.item);
        p.AddBooleanParameter("Include Initialization", "Init", "Only for HOURLY output: include initialization samples before the reporting year.", GH_ParamAccess.item);
        for (var i = 1; i < 7; i++) p[i].Optional = true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Time Series", "Series", "Raw typed source EpbTimeSeries before selected aggregation.", GH_ParamAccess.item);
        p.AddNumberParameter("Values", "Values", "Values after the selected temporal aggregation and aggregation type.", GH_ParamAccess.list);
        p.AddTextParameter("Unit", "Unit", "Unit of Values after aggregation.", GH_ParamAccess.item);
        p.AddTextParameter("Scope ID", "Scope ID", "Building or stable ZoneId.", GH_ParamAccess.item);
        p.AddTextParameter("Available Quantities", "Available", "Physical quantities available from the selected calculation route. HeatingNeed/CoolingNeed are intentionally folded into Heating/Cooling aggregation.", GH_ParamAccess.list);
        p.AddTextParameter("Report", "Report", "Scope, source method, aggregation and unit semantics.", GH_ParamAccess.item);
        p.AddTextParameter("EN 15316-2 Monthly Heating", "EN2 Heat", "Separate research-only Clause 6.4 heating month/annual rows; never an H5056 result.", GH_ParamAccess.list);
        p.AddTextParameter("EN 15316-2 Auxiliary Electricity", "EN2 Aux", "Device-ID-owned month/annual electricity rows; NOT part of H505x final energy.", GH_ParamAccess.list);
        p.AddTextParameter("EN 15316-2 Coverage", "EN2 Status", "Method, coverage, diagnostics and double-count boundary.", GH_ParamAccess.item);
        // Append-only: all Stage4B.3 existing output indices/GUID remain unchanged.
        p.AddTextParameter("EN 15316-2 Hourly Two-Pass", "EN2 Hourly", "Research-only signed two-pass ISO52016 zone/month heating and cooling differences [kWh]; NOT added to H505x or Stage3C.", GH_ParamAccess.list);
        p.AddTextParameter("EN 15316-2 Hourly Coverage", "EN2 Hourly Status", "Research-only two-pass status, signed temperature source and unresolved blockers.", GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, 1, "Scope", new[]
        {
            Item("Building", "Building", true), Item("Zone", "Zone", false),
        });
        EawCanvasControlFactory.ScheduleValueList(document, this, 3, "Quantity", new[]
        {
            Item("Heating", "HeatingLoad", true), Item("Cooling", "CoolingLoad", false), Item("Signed thermal load", "SignedThermalLoad", false),
            Item("Operative temperature", "OperativeTemperature", false), Item("Air temperature", "AirTemperature", false),
            Item("Mean radiant temperature", "MeanRadiantTemperature", false), Item("Free-floating operative temperature", "FreeFloatingOperativeTemperature", false),
            Item("Relative humidity", "RelativeHumidity", false), Item("Humidification", "HumidificationLoad", false),
            Item("Dehumidification", "DehumidificationLoad", false), Item("Solar gain", "SolarGain", false),
        });
        EawCanvasControlFactory.ScheduleValueList(document, this, 4, "Aggregation", new[]
        {
            Item("Hourly", "HOURLY", false), Item("Monthly", "MONTHLY", true), Item("Annual", "ANNUAL", false),
        });
        EawCanvasControlFactory.ScheduleValueList(document, this, 5, "Aggregation Type", new[]
        {
            Item("Sum / integrated energy", "SUM", true), Item("Mean", "MEAN", false),
        });
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, 6, "Include Initialization", false);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var raw = Unwrap(EawDataAccess.Object(da, 0));
        var result = raw switch
        {
            EpbThermalBalanceResult direct => direct,
            EawResult eaw when eaw.Data?.ThermalBalance is not null => eaw.Data.ThermalBalance,
            EawCalculationResultData data when data.ThermalBalance is not null => data.ThermalBalance,
            _ => null,
        };
        if (result is null)
        {
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Input must be EpbThermalBalanceResult or a Calculate Result containing ThermalBalance.");
            return;
        }

        try
        {
            result.Validate();
            var scope = EawDataAccess.Text(da, 1, "Building");
            var zoneId = EawDataAccess.Text(da, 2, string.Empty);
            var quantity = ParseQuantity(EawDataAccess.Text(da, 3, "HeatingLoad"));
            var aggregation = NormalizeAggregation(EawDataAccess.Text(da, 4, "MONTHLY"));
            var aggregationType = NormalizeAggregationType(EawDataAccess.Text(da, 5, "SUM"));
            var includeInitialization = EawDataAccess.Boolean(da, 6, false);
            var zoneScope = string.Equals(scope, "Zone", StringComparison.OrdinalIgnoreCase);
            if (zoneScope && string.IsNullOrWhiteSpace(zoneId))
                zoneId = result.Zones.Count == 1 ? result.Zones[0].ZoneId : throw new InvalidOperationException("Zone ID is required when Scope=Zone and the result contains multiple zones.");

            var hasHourly = result.Zones.All(z => z.Hourly is not null);
            EpbTimeSeries series;
            IReadOnlyList<double> values;
            string unit;
            string semantics;

            if (hasHourly)
            {
                series = zoneScope
                    ? EpbThermalBalanceSeriesReader.ReadZone(result, zoneId, quantity)
                    : EpbThermalBalanceSeriesReader.ReadBuilding(result, quantity);
                (values, unit, semantics) = AggregateHourlySource(series, aggregation, aggregationType, includeInitialization);
            }
            else if (quantity is EpbResultQuantity.HeatingLoad or EpbResultQuantity.CoolingLoad)
            {
                series = BuildMonthlyHeatingCoolingSeries(result, zoneScope ? zoneId : null, quantity);
                (values, unit, semantics) = AggregateMonthlyNeedSource(series, aggregation, aggregationType);
            }
            else
            {
                throw new InvalidOperationException($"Quantity '{quantity}' requires hourly vectors, but thermal method {result.Method} provides monthly need only.");
            }

            var available = AvailableQuantitiesForUi(result, zoneScope ? zoneId : null);
            var metadataLine = zoneScope && result.ZoneMetadataByZoneId.TryGetValue(zoneId, out var zoneMetadata)
                ? $"\nUse: {zoneMetadata.UsageProfileId}; floor area: {zoneMetadata.FloorAreaSquareMetres:0.###} m²; regulatory partition: {zoneMetadata.RegulatoryPartitionId}"
                : result.ZoneMetadataByZoneId.Count == result.Zones.Count
                    ? $"\nZones: {result.Zones.Count}; uses: {string.Join(", ", result.ZoneMetadataByZoneId.Values.Select(x => x.UsageProfileId).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal))}; total floor area: {result.ZoneMetadataByZoneId.Values.Sum(x => x.FloorAreaSquareMetres):0.###} m²"
                    : string.Empty;

            da.SetData(0, series);
            da.SetDataList(1, values);
            da.SetData(2, unit);
            da.SetData(3, series.ScopeId);
            da.SetDataList(4, available.Select(x => x.ToString()));
            da.SetData(5,
                $"Thermal Balance Reader\nScope: {series.ScopeKind} / {series.ScopeId}\nQuantity: {quantity}{metadataLine}\n" +
                $"Method: {result.Method} / {result.MethodOwner}\nAggregation: {aggregation} / {aggregationType}\n" +
                $"Source samples: {series.Values.Count}; initialization: {series.InitializationCount}; reporting: {series.ReportingCount}\n" +
                $"Output: {values.Count} value(s) [{unit}]\n{semantics}\n" +
                "Heating/Cooling SUM is useful-energy aggregation of the load; HeatingNeed/CoolingNeed are therefore not separate reader quantities. Multi-zone non-additive quantities require explicit Zone scope; no silent averaging is performed.");
            var en2Hourly = raw switch
            {
                EawResult eaw => eaw.Data?.HourlyEn15316Part2,
                EawCalculationResultData data => data.HourlyEn15316Part2,
                _ => null,
            };
            if(en2Hourly is null)
            {
                da.SetDataList(9,Array.Empty<string>());
                da.SetData(10,"EN15316-2 HOURLY: NOT_SELECTED");
            }
            else
            {
                var rows=new List<string>();
                foreach(var zone in en2Hourly.Zones.Where(z=>!zoneScope||z.ZoneId==zoneId))
                {
                    for(var m=1;m<=12;m++)
                        rows.Add($"ZONE={zone.ZoneId};MONTH={m:D2};HEATING_DIFFERENCE_KWH={zone.MonthlyHeatingDifferenceKwh[m-1]:R};COOLING_DIFFERENCE_KWH={zone.MonthlyCoolingDifferenceKwh[m-1]:R};HEATING_SOURCE={zone.HeatingSource};COOLING_SOURCE={zone.CoolingSource}");
                    rows.Add($"ZONE={zone.ZoneId};ANNUAL;HEATING_DIFFERENCE_KWH={(zone.AdjustedHeatingKwh-zone.BaselineHeatingKwh):R};COOLING_DIFFERENCE_KWH={(zone.AdjustedCoolingKwh-zone.BaselineCoolingKwh):R};HEATING_SHIFT_K={zone.HeatingShiftK:R};COOLING_SHIFT_K={zone.CoolingShiftK:R}");
                }
                da.SetDataList(9,rows);
                da.SetData(10,$"EN15316-2 HOURLY RESEARCH ONLY; STATUS={en2Hourly.Status}; BOUNDARY={en2Hourly.Boundary}; ANNUAL_HEATING_DELTA_KWH={(en2Hourly.Status=="UNRESOLVED"?"UNRESOLVED":en2Hourly.AnnualHeatingDifferenceKwh.ToString("R",System.Globalization.CultureInfo.InvariantCulture))}; ANNUAL_COOLING_DELTA_KWH={(en2Hourly.Status=="UNRESOLVED"?"UNRESOLVED":en2Hourly.AnnualCoolingDifferenceKwh.ToString("R",System.Globalization.CultureInfo.InvariantCulture))}; DIAGNOSTICS={string.Join(" | ",en2Hourly.Diagnostics)}");
            }
            var normative = raw switch
            {
                EawResult eaw => eaw.Data?.MonthlyEn15316Part2Heating,
                EawCalculationResultData data => data.MonthlyEn15316Part2Heating,
                _ => null,
            };
            if(normative is null)
            {
                da.SetDataList(6,Array.Empty<string>());
                da.SetDataList(7,Array.Empty<string>());
                da.SetData(8,"EN15316-2: NOT_APPLICABLE_NO_MONTHLY_PROJECTION");
            }
            else
            {
                var heatingRows=new List<string>();
                foreach(var z in normative.Zones.Where(z=>!zoneScope||z.ZoneId==zoneId))
                {
                    foreach(var m in z.Months.OrderBy(m=>m.Month))
                        heatingRows.Add($"ZONE={z.ZoneId};MONTH={m.Month:D2};USEFUL_KWH={m.UsefulOutputKwh:R};ADDITIONAL_KWH={m.AdditionalNormativeEmissionRequirementKwh:R};NORMATIVE_INPUT_KWH={m.NormativeEmissionInputKwh:R};SOURCE={m.Source}");
                    heatingRows.Add($"ZONE={z.ZoneId};ANNUAL;USEFUL_KWH={z.AnnualUsefulOutputKwh:R};ADDITIONAL_KWH={z.AnnualAdditionalRequirementKwh:R};NORMATIVE_INPUT_KWH={z.AnnualNormativeEmissionInputKwh:R};FACTOR={z.AnnualExpenditureFactor?.ToString("R",System.Globalization.CultureInfo.InvariantCulture)??"UNRESOLVED"}");
                }
                da.SetDataList(6,heatingRows);
                // Device energy is system-wide and cannot be attributed to a zone without
                // a declared ownership topology. Show only for Building scope.
                var auxiliaryRows=new List<string>();
                if(!zoneScope)
                    foreach(var device in normative.AuxiliaryDevices)
                    {
                        foreach(var m in device.Months)
                            auxiliaryRows.Add($"DEVICE={device.DeviceId};MONTH={m.Month:D2};HOURS={m.Hours:R};ELECTRICITY_KWH={m.EnergyKwh:R};SOURCE={m.Source}");
                        auxiliaryRows.Add($"DEVICE={device.DeviceId};ANNUAL;ELECTRICITY_KWH={device.AnnualEnergyKwh:R};SOURCE={device.Source}");
                    }
                da.SetDataList(7,auxiliaryRows);
                da.SetData(8,$"EN15316-2 RESEARCH-ONLY; {normative.Status}; THERMAL_ZONES={normative.CalculatedZoneCount}/{normative.DeclaredZoneCount}; AUX_DEVICES={normative.CalculatedAuxiliaryDeviceCount}/{normative.DeclaredAuxiliaryDeviceCount}; AUX_ANNUAL_KWH={(normative.AnnualAuxiliaryElectricityKwh?.ToString("R",System.Globalization.CultureInfo.InvariantCulture)??"UNRESOLVED")}; BOUNDARY={normative.Boundary} | {normative.AuxiliaryEnergyBoundary}; ZONE_AUXILIARY_ALLOCATION={(zoneScope?"NOT_AVAILABLE_SYSTEM_DEVICE":"SYSTEM_WIDE")}; DIAGNOSTICS={string.Join(" | ",normative.Diagnostics)}");
            }
        }
        catch (Exception ex)
        {
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
        }
    }

    private static (IReadOnlyList<double> Values, string Unit, string Semantics) AggregateHourlySource(
        EpbTimeSeries series, string aggregation, string aggregationType, bool includeInitialization)
    {
        var isPower = EpbThermalBalanceSeriesReader.IsPowerQuantity(series.Quantity);
        if (aggregationType == "SUM" && !isPower)
            throw new InvalidOperationException($"SUM is not physically supported for non-additive quantity '{series.Quantity}'. Use MEAN.");

        if (aggregation == "HOURLY")
        {
            var source = includeInitialization ? series.Values.ToArray() : series.ReportingValues().ToArray();
            if (aggregationType == "MEAN")
                return (source, series.Unit, $"Hourly reporting values in the native quantity unit. Initialization is {(includeInitialization ? "included" : "excluded")}.");
            return (source.Select(x => x / 1000d).ToArray(), "kWh", $"Each one-hour power sample is integrated to hourly energy [kWh]. Initialization is {(includeInitialization ? "included" : "excluded")}.");
        }

        var reporting = series.ReportingValues().ToArray();
        if (aggregation == "ANNUAL")
        {
            if (aggregationType == "MEAN")
                return (new[] { reporting.Length == 0 ? 0d : reporting.Average() }, series.Unit, $"Annual reporting-period arithmetic mean [{series.Unit}]; initialization excluded.");
            return (new[] { reporting.Sum() / 1000d }, "kWh", "Annual useful energy from reporting-hour power integration; initialization excluded.");
        }

        if (series.MonthIndexOneBased is null) throw new InvalidOperationException("MONTHLY aggregation requires MonthIndexOneBased in the hourly result.");
        var monthly = new double[12];
        var counts = new int[12];
        for (var i = series.ReportingStart; i < series.ReportingEndExclusive; i++)
        {
            var m = series.MonthIndexOneBased[i] - 1;
            monthly[m] += series.Values[i];
            counts[m]++;
        }
        if (aggregationType == "MEAN")
        {
            for (var m = 0; m < 12; m++) monthly[m] = counts[m] == 0 ? 0d : monthly[m] / counts[m];
            return (monthly, series.Unit, $"Monthly arithmetic mean [{series.Unit}] from reporting hours; initialization excluded.");
        }
        for (var m = 0; m < 12; m++) monthly[m] /= 1000d;
        return (monthly, "kWh", "Monthly useful energy from one-hour power integration; initialization excluded.");
    }

    private static (IReadOnlyList<double> Values, string Unit, string Semantics) AggregateMonthlyNeedSource(EpbTimeSeries series, string aggregation, string aggregationType)
    {
        if (aggregation == "HOURLY")
            throw new InvalidOperationException("HOURLY aggregation is unavailable because the active thermal method provides monthly useful energy only; no synthetic hourly profile is generated.");
        var monthlyEnergy = series.ReportingValues().ToArray();
        if (aggregation == "ANNUAL")
        {
            var annual = monthlyEnergy.Sum();
            if (aggregationType == "SUM") return (new[] { annual }, "kWh", "Annual useful energy from the twelve source monthly need rows; no hourly reconstruction.");
            return (new[] { annual * 1000d / CanonicalMonthHours.Sum() }, "W", "Annual equivalent mean thermal power = source annual useful energy / 8760 h; no hourly profile is reconstructed.");
        }
        if (aggregationType == "SUM") return (monthlyEnergy, "kWh", "Direct source monthly useful-energy rows; no hourly reconstruction.");
        return (monthlyEnergy.Select((x, i) => x * 1000d / CanonicalMonthHours[i]).ToArray(), "W", "Monthly equivalent mean thermal power = source monthly useful energy / canonical month hours; no hourly profile is reconstructed.");
    }

    private static EpbTimeSeries BuildMonthlyHeatingCoolingSeries(EpbThermalBalanceResult result, string? zoneId, EpbResultQuantity quantity)
    {
        var needQuantity = quantity == EpbResultQuantity.HeatingLoad ? EpbResultQuantity.HeatingNeed : EpbResultQuantity.CoolingNeed;
        var source = EpbThermalBalanceSeriesReader.ReadMonthlyNeed(result, zoneId, needQuantity);
        var mapped = source with
        {
            Quantity = quantity,
            Diagnostics = (source.Diagnostics ?? Array.Empty<string>()).Concat(new[] { $"THERMAL_READER_MAPPING:{needQuantity}->{quantity}:aggregation owns energy/power semantics" }).ToArray(),
        };
        mapped.Validate();
        return mapped;
    }

    private static IReadOnlyList<EpbResultQuantity> AvailableQuantitiesForUi(EpbThermalBalanceResult result, string? zoneId)
    {
        var raw = EpbThermalBalanceSeriesReader.AvailableQuantities(result, zoneId).ToHashSet();
        raw.Remove(EpbResultQuantity.HeatingNeed);
        raw.Remove(EpbResultQuantity.CoolingNeed);
        raw.Add(EpbResultQuantity.HeatingLoad);
        raw.Add(EpbResultQuantity.CoolingLoad);
        return raw.OrderBy(x => x).ToArray();
    }

    private static EpbResultQuantity ParseQuantity(string value)
    {
        var token = new string((value ?? string.Empty).Where(char.IsLetterOrDigit).ToArray());
        if (string.Equals(token, "HeatingNeed", StringComparison.OrdinalIgnoreCase)) token = "HeatingLoad"; // saved legacy graphs migrate semantically
        if (string.Equals(token, "CoolingNeed", StringComparison.OrdinalIgnoreCase)) token = "CoolingLoad";
        return Enum.TryParse<EpbResultQuantity>(token, true, out var q)
            ? q
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown thermal-balance quantity.");
    }

    private static string NormalizeAggregation(string value) => (value ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "HOURLY" or "HOUR" => "HOURLY",
        "MONTHLY" or "MONTH" => "MONTHLY",
        "ANNUAL" or "YEARLY" or "YEAR" => "ANNUAL",
        var x => throw new ArgumentOutOfRangeException(nameof(value), value, $"Unknown aggregation '{x}'. Use HOURLY, MONTHLY or ANNUAL."),
    };

    private static string NormalizeAggregationType(string value) => (value ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "MEAN" or "AVERAGE" or "AVG" => "MEAN",
        "SUM" or "TOTAL" => "SUM",
        var x => throw new ArgumentOutOfRangeException(nameof(value), value, $"Unknown aggregation type '{x}'. Use MEAN or SUM."),
    };

    private static object? Unwrap(object? value)
    {
        object? current = value;
        for (var i = 0; i < 5 && current is not null; i++)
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

    private static EawValueListItemSpec Item(string label, string value, bool selected) =>
        new(label, $"\"{value.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"", selected);
}
