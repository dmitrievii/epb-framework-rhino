using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso14683;
using IVANCALC.Epb.Iso52010;
#if !GRASSHOPPER_STUBS
using System.Drawing;
using Rhino.Display;
using Rhino.Geometry;
#endif

namespace IVANCALC.Eaw.Grasshopper.Components;

internal static class AuthoringParameterVisibility
{
    public static void Set(GH_Component component, int index, bool visible) =>
        UiNormalization.SetInputVisible(component, index, visible);
}

public sealed record EawClimateMonthlyPreview(
    string Dataset,
    int Month,
    double OutdoorTemperatureCelsius,
    double HorizontalGlobalIrradiationKWhPerSquareMetre,
    double? SurfaceIrradiationKWhPerSquareMetre);

public sealed class ClimateReaderComponent : GH_Component
{
    private static readonly At2025ClimateDataRepository AtRepository = new();
    private static readonly int[] NormativeMonthDays={31,28,31,30,31,30,31,31,30,31,30,31};
    private string? _lastSeriesSignature;
    private string? _lastAggregationSignature;
    private string? _lastClimateModeSignature;

    private static readonly EawDynamicInputSpec ClimateInput = new(
        "Climate", "Climate", "Unified Climate object.", GH_ParamAccess.item, EawDynamicInputKind.Generic, false);
    private static readonly EawDynamicInputSpec AggregationInput = new(
        "Aggregation", "Aggregation", "Temporal aggregation shown by the reader. Native resolution is the default: EPW=HOURLY, AT_NORMATIVE=MONTHLY. MONTHLY and ANNUAL are available without synthetic upsampling.", GH_ParamAccess.item, EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec SeriesInput = new(
        "Series", "Series", "Native or calculation-aligned aggregated time series available in the connected Climate.", GH_ParamAccess.item, EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec DatasetInput = new(
        "Normative Dataset", "Dataset", "AT_NORMATIVE only: SITE or REFERENCE. Selects which member of the mandatory normative pair is inspected.", GH_ParamAccess.item, EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec GeometryInput = new(
        "Surface / Window / Boundary", "Geometry", "Optional analytical/Rhino geometry. When connected, its current orientation always has priority over manual sliders.", GH_ParamAccess.item, EawDynamicInputKind.Generic);
    private static readonly EawDynamicInputSpec AzimuthInput = new(
        "Azimuth", "Az", "Manual geographical azimuth [°], North=0 clockwise. Used only when geometry is absent.", GH_ParamAccess.item, EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec TiltInput = new(
        "Tilt", "Tilt", "Manual tilt from horizontal [°]. Used only when geometry is absent.", GH_ParamAccess.item, EawDynamicInputKind.Number);

    public ClimateReaderComponent():base(
        "Climate Reader","Climate Reader",
        "Reads Climate series as normal Grasshopper number lists. Aggregation defaults to the dataset's native resolution and can be changed to MONTHLY or ANNUAL. EPW MONTHLY uses the same aggregation kernel as the MONTHLY calculation bridge; no synthetic hourly values are created from monthly normative climate.",
        "EAW","01 Climate"){}
    public override Guid ComponentGuid=>new("49E43C20-71AE-5DE0-B89B-1BB6E9015D48");
    public override GH_Exposure Exposure=>GH_Exposure.primary;
    public static IReadOnlyList<string> InputNamesForMode(string? mode)=>DesiredInputs(!string.Equals((mode??"AT_NORMATIVE").Trim(),"HOURLY_EPW",StringComparison.OrdinalIgnoreCase)&&!string.Equals((mode??string.Empty).Trim(),"EPW",StringComparison.OrdinalIgnoreCase)&&!string.Equals((mode??string.Empty).Trim(),"HOURLY",StringComparison.OrdinalIgnoreCase)).Select(x=>x.Name).ToArray();

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        Add(p,ClimateInput);Add(p,AggregationInput);Add(p,SeriesInput);Add(p,DatasetInput);Add(p,GeometryInput);Add(p,AzimuthInput);Add(p,TiltInput);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        ScheduleReaderControls(document,true,"MONTHLY");
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddNumberParameter("Values","Values","Selected climate series at the requested aggregation.",GH_ParamAccess.list);
        p.AddTextParameter("Report","Report","Source resolution, selected aggregation, series, count, units, aggregation semantics, orientation and provenance.",GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var climateIndex=DynamicInputs.IndexOf(this,"Climate");
        var climate=Unwrap(EawDataAccess.Object(da,climateIndex)) as EawClimateContextDefinition ?? throw new ArgumentException("Climate is required.");
        var normative=climate.Mode==EawClimateModeKind.AtNormative;
        var desired=DesiredInputs(normative);
        if(!DynamicInputs.Ensure(this,desired,d=>ScheduleReaderControls(d,normative,DefaultAggregation(normative)))) return;

        var aggregationIndex=DynamicInputs.IndexOf(this,"Aggregation");
        var seriesIndex=DynamicInputs.IndexOf(this,"Series");
        var datasetIndex=DynamicInputs.IndexOf(this,"Normative Dataset");
        var geometryIndex=DynamicInputs.IndexOf(this,"Surface / Window / Boundary");
        var azimuthIndex=DynamicInputs.IndexOf(this,"Azimuth");
        var tiltIndex=DynamicInputs.IndexOf(this,"Tilt");

        var nativeAggregation=DefaultAggregation(normative);
        var modeSignature=normative?"AT_NORMATIVE":"HOURLY_EPW";
        var modeChanged=!string.Equals(_lastClimateModeSignature,modeSignature,StringComparison.Ordinal);
        _lastClimateModeSignature=modeSignature;
        var aggregation=(EawDataAccess.Text(da,aggregationIndex,nativeAggregation)??nativeAggregation).Trim().ToUpperInvariant();
        var allowedAggregations=AggregationValues(normative);
        if(!allowedAggregations.Contains(aggregation,StringComparer.Ordinal))aggregation=nativeAggregation;
        // The component initially creates the AT-native MONTHLY value list before a Climate is connected.
        // If the first connected dataset is EPW (or the climate mode is later changed), refresh only the
        // standard named Value List to that dataset's native resolution. Arbitrary user sources are left alone.
        if(modeChanged&&HasStandardAggregationValueList(aggregationIndex))aggregation=nativeAggregation;
        RefreshAggregationControl(normative,aggregation);

        var datasetToken=normative ? (EawDataAccess.Text(da,datasetIndex,"SITE")??"SITE").Trim().ToUpperInvariant() : "EPW";
        if(normative && datasetToken is not ("SITE" or "REFERENCE")) throw new ArgumentException("Normative Dataset must be SITE or REFERENCE.");

        var rawGeometry=Unwrap(EawDataAccess.Object(da,geometryIndex));
        double? azimuth=null,tilt=null;
        var orientationSource="MANUAL";
        string? geometrySignature=null;
        if(rawGeometry is not null)
        {
            try
            {
                var geometry=EawGeometryAdapter.ResolveSurface(rawGeometry);
                azimuth=NormalizeAz(geometry.AzimuthDegrees);
                tilt=geometry.TiltDegrees;
                geometrySignature=geometry.GeometrySignature;
                orientationSource="GEOMETRY";
            }
            catch(Exception ex)
            {
                throw new ArgumentException($"Connected geometry could not resolve a current surface orientation: {ex.Message}",ex);
            }
        }
        else
        {
            var manualAzimuth=EawDataAccess.NullableNumber(da,azimuthIndex);
            var manualTilt=EawDataAccess.NullableNumber(da,tiltIndex);
            if(manualAzimuth.HasValue)azimuth=NormalizeAz(manualAzimuth.Value);
            if(manualTilt.HasValue)tilt=manualTilt.Value;
            if(!manualAzimuth.HasValue||!manualTilt.HasValue)orientationSource="MANUAL_INCOMPLETE";
        }

        if(tilt is { } t && (!double.IsFinite(t)||t<0||(normative?t>90:t>180)))
            throw new ArgumentOutOfRangeException("Tilt",normative?"AT normative surface tilt must be within 0..90°.":"EPW/ISO 52010 surface tilt must be within 0..180°.");

        var available=AvailableSeries(climate,normative,aggregation,azimuth.HasValue&&tilt.HasValue,datasetToken);
        var defaultSeries=DefaultSeries(aggregation);
        var requested=(EawDataAccess.Text(da,seriesIndex,defaultSeries)??defaultSeries).Trim().ToUpperInvariant();
        if(!available.Contains(requested,StringComparer.Ordinal))requested=defaultSeries;
        RefreshSeriesControl(available,requested,aggregation);

        IReadOnlyList<double> values;
        var missing=0;
        string aggregationMethod;
        if(normative)
        {
            var monthly=datasetToken=="REFERENCE"
                ? climate.ReferenceMonthlyAt2025 ?? throw new InvalidOperationException("Reference monthly climate payload missing.")
                : climate.SiteMonthlyAt2025 ?? throw new InvalidOperationException("Site monthly climate payload missing.");
            var monthlyValues=ReadMonthlySeries(monthly,datasetToken,requested,azimuth,tilt);
            values=aggregation=="ANNUAL"?AggregateNormativeAnnual(monthlyValues,requested):monthlyValues;
            aggregationMethod=aggregation=="ANNUAL"?AnnualMethod(requested):"Native monthly normative dataset; no temporal synthesis.";
        }
        else if(aggregation=="HOURLY")
        {
            var hourly=climate.HourlyDataset ?? throw new InvalidOperationException("Hourly climate payload missing.");
            values=ReadHourlySeries(hourly,requested,azimuth,tilt,out missing);
            aggregationMethod="Native EPW chronology; no temporal aggregation.";
        }
        else
        {
            var hourly=climate.HourlyDataset ?? throw new InvalidOperationException("Hourly climate payload missing.");
            var monthlyValues=ReadEpwMonthlySeries(hourly,requested,azimuth,tilt);
            if(aggregation=="MONTHLY")
            {
                values=monthlyValues;
                aggregationMethod=MonthlyMethod(requested);
            }
            else
            {
                var agg=HourlyAtMonthlyBridgeRuntime.AggregateMonthlyClimate(hourly);
                values=AggregateEpwAnnual(monthlyValues,requested,agg);
                aggregationMethod=AnnualMethod(requested);
            }
        }

        da.SetDataList(0,values);
        da.SetData(1,string.Join(Environment.NewLine,new[]{
            "Climate Reader",
            $"Mode: {climate.Mode}",
            $"Dataset: {datasetToken}",
            $"Native resolution: {climate.TemporalResolution.ToString().ToUpperInvariant()}",
            $"Selected aggregation: {aggregation}",
            $"Source samples: {climate.NativeCount}",
            $"Output values: {values.Count}",
            $"Series: {requested}",
            $"Unit: {SeriesUnit(requested,aggregation)}",
            $"Aggregation method: {aggregationMethod}",
            $"Orientation source: {orientationSource}",
            $"Azimuth: {(azimuth?.ToString("0.###")??"N/A")}°",
            $"Tilt: {(tilt?.ToString("0.###")??"N/A")}°",
            $"Geometry signature: {geometrySignature??"N/A"}",
            $"Missing samples represented as NaN: {missing}",
            "Synthetic monthly-to-hourly expansion: NO",
            $"Provenance: {climate.Provenance}"
        }));
    }

    private static IReadOnlyList<EawDynamicInputSpec> DesiredInputs(bool normative)=>normative
        ?new[]{ClimateInput,AggregationInput,SeriesInput,DatasetInput,GeometryInput,AzimuthInput,TiltInput}
        :new[]{ClimateInput,AggregationInput,SeriesInput,GeometryInput,AzimuthInput,TiltInput};

    private void ScheduleReaderControls(GH_Document document,bool normative,string aggregation)
    {
        var aggregationIndex=DynamicInputs.IndexOf(this,"Aggregation");
        if(aggregationIndex>=0)EawCanvasControlFactory.ScheduleValueList(document,this,aggregationIndex,"Aggregation",AggregationSpecs(normative,aggregation));
        var series=DynamicInputs.IndexOf(this,"Series");
        if(series>=0)
        {
            var initial=aggregation=="HOURLY"
                ?new[]{"DRY_BULB_TEMPERATURE","RELATIVE_HUMIDITY","GHI","DNI","DHI","WIND_SPEED","WIND_DIRECTION","ATMOSPHERIC_LONGWAVE","GROUND_REFLECTIVITY","DIRECT_HORIZONTAL","SURFACE_TOTAL_IRRADIANCE","SURFACE_DIRECT_IRRADIANCE","SURFACE_DIFFUSE_IRRADIANCE","SOLAR_ALTITUDE","SOLAR_AZIMUTH","INCIDENCE_ANGLE","GLOBAL_ILLUMINANCE"}
                :new[]{"OUTDOOR_TEMPERATURE","HORIZONTAL_GLOBAL_IRRADIATION","DAILY_TEMPERATURE_AMPLITUDE","MONTHLY_TEMPERATURE_AMPLITUDE","SURFACE_IRRADIATION"};
            EawCanvasControlFactory.ScheduleValueList(document,this,series,"Series",SeriesSpecs(initial,DefaultSeries(aggregation),aggregation));
        }
        var dataset=DynamicInputs.IndexOf(this,"Normative Dataset");
        if(normative&&dataset>=0)EawCanvasControlFactory.ScheduleValueList(document,this,dataset,"Normative Dataset",new[]{new EawValueListItemSpec("Site","\"SITE\"",true),new EawValueListItemSpec("Reference","\"REFERENCE\"",false)});
        var az=DynamicInputs.IndexOf(this,"Azimuth");
        var ti=DynamicInputs.IndexOf(this,"Tilt");
        if(az>=0)EawCanvasControlFactory.ScheduleNumberSlider(document,this,az,"Azimuth",0,360,180,1);
        if(ti>=0)EawCanvasControlFactory.ScheduleNumberSlider(document,this,ti,"Tilt",0,normative?90:180,90,1);
    }

    private static string[] AggregationValues(bool normative)=>normative?new[]{"MONTHLY","ANNUAL"}:new[]{"HOURLY","MONTHLY","ANNUAL"};
    private static string DefaultAggregation(bool normative)=>normative?"MONTHLY":"HOURLY";
    private static EawValueListItemSpec[] AggregationSpecs(bool normative,string selected)=>AggregationValues(normative).Select(x=>new EawValueListItemSpec(x switch{"HOURLY"=>"Hourly","MONTHLY"=>"Monthly","ANNUAL"=>"Annual",_=>x},$"\"{x}\"",string.Equals(x,selected,StringComparison.Ordinal))).ToArray();

    private bool HasStandardAggregationValueList(int inputIndex)
    {
        if(inputIndex<0||inputIndex>=Params.Input.Count)return false;
        var input=Params.Input[inputIndex];
        if(input.Sources.Count!=1)return false;
        var source=input.Sources[0];
        if(!string.Equals(source.GetType().FullName,"Grasshopper.Kernel.Special.GH_ValueList",StringComparison.Ordinal))return false;
        try
        {
            var name=source.GetType().GetProperty("Name")?.GetValue(source) as string;
            return string.Equals(name,"Aggregation",StringComparison.Ordinal);
        }
        catch{return false;}
    }

    private void RefreshAggregationControl(bool normative,string selected)
    {
        var signature=(normative?"AT":"EPW")+"|"+selected;
        if(string.Equals(_lastAggregationSignature,signature,StringComparison.Ordinal))return;
        _lastAggregationSignature=signature;
        var index=DynamicInputs.IndexOf(this,"Aggregation");
        EawCanvasControlFactory.ScheduleRefreshValueList(OnPingDocument(),this,index,"Aggregation",AggregationSpecs(normative,selected));
    }

    private void RefreshSeriesControl(IReadOnlyList<string> available,string selected,string aggregation)
    {
        var signature=aggregation+"|"+string.Join("|",available)+"|SELECTED="+selected;
        if(string.Equals(_lastSeriesSignature,signature,StringComparison.Ordinal))return;
        _lastSeriesSignature=signature;
        var index=DynamicInputs.IndexOf(this,"Series");
        EawCanvasControlFactory.ScheduleRefreshValueList(OnPingDocument(),this,index,"Series",SeriesSpecs(available,selected,aggregation));
    }

    private static EawValueListItemSpec[] SeriesSpecs(IEnumerable<string> values,string selected,string aggregation)=>values
        .Select(x=>new EawValueListItemSpec(SeriesLabel(x,aggregation),"\""+x+"\"",string.Equals(x,selected,StringComparison.Ordinal))).ToArray();

    private static string SeriesLabel(string x,string aggregation)=>x switch
    {
        "OUTDOOR_TEMPERATURE"=>"Outdoor temperature [°C]",
        "HORIZONTAL_GLOBAL_IRRADIATION"=>aggregation=="ANNUAL"?"Horizontal global irradiation [kWh/m²·year]":"Horizontal global irradiation [kWh/m²·month]",
        "DAILY_TEMPERATURE_AMPLITUDE"=>"Daily temperature amplitude [K]",
        "MONTHLY_TEMPERATURE_AMPLITUDE"=>aggregation=="ANNUAL"?"Temperature amplitude [K]":"Monthly temperature amplitude [K]",
        "SURFACE_IRRADIATION"=>aggregation=="ANNUAL"?"Surface irradiation [kWh/m²·year]":"Surface irradiation [kWh/m²·month]",
        "DRY_BULB_TEMPERATURE"=>"Dry-bulb temperature [°C]",
        "RELATIVE_HUMIDITY"=>"Relative humidity [-]",
        "GHI"=>"Global horizontal irradiance [W/m²]",
        "DNI"=>"Direct normal irradiance [W/m²]",
        "DHI"=>"Diffuse horizontal irradiance [W/m²]",
        "WIND_SPEED"=>"Wind speed [m/s]",
        "WIND_DIRECTION"=>"Wind direction [° from North]",
        "ATMOSPHERIC_LONGWAVE"=>"Atmospheric long-wave irradiance [W/m²]",
        "GROUND_REFLECTIVITY"=>"Ground solar reflectivity [-]",
        "DIRECT_HORIZONTAL"=>"Direct horizontal irradiance [W/m²]",
        "SURFACE_TOTAL_IRRADIANCE"=>"Surface total irradiance [W/m²]",
        "SURFACE_DIRECT_IRRADIANCE"=>"Surface direct irradiance [W/m²]",
        "SURFACE_DIFFUSE_IRRADIANCE"=>"Surface diffuse irradiance [W/m²]",
        "SOLAR_ALTITUDE"=>"Solar altitude [°]",
        "SOLAR_AZIMUTH"=>"Solar azimuth [°]",
        "INCIDENCE_ANGLE"=>"Incidence angle [°]",
        "GLOBAL_ILLUMINANCE"=>"Global illuminance [lx]",
        _=>x
    };

    private static string SeriesUnit(string series,string aggregation)=>series switch
    {
        "OUTDOOR_TEMPERATURE" or "DRY_BULB_TEMPERATURE"=>"°C",
        "HORIZONTAL_GLOBAL_IRRADIATION" or "SURFACE_IRRADIATION"=>aggregation=="ANNUAL"?"kWh/m²·year":"kWh/m²·month",
        "DAILY_TEMPERATURE_AMPLITUDE" or "MONTHLY_TEMPERATURE_AMPLITUDE"=>"K",
        "RELATIVE_HUMIDITY" or "GROUND_REFLECTIVITY"=>"-",
        "GHI" or "DNI" or "DHI" or "DIRECT_HORIZONTAL" or "ATMOSPHERIC_LONGWAVE" or "SURFACE_TOTAL_IRRADIANCE" or "SURFACE_DIRECT_IRRADIANCE" or "SURFACE_DIFFUSE_IRRADIANCE"=>"W/m²",
        "WIND_SPEED"=>"m/s",
        "WIND_DIRECTION" or "SOLAR_ALTITUDE" or "SOLAR_AZIMUTH" or "INCIDENCE_ANGLE"=>"°",
        "GLOBAL_ILLUMINANCE"=>"lx",
        _=>"-"
    };

    private static string DefaultSeries(string aggregation)=>aggregation=="HOURLY"?"DRY_BULB_TEMPERATURE":"OUTDOOR_TEMPERATURE";

    private static IReadOnlyList<string> AvailableSeries(EawClimateContextDefinition climate,bool normative,string aggregation,bool hasOrientation,string datasetToken)
    {
        if(aggregation!="HOURLY")
        {
            if(normative)
            {
                var selected=datasetToken=="REFERENCE"?climate.ReferenceMonthlyAt2025:climate.SiteMonthlyAt2025;
                var result=new List<string>{"OUTDOOR_TEMPERATURE","HORIZONTAL_GLOBAL_IRRADIATION"};
                if(selected?.MonthlyDailyTemperatureAmplitudeKelvin is not null)result.Add("DAILY_TEMPERATURE_AMPLITUDE");
                if(selected?.MonthlyTemperatureAmplitudeKelvin is not null)result.Add("MONTHLY_TEMPERATURE_AMPLITUDE");
                if(hasOrientation)result.Add("SURFACE_IRRADIATION");
                return result;
            }
            var r=new List<string>{"OUTDOOR_TEMPERATURE","HORIZONTAL_GLOBAL_IRRADIATION","DAILY_TEMPERATURE_AMPLITUDE","MONTHLY_TEMPERATURE_AMPLITUDE"};
            if(hasOrientation)r.Add("SURFACE_IRRADIATION");
            return r;
        }
        if(normative)throw new InvalidOperationException("HOURLY aggregation is unavailable for native monthly AT_NORMATIVE climate.");
        var h=climate.HourlyDataset??throw new InvalidOperationException("Hourly climate payload missing.");
        var hourlySeries=new List<string>{"DRY_BULB_TEMPERATURE"};
        AddIf(hourlySeries,"RELATIVE_HUMIDITY",h.Samples.Any(x=>x.RelativeHumidityFraction.HasValue));
        AddIf(hourlySeries,"GHI",h.Samples.Any(x=>x.GlobalHorizontalIrradianceWm2.HasValue));
        AddIf(hourlySeries,"DNI",h.Samples.Any(x=>x.DirectNormalIrradianceWm2.HasValue));
        AddIf(hourlySeries,"DHI",h.Samples.Any(x=>x.DiffuseHorizontalIrradianceWm2.HasValue));
        AddIf(hourlySeries,"WIND_SPEED",h.Samples.Any(x=>x.WindSpeedMs.HasValue));
        AddIf(hourlySeries,"WIND_DIRECTION",h.Samples.Any(x=>x.WindDirectionDegFromNorth.HasValue));
        AddIf(hourlySeries,"ATMOSPHERIC_LONGWAVE",h.Samples.Any(x=>x.AtmosphericLongWaveIrradianceWm2.HasValue));
        AddIf(hourlySeries,"GROUND_REFLECTIVITY",h.Samples.Any(x=>x.GroundSolarReflectivity.HasValue));
        AddIf(hourlySeries,"DIRECT_HORIZONTAL",h.Samples.Any(x=>x.DirectHorizontalIrradianceWm2.HasValue));
        if(hasOrientation)hourlySeries.AddRange(new[]{"SURFACE_TOTAL_IRRADIANCE","SURFACE_DIRECT_IRRADIANCE","SURFACE_DIFFUSE_IRRADIANCE","SOLAR_ALTITUDE","SOLAR_AZIMUTH","INCIDENCE_ANGLE","GLOBAL_ILLUMINANCE"});
        return hourlySeries;
    }

    private static void AddIf(List<string> list,string value,bool condition){if(condition)list.Add(value);}

    private static IReadOnlyList<double> ReadMonthlySeries(ClimateResult climate,string dataset,string series,double? azimuth,double? tilt)=>series switch
    {
        "OUTDOOR_TEMPERATURE"=>climate.MonthlyOutdoorTemperatureCelsius.ToArray(),
        "HORIZONTAL_GLOBAL_IRRADIATION"=>climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre.ToArray(),
        "DAILY_TEMPERATURE_AMPLITUDE"=>climate.MonthlyDailyTemperatureAmplitudeKelvin?.ToArray()??throw new InvalidOperationException("Daily temperature amplitude is unavailable in this normative dataset."),
        "MONTHLY_TEMPERATURE_AMPLITUDE"=>climate.MonthlyTemperatureAmplitudeKelvin?.ToArray()??throw new InvalidOperationException("Monthly temperature amplitude is unavailable in this normative dataset."),
        "SURFACE_IRRADIATION"=>ReadMonthlySurface(climate,dataset,azimuth,tilt),
        _=>throw new ArgumentException($"Series '{series}' is not available for AT_NORMATIVE Climate.")
    };

    private static IReadOnlyList<double> ReadMonthlySurface(ClimateResult climate,string dataset,double? azimuth,double? tilt)
    {
        if(!azimuth.HasValue||!tilt.HasValue)throw new InvalidOperationException("Surface irradiation requires Geometry or complete Azimuth/Tilt.");
        var orientation=new SurfaceOrientation(new ElementId("CLIMATE_READER"),azimuth.Value,tilt.Value);
        var result=dataset=="REFERENCE"
            ?At2025SurfaceIrradiationCalculator.CalculateReference(orientation,AtRepository.ReferenceClimate)
            :At2025SurfaceIrradiationCalculator.CalculateSite(orientation,climate.Location.ElevationMetres??throw new InvalidOperationException("AT site elevation missing."),climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre,AtRepository.TranspositionFactors);
        return result.MonthlyIrradiationKWhPerSquareMetre.ToArray();
    }

    private static IReadOnlyList<double> ReadEpwMonthlySeries(EpbClimateDataset climate,string series,double? azimuth,double? tilt)
    {
        var aggregate=HourlyAtMonthlyBridgeRuntime.AggregateMonthlyClimate(climate);
        return series switch
        {
            "OUTDOOR_TEMPERATURE"=>aggregate.OutdoorTemperatureCelsius,
            "HORIZONTAL_GLOBAL_IRRADIATION"=>aggregate.HorizontalGlobalIrradiationKWhPerSquareMetre,
            "DAILY_TEMPERATURE_AMPLITUDE"=>aggregate.DailyTemperatureAmplitudeKelvin,
            "MONTHLY_TEMPERATURE_AMPLITUDE"=>aggregate.MonthlyTemperatureAmplitudeKelvin,
            "SURFACE_IRRADIATION"=>azimuth.HasValue&&tilt.HasValue
                ?HourlyAtMonthlyBridgeRuntime.AggregateMonthlySurfaceIrradiation(climate,azimuth.Value,tilt.Value)
                :throw new InvalidOperationException("Surface irradiation requires Geometry or complete Azimuth/Tilt."),
            _=>throw new ArgumentException($"Series '{series}' is not available for MONTHLY EPW aggregation.")
        };
    }

    private static IReadOnlyList<double> AggregateNormativeAnnual(IReadOnlyList<double> monthly,string series)
    {
        if(monthly.Count!=12)throw new InvalidOperationException("Annual aggregation of normative climate requires 12 monthly values.");
        if(IsIrradiationSeries(series))return new[]{monthly.Sum()};
        var weights=NormativeMonthDays.Select(x=>(double)x).ToArray();
        return new[]{WeightedMean(monthly,weights)};
    }

    private static IReadOnlyList<double> AggregateEpwAnnual(IReadOnlyList<double> monthly,string series,HourlyAtMonthlyBridgeRuntime.MonthlyClimateAggregation aggregate)
    {
        if(monthly.Count!=12)throw new InvalidOperationException("Annual EPW aggregation requires 12 monthly values.");
        if(IsIrradiationSeries(series))return new[]{monthly.Sum()};
        var weights=series=="DAILY_TEMPERATURE_AMPLITUDE"
            ?aggregate.MonthDayCounts.Select(x=>(double)Math.Max(1,x)).ToArray()
            :aggregate.MonthHours.ToArray();
        return new[]{WeightedMean(monthly,weights)};
    }

    private static bool IsIrradiationSeries(string series)=>series is "HORIZONTAL_GLOBAL_IRRADIATION" or "SURFACE_IRRADIATION";
    private static double WeightedMean(IReadOnlyList<double> values,IReadOnlyList<double> weights)
    {
        if(values.Count!=weights.Count||values.Count==0)throw new ArgumentException("Weighted mean requires equally sized non-empty value and weight arrays.");
        double numerator=0,denominator=0;
        for(var i=0;i<values.Count;i++){if(!double.IsFinite(values[i])||!double.IsFinite(weights[i])||weights[i]<=0)continue;numerator+=values[i]*weights[i];denominator+=weights[i];}
        return denominator>0?numerator/denominator:double.NaN;
    }

    private static string MonthlyMethod(string series)=>series switch
    {
        "OUTDOOR_TEMPERATURE"=>"EPW calculation bridge: duration-weighted monthly mean dry-bulb temperature.",
        "HORIZONTAL_GLOBAL_IRRADIATION"=>"EPW calculation bridge: positive GHI integrated over each calendar month to kWh/m².",
        "DAILY_TEMPERATURE_AMPLITUDE"=>"EPW calculation bridge: mean daily half-range within each calendar month.",
        "MONTHLY_TEMPERATURE_AMPLITUDE"=>"EPW calculation bridge: half of monthly dry-bulb maximum minus minimum.",
        "SURFACE_IRRADIATION"=>"EPW calculation bridge: ISO 52010 hourly incident irradiance integrated over each calendar month to kWh/m².",
        _=>"EPW monthly aggregation."
    };
    private static string AnnualMethod(string series)=>IsIrradiationSeries(series)
        ?"Annual sum of the twelve calculation-aligned monthly irradiation values."
        :"Annual duration-weighted mean of the twelve monthly values (daily-amplitude series is weighted by represented days).";

    private static IReadOnlyList<double> ReadHourlySeries(EpbClimateDataset climate,string series,double? azimuth,double? tilt,out int missing)
    {
        missing=0;
        if(series=="DRY_BULB_TEMPERATURE")return climate.Samples.Select(x=>x.DryBulbTemperatureC).ToArray();
        if(series is "SURFACE_TOTAL_IRRADIANCE" or "SURFACE_DIRECT_IRRADIANCE" or "SURFACE_DIFFUSE_IRRADIANCE" or "SOLAR_ALTITUDE" or "SOLAR_AZIMUTH" or "INCIDENCE_ANGLE" or "GLOBAL_ILLUMINANCE")
        {
            if(!azimuth.HasValue||!tilt.HasValue)throw new InvalidOperationException($"{series} requires Geometry or complete Azimuth/Tilt.");
            var solar=Iso52010Calculator.Calculate(climate,EpbSolarSurfaceOrientation.FromNorthClockwise(tilt.Value,azimuth.Value),Iso52010ChoiceSet.AnnexBDefault);
            return series switch
            {
                "SURFACE_TOTAL_IRRADIANCE"=>solar.Hourly.Select(x=>x.ShadedTotalIrradianceWm2).ToArray(),
                "SURFACE_DIRECT_IRRADIANCE"=>solar.Hourly.Select(x=>x.TotalDirectIrradianceWm2*x.DirectShadingFactor).ToArray(),
                "SURFACE_DIFFUSE_IRRADIANCE"=>solar.Hourly.Select(x=>x.TotalDiffuseIrradianceWm2).ToArray(),
                "SOLAR_ALTITUDE"=>solar.Hourly.Select(x=>x.SolarPosition.SolarAltitudeDeg).ToArray(),
                "SOLAR_AZIMUTH"=>solar.Hourly.Select(x=>x.SolarPosition.SolarAzimuthDeg??double.NaN).ToArray(),
                "INCIDENCE_ANGLE"=>solar.Hourly.Select(x=>x.SolarPosition.IncidenceAngleDeg).ToArray(),
                "GLOBAL_ILLUMINANCE"=>solar.Hourly.Select(x=>x.GlobalIlluminanceLux).ToArray(),
                _=>throw new InvalidOperationException("Unreachable Climate Reader series branch.")
            };
        }
        double? Pick(EpbWeatherSample x)=>series switch
        {
            "RELATIVE_HUMIDITY"=>x.RelativeHumidityFraction,
            "GHI"=>x.GlobalHorizontalIrradianceWm2,
            "DNI"=>x.DirectNormalIrradianceWm2,
            "DHI"=>x.DiffuseHorizontalIrradianceWm2,
            "WIND_SPEED"=>x.WindSpeedMs,
            "WIND_DIRECTION"=>x.WindDirectionDegFromNorth,
            "ATMOSPHERIC_LONGWAVE"=>x.AtmosphericLongWaveIrradianceWm2,
            "GROUND_REFLECTIVITY"=>x.GroundSolarReflectivity,
            "DIRECT_HORIZONTAL"=>x.DirectHorizontalIrradianceWm2,
            _=>throw new ArgumentException($"Series '{series}' is not available for HOURLY_EPW Climate.")
        };
        var values=new double[climate.Samples.Count];
        for(var i=0;i<values.Length;i++){var value=Pick(climate.Samples[i]);if(value.HasValue)values[i]=value.Value;else{values[i]=double.NaN;missing++;}}
        return values;
    }

    private static double NormalizeAz(double x){if(!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));x%=360;if(x<0)x+=360;return x>=360?0:x;}
    private static object? Unwrap(object? v)=>v is IGH_Goo g?g.ScriptVariable():v;
    private static void Add(GH_InputParamManager p,EawDynamicInputSpec s){var i=s.Kind switch{EawDynamicInputKind.Text=>p.AddTextParameter(s.Name,s.NickName,s.Description,s.Access),EawDynamicInputKind.Number=>p.AddNumberParameter(s.Name,s.NickName,s.Description,s.Access),EawDynamicInputKind.Integer=>p.AddIntegerParameter(s.Name,s.NickName,s.Description,s.Access),_=>p.AddGenericParameter(s.Name,s.NickName,s.Description,s.Access)};p[i].Optional=s.Optional;}
}


public abstract class FixedShadingElementComponent : GH_Component
{
    protected FixedShadingElementComponent(string name,string nick,string desc):base(name,nick,desc,"EAW","03 Building Physics"){}
    protected static void ValidatePositive(double x,string name,bool allowZero=false){if(!double.IsFinite(x)||(allowZero?x<0:x<=0))throw new ArgumentOutOfRangeException(name);}
    protected static EawFixedShadingElementData Make(EawFixedShadingElementKind kind,string side,double? projection,double? offset,double? ext1,double? ext2,double? width,double? height,string source)
    {
        var seed=new{kind,side,projection,offset,ext1,ext2,width,height,source};
        return new EawFixedShadingElementData("SHADE-"+EawFingerprint.Short(seed),kind,side,projection,offset,ext1,ext2,width,height,EawFingerprint.Of(seed),source,new ShadingPreviewDescriptor(kind.ToString(),side,projection,offset,ext1,ext2,width,height));
    }
}

public sealed record ShadingPreviewDescriptor(string Kind,string Side,double? ProjectionMetres,double? OffsetMetres,double? Extension1Metres,double? Extension2Metres,double? WidthMetres,double? HeightMetres);

public sealed class OverhangComponent : FixedShadingElementComponent
{
    public OverhangComponent():base("Overhang","Overhang","Physical overhang authoring in the window-local frame. Calculation-factor conversion remains source-gated until the normative geometry mapping is available."){}
    public override Guid ComponentGuid=>new("43D99475-B10F-50C6-8C86-A4849E478245"); public override GH_Exposure Exposure=>GH_Exposure.primary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddNumberParameter("Depth","Depth","Projection depth [m].",GH_ParamAccess.item);p.AddNumberParameter("Vertical Offset","Offset","Offset above window [m].",GH_ParamAccess.item);p.AddNumberParameter("Left Extension","Left","Extension beyond left jamb [m].",GH_ParamAccess.item);p.AddNumberParameter("Right Extension","Right","Extension beyond right jamb [m].",GH_ParamAccess.item);p[1].Optional=p[2].Optional=p[3].Optional=true;}
    public override void AddedToDocument(GH_Document d){base.AddedToDocument(d);EawCanvasControlFactory.ScheduleNumberSlider(d,this,0,"Depth",0.05,5,1.0,2);EawCanvasControlFactory.ScheduleNumberSlider(d,this,1,"Vertical Offset",0,3,0.5,2);EawCanvasControlFactory.ScheduleNumberSlider(d,this,2,"Left Extension",0,3,0,2);EawCanvasControlFactory.ScheduleNumberSlider(d,this,3,"Right Extension",0,3,0,2);}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Shading Element","Element","Typed physical overhang.",GH_ParamAccess.item);p.AddGenericParameter("Preview Surface","Preview","Portable preview descriptor; Window Override places the same dimensions on selected analytical windows.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var dep=EawDataAccess.Number(da,0,1.0);var off=EawDataAccess.Number(da,1,0.5);var l=EawDataAccess.Number(da,2,0);var r=EawDataAccess.Number(da,3,0);ValidatePositive(dep,"Depth");ValidatePositive(off,"Offset",true);ValidatePositive(l,"Left",true);ValidatePositive(r,"Right",true);var e=Make(EawFixedShadingElementKind.Overhang,"CENTER",dep,off,l,r,null,null,"PROJECT_PHYSICAL_GEOMETRY");da.SetData(0,e);da.SetData(1,e.PreviewGeometry);}
}

public sealed class SideFinComponent : FixedShadingElementComponent
{
    public SideFinComponent():base("Side Fin","Side Fin","Physical side-fin authoring in the window-local frame."){}
    public override Guid ComponentGuid=>new("9F0E2905-B732-5502-95DD-51A064FFAC9B"); public override GH_Exposure Exposure=>GH_Exposure.primary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddTextParameter("Side","Side","LEFT, RIGHT or LEFT+RIGHT.",GH_ParamAccess.item);p.AddNumberParameter("Depth","Depth","Projection [m].",GH_ParamAccess.item);p.AddNumberParameter("Horizontal Offset","Offset","Offset from jamb [m].",GH_ParamAccess.item);p.AddNumberParameter("Top Extension","Top","Extension above window [m].",GH_ParamAccess.item);p.AddNumberParameter("Bottom Extension","Bottom","Extension below window [m].",GH_ParamAccess.item);for(var i=2;i<5;i++)p[i].Optional=true;}
    public override void AddedToDocument(GH_Document d){base.AddedToDocument(d);EawCanvasControlFactory.ScheduleValueList(d,this,0,"Side",new[]{new EawValueListItemSpec("Left","\"LEFT\"",true),new EawValueListItemSpec("Right","\"RIGHT\"",false),new EawValueListItemSpec("Left + Right","\"LEFT+RIGHT\"",false)});EawCanvasControlFactory.ScheduleNumberSlider(d,this,1,"Depth",0.05,5,1.0,2);EawCanvasControlFactory.ScheduleNumberSlider(d,this,2,"Horizontal Offset",0,3,0.5,2);EawCanvasControlFactory.ScheduleNumberSlider(d,this,3,"Top Extension",0,3,0,2);EawCanvasControlFactory.ScheduleNumberSlider(d,this,4,"Bottom Extension",0,3,0,2);}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Shading Element","Element","Typed physical side fin.",GH_ParamAccess.item);p.AddGenericParameter("Preview Surface","Preview","Preview descriptor.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var side=EawDataAccess.Text(da,0,"LEFT").Trim().ToUpperInvariant();if(side is not("LEFT" or "RIGHT" or "LEFT+RIGHT" or "BOTH"))throw new ArgumentException("Side must be LEFT, RIGHT or LEFT+RIGHT.");if(side=="BOTH")side="LEFT+RIGHT";var dep=EawDataAccess.Number(da,1,1.0);var off=EawDataAccess.Number(da,2,0.5);var t=EawDataAccess.Number(da,3,0);var b=EawDataAccess.Number(da,4,0);ValidatePositive(dep,"Depth");ValidatePositive(off,"Offset",true);ValidatePositive(t,"Top",true);ValidatePositive(b,"Bottom",true);var e=Make(EawFixedShadingElementKind.SideFin,side,dep,off,t,b,null,null,"PROJECT_PHYSICAL_GEOMETRY");da.SetData(0,e);da.SetData(1,e.PreviewGeometry);}
}

