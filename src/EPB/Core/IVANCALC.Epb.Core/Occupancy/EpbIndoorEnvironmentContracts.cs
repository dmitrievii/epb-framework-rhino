using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Core.Occupancy;

/// <summary>Indoor-environment expectation category used by M1-6 style operating-condition providers.</summary>
public enum EpbIndoorEnvironmentCategory
{
    I = 1,
    II = 2,
    III = 3,
    IV = 4,
}

/// <summary>Building-emission class for indoor-air-quality ventilation criteria.</summary>
public enum EpbBuildingPollutionClass
{
    VeryLowPollutingLpb1 = 1,
    LowPollutingLpb2 = 2,
    NonLowPollutingLpb3 = 3,
}

public enum EpbVentilationRequirementMethod
{
    PerceivedAirQualityMethod1 = 1,
    SubstanceDilutionMethod2 = 2,
    PredefinedFlowMethod3 = 3,
}

public enum EpbThermalConditioningMode
{
    MechanicallyHeatedAndCooled,
    HeatedWithoutMechanicalCoolingAdaptive,
    ProjectDefined,
}

public enum EpbOperationalDayType
{
    Weekday,
    Weekend,
    Holiday,
    SpecialDay,
}

/// <summary>Closed numeric interval. The owner of the quantity defines whether its bounds are setpoints or admissible limits.</summary>
public readonly record struct EpbTemperatureRangeC
{
    public double MinimumC { get; }
    public double MaximumC { get; }

    public EpbTemperatureRangeC(double minimumC, double maximumC)
    {
        if (!double.IsFinite(minimumC) || !double.IsFinite(maximumC) || minimumC > maximumC)
            throw new ArgumentOutOfRangeException(nameof(minimumC), "Temperature range must be finite and minimumC <= maximumC.");
        MinimumC = minimumC;
        MaximumC = maximumC;
    }
}

/// <summary>One 24-hour set of diversity factors. Hour index 0 corresponds to source-table hour 1.</summary>
public sealed record EpbHourlyDiversityProfile
{
    public IReadOnlyList<double> Occupants { get; }
    public IReadOnlyList<double> Appliances { get; }
    public IReadOnlyList<double> Lighting { get; }

    public EpbHourlyDiversityProfile(
        IReadOnlyList<double> occupants,
        IReadOnlyList<double> appliances,
        IReadOnlyList<double> lighting)
    {
        Occupants = Validate(occupants, nameof(occupants));
        Appliances = Validate(appliances, nameof(appliances));
        Lighting = Validate(lighting, nameof(lighting));
    }

    public double Factor(string load, int sourceHour1To24)
    {
        if (sourceHour1To24 is < 1 or > 24)
            throw new ArgumentOutOfRangeException(nameof(sourceHour1To24), "Source-table hour must be in 1..24.");
        var values = load.Trim().ToUpperInvariant() switch
        {
            "OCCUPANTS" => Occupants,
            "APPLIANCES" => Appliances,
            "LIGHTING" => Lighting,
            _ => throw new ArgumentOutOfRangeException(nameof(load), load, "Use OCCUPANTS, APPLIANCES or LIGHTING."),
        };
        return values[sourceHour1To24 - 1];
    }

    private static IReadOnlyList<double> Validate(IReadOnlyList<double> values, string name)
    {
        if (values is null || values.Count != 24)
            throw new ArgumentException("Hourly diversity profile must contain exactly 24 values.", name);
        var copy = values.ToArray();
        if (copy.Any(x => !double.IsFinite(x) || x < 0d))
            throw new ArgumentOutOfRangeException(name, "Hourly diversity factors must be finite and non-negative.");
        return Array.AsReadOnly(copy);
    }
}

/// <summary>
/// Generic occupancy/operating-profile contract. Nullable quantities are deliberately preserved as missing;
/// a downstream model must not infer a value merely to complete a vector.
/// </summary>
public sealed record EpbOccupancyOperatingProfile(
    string Id,
    string DisplayName,
    double OperationStartHour,
    double OperationEndHour,
    double BreaksInsideRangeHours,
    double DaysPerWeek,
    double HoursPerDay,
    double HoursPerYear,
    double? OccupancyAreaM2PerPerson,
    double? OccupantsTotalGainWm2,
    double? OccupantsDryGainWm2,
    double? AppliancesGainWm2,
    double? LightingGainWm2,
    double? MoistureProductionGm2h,
    double? Co2ProductionLm2h,
    double? MinOperativeTemperatureUnoccupiedC,
    double? MaxOperativeTemperatureUnoccupiedC,
    double? MinOperativeTemperatureOccupiedC,
    double? MaxOperativeTemperatureOccupiedC,
    double? MinimumVentilationRateLpsM2,
    double? VentilationRateForCo2LpsM2,
    double? MaxCo2AboveOutdoorPpm,
    double? MinRelativeHumidityPercent,
    double? MaxRelativeHumidityPercent,
    double? LightingIlluminanceLux,
    double? DomesticHotWaterLm2Year,
    EpbHourlyDiversityProfile Weekday,
    EpbHourlyDiversityProfile Weekend,
    EpbSourceReference Provenance)
{
    /// <summary>Optional explicit holiday schedule. Null means the provider has not authored a holiday profile.</summary>
    /// <summary>Explicit source-backed metabolic and clothing properties. These are NOT energy gains.
    /// The owning hourly coupled solver replaces legacy person-gain estimates exactly once.</summary>
    public EpbSiaHumanPhysiology? HumanPhysiology { get; init; }

    public EpbHourlyDiversityProfile? Holiday { get; init; }

    /// <summary>Optional explicit special-day schedule. Null means the provider has not authored one.</summary>
    public EpbHourlyDiversityProfile? SpecialDay { get; init; }

    /// <summary>Optional twelve monthly schedule multipliers. These are profile/calendar modifiers, not energy-normalization factors.</summary>
    public IReadOnlyList<double>? MonthlyScheduleModifiers { get; init; }

    /// <summary>Optional generic lighting-runtime intent carried by the use profile. Installed connected power remains owned by the lighting system.</summary>
    public EpbLightingRuntimeControl? LightingRuntimeControl { get; init; }

    /// <summary>Optional use-owned ventilation runtime profile. It is a dimensionless availability/modulation schedule only; design airflow and fan/AHU physics remain system-owned.</summary>
    public EpbVentilationRuntimeProfile? VentilationRuntimeProfile { get; init; }

    /// <summary>Optional process-electricity reference owned by the use profile. It does not imply a thermal gain unless the source explicitly defines one.</summary>
    public EpbProcessLoadReference? ProcessLoadReference { get; init; }

    /// <summary>Optional area-normalized ventilation requirement reference. This is never actual airflow and cannot by itself drive the ISO 52016 ventilation boundary.</summary>
    public EpbVentilationRequirementReference? VentilationRequirementReference { get; init; }

    public double OccupancyFactor(EpbOperationalDayType dayType, int sourceHour1To24) =>
        Select(dayType).Factor("OCCUPANTS", sourceHour1To24);

    public EpbHourlyDiversityProfile Select(EpbOperationalDayType dayType) => dayType switch
    {
        EpbOperationalDayType.Weekday => Weekday,
        EpbOperationalDayType.Weekend => Weekend,
        EpbOperationalDayType.Holiday when Holiday is not null => Holiday,
        EpbOperationalDayType.SpecialDay when SpecialDay is not null => SpecialDay,
        EpbOperationalDayType.Holiday => Weekend,
        EpbOperationalDayType.SpecialDay => Weekday,
        _ => throw new ArgumentOutOfRangeException(nameof(dayType), dayType, null),
    };

    public double MonthlyModifier(int monthOneBased)
    {
        if(monthOneBased is <1 or >12) throw new ArgumentOutOfRangeException(nameof(monthOneBased));
        if(MonthlyScheduleModifiers is null) return 1d;
        if(MonthlyScheduleModifiers.Count!=12) throw new InvalidOperationException($"Profile '{Id}' MonthlyScheduleModifiers must contain exactly 12 values.");
        var value=MonthlyScheduleModifiers[monthOneBased-1];
        if(!double.IsFinite(value)||value<0d) throw new InvalidOperationException($"Profile '{Id}' monthly modifier {monthOneBased} is invalid: {value}.");
        return value;
    }
}