public sealed class ShadingObstacleComponent : FixedShadingElementComponent
{
    public ShadingObstacleComponent():base("Shading Obstacle","Obstacle","Parametric external shading obstacle described by physical dimensions."){}
    public override Guid ComponentGuid=>new("1C91A1B2-BD7C-5EFA-98A8-A02DCFC53B18"); public override GH_Exposure Exposure=>GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddNumberParameter("Distance","Distance","Horizontal distance from window plane [m].",GH_ParamAccess.item);p.AddNumberParameter("Bottom Offset","Bottom","Bottom elevation relative to window origin [m].",GH_ParamAccess.item);p.AddNumberParameter("Width","Width","Obstacle width [m].",GH_ParamAccess.item);p.AddNumberParameter("Height","Height","Obstacle height [m].",GH_ParamAccess.item);p.AddNumberParameter("Horizontal Offset","Offset","Horizontal offset from window centre [m].",GH_ParamAccess.item);p[1].Optional=p[4].Optional=true;}
    public override void AddedToDocument(GH_Document d){base.AddedToDocument(d);EawCanvasControlFactory.ScheduleNumberSlider(d,this,0,"Distance",0.05,20,2.0,2);EawCanvasControlFactory.ScheduleNumberSlider(d,this,1,"Bottom Offset",-5,10,0,2);EawCanvasControlFactory.ScheduleNumberSlider(d,this,2,"Width",0.05,20,2.0,2);EawCanvasControlFactory.ScheduleNumberSlider(d,this,3,"Height",0.05,20,2.0,2);EawCanvasControlFactory.ScheduleNumberSlider(d,this,4,"Horizontal Offset",-10,10,0,2);}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Shading Element","Element","Typed physical obstacle.",GH_ParamAccess.item);p.AddGenericParameter("Preview Surface","Preview","Preview descriptor; Window Override places it in each selected window-local frame.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var dist=EawDataAccess.Number(da,0,2);var bottom=EawDataAccess.Number(da,1,0);var w=EawDataAccess.Number(da,2,2);var h=EawDataAccess.Number(da,3,2);var off=EawDataAccess.Number(da,4,0);ValidatePositive(dist,"Distance");ValidatePositive(w,"Width");ValidatePositive(h,"Height");var e=Make(EawFixedShadingElementKind.Obstacle,"CENTER",dist,bottom,off,null,w,h,"PROJECT_PHYSICAL_GEOMETRY");da.SetData(0,e);da.SetData(1,e.PreviewGeometry);}
}