public enum EpbProcessLoadScheduleKind
{
    ApplianceSchedule,
}

/// <summary>Use-owned process-electricity reference. Electrical demand, runtime schedule and zone heat conversion remain explicitly separated.</summary>
public sealed record EpbProcessLoadReference(
    double ConnectedElectricalPowerWm2,
    EpbProcessLoadScheduleKind ScheduleKind,
    double? ZoneSensibleHeatGainFraction,
    string Basis,
    EpbSourceReference Provenance)
{
    public void Validate()
    {
        if(!double.IsFinite(ConnectedElectricalPowerWm2)||ConnectedElectricalPowerWm2<0d) throw new ArgumentOutOfRangeException(nameof(ConnectedElectricalPowerWm2));
        if(ZoneSensibleHeatGainFraction is { } f && (!double.IsFinite(f)||f is <0d or >1d)) throw new ArgumentOutOfRangeException(nameof(ZoneSensibleHeatGainFraction));
        if(string.IsNullOrWhiteSpace(Basis)) throw new ArgumentException("Process-load basis is required.",nameof(Basis));
    }
}

/// <summary>Area-normalized outdoor-air requirement evidence. It is intentionally not an actual-airflow model or a system design-flow owner.</summary>
public sealed record EpbVentilationRequirementReference(
    double? NonPersonOutdoorAirLpsM2,
    double? ProcessOutdoorAirLpsM2,
    double? PersonOutdoorAirLpsM2,
    string Basis,
    EpbSourceReference Provenance)
{
    public double KnownComponentTotalLpsM2 => (NonPersonOutdoorAirLpsM2??0d)+(ProcessOutdoorAirLpsM2??0d)+(PersonOutdoorAirLpsM2??0d);
    public void Validate()
    {
        static void Check(double? v,string n){if(v is { } x && (!double.IsFinite(x)||x<0d))throw new ArgumentOutOfRangeException(n);}
        Check(NonPersonOutdoorAirLpsM2,nameof(NonPersonOutdoorAirLpsM2));
        Check(ProcessOutdoorAirLpsM2,nameof(ProcessOutdoorAirLpsM2));
        Check(PersonOutdoorAirLpsM2,nameof(PersonOutdoorAirLpsM2));
        if(string.IsNullOrWhiteSpace(Basis)) throw new ArgumentException("Ventilation-requirement-reference basis is required.",nameof(Basis));
    }
}

public enum EpbVentilationRuntimeProfileKind
{
    SourceSchedule,
}