public sealed class ShadingGeometryComponent : GH_Component
{
    public ShadingGeometryComponent():base("Shading Geometry","Shading Geometry","Wraps explicit Rhino/project geometry as a physical fixed-shading element. No shading factor is invented from geometry alone.","EAW","03 Building Physics"){}
    public override Guid ComponentGuid=>new("691F85A9-B746-5270-87C6-3AAB5F06C31F"); public override GH_Exposure Exposure=>GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Geometry","Geometry","Shading geometry.",GH_ParamAccess.item);}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Shading Element","Element","Typed geometry shading element.",GH_ParamAccess.item);p.AddGenericParameter("Preview Geometry","Preview","Same source geometry used for preview/provenance.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var g=EawDataAccess.Object(da,0)??throw new ArgumentException("Geometry is required.");var raw=g is IGH_Goo goo?goo.ScriptVariable():g;var sig=EawFingerprint.Of(raw?.ToString()??raw?.GetType().FullName??"geometry");var e=new EawFixedShadingElementData("SHADE-"+EawFingerprint.Short(sig),EawFixedShadingElementKind.Geometry,"N/A",null,null,null,null,null,null,sig,"PROJECT_RHINO_GEOMETRY",raw);da.SetData(0,e);da.SetData(1,raw);}
}

public sealed class FixedShadingComponent : GH_Component
{
    public FixedShadingComponent():base("Fixed Shading","Fixed Shading","Collects physical Overhang/Side Fin/Obstacle/Shading Geometry elements. Factors are resolved per assigned opening through ÖNORM B 8110-6-1 Tables 12–14.","EAW","03 Building Physics"){}
    public override Guid ComponentGuid=>new("E1563752-036D-5A71-AB96-C6EAC29C0F7A"); public override GH_Exposure Exposure=>GH_Exposure.primary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Elements","Elements","FixedShadingElement list.",GH_ParamAccess.list);}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Fixed Shading","Shading","Typed fixed shading collector.",GH_ParamAccess.item);p.AddGenericParameter("Preview","Preview","All preview geometries/descriptors.",GH_ParamAccess.list);p.AddTextParameter("Report","Report","Physical-element and normative-factor status.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var elems=EawDataAccess.ObjectList(da,0).Select(Unwrap).OfType<EawFixedShadingElementData>().ToArray();var data=new EawFixedShadingData("PHYSICAL_GEOMETRY",0,0,0,1,1){PhysicalElements=elems,NormativeFactorResolutionReady=false,FactorResolutionStatus="RESOLVE_PER_OPENING_B8110_TABLE12_14"};var v=new EawFixedShading($"Physical fixed shading: {elems.Length} element(s); factors resolve per opening at Construction Assignment",EawFingerprint.Of(data),false){Data=data};da.SetData(0,v);da.SetDataList(1,elems.Select(x=>x.PreviewGeometry).Where(x=>x is not null));da.SetData(2,$"Fixed Shading\nElements: {elems.Length}\nPreview: same physical authoring data\nFactor route: opening geometry -> obstruction angles -> ÖNORM B 8110-6-1 Tables 12-14 -> Fs,h/Fs,c\nResolution owner: Construction Assignment / OpeningId.");}
    private static object? Unwrap(object? v)=>v is IGH_Goo g?g.ScriptVariable():v;
}

public sealed class SolarProtectionOverrideComponent : GH_Component
{
    public SolarProtectionOverrideComponent():base("Solar Protection Override","Solar Override","Advanced complete solar/visible/IR protection properties for manufacturer/product/research data.","EAW","03 Building Physics"){}
    public override Guid ComponentGuid=>new("87FDC34A-6DDA-50EF-9A90-A278E0C41636"); public override GH_Exposure Exposure=>GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddTextParameter("Position","Position","EXTERNAL, INTERNAL or BETWEEN_GLAZING.",GH_ParamAccess.item);foreach(var x in new[]{"Tau e front","Tau e back","Rho e front","Rho e back","Tau v front","Tau v back","Rho v front","Rho v back","Tau thermal","Emissivity front","Emissivity back","Declared gTot"}){var i=p.AddNumberParameter(x,x,"Optional coefficient [0..1]. Supply all optical/IR coefficients for EN ISO 52022 calculation, or only Declared gTot for a thermal-only declared product value.",GH_ParamAccess.item);p[i].Optional=true;}}
    public override void AddedToDocument(GH_Document d){base.AddedToDocument(d);EawCanvasControlFactory.ScheduleValueList(d,this,0,"Position",new[]{new EawValueListItemSpec("External","\"EXTERNAL\"",true),new EawValueListItemSpec("Internal","\"INTERNAL\"",false),new EawValueListItemSpec("Between glazing","\"BETWEEN_GLAZING\"",false)});}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Solar Protection Override","Override","Typed declared gTot and/or complete optical/IR product state.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var pos=EawDataAccess.Text(da,0,"EXTERNAL").Trim().ToUpperInvariant() switch{"EXTERNAL"=>EpbSolarProtectionPosition.External,"INTERNAL"=>EpbSolarProtectionPosition.Internal,"BETWEEN_GLAZING"=>EpbSolarProtectionPosition.BetweenGlazing,_=>throw new ArgumentException("Unknown Position.")};var a=Enumerable.Range(1,11).Select(i=>EawDataAccess.NullableNumber(da,i)).ToArray();var gt=EawDataAccess.NullableNumber(da,12);if(gt is { } g && (g<0||g>1||!double.IsFinite(g)))throw new ArgumentException("Declared gTot must be within [0,1].");var any=a.Any(x=>x.HasValue);var complete=a.All(x=>x.HasValue);if(any&&!complete)throw new ArgumentException("Solar Protection Override optical route is partial. Supply all 11 optical/IR coefficients, or leave all of them empty and provide Declared gTot only.");if(complete){var v=a.Select(x=>x!.Value).ToArray();if(v.Any(x=>!double.IsFinite(x)||x<0||x>1))throw new ArgumentException("All optical/IR coefficients must be within [0,1].");Check(v[0],v[2],"front solar");Check(v[1],v[3],"back solar");Check(v[4],v[6],"front visible");Check(v[5],v[7],"back visible");if(v[8]+v[9]>1+1e-12||v[8]+v[10]>1+1e-12)throw new ArgumentException("Thermal transmittance + emissivity must be <= 1 on each side.");}if(!complete&&!gt.HasValue)throw new ArgumentException("Solar Protection Override requires either Declared gTot or a complete 11-value optical/IR state.");da.SetData(0,new EawSolarProtectionOverrideDefinition(pos,a[0],a[1],a[2],a[3],a[4],a[5],a[6],a[7],a[8],a[9],a[10],gt));}
    private static void Check(double t,double r,string n){if(t+r>1+1e-12)throw new ArgumentException($"{n}: τ + ρ must be <= 1.");}
}

public sealed class SolarProtectionComponent : GH_Component
{
    private static readonly string[] Types={
        "NONE",
        "INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3",
        "INTERNAL_SLAT_CLASS1_TEXTILE_CLASS2_OR_FILM_TV_6_18",
        "INTERNAL_ALUMINIZED_TEXTILE",
        "EXTERNAL_BLIND",
        "EXTERNAL_SHUTTER",
        "EXTERNAL_AWNING_ALUMINIZED_LE5",
        "EXTERNAL_AWNING_UNCOATED_LE5",
        "EXTERNAL_AWNING_PERFORATION_LT15",
        "EXTERNAL_AWNING_ACRYLIC_DENSE",
        "BETWEEN_GLAZING",
        "CUSTOM"};