/// <summary>Dimensionless use-owned mechanical-ventilation runtime schedule. This never owns design airflow, fan power, heat recovery or pressure/IAQ physics.</summary>
public sealed record EpbVentilationRuntimeProfile(
    EpbVentilationRuntimeProfileKind Kind,
    IReadOnlyList<double> Weekday24,
    IReadOnlyList<double> Weekend24,
    string Basis,
    EpbSourceReference Provenance)
{
    public IReadOnlyList<double>? Holiday24 { get; init; }
    public IReadOnlyList<double>? SpecialDay24 { get; init; }

    public double Factor(EpbOperationalDayType dayType,int sourceHour1To24)
    {
        Validate();
        if(sourceHour1To24 is <1 or >24) throw new ArgumentOutOfRangeException(nameof(sourceHour1To24));
        var row=dayType switch
        {
            EpbOperationalDayType.Weekday=>Weekday24,
            EpbOperationalDayType.Weekend=>Weekend24,
            EpbOperationalDayType.Holiday when Holiday24 is not null=>Holiday24,
            EpbOperationalDayType.SpecialDay when SpecialDay24 is not null=>SpecialDay24,
            EpbOperationalDayType.Holiday=>Weekend24,
            EpbOperationalDayType.SpecialDay=>Weekday24,
            _=>throw new ArgumentOutOfRangeException(nameof(dayType),dayType,null),
        };
        return row[sourceHour1To24-1];
    }

    public void Validate()
    {
        static void Check(IReadOnlyList<double>? x,string n,bool required)
        {
            if(x is null){if(required)throw new ArgumentNullException(n);return;}
            if(x.Count!=24)throw new ArgumentException($"{n} must contain exactly 24 values.",n);
            if(x.Any(v=>!double.IsFinite(v)||v is <0d or >1d))throw new ArgumentOutOfRangeException(n,$"{n} values must be finite and in 0..1.");
        }
        Check(Weekday24,nameof(Weekday24),true);Check(Weekend24,nameof(Weekend24),true);Check(Holiday24,nameof(Holiday24),false);Check(SpecialDay24,nameof(SpecialDay24),false);
        if(string.IsNullOrWhiteSpace(Basis))throw new ArgumentException("Ventilation runtime profile basis is required.",nameof(Basis));
    }
}

public enum EpbLightingRuntimeControlKind
{
    ProfileSchedule,
    DaylightResponsive,
    IlluminanceClosedLoop,
}

/// <summary>Use-owned lighting-control intent. It never owns installed lamp/luminaire power or product properties.</summary>
/// <summary>Explicit ISO 52016-3 Eq. (2)/(4) simplified desk-illuminance inputs.
/// All geometry/photometric coefficients are source-owned; never derived from gTot or a SIA schedule.
/// A single representative transparent element defines the reference work plane.</summary>
public sealed record EpbLightingDaylightDeskModel(
    string TransparentElementId,
    double LuminousEfficacyLumensPerWatt,
    double HeightAboveOneMetre,
    double DaylightCoefficientPerMetre,
    double DaylightOffsetLux,
    string SourceId)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(TransparentElementId)||string.IsNullOrWhiteSpace(SourceId)||
           !SourceId.StartsWith("MODEL:",StringComparison.Ordinal) && !SourceId.StartsWith("MEASURED:",StringComparison.Ordinal))
            throw new ArgumentException("WP014-R1: desk geometry and provenance must be source-backed.");
        if(!double.IsFinite(LuminousEfficacyLumensPerWatt)||LuminousEfficacyLumensPerWatt<=0||
           !double.IsFinite(HeightAboveOneMetre)||HeightAboveOneMetre<0||
           !double.IsFinite(DaylightCoefficientPerMetre)||DaylightCoefficientPerMetre<0||
           !double.IsFinite(DaylightOffsetLux)||DaylightOffsetLux<0)
            throw new ArgumentOutOfRangeException(nameof(LuminousEfficacyLumensPerWatt),"Invalid Eq. (2)/(4) source coefficient.");
    }
}

/// <summary>Measured or manufacturer-backed electrical input at a given light-output fraction.
/// Values (0,0) and (1,1) are required; intermediate points are interpolated, never guessed.</summary>
public sealed record EpbLightingDimmingPoint(double LightOutputFraction,double ElectricalPowerFraction);

/// <summary>Independently switched non-dimmable group. Capacity is the fraction of installed
/// electrical input; LuxContribution is its declared contribution at the chosen work plane.</summary>
public sealed record EpbLightingSwitchGroup(string GroupId,double LuxContribution,double ElectricalCapacityFraction);

public sealed record EpbLightingRuntimeControl(
    EpbLightingRuntimeControlKind Kind,
    double TargetIlluminanceLux,
    double MinimumPowerFraction,
    string Basis,
    EpbSourceReference Provenance)
{
    /// <summary>Physical light-availability feedback, not the SIA relative-tau-v research correction.</summary>
    public EpbLightingDaylightDeskModel? DeskIlluminanceModel { get; init; }
    /// <summary>Artificial lux at the task plane when the complete installed circuit is at full output.</summary>
    public double? RatedArtificialIlluminanceLux { get; init; }
    /// <summary>Source-backed output-to-electrical-power curve. Required only if the system actually supports dimming.</summary>
    public IReadOnlyList<EpbLightingDimmingPoint>? DimmingCurve { get; init; }
    /// <summary>Explicit switching groups for partial ON/OFF without dimming; otherwise the whole circuit switches at 0/100%.</summary>
    public IReadOnlyList<EpbLightingSwitchGroup>? SwitchingGroups { get; init; }
    /// <summary>Optional control deadbands, in lux. 0/0 is a memoryless threshold; controller state is committed once per hour.</summary>
    public double SwitchOnDeficitLux { get; init; }
    public double SwitchOffSurplusLux { get; init; }

    /// <summary>Optional visible-transmittance reference used by source-backed relative daylight/shading corrections. It is not a glazing-system owner.</summary>
    public double? ReferenceVisibleTransmittance { get; init; }

    /// <summary>Optional 24-hour source control-availability profile. It gates whether daylight loss may activate artificial lighting; installed power remains system-owned.</summary>
    public IReadOnlyList<double>? SourceAvailability24 { get; init; }

    public void Validate()
    {
        if(!double.IsFinite(TargetIlluminanceLux)||TargetIlluminanceLux<0d) throw new ArgumentOutOfRangeException(nameof(TargetIlluminanceLux));
        if(!double.IsFinite(MinimumPowerFraction)||MinimumPowerFraction is <0d or >1d) throw new ArgumentOutOfRangeException(nameof(MinimumPowerFraction));
        if(Kind==EpbLightingRuntimeControlKind.IlluminanceClosedLoop)
        {
            DeskIlluminanceModel?.Validate();
            if(DeskIlluminanceModel is null || RatedArtificialIlluminanceLux is not >0d ||
               !double.IsFinite(RatedArtificialIlluminanceLux.Value))
                throw new InvalidOperationException("WP014-R1-HOLD: calibrated desk illuminance and full-output artificial lux are required.");
        }
        if(!double.IsFinite(SwitchOnDeficitLux)||SwitchOnDeficitLux<0||
           !double.IsFinite(SwitchOffSurplusLux)||SwitchOffSurplusLux<0)
            throw new ArgumentOutOfRangeException(nameof(SwitchOnDeficitLux));
        if(DimmingCurve is not null)
        {
            if(DimmingCurve.Count<2 || DimmingCurve[0]!=new EpbLightingDimmingPoint(0,0) ||
               DimmingCurve[^1]!=new EpbLightingDimmingPoint(1,1))
                throw new InvalidOperationException("WP014-R1-HOLD: dimming curve must start (0,0), end (1,1).");
            for(var i=0;i<DimmingCurve.Count;i++)
            {
                var p=DimmingCurve[i];
                if(!double.IsFinite(p.LightOutputFraction)||!double.IsFinite(p.ElectricalPowerFraction)||
                   p.LightOutputFraction is <0 or >1 ||p.ElectricalPowerFraction is <0 or >1 ||
                   i>0 && (p.LightOutputFraction<=DimmingCurve[i-1].LightOutputFraction ||
                            p.ElectricalPowerFraction<=DimmingCurve[i-1].ElectricalPowerFraction))
                    throw new InvalidOperationException("WP014-R1-HOLD: nonmonotone dimming characteristic.");
            }
        }
        if(SwitchingGroups is not null)
        {
            if(SwitchingGroups.Count==0 || SwitchingGroups.Any(g=>string.IsNullOrWhiteSpace(g.GroupId)||
               !double.IsFinite(g.LuxContribution)||g.LuxContribution<=0||
               !double.IsFinite(g.ElectricalCapacityFraction)||g.ElectricalCapacityFraction<=0)||
               SwitchingGroups.Select(g=>g.GroupId).Distinct(StringComparer.Ordinal).Count()!=SwitchingGroups.Count ||
               Math.Abs(SwitchingGroups.Sum(g=>g.ElectricalCapacityFraction)-1)>1e-8 ||
               (RatedArtificialIlluminanceLux is { } fullLux && Math.Abs(SwitchingGroups.Sum(g=>g.LuxContribution)-fullLux)>1e-5))
                throw new InvalidOperationException("WP014-R1-HOLD: invalid source-owned switching groups.");
        }
        if(ReferenceVisibleTransmittance is { } tv && (!double.IsFinite(tv)||tv is <=0d or >1d)) throw new ArgumentOutOfRangeException(nameof(ReferenceVisibleTransmittance));
        if(SourceAvailability24 is not null)
        {
            if(SourceAvailability24.Count!=24) throw new ArgumentException("Lighting SourceAvailability24 must contain exactly 24 values.",nameof(SourceAvailability24));
            if(SourceAvailability24.Any(x=>!double.IsFinite(x)||x is <0d or >1d)) throw new ArgumentOutOfRangeException(nameof(SourceAvailability24),"Lighting availability values must be finite and in 0..1.");
        }
        if(string.IsNullOrWhiteSpace(Basis)) throw new ArgumentException("Lighting runtime control basis is required.",nameof(Basis));
    }
}