    public SolarProtectionComponent():base(
        "Solar Protection","Solar Protection",
        "Preset-first solar protection. Monthly Control owns B 8110 monthly activation; Hourly Control provides direct simplified ISO-reference switching without requiring ISO 52016-3. Explicit Stage-E / ISO 52016-3 control supersedes the simplified hourly owner. External B 8110 presets use Reflection Class + assigned window U-value.",
        "EAW","03 Building Physics"){}
    public override Guid ComponentGuid=>new("AA460589-658B-518D-8F12-7D584EBFBFEA"); public override GH_Exposure Exposure=>GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Type","Type","Source-backed preset or CUSTOM. The preset owns its active configuration; no external closure-state authoring is required.",GH_ParamAccess.item);
        p.AddTextParameter("Monthly Control","Monthly","NONE, MANUAL (reactive), PRECAUTIONARY_MANUAL or AUTOMATIC. AUTOMATIC is the normal B 8110 monthly control and is the default for active protection.",GH_ParamAccess.item);
        p.AddGenericParameter("Override","Override","Optional complete optical/IR state or declared gTot. Required for CUSTOM and for BETWEEN_GLAZING unless product data are otherwise available.",GH_ParamAccess.item);
        p.AddIntegerParameter("Reflection Class","Reflection","External Table 19/20 product property: 1 very light, 2 light, 3 dark, 4 very dark. Shown only for external presets.",GH_ParamAccess.item);
        // Compatibility socket retained so existing GH documents deserialize without parameter-index drift.
        // It stays hidden and is never a normal authoring control.
        p.AddTextParameter("Deprecated Compatibility State","Deprecated","Deprecated serialized compatibility input. Ignored by ordinary presets. Use Override for product/optical data.",GH_ParamAccess.item);
        p.AddTextParameter("Hourly Control","Hourly","OFF, ISO_REFERENCE_IRRADIANCE, or ISO_REFERENCE_IRRADIANCE_TEMPERATURE. Direct simplified hourly switching; explicit ISO 52016-3 Adaptive Control supersedes it.",GH_ParamAccess.item);
        for(var i=0;i<6;i++)p[i].Optional=true;
    }

    internal static EawValueListItemSpec[] ProtectionTypeItems(string selectedType)
    {
        var selected=NormalizeType(selectedType);
        return Types.Select(x=>new EawValueListItemSpec(H(x),"\""+x+"\"",string.Equals(x,selected,StringComparison.Ordinal))).ToArray();
    }

    internal static EawValueListItemSpec[] MonthlyControlItems(string selectedControl)
    {
        var selected=(selectedControl??string.Empty).Trim().ToUpperInvariant();
        return new[]{
            new EawValueListItemSpec("Automatic","\"AUTOMATIC\"",selected=="AUTOMATIC"),
            new EawValueListItemSpec("Manual · reactive","\"MANUAL\"",selected=="MANUAL"),
            new EawValueListItemSpec("Manual · precautionary","\"PRECAUTIONARY_MANUAL\"",selected=="PRECAUTIONARY_MANUAL"),
            new EawValueListItemSpec("None","\"NONE\"",selected is "NONE" or "OFF")};
    }

    internal static EawValueListItemSpec[] HourlyControlItems(string selectedControl)
    {
        var selected=(selectedControl??string.Empty).Trim().ToUpperInvariant();
        return new[]{
            new EawValueListItemSpec("Irradiance · ISO reference 10/15 klux","\"ISO_REFERENCE_IRRADIANCE\"",selected=="ISO_REFERENCE_IRRADIANCE"),
            new EawValueListItemSpec("Irradiance + temperature · ISO reference","\"ISO_REFERENCE_IRRADIANCE_TEMPERATURE\"",selected=="ISO_REFERENCE_IRRADIANCE_TEMPERATURE"),
            new EawValueListItemSpec("Off","\"OFF\"",selected is "OFF" or "NONE")};
    }

    internal static EawValueListItemSpec[] ReflectionClassItems(int? selectedClass) => new[]{
        new EawValueListItemSpec("1 · very light","1",selectedClass==1),
        new EawValueListItemSpec("2 · light","2",selectedClass==2),
        new EawValueListItemSpec("3 · dark","3",selectedClass==3),
        new EawValueListItemSpec("4 · very dark","4",selectedClass==4)};

    public override void AddedToDocument(GH_Document d)
    {
        base.AddedToDocument(d);
        EawCanvasControlFactory.ScheduleValueList(d,this,0,"Protection Type",ProtectionTypeItems("NONE"));
        EawCanvasControlFactory.ScheduleValueList(d,this,1,"Monthly Control",MonthlyControlItems("AUTOMATIC"));
        EawCanvasControlFactory.ScheduleValueList(d,this,5,"Hourly Control",HourlyControlItems("ISO_REFERENCE_IRRADIANCE"));
        EawCanvasControlFactory.ScheduleValueList(d,this,3,"Reflection Class",ReflectionClassItems(null));
        AuthoringParameterVisibility.Set(this,3,false);
        AuthoringParameterVisibility.Set(this,4,false);
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Solar Protection","Protection","Typed solar protection.",GH_ParamAccess.item);
        p.AddTextParameter("Report","Report","Resolved position/active configuration/properties/provenance and remaining product dimensions.",GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var type=NormalizeType(EawDataAccess.Text(da,0,"NONE"));
        var requestedControl=EawDataAccess.Text(da,1,"AUTOMATIC").Trim().ToUpperInvariant();
        var control=type=="NONE"?"NONE":string.IsNullOrWhiteSpace(requestedControl)?"AUTOMATIC":requestedControl;
        var hourlyRequested=EawDataAccess.Text(da,5,"ISO_REFERENCE_IRRADIANCE").Trim().ToUpperInvariant();
        var hourlyControl=type=="NONE"?"OFF":hourlyRequested switch
        {
            "OFF" or "NONE"=>"OFF",
            "IRRADIANCE" or "ISO_REFERENCE_IRRADIANCE"=>"ISO_REFERENCE_IRRADIANCE",
            "IRRADIANCE_TEMPERATURE" or "IRRADIANCE+TEMPERATURE" or "ISO_REFERENCE_IRRADIANCE_TEMPERATURE"=>"ISO_REFERENCE_IRRADIANCE_TEMPERATURE",
            _=>throw new ArgumentException("Hourly Control must be OFF, ISO_REFERENCE_IRRADIANCE, or ISO_REFERENCE_IRRADIANCE_TEMPERATURE."),
        };
        var ov=Unwrap(EawDataAccess.Object(da,2)) as EawSolarProtectionOverrideDefinition;
        var reflection=EawDataAccess.NullableInteger(da,3);
        if(reflection is { } rc && rc is <1 or >4)throw new ArgumentException("Reflection Class must be 1, 2, 3 or 4.");
        var mode=control switch{"NONE"=>ShadingControlMode.None,"MANUAL"=>ShadingControlMode.NormativeReactiveManual,"PRECAUTIONARY_MANUAL"=>ShadingControlMode.NormativePrecautionaryManual,"AUTOMATIC"=>ShadingControlMode.NormativeAutomatic,_=>throw new ArgumentException("Control must be NONE, MANUAL, PRECAUTIONARY_MANUAL or AUTOMATIC.")};
        EpbSolarProtectionOpticalState? state=null;EpbSolarProtectionPosition? position=null;double? gtot=ov?.DeclaredGTot;string source;bool defaults;
        if(type=="CUSTOM")
        {
            if(ov is null)throw new ArgumentException("CUSTOM Solar Protection requires Solar Protection Override.");
            position=ov.Position;state=ov.HasCompleteOpticalState?ToState(ov):null;source=ov.Source;defaults=false;
        }
        else
        {
            if(!Types.Contains(type,StringComparer.Ordinal))throw new ArgumentException($"Unknown Solar Protection type '{type}'.");
            position=type switch
            {
                "NONE"=>null,
                "EXTERNAL_BLIND" or "EXTERNAL_SHUTTER"
                    or "EXTERNAL_AWNING_ALUMINIZED_LE5" or "EXTERNAL_AWNING_UNCOATED_LE5"
                    or "EXTERNAL_AWNING_PERFORATION_LT15" or "EXTERNAL_AWNING_ACRYLIC_DENSE"=>EpbSolarProtectionPosition.External,
                "BETWEEN_GLAZING"=>EpbSolarProtectionPosition.BetweenGlazing,
                _=>EpbSolarProtectionPosition.Internal,
            };
            if(ov is not null)
            {
                if(position is not null && ov.Position!=position)
                    throw new ArgumentException($"Solar Protection type '{type}' owns position {position}, but connected Override declares {ov.Position}.");
                position=ov.Position;state=ov.HasCompleteOpticalState?ToState(ov):null;source=ov.Source;defaults=false;
            }
            else
            {
                var tableBacked=type is "INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3" or "INTERNAL_SLAT_CLASS1_TEXTILE_CLASS2_OR_FILM_TV_6_18" or "INTERNAL_ALUMINIZED_TEXTILE"
                    or "EXTERNAL_BLIND" or "EXTERNAL_SHUTTER" or "EXTERNAL_AWNING_ALUMINIZED_LE5" or "EXTERNAL_AWNING_UNCOATED_LE5" or "EXTERNAL_AWNING_PERFORATION_LT15" or "EXTERNAL_AWNING_ACRYLIC_DENSE";
                source=type=="NONE"?"NO_PROTECTION":tableBacked?"ÖNORM B 8110-6-1 Table 19/20/21 preset; active gTot resolves at Window after U/reflection dimensions are known":"TYPE/POSITION_ONLY; declared or EN ISO 52022-calculable optical data required downstream";
                defaults=tableBacked;
            }
        }
        var activeConfiguration=B8110PublicSolarProtectionCatalog.ActiveConfigurationForType(type);
        var external=position==EpbSolarProtectionPosition.External;
        AuthoringParameterVisibility.Set(this,3,external);
        AuthoringParameterVisibility.Set(this,4,false);
        var data=new EawSolarProtectionData(control,type,string.Empty,string.Empty,gtot,mode)
        {
            EpbOpticalState=state,ResolvedPosition=position,PropertySource=source,UsesDefaultProperties=defaults,
            ReflectionClass=external?reflection:null,ClosureState=activeConfiguration,HourlyControl=hourlyControl,
        };
        var v=new EawSolarProtection($"{type}; control={control}; position={(position?.ToString()??"N/A")}",EawFingerprint.Of(data),false){Data=data};
        string pending;
        if(external && !gtot.HasValue && state is null)
            pending=$"\nTable selection: reflection={(reflection?.ToString()??"MISSING")}; active configuration={(activeConfiguration??"TYPE-SPECIFIC")}; window U resolves at Window/Construction Assignment.";
        else if(position==EpbSolarProtectionPosition.BetweenGlazing && !gtot.HasValue && state is null)
            pending="\nProduct data required: B 8110 §9.4.2.3 has no tabulated between-glazing gTot; connect declared gTot or complete optical data.";
        else pending=string.Empty;
        da.SetData(0,v);
        var hourlySummary=hourlyControl switch
        {
            "ISO_REFERENCE_IRRADIANCE"=>"incident-plane irradiance hysteresis RL/RH = 10/15 klux = 86.96/130.43 W/m² (Kv=115 lm/W)",
            "ISO_REFERENCE_IRRADIANCE_TEMPERATURE"=>"incident-plane irradiance + operative-temperature bands: <22°C OPEN; 22–24°C RAD 15/30 klux; ≥24°C RAD 10/15 klux",
            _=>"OFF",
        };
        string tableProperties=string.Empty;
        if(external && type!="NONE")
        {
            var rows=new List<string>();
            foreach(var reflectionClass in Enumerable.Range(1,4))
            {
                var low=B8110PublicSolarProtectionCatalog.TryResolve(type,0.50,1.5,reflectionClass,activeConfiguration,out var lowValue,out _)?lowValue.TotalSolarEnergyTransmittance:(double?)null;
                var high=B8110PublicSolarProtectionCatalog.TryResolve(type,0.50,1.5001,reflectionClass,activeConfiguration,out var highValue,out _)?highValue.TotalSolarEnergyTransmittance:(double?)null;
                rows.Add($"  RC{reflectionClass}: g_tot(Uw≤1.5)={(low?.ToString("0.###")??"N/A")}; g_tot(Uw>1.5)={(high?.ToString("0.###")??"N/A")}");
            }
            tableProperties="\nTabulated active properties (B 8110-6-1):\n"+string.Join("\n",rows);
        }
        var resolvedProperty=gtot.HasValue?$"Declared/overridden active g_tot: {gtot.Value:0.###}":external?$"Resolved active g_tot: pending assigned window Uw + Reflection Class {(reflection?.ToString()??"MISSING")}":state is not null?"Resolved active g_tot: calculated downstream from complete optical state":"Resolved active g_tot: pending product/optical data";
        da.SetData(1,$"Solar Protection\nType: {type}\nPosition: {(position?.ToString()??"N/A")}\nActive configuration: {(activeConfiguration??"product/override dependent")}\nReflection class: {(external?(reflection?.ToString()??"MISSING"):"N/A")}\n{resolvedProperty}\nMonthly Control: {control}\nHourly Control: {hourlyControl} — {hourlySummary}\nMonthly AT: B 8110 activation fraction mixes open g and active g_tot.\nHourly ISO52016: simplified direct control is active unless an explicit Stage-E / ISO 52016-3 controller supersedes it.\nSource: {source}\nDefaults: {defaults}\nDetailed optical override: {(state is null?"NO":"YES")}{tableProperties}{pending}");
    }

    private static EpbSolarProtectionOpticalState ToState(EawSolarProtectionOverrideDefinition x)
    {
        if(!x.HasCompleteOpticalState)throw new InvalidOperationException("Complete optical state is required for EN ISO 52022 calculation.");var s=new EpbSolarProtectionOpticalState("SP-"+EawFingerprint.Short(x),x.Position,new EpbBidirectionalOpticalProperties(x.TauEFront!.Value,x.TauEBack!.Value,x.RhoEFront!.Value,x.RhoEBack!.Value),new EpbBidirectionalOpticalProperties(x.TauVFront!.Value,x.TauVBack!.Value,x.RhoVFront!.Value,x.RhoVBack!.Value),x.TauThermal!.Value,x.EmissivityFront!.Value,x.EmissivityBack!.Value,new EpbSourceReference(x.Source,null,EvidenceStatus:EpbSourceEvidenceStatus.DeclaredProductData));s.Validate();return s;
    }
    private static string NormalizeType(string value)=>value.Trim().ToUpperInvariant() switch
    {
        "EXTERNAL_BLIND_CUSTOM"=>"EXTERNAL_BLIND",
        "EXTERNAL_SHUTTER_CUSTOM"=>"EXTERNAL_SHUTTER",
        "BETWEEN_GLASS_CUSTOM"=>"BETWEEN_GLAZING",
        var x=>x,
    };
    private static string H(string x)=>x switch
    {
        "NONE"=>"None",
        "INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3"=>"Internal textile class 1 / film Tv ≤ 3%",
        "INTERNAL_SLAT_CLASS1_TEXTILE_CLASS2_OR_FILM_TV_6_18"=>"Internal slats class 1 / textile class 2 / film Tv 6–18%",
        "INTERNAL_ALUMINIZED_TEXTILE"=>"Internal aluminized textile",
        "EXTERNAL_BLIND"=>"External venetian blind · active fast-closed",
        "EXTERNAL_SHUTTER"=>"External shutter · active closed",
        "EXTERNAL_AWNING_ALUMINIZED_LE5"=>"External awning · aluminized · openings ≤5%",
        "EXTERNAL_AWNING_UNCOATED_LE5"=>"External awning · uncoated · openings ≤5%",
        "EXTERNAL_AWNING_PERFORATION_LT15"=>"External awning · openings <15%",
        "EXTERNAL_AWNING_ACRYLIC_DENSE"=>"External awning · dense acrylic",
        "BETWEEN_GLAZING"=>"Between glazing protection · product gTot/optics required",
        "CUSTOM"=>"Custom optical state",
        _=>x.Replace('_',' '),
    };
    private static object? Unwrap(object? v)=>v is IGH_Goo g?g.ScriptVariable():v;
}

public sealed class ThermalBridgesOverrideComponent : GH_Component
{
    public ThermalBridgesOverrideComponent():base(
        "Thermal Bridges Override","TB Override",
        "Addressed linear ψ or point χ override. Optional per-zone W/K allocation resolves numerical ownership for bridges shared by several zones. No implicit redistribution is invented.",
        "EAW","03 Building Physics"){}
    public override Guid ComponentGuid=>new("97CF1AF0-4C3B-581D-BDDC-C82D61A66E88");
    public override GH_Exposure Exposure=>GH_Exposure.secondary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Target ID","Target","Analytical Junction/target ID.",GH_ParamAccess.item);
        p.AddTextParameter("Bridge Type","Type","LINEAR or POINT.",GH_ParamAccess.item);
        p.AddNumberParameter("Psi","ψ","Optional linear declared override [W/(m·K)]. Signed source-backed values are retained. Leave empty to retain a uniquely resolved automatic ISO 14683 value while supplying only zone allocation.",GH_ParamAccess.item);
        p.AddNumberParameter("Chi","χ","Point value [W/K]. Signed source-backed values are retained.",GH_ParamAccess.item);
        p.AddNumberParameter("Length Override","L","Optional linear length [m].",GH_ParamAccess.item);
        p.AddIntegerParameter("Count Override","n","Optional count of identical point bridges; contribution is n·χ.",GH_ParamAccess.item);
        p.AddTextParameter("Annex Detail","Detail","Optional ISO 14683 detail ID for a linear bridge.",GH_ParamAccess.item);
        p.AddTextParameter("Zone IDs","Zones","Optional explicit per-zone numerical ownership. Required when one bridge contribution must be split across several zones; no normative redistribution is guessed.",GH_ParamAccess.list);
        p.AddNumberParameter("Zone Conductance","Hψ/χ zone","Per-zone conductance shares [W/K], matching Zone IDs. Sum must equal the physical bridge contribution.",GH_ParamAccess.list);
        for(var i=2;i<9;i++)p[i].Optional=true;
    }

    public override void AddedToDocument(GH_Document d)
    {
        base.AddedToDocument(d);
        EawCanvasControlFactory.ScheduleValueList(d,this,1,"Bridge Type",new[]{
            new EawValueListItemSpec("Linear — ψ","\"LINEAR\"",true),
            new EawValueListItemSpec("Point — χ","\"POINT\"",false)});
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p) =>
        p.AddGenericParameter("Thermal Bridges Override","Override","Typed addressed override including optional explicit zone allocation.",GH_ParamAccess.item);

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var id=EawDataAccess.Text(da,0,string.Empty).Trim();
        if(string.IsNullOrWhiteSpace(id))throw new ArgumentException("Target ID is required.");
        var kind=EawDataAccess.Text(da,1,"LINEAR").Trim().ToUpperInvariant();
        if(kind is not("LINEAR" or "POINT"))throw new ArgumentException("Bridge Type must be LINEAR or POINT.");
        var psi=EawDataAccess.NullableNumber(da,2);
        var chi=EawDataAccess.NullableNumber(da,3);
        if(psi.HasValue&&!double.IsFinite(psi.Value))throw new ArgumentException("ψ must be finite when supplied.");
        if(chi.HasValue&&!double.IsFinite(chi.Value))throw new ArgumentException("χ must be finite when supplied.");
        var zoneIds=EawDataAccess.TextList(da,7).Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
        var zoneH=EawDataAccess.NumberList(da,8);
        if(zoneIds.Length!=zoneH.Count)throw new ArgumentException("Zone IDs and Zone Conductance must have identical counts.");
        if(zoneH.Any(x=>!double.IsFinite(x)))throw new ArgumentException("Zone Conductance values must be finite.");
        var allocations=zoneIds.Select((z,i)=>new EawThermalBridgeZoneAllocation(z,zoneH[i])).ToArray();
        if(kind=="POINT"&&!chi.HasValue)throw new ArgumentException("POINT override requires χ.");
        if(kind=="LINEAR"&&!psi.HasValue&&allocations.Length==0&&string.IsNullOrWhiteSpace(EawDataAccess.Text(da,6,string.Empty)))
            throw new ArgumentException("LINEAR override requires ψ, an Annex Detail, or a per-zone allocation that is applied to a uniquely resolvable automatic bridge.");
        da.SetData(0,new EawThermalBridgeOverrideDefinition(
            id,
            kind=="LINEAR"?EawThermalBridgeOverrideKind.Linear:EawThermalBridgeOverrideKind.Point,
            psi,chi,EawDataAccess.NullableNumber(da,4),EawDataAccess.NullableInteger(da,5),
            EawDataAccess.Text(da,6,string.Empty),"PROJECT_OVERRIDE","PROJECT",allocations));
    }
}