/// <summary>
/// Requirement-only outdoor airflow. This type is intentionally distinct from any actual airflow produced by
/// infiltration/natural/mechanical airflow models.
/// </summary>
public sealed record EpbVentilationRequirement(
    EpbVentilationRequirementMethod Method,
    double DesignOutdoorAirflowLps,
    string Basis,
    EpbSourceReference Provenance,
    IReadOnlyList<string>? Diagnostics = null)
{
    public bool IsActualAirflow => false;
}

public sealed record EpbHourlyOperatingState(
    DateOnly Date,
    int SourceHour1To24,
    EpbOperationalDayType DayType,
    double OccupancyFactor,
    double ApplianceFactor,
    double LightingFactor,
    double? OccupantsDryGainWm2,
    double? AppliancesGainWm2,
    double? LightingGainWm2,
    double? MoistureProductionGm2h,
    double? Co2ProductionLm2h,
    double? MinOperativeTemperatureC,
    double? MaxOperativeTemperatureC,
    double? MinimumVentilationRateLpsM2)
{
    /// <summary>Optional dimensionless use-owned ventilation runtime factor. Null means no use-profile runtime schedule is authored.</summary>
    public double? VentilationRuntimeFactor { get; init; }

    /// <summary>Hourly process electrical demand density. It is not included in zone sensible gains unless a separate heat-conversion owner says so.</summary>
    public double? ProcessElectricalPowerWm2 { get; init; }

    /// <summary>Requirement-only ventilation evidence retained for the hour. It is never interpreted as actual airflow.</summary>
    public EpbVentilationRequirementReference? VentilationRequirementReference { get; init; }
}

/// <summary>Minimal calendar boundary. The default implementation may classify only weekday/weekend.</summary>
public interface IEpbOperationalCalendar
{
    EpbOperationalDayType GetDayType(DateOnly date);
}

public sealed class EpbWeekdayWeekendCalendar : IEpbOperationalCalendar
{
    public EpbOperationalDayType GetDayType(DateOnly date) => date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
        ? EpbOperationalDayType.Weekend
        : EpbOperationalDayType.Weekday;
}

/// <summary>Source-resolved SIA human inputs. Two clothing reference values are
/// interpolated in the actual indoor air temperature; this interpolation is a
/// declared EAW modelling rule, not a claimed SIA normative equation.</summary>
public sealed record EpbSiaHumanPhysiology(
    double MetabolicRateMet, double HeatingClothingClo, double CoolingClothingClo,
    double HeatingReferenceC, double CoolingReferenceC, double ExternalWorkMet,
    string IndependentSource);