public sealed class ConstructionSetComponent : GH_Component
{
#if !GRASSHOPPER_STUBS
    private sealed record QaSurface(Brep Geometry,double U,DisplayMaterial Material);
    private sealed record QaLabel(Plane Plane,string Text,Color Color,double Height);
    private readonly List<QaSurface> _qaSurfaces=new();
    private readonly List<QaLabel> _qaLabels=new();
    private BoundingBox _qaBox=BoundingBox.Empty;
    private double? _qaMinU;
    private double? _qaMaxU;
#endif
    public ConstructionSetComponent():base("Construction Set","Construction Set","Assigns physical constructions by role, accepts compact declared-U presets or typed Opaque Construction objects, resolves thermal bridges and previews U/ψ/χ for QA.","EAW","03 Building Physics"){}
    public override Guid ComponentGuid=>new("C9A66335-D4B4-5B0A-97BE-FC9BA636E758"); public override GH_Exposure Exposure=>GH_Exposure.primary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Building Model","Model","BuildingModelSnapshot from Zone Generator.",GH_ParamAccess.item);foreach(var n in new[]{"External Wall","Roof","Ground Floor","Ground Wall","Internal Wall","Interzone Floor","Floor over Outdoor","Floor over Unconditioned","Window"})p.AddGenericParameter(n,n,n+" construction. Opaque roles accept a preset token or a typed Opaque Construction.",GH_ParamAccess.item);p.AddGenericParameter("Thermal Bridges Override","TB Override","Optional addressed linear/point overrides. Empty means AUTO.",GH_ParamAccess.list);p.AddGenericParameter("Ground Override","Ground","Optional ground override.",GH_ParamAccess.item);p.AddGenericParameter("Opaque Overrides","Opaque Overrides","Optional addressed Opaque Override objects from Opaque Manager/Set. These override Construction Set defaults only on selected BoundaryIds.",GH_ParamAccess.list);p.AddGenericParameter("Window Overrides","Window Overrides","Optional addressed Window Override objects from Window Manager/Set. Construction/shading/protection remain opening-owned.",GH_ParamAccess.list);p.AddBooleanParameter("QA Preview","Preview","Show resolved U-values on surfaces/openings and ψ/χ thermal-bridge labels in the Rhino viewport.",GH_ParamAccess.item);p.AddGenericParameter("Default Solar Protection","Solar Protection","Optional building-wide Solar Protection applied to every window. Addressed Window Overrides remain the advanced exception mechanism and supersede the global protection only when they explicitly author Solar Protection.",GH_ParamAccess.item);for(var i=1;i<16;i++)p[i].Optional=true;}
    public override void AddedToDocument(GH_Document d){base.AddedToDocument(d);SchedulePreset(d,1,EawConstructionRole.ExternalWall,"External Wall");SchedulePreset(d,2,EawConstructionRole.Roof,"Roof");SchedulePreset(d,3,EawConstructionRole.GroundFloor,"Ground Floor");SchedulePreset(d,4,EawConstructionRole.GroundWall,"Ground Wall");SchedulePreset(d,5,EawConstructionRole.InternalWall,"Internal Wall");SchedulePreset(d,6,EawConstructionRole.InterzoneFloor,"Interzone Floor");SchedulePreset(d,7,EawConstructionRole.FloorOverOutdoorAir,"Floor over Outdoor");SchedulePreset(d,8,EawConstructionRole.FloorOverUnconditionedSpace,"Floor over Unconditioned");EawCanvasControlFactory.ScheduleBooleanToggle(d,this,14,"QA Preview",false);}
    private void SchedulePreset(GH_Document d,int index,EawConstructionRole role,string name)=>EawCanvasControlFactory.ScheduleValueList(d,this,index,name+" Preset",OpaquePresetLibrary.ValueList(role));
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Construction Context","Constructions","Resolved construction context.",GH_ParamAccess.item);p.AddTextParameter("Thermal Bridges","Bridges","Automatic/override/unresolved bridge audit.",GH_ParamAccess.item);p.AddTextParameter("ISO 52016 Node Audit","Nodes","Opaque/window node materialization audit.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Full assignment report.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var model=Unwrap(EawDataAccess.Object(da,0)) as BuildingModelSnapshot??throw new ArgumentException("Building Model is required.");var opaque=new List<EawAssignedOpaqueConstruction>();Add(1,EawConstructionRole.ExternalWall,"External Wall",false);Add(2,EawConstructionRole.Roof,"Roof",false);Add(3,EawConstructionRole.GroundFloor,"Ground Floor",true);Add(4,EawConstructionRole.GroundWall,"Ground Wall",true);Add(5,EawConstructionRole.InternalWall,"Internal Wall",true);Add(6,EawConstructionRole.InterzoneFloor,"Interzone Floor",true);Add(7,EawConstructionRole.FloorOverOutdoorAir,"Floor over Outdoor",true);Add(8,EawConstructionRole.FloorOverUnconditionedSpace,"Floor over Unconditioned",true);var windowInputRaw=Unwrap(EawDataAccess.Object(da,9));var win=ConstructionAssignmentResolver.Window(windowInputRaw);var defaultWindowData=WindowData(windowInputRaw);var globalSolar=Unwrap(EawDataAccess.Object(da,15)) switch{EawSolarProtection sp=>sp,EawSolarProtectionGoo sg=>sg.Value,_=>null};var ovs=EawDataAccess.ObjectList(da,10).Select(Unwrap).OfType<EawThermalBridgeOverrideDefinition>().ToArray();var (lin,pt,tbReport)=ConstructionAssignmentResolver.ResolveThermalBridges(model,ovs);var ground=Unwrap(EawDataAccess.Object(da,11)) as EawGroundOverrideDefinition;var opaqueOverrides=ResolveOpaqueOverrides(model,EawDataAccess.ObjectList(da,12));var windowOverrides=ResolveWindowOverrides(EawDataAccess.ObjectList(da,13),globalSolar);var result=ConstructionAssignmentMaterializer.Create(model,opaque,win,lin,pt,ground,opaqueOverrides,windowOverrides);
#if !GRASSHOPPER_STUBS
        BuildQaPreview(model,result,EawDataAccess.Boolean(da,14,false));
#endif
        da.SetData(0,result);da.SetData(1,tbReport);da.SetData(2,string.Join(Environment.NewLine,result.NodeAudit.Select(n=>$"{n.ShortName}: {n.Role}; nodes={n.NodeCount}; κ=[{string.Join(",",n.NodeHeatCapacitiesJoulesPerSquareMetreKelvin.Select(x=>x?.ToString("0.###")??"N/A"))}]")));da.SetData(3,result.Report);
        void Add(int idx,EawConstructionRole role,string name,bool optional){var raw=Unwrap(EawDataAccess.Object(da,idx));if(raw is null){if(optional)return;throw new ArgumentException(name+" construction is required.");}opaque.Add(ConstructionAssignmentResolver.Opaque(raw,role,name));}
        static EawWindowConstructionData? WindowData(object? raw)=>raw switch{EawWindowConstruction v=>v.Data,EawWindowConstructionGoo g=>g.Value.Data,EawWindowConstructionData d=>d,_=>null};
        IReadOnlyList<EawOpaqueEnvelopeOverride> ResolveOpaqueOverrides(BuildingModelSnapshot m,IReadOnlyList<object?> raw){var list=new List<EawOpaqueEnvelopeOverride>();var by=m.Boundaries.ToDictionary(x=>x.BoundaryId,StringComparer.Ordinal);foreach(var author in raw.Select(Unwrap).OfType<EawOpaqueOverride>().Where(x=>x.Enabled)){if(!string.Equals(author.Target.ModelId,m.ModelId,StringComparison.Ordinal))throw new ArgumentException($"Opaque Override '{author.Target.Name}' belongs to a different Building Model.");if(author.Construction is null)continue;foreach(var id in author.Target.BoundaryIds){if(!by.TryGetValue(id,out var boundary))throw new ArgumentException($"Opaque Override target '{id}' is not present in Building Model.");var role=EawResolvedEpbModelMaterializer.ResolveRole(boundary);var assigned=ConstructionAssignmentResolver.Opaque(author.Construction,role,author.Construction.Data?.Name??role.ToString());list.Add(new(id,assigned,author.Priority,$"OPAQUE_OVERRIDE:{author.Target.Name}"));}}return list;}
        IReadOnlyList<EawWindowEnvelopeOverride> ResolveWindowOverrides(IReadOnlyList<object?> raw,EawSolarProtection? defaultSolar)
        {
            var list=new List<EawWindowEnvelopeOverride>();
            var authored=new HashSet<string>(StringComparer.Ordinal);
            foreach(var author in raw.Select(Unwrap).OfType<EawWindowOverride>().Where(x=>x.Enabled))
            {
                if(!string.Equals(author.Target.ModelId,model.ModelId,StringComparison.Ordinal))throw new ArgumentException($"Window Override '{author.Target.Name}' belongs to a different Building Model.");
                var construction=author.Construction is null?null:ConstructionAssignmentResolver.Window(author.Construction);
                var fs=author.FixedShading?.Data;
                var sp=(author.SolarProtection??defaultSolar)?.Data;
                var solarSource=author.SolarProtection is null && defaultSolar is not null?"|GLOBAL_DEFAULT_SOLAR_PROTECTION":"";
                var windows=author.Target.Windows.ToDictionary(x=>x.OpeningId,StringComparer.Ordinal);
                foreach(var id in author.Target.OpeningIds)
                {
                    authored.Add(id);
                    double? fsH=null,fsC=null;var shadingSource=string.Empty;
                    if(fs is not null)
                    {
                        if(!windows.TryGetValue(id,out var window))throw new ArgumentException($"Window Override target '{id}' has no EawWindowReference geometry metadata.");
                        FixedShadingFactorResolver.AdditionalGeometryAngles? nativeAngles=null;
#if !GRASSHOPPER_STUBS
                        nativeAngles=ResolveNativeShadingGeometryAngles(fs,window);
#endif
                        var resolved=FixedShadingFactorResolver.Resolve(fs,window,nativeAngles);
                        fsH=resolved.FixedShadingFactorHeating;fsC=resolved.FixedShadingFactorCooling;
                        shadingSource="|"+resolved.Source;
                    }
                    double? activatedG=sp?.TotalSolarEnergyTransmittanceActivated;var protectionSource=string.Empty;var lowGtotJustification=string.Empty;
                    if(sp is not null && !string.Equals(sp.Type,"NONE",StringComparison.OrdinalIgnoreCase) && !string.Equals(sp.Control,"NONE",StringComparison.OrdinalIgnoreCase) && !activatedG.HasValue)
                    {
                        var effectiveWindowData=author.Construction?.Data??defaultWindowData??throw new InvalidOperationException($"Window Override '{author.Target.Name}' applies Solar Protection to '{id}', but no effective Window construction data is available to resolve gTot.");
                        if(SolarProtectionRuntime.TryResolve(sp,effectiveWindowData,out var resolvedProtection,out var reason))
                        {
                            activatedG=resolvedProtection.TotalSolarEnergyTransmittance;
                            protectionSource="|"+resolvedProtection.Source+(string.IsNullOrWhiteSpace(resolvedProtection.Note)?string.Empty:"|"+resolvedProtection.Note);
                            if(activatedG.Value<0.10d && resolvedProtection.Source.Contains("B 8110-6-1",StringComparison.OrdinalIgnoreCase))
                                lowGtotJustification=$"Normative tabulated g_tot from {resolvedProtection.Source}.{(string.IsNullOrWhiteSpace(resolvedProtection.Note)?string.Empty:" "+resolvedProtection.Note)}";
                        }
                        else throw new InvalidOperationException($"Solar Protection '{sp.Type}' on opening '{id}' is active but gTot is unresolved: {reason}");
                    }
                    var envelopeOverride=new EawWindowEnvelopeOverride(id,construction,fsH,fsC,activatedG,sp?.Control??string.Empty,sp?.Type??string.Empty,author.Priority,$"WINDOW_OVERRIDE:{author.Target.Name}{solarSource}{shadingSource}{protectionSource}",sp?.HourlyControl??"OFF",lowGtotJustification)
                    {
                        FixedShadingGeometry=fs?.PhysicalElements.Select(e=>new EawWindowFixedShadingGeometry(
                            e.ElementId,e.Kind.ToString(),e.Side,e.ProjectionMetres,e.OffsetMetres,e.Extension1Metres,e.Extension2Metres,e.WidthMetres,e.HeightMetres,e.Source)).ToArray()
                            ?? Array.Empty<EawWindowFixedShadingGeometry>()
                    };
                    list.Add(envelopeOverride);
                }
            }
            if(defaultSolar?.Data is { } global && !string.Equals(global.Type,"NONE",StringComparison.OrdinalIgnoreCase) && !string.Equals(global.Control,"NONE",StringComparison.OrdinalIgnoreCase))
            {
                foreach(var opening in model.Openings.Where(x=>!authored.Contains(x.OpeningId)))
                {
                    double? activatedG=global.TotalSolarEnergyTransmittanceActivated;var protectionSource="GLOBAL_DEFAULT_SOLAR_PROTECTION";var lowGtotJustification=string.Empty;
                    if(!activatedG.HasValue)
                    {
                        var effectiveWindowData=defaultWindowData??throw new InvalidOperationException($"Default Solar Protection applies to '{opening.OpeningId}', but no default Window construction data is available to resolve gTot.");
                        if(SolarProtectionRuntime.TryResolve(global,effectiveWindowData,out var resolvedProtection,out var reason))
                        {
                            activatedG=resolvedProtection.TotalSolarEnergyTransmittance;
                            protectionSource+="|"+resolvedProtection.Source+(string.IsNullOrWhiteSpace(resolvedProtection.Note)?string.Empty:"|"+resolvedProtection.Note);
                            if(activatedG.Value<0.10d && resolvedProtection.Source.Contains("B 8110-6-1",StringComparison.OrdinalIgnoreCase))
                                lowGtotJustification=$"Normative tabulated g_tot from {resolvedProtection.Source}.{(string.IsNullOrWhiteSpace(resolvedProtection.Note)?string.Empty:" "+resolvedProtection.Note)}";
                        }
                        else throw new InvalidOperationException($"Default Solar Protection '{global.Type}' on opening '{opening.OpeningId}' is active but gTot is unresolved: {reason}");
                    }
                    list.Add(new EawWindowEnvelopeOverride(opening.OpeningId,null,null,null,activatedG,global.Control,global.Type,int.MinValue/2,protectionSource,global.HourlyControl,lowGtotJustification));
                }
            }
            return list;
        }}
    private static object? Unwrap(object? v)=>v is IGH_Goo g?g.ScriptVariable():v;
#if !GRASSHOPPER_STUBS
    private static FixedShadingFactorResolver.AdditionalGeometryAngles? ResolveNativeShadingGeometryAngles(EawFixedShadingData data,EawWindowReference window)
    {
        var geometryElements=data.PhysicalElements.Where(x=>x.Kind==EawFixedShadingElementKind.Geometry&&x.PreviewGeometry is GeometryBase).ToArray();
        if(geometryElements.Length==0)return null;
        if(string.IsNullOrWhiteSpace(window.SurfaceElementId)||!EawModelGeometryRegistry.TryGet(window.ModelId,out var geo)||!geo.Surfaces.TryGetValue(window.SurfaceElementId,out var opening))
            throw new InvalidOperationException($"Opening '{window.OpeningId}' has no native Rhino geometry required to resolve arbitrary fixed shading.");
        if(!TryOpeningFrame(window,opening,out var origin,out var xAxis,out var yAxis,out var normal,out var minX,out var maxX,out var minY,out var maxY))
            throw new InvalidOperationException($"Opening '{window.OpeningId}' local frame could not be resolved for fixed shading.");
        var horizon=0d;var overhang=0d;var side=0d;var tol=Math.Max(1e-5,opening.GetBoundingBox(true).Diagonal.Length*1e-6);
        foreach(var element in geometryElements)
        {
            var geometry=(GeometryBase)element.PreviewGeometry!;var bb=geometry.GetBoundingBox(true);if(!bb.IsValid)continue;
            var rows=bb.GetCorners().Select(p=>new{X=Vector3d.Multiply(p-origin,xAxis),Y=Vector3d.Multiply(p-origin,yAxis),Z=Vector3d.Multiply(p-origin,normal)}).Where(p=>p.Z>tol).ToArray();
            if(rows.Length==0)continue;
            var gx0=rows.Min(p=>p.X);var gx1=rows.Max(p=>p.X);var gy0=rows.Min(p=>p.Y);var gy1=rows.Max(p=>p.Y);
            if(gy0>=maxY-tol)
            {
                foreach(var p in rows){var rise=p.Y; if(rise>tol)overhang=Math.Max(overhang,Math.Atan2(p.Z,rise)*180d/Math.PI);}
            }
            else if(gx1<=minX+tol||gx0>=maxX-tol)
            {
                foreach(var p in rows){var run=Math.Abs(p.X);if(run>tol)side=Math.Max(side,Math.Atan2(p.Z,run)*180d/Math.PI);}
            }
            else
            {
                foreach(var p in rows){if(p.Y>tol)horizon=Math.Max(horizon,Math.Atan2(p.Y,p.Z)*180d/Math.PI);}
            }
        }
        return new FixedShadingFactorResolver.AdditionalGeometryAngles(horizon,overhang,side,"PROJECT_RHINO_GEOMETRY");
    }
    private static bool TryOpeningFrame(EawWindowReference w,Brep brep,out Point3d origin,out Vector3d xAxis,out Vector3d yAxis,out Vector3d normal,out double minX,out double maxX,out double minY,out double maxY)
    {
        var box=brep.GetBoundingBox(true);origin=box.Center;var a=Rhino.RhinoMath.ToRadians(w.AzimuthDegrees);var t=Rhino.RhinoMath.ToRadians(w.TiltDegrees);normal=new Vector3d(Math.Sin(t)*Math.Sin(a),Math.Sin(t)*Math.Cos(a),Math.Cos(t));if(!normal.Unitize())normal=Vector3d.ZAxis;
        yAxis=Vector3d.ZAxis-normal*Vector3d.Multiply(Vector3d.ZAxis,normal);if(!yAxis.Unitize()){yAxis=Vector3d.YAxis-normal*Vector3d.Multiply(Vector3d.YAxis,normal);if(!yAxis.Unitize())yAxis=Vector3d.XAxis;}xAxis=Vector3d.CrossProduct(yAxis,normal);if(!xAxis.Unitize()){minX=maxX=minY=maxY=0;return false;}
        var pts=brep.Vertices.Select(v=>v.Location).ToArray();if(pts.Length<3)pts=box.GetCorners();if(pts.Length<3){minX=maxX=minY=maxY=0;return false;}var o=origin;var x=xAxis;var y=yAxis;var px=pts.Select(p=>Vector3d.Multiply(p-o,x)).ToArray();var py=pts.Select(p=>Vector3d.Multiply(p-o,y)).ToArray();minX=px.Min();maxX=px.Max();minY=py.Min();maxY=py.Max();return maxX-minX>1e-6&&maxY-minY>1e-6;
    }
    public override BoundingBox ClippingBox=>_qaBox;
    public override void DrawViewportMeshes(IGH_PreviewArgs args)
    {
        base.DrawViewportMeshes(args);if(args?.Display is null)return;
        foreach(var x in _qaSurfaces)args.Display.DrawBrepShaded(x.Geometry,x.Material);
    }
    public override void DrawViewportWires(IGH_PreviewArgs args)
    {
        base.DrawViewportWires(args);if(args?.Display is null)return;
        foreach(var x in _qaSurfaces)args.Display.DrawBrepWires(x.Geometry,Color.FromArgb(70,70,70),1);
        foreach(var x in _qaLabels){using var text=new Text3d(x.Text,x.Plane,x.Height);args.Display.Draw3dText(text,x.Color);}
        if(_qaMinU.HasValue&&_qaMaxU.HasValue)
        {
            const int x0=28,y0=54,w=22,h=20,steps=5;
            args.Display.Draw2dText("Construction Set · U [W/m²K]",Color.FromArgb(25,25,25),new Point2d(x0,y0-20),false);
            for(var i=0;i<steps;i++)
            {
                var t=(double)i/(steps-1);var y=y0+(steps-1-i)*h;var c=UColor(t);var v=_qaMinU.Value+(_qaMaxU.Value-_qaMinU.Value)*t;
                args.Display.Draw2dRectangle(new Rectangle(x0,y,w,h),Color.FromArgb(70,70,70),1,c);
                args.Display.Draw2dText(v.ToString("0.###"),Color.FromArgb(25,25,25),new Point2d(x0+w+8,y+h-4),false);
            }
        }
    }
    private void BuildQaPreview(BuildingModelSnapshot model,EawConstructionAssignment result,bool enabled)
    {
        _qaSurfaces.Clear();_qaLabels.Clear();_qaBox=BoundingBox.Empty;_qaMinU=null;_qaMaxU=null;
        if(!enabled||!EawModelGeometryRegistry.TryGet(model.ModelId,out var geo))return;
        var pending=new List<(Brep Geometry,double U)>();
        var labels=new List<(Point3d Center,double Azimuth,double Tilt,string Text,bool Opening,double FeatureSize)>();
        foreach(var b in model.Boundaries)
        {
            EawAssignedOpaqueConstruction? c=null;try{c=result.ResolveOpaque(EawResolvedEpbModelMaterializer.ResolveRole(b),b.BoundaryId);}catch{continue;}
            var dir=b.TiltDegrees<=45?EpbHeatFlowDirection.Upward:b.TiltDegrees>=135?EpbHeatFlowDirection.Downward:EpbHeatFlowDirection.Horizontal;
            var u=c.ThermalPerformance.For(dir).ThermalTransmittanceWattsPerSquareMetreKelvin;
            var isOverride=result.ResolvedOpaqueOverridesByBoundaryId.ContainsKey(b.BoundaryId);var centres=new List<Point3d>();
            foreach(var sid in b.SurfaceElementIds)if(geo.Surfaces.TryGetValue(sid,out var brep)){var copy=brep.DuplicateBrep();pending.Add((copy,u));var bb=copy.GetBoundingBox(true);if(bb.IsValid){centres.Add(bb.Center);Union(bb);}}
            if(centres.Count>0)labels.Add((Average(centres),b.AzimuthDegrees,b.TiltDegrees,$"U = {u:0.###}{(isOverride?" [OVERRIDE]":"")}",false,0d));
        }
        foreach(var o in model.Openings)
        {
            EawAssignedWindowConstruction? wc=null;try{wc=result.ResolveWindow(o.OpeningId);}catch{continue;}
            if(wc is null||string.IsNullOrWhiteSpace(o.SurfaceElementId)||!geo.Surfaces.TryGetValue(o.SurfaceElementId,out var brep))continue;
            var u=wc.ThermalPerformance.ThermalTransmittanceWattsPerSquareMetreKelvin;var bb0=brep.GetBoundingBox(true);if(!bb0.IsValid)continue;var normal=SurfaceNormal(o.AzimuthDegrees,o.TiltDegrees);var outwardOffset=Math.Clamp(bb0.Diagonal.Length*0.006,0.01,0.04);var copy=brep.DuplicateBrep();copy.Transform(Transform.Translation(normal*outwardOffset));pending.Add((copy,u));var bb=copy.GetBoundingBox(true);Union(bb);var ov=result.ResolvedWindowOverridesByOpeningId.ContainsKey(o.OpeningId);labels.Add((bb0.Center,o.AzimuthDegrees,o.TiltDegrees,$"U = {u:0.###}{(ov?" [OVERRIDE]":"")}",true,bb0.Diagonal.Length));
        }
        if(pending.Count>0)
        {
            _qaMinU=pending.Min(x=>x.U);_qaMaxU=pending.Max(x=>x.U);var span=_qaMaxU.Value-_qaMinU.Value;
            foreach(var row in pending){var t=span<=1e-12?0.5:(row.U-_qaMinU.Value)/span;_qaSurfaces.Add(new QaSurface(row.Geometry,row.U,new DisplayMaterial(UColor(t)){Transparency=0.38}));}
        }
        var diag=_qaBox.IsValid?_qaBox.Diagonal.Length:10d;var textHeight=Math.Clamp(diag*0.007,0.05,0.18);
        foreach(var row in labels){var plane=SurfacePlane(row.Center,row.Azimuth,row.Tilt,row.Opening?Math.Max(0.008,diag*0.0012):Math.Max(0.003,diag*0.0005));if(row.Opening)plane.Origin+=plane.YAxis*Math.Max(textHeight*1.6,row.FeatureSize*0.08);_qaLabels.Add(new QaLabel(plane,row.Text,Color.FromArgb(25,25,25),textHeight));}
        foreach(var tb in result.LinearThermalBridges)
        {
            var loc=BridgeLocation(tb.ResolvedBoundaryIds);if(loc is null)continue;_qaLabels.Add(new QaLabel(loc.Value.Plane,$"ψ = {tb.Performance.LinearThermalTransmittanceWattsPerMetreKelvin:0.###}",Color.DarkSlateBlue,textHeight*0.9));
        }
        foreach(var tb in result.PointThermalBridges)
        {
            var loc=BridgeLocation(tb.ResolvedBoundaryIds);if(loc is null)continue;_qaLabels.Add(new QaLabel(loc.Value.Plane,$"χ = {tb.Performance.PointThermalTransmittanceWattsPerKelvin:0.###}",Color.DarkMagenta,textHeight*0.9));
        }
        (Plane Plane,Point3d Center)? BridgeLocation(IReadOnlyList<string> ids)
        {
            var rows=model.Boundaries.Where(b=>ids.Contains(b.BoundaryId,StringComparer.Ordinal)).ToArray();var pts=rows.SelectMany(b=>b.SurfaceElementIds).Where(id=>geo.Surfaces.ContainsKey(id)).Select(id=>geo.Surfaces[id].GetBoundingBox(true).Center).ToArray();if(pts.Length==0)return null;var center=Average(pts);var b0=rows.FirstOrDefault();return(SurfacePlane(center,b0?.AzimuthDegrees??0,b0?.TiltDegrees??0,Math.Max(0.004,diag*0.0007)),center);
        }
        void Union(BoundingBox bb){if(!_qaBox.IsValid)_qaBox=bb;else _qaBox.Union(bb);}
    }
    private static Plane SurfacePlane(Point3d origin,double azimuthDeg,double tiltDeg,double offset)
    {
        var n=SurfaceNormal(azimuthDeg,tiltDeg);
        var y=Vector3d.ZAxis-n*Vector3d.Multiply(Vector3d.ZAxis,n);if(!y.Unitize()){y=Vector3d.YAxis-n*Vector3d.Multiply(Vector3d.YAxis,n);if(!y.Unitize())y=Vector3d.XAxis;}var x=Vector3d.CrossProduct(y,n);if(!x.Unitize())x=Vector3d.XAxis;return new Plane(origin+n*offset,x,y);
    }
    private static Vector3d SurfaceNormal(double azimuthDeg,double tiltDeg)
    {
        var a=Rhino.RhinoMath.ToRadians(azimuthDeg);var t=Rhino.RhinoMath.ToRadians(tiltDeg);var n=new Vector3d(Math.Sin(t)*Math.Sin(a),Math.Sin(t)*Math.Cos(a),Math.Cos(t));if(!n.Unitize())n=Vector3d.ZAxis;return n;
    }
    private static Color UColor(double t){t=Math.Clamp(t,0,1);return Color.FromArgb((int)Math.Round(45+190*t),(int)Math.Round(175-125*t),(int)Math.Round(70-25*t));}
    private static Point3d Average(IReadOnlyList<Point3d> pts)=>new(pts.Average(x=>x.X),pts.Average(x=>x.Y),pts.Average(x=>x.Z));
#endif
}

public sealed class LightingComponent : GH_Component
{
    public LightingComponent():base("Lighting","Lighting","Reusable area-normalized H 5059 lighting definition. Zone and Area Share are assigned later; exhaust-luminaire air-path inputs are relevant only for ExhaustLuminaire.","EAW","03 Profiles"){}
    public override Guid ComponentGuid=>new("8E11D03E-B657-5E27-BA9C-7083BD92BB04"); public override GH_Exposure Exposure=>GH_Exposure.quarternary; // Expert standalone lighting authoring; standard task authoring is Zone Manager.
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddTextParameter("Calculation Mode","Mode","FAST_TRACK or BENCHMARK.",GH_ParamAccess.item);p.AddTextParameter("Luminaire","Luminaire","H 5059 luminaire type.",GH_ParamAccess.item);p.AddTextParameter("Lamp","Lamp","H 5059 lamp type.",GH_ParamAccess.item);p.AddTextParameter("Occupancy Control","Occ","H 5059 occupancy control.",GH_ParamAccess.item);p.AddTextParameter("Constant-Light Control","Const","H 5059 constant-light system.",GH_ParamAccess.item);p.AddBooleanParameter("Emergency Lighting","Emergency","Emergency lighting present.",GH_ParamAccess.item);p.AddNumberParameter("Specific Connected Power Override","P/A","Optional [W/m²].",GH_ParamAccess.item);p.AddTextParameter("Room Load","Room Load","STANDARD or EXHAUST_LUMINAIRE.",GH_ParamAccess.item);p.AddTextParameter("Air Path","Air Path","ExhaustLuminaire only.",GH_ParamAccess.item);p.AddNumberParameter("Specific Airflow","q/A","ExhaustLuminaire only [m³/(h·W)].",GH_ParamAccess.item);for(var i=0;i<10;i++)p[i].Optional=true;}
    public override void AddedToDocument(GH_Document d){base.AddedToDocument(d);EawCanvasControlFactory.ScheduleValueList(d,this,0,"Mode",new[]{new EawValueListItemSpec("Fast track","\"FAST_TRACK\"",true),new EawValueListItemSpec("Benchmark","\"BENCHMARK\"",false)});EawCanvasControlFactory.ScheduleValueList(d,this,1,"Luminaire",Enum.GetNames<H5059LuminaireType>().Select((x,i)=>new EawValueListItemSpec(x,"\""+x+"\"",i==0)).ToArray());EawCanvasControlFactory.ScheduleValueList(d,this,2,"Lamp",Enum.GetNames<H5059LampType>().Select((x,i)=>new EawValueListItemSpec(x,"\""+x+"\"",x=="LedUnspecified")).ToArray());EawCanvasControlFactory.ScheduleValueList(d,this,7,"Room Load",new[]{new EawValueListItemSpec("Standard","\"STANDARD\"",true),new EawValueListItemSpec("Exhaust luminaire","\"EXHAUST_LUMINAIRE\"",false)});AuthoringParameterVisibility.Set(this,8,false);AuthoringParameterVisibility.Set(this,9,false);}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Lighting","Lighting","Reusable lighting definition template.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Resolved per-area/equipment properties.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var room=EawDataAccess.Text(da,7,"STANDARD").Trim().ToUpperInvariant();var exhaust=room=="EXHAUST_LUMINAIRE";AuthoringParameterVisibility.Set(this,8,exhaust);AuthoringParameterVisibility.Set(this,9,exhaust);var method=EawDataAccess.Text(da,0,"FAST_TRACK").Trim().ToUpperInvariant()=="BENCHMARK"?H5059LightingMethod.Benchmark:H5059LightingMethod.FastTrack;var lum=Parse<H5059LuminaireType>(EawDataAccess.Text(da,1,"RasterPrismatic"));var lamp=Parse<H5059LampType>(EawDataAccess.Text(da,2,"LedUnspecified"));var occ=Parse<H5059OccupancyControl>(EawDataAccess.Text(da,3,"ManualOnOff"));var con=Parse<H5059ConstantLightSystem>(EawDataAccess.Text(da,4,"NonDimmable"));var air=exhaust?Parse<ExhaustLuminaireAirPath>(EawDataAccess.Text(da,8,"CeilingVoid")):(ExhaustLuminaireAirPath?)null;var q=exhaust?EawDataAccess.NullableNumber(da,9):null;if(exhaust&&q is null)q=0.2;var t=new EawLightingDefinitionTemplate(method,lum,lamp,occ,con,EawDataAccess.Boolean(da,5,false),EawDataAccess.NullableNumber(da,6),room,air,q,"H5059/B8110_STAGE_B");if(exhaust&&air.HasValue&&q.HasValue)_=new B8110LightingRoomLoadFactorCatalog().ResolveExact(air.Value,q.Value);da.SetData(0,t);da.SetData(1,$"Lighting\nMethod: {method}\nLuminaire: {lum}\nLamp: {lamp}\nOccupancy control: {occ}\nConstant-light: {con}\nSpecific connected power: {(t.SpecificConnectedLightingPowerWattsPerSquareMetre?.ToString("0.###")??"catalogue") } W/m²\nRoom-load treatment: {room}\nZone/Area Share: assigned later");}
    private static T Parse<T>(string s)where T:struct,Enum=>Enum.TryParse<T>(s,false,out var x)?x:throw new ArgumentException($"Unknown {typeof(T).Name} '{s}'.");
}

public sealed class LightingAssignmentComponent : GH_Component
{
    public LightingAssignmentComponent():base("Lighting Assignment","Lighting Assignment","Materializes reusable Lighting definitions for Building Model zones. One Lighting applies to all zones; N Lighting definitions map deterministically one-to-one to sorted ZoneId. Optional area shares belong here, not in Lighting.","EAW","03 Profiles"){}
    public override Guid ComponentGuid=>new("619BC9F1-2DA6-5BB8-84EA-086DD57F10EA"); public override GH_Exposure Exposure=>GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Building Model","Model","Building Model containing stable ZoneIds.",GH_ParamAccess.item);p.AddGenericParameter("Lighting","Lighting","One reusable Lighting or one per zone.",GH_ParamAccess.list);p.AddNumberParameter("Area Share","Share","Optional percent per assignment; one value applies to all or one per zone.",GH_ParamAccess.list);p[2].Optional=true;}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Lighting Systems","Lighting","Zone-bound H 5059 lighting systems for the existing model materializer.",GH_ParamAccess.list);p.AddTextParameter("Map","Map","ZoneId → Lighting mapping.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var model=Unwrap(EawDataAccess.Object(da,0)) as BuildingModelSnapshot??throw new ArgumentException("Building Model is required.");var defs=EawDataAccess.ObjectList(da,1).Select(Unwrap).OfType<EawLightingDefinitionTemplate>().ToArray();if(defs.Length==0)throw new ArgumentException("At least one Lighting definition is required.");var zones=model.Zones.OrderBy(z=>z.ZoneId,StringComparer.Ordinal).ToArray();if(defs.Length!=1&&defs.Length!=zones.Length)throw new ArgumentException($"Lighting count must be 1 or equal zone count ({zones.Length}).");var shares=EawDataAccess.NumberList(da,2);var list=new List<EawLightingSystem>();var map=new List<string>();for(var i=0;i<zones.Length;i++){var z=zones[i];var t=defs.Length==1?defs[0]:defs[i];var share=shares.Count switch{0=>100d,1=>shares[0],var n when n==zones.Length=>shares[i],_=>throw new ArgumentException("Area Share count must be 0, 1 or zone count.")};if(share<=0||share>100||!double.IsFinite(share))throw new ArgumentException("Area Share must be within (0,100].");var room=1d;var sel="B8110-6-1 Table 11 standard room-load factor μL=1";if(t.RoomLoadTreatment=="EXHAUST_LUMINAIRE"&&t.ExhaustAirPath.HasValue&&t.SpecificAirflowCubicMetresPerHourPerWatt.HasValue){room=new B8110LightingRoomLoadFactorCatalog().ResolveExact(t.ExhaustAirPath.Value,t.SpecificAirflowCubicMetresPerHourPerWatt.Value);sel=$"B8110 Table 11 {t.ExhaustAirPath}/{t.SpecificAirflowCubicMetresPerHourPerWatt:0.###}";}var def=new H5059LightingDefinition(new IVANCALC.Eaw.Core.Primitives.ZoneId(z.ZoneId),t.Method,share/100d,t.Luminaire,t.Lamp,t.OccupancyControl,t.ConstantLightSystem,t.EmergencyLighting,t.SpecificConnectedLightingPowerWattsPerSquareMetre,null,t.Source);var sys=new EawLightingSystemDefinition(def,room,sel).Validate();var wrapper=new EawLightingSystem($"{z.ZoneId}: {t.Lamp}; share={share:0.##}%",EawFingerprint.Of(sys),false){Definition=sys};list.Add(wrapper);map.Add($"{z.ZoneId} → {t.Lamp} / {t.Luminaire} ({share:0.##}%)");}da.SetDataList(0,list);da.SetData(1,string.Join(Environment.NewLine,map));}
    private static object? Unwrap(object? v)=>v is IGH_Goo g?g.ScriptVariable():v;
}

internal static class ConstructionAssignmentResolver
{
    public static EawAssignedOpaqueConstruction Opaque(object raw,EawConstructionRole role,string shortName)
    {
        if(raw is string token && OpaquePresetLibrary.TryResolve(role,token,out var preset)) raw=preset;
        var d=raw switch{EawOpaqueConstruction v=>v.Data,EawOpaqueConstructionGoo g=>g.Value.Data,EawOpaqueConstructionData x=>x,_=>null}??throw new ArgumentException(shortName+" requires an Opaque Construction or one of its role-specific preset tokens.");
        if(d.EpbThermalPerformance is null)throw new ArgumentException(shortName+" has no resolved thermal performance.");
        if(d.MassDistribution is null||d.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin is not >0)throw new ArgumentException(shortName+" requires resolved C Class/physical κm;op and Mass Distribution.");
        var connection=role switch{EawConstructionRole.GroundFloor or EawConstructionRole.GroundWall=>"Ground",EawConstructionRole.InternalWall or EawConstructionRole.InterzoneFloor=>"AdjacentZone",EawConstructionRole.FloorOverUnconditionedSpace=>"InteriorUnmodelledSpace",_=>"Outdoors"};
        return new(role,d.Name.Length>0?d.Name:shortName,d.EpbConstruction,d.EpbThermalPerformance,d.MassDistribution.ResolvedClass,EawLayerAuthoringDirection.ExteriorToInterior,d.SurfaceColourClass,d.SolarAbsorptance,connection,d.EpbThermalPerformance.Source,d.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin,d.HeatCapacitySource){NominalThicknessMetres=d.NominalThicknessMetres,NominalThicknessSource=d.NominalThicknessSource};
    }
    public static EawAssignedWindowConstruction? Window(object? raw)
    {
        if(raw is null)return null;var d=raw switch{EawWindowConstruction v=>v.Data,EawWindowConstructionGoo g=>g.Value.Data,EawWindowConstructionData x=>x,_=>null};if(d?.EpbThermalPerformance is null)throw new ArgumentException("Window requires resolved Window Construction.");return new(EawConstructionRole.Window,d.Name,d.EpbThermalPerformance,d.SolarEnergyTransmittance,d.VisibleTransmittance,d.EffectiveGlazingFraction,"Outdoors",d.EpbThermalPerformance.Source);
    }
    public static (IReadOnlyList<EawAssignedLinearThermalBridge> Linear,IReadOnlyList<EawAssignedPointThermalBridge> Point,string Report) ResolveThermalBridges(BuildingModelSnapshot model,IReadOnlyList<EawThermalBridgeOverrideDefinition> overrides)
    {
        var lines=new List<EawAssignedLinearThermalBridge>();
        var points=new List<EawAssignedPointThermalBridge>();
        var report=new List<string>{"Thermal Bridges — AUTO + addressed overrides"};
        var by=overrides.GroupBy(x=>x.TargetId,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.Ordinal);
        if(by.Any(x=>x.Value.Length>1))throw new ArgumentException("Each Thermal Bridges Override Target ID may occur only once.");
        var used=new HashSet<string>(StringComparer.Ordinal);

        foreach(var j in model.AnalyticalJunctions.OrderBy(x=>x.JunctionId,StringComparer.Ordinal))
        {
            by.TryGetValue(j.JunctionId,out var overrideRows);
            var o=overrideRows?.SingleOrDefault();
            if(o is not null) used.Add(o.TargetId);

            if(o?.Kind==EawThermalBridgeOverrideKind.Point)
            {
                var chi=o.ChiWattsPerKelvin!.Value;
                var count=o.Count is >0 ? o.Count.Value : 1;
                var total=chi*count;
                var p=new EpbPointThermalBridgePerformance(o.TargetId,total,EpbPointThermalBridgePolicy.ExplicitValue,new EpbSourceReference(o.Provenance,null,EvidenceStatus:EpbSourceEvidenceStatus.DeclaredProductData));
                points.Add(new(p,j.ZoneIds,j.BoundaryIds,o.ZoneAllocations));
                report.Add($"{j.JunctionId}: OVERRIDE point χ={chi:0.###}, n={count}, Σχ={total:0.###}; zone allocation={(o.ZoneAllocations?.Count??0)}");
                continue;
            }

            var top=MapTopology(j.Topology);
            var basis=MapBasis(j.ReferenceDimensionBasis);
            var length=o?.LengthMetres??j.LengthM;
            EpbLinearThermalBridgePerformance? perf=null;
            string status;
            if(o?.PsiWattsPerMetreKelvin is { } declaredPsi)
            {
                perf=new EpbLinearThermalBridgePerformance(
                    j.JunctionId,top,string.IsNullOrWhiteSpace(o.AnnexDetail)?null:o.AnnexDetail,length,declaredPsi,basis,
                    EpbThermalBridgeMethodKind.ExplicitProjectValue,
                    new EpbSourceReference(o.Provenance,null,EvidenceStatus:EpbSourceEvidenceStatus.DeclaredProductData),
                    new[]{"Addressed Stage-C override; AUTO remains active for all other analytical junctions."});
                status="OVERRIDE";
            }
            else if(o is not null && !string.IsNullOrWhiteSpace(o.AnnexDetail))
            {
                perf=Iso14683Calculator.CalculateAnnexC(new Iso14683LinearBridgeInput(j.JunctionId,o.AnnexDetail,top,length,basis));
                status="OVERRIDE_DETAIL";
            }
            else
            {
                var cand=Iso14683Mapping.Candidates(top);
                if(cand.Status==EpbThermalBridgeResolutionStatus.Resolved&&cand.CandidateDetailIds.Count==1)
                {
                    perf=Iso14683Calculator.CalculateAnnexC(new Iso14683LinearBridgeInput(j.JunctionId,cand.CandidateDetailIds[0],top,length,basis));
                    status=o is null?"AUTO":"AUTO_VALUE_WITH_EXPLICIT_ZONE_ALLOCATION";
                }
                else
                {
                    report.Add($"{j.JunctionId}: UNRESOLVED ({string.Join(",",cand.CandidateDetailIds)}) — no detail guessed");
                    continue;
                }
            }
            var resolvedPerf=perf ?? throw new InvalidOperationException($"Thermal bridge {j.JunctionId} did not resolve a performance record.");
            lines.Add(new(resolvedPerf,j.JunctionId,j.ZoneIds,j.BoundaryIds,j.OpeningIds,o?.ZoneAllocations));
            report.Add($"{j.JunctionId}: {status} {resolvedPerf.StandardDetailId??"declared"}, L={resolvedPerf.LengthMetres:0.###}, ψ={resolvedPerf.LinearThermalTransmittanceWattsPerMetreKelvin:0.###}; zone allocation={(o?.ZoneAllocations?.Count??0)}");
        }

        foreach(var o in overrides.Where(x=>!used.Contains(x.TargetId)))
        {
            if(o.Kind==EawThermalBridgeOverrideKind.Point)
            {
                var chi=o.ChiWattsPerKelvin!.Value;
                var count=o.Count is >0 ? o.Count.Value : 1;
                var total=chi*count;
                points.Add(new(
                    new EpbPointThermalBridgePerformance(o.TargetId,total,EpbPointThermalBridgePolicy.ExplicitValue,new EpbSourceReference(o.Provenance,null,EvidenceStatus:EpbSourceEvidenceStatus.DeclaredProductData)),
                    ZoneAllocations:o.ZoneAllocations));
                report.Add($"{o.TargetId}: OVERRIDE point explicit target; χ={chi:0.###}, n={count}, Σχ={total:0.###}");
            }
            else report.Add($"{o.TargetId}: INVALID linear override target not found in Building Model");
        }
        return(lines,points,string.Join(Environment.NewLine,report));
    }
    private static EpbDimensionSystem MapBasis(AnalyticalDimensionBasisKind x)=>x switch{AnalyticalDimensionBasisKind.External=>EpbDimensionSystem.External,AnalyticalDimensionBasisKind.OverallInternal=>EpbDimensionSystem.OverallInternal,AnalyticalDimensionBasisKind.Internal=>EpbDimensionSystem.Internal,_=>throw new InvalidOperationException("Analytical junction has no dimension basis.")};
    private static EpbThermalBridgeTopology MapTopology(AnalyticalJunctionTopologyKind x)=>x switch{AnalyticalJunctionTopologyKind.RoofWall=>EpbThermalBridgeTopology.RoofWall,AnalyticalJunctionTopologyKind.ExternalCorner=>EpbThermalBridgeTopology.ExternalCorner,AnalyticalJunctionTopologyKind.IntermediateFloorExternalWall=>EpbThermalBridgeTopology.IntermediateFloorExternalWall,AnalyticalJunctionTopologyKind.InternalWallExternalEnvelope=>EpbThermalBridgeTopology.InternalWallExternalEnvelope,AnalyticalJunctionTopologyKind.GroundFloorExternalWall=>EpbThermalBridgeTopology.GroundFloorExternalWall,AnalyticalJunctionTopologyKind.OpeningExternalWall=>EpbThermalBridgeTopology.OpeningExternalWall,AnalyticalJunctionTopologyKind.Balcony=>EpbThermalBridgeTopology.Balcony,AnalyticalJunctionTopologyKind.PillarInExternalWall=>EpbThermalBridgeTopology.PillarInExternalWall,_=>EpbThermalBridgeTopology.Other};
}
