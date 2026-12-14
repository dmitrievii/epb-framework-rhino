using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Physical, unit-safe EN 15316-3:2017 selected-equation kernel. Only one executable
/// interpretation of heat/enthalpy conservation is provided. 2014 prEN workbook and
/// CEN/TR 15316-6-3 are SECONDARY validation evidence, not authoritative 2017 code.
/// The module does NOT register any H505x final energy and does NOT replace the
/// existing Stage 4C.3 physical hydraulic solver or invent its frozen inputs.
/// </summary>
public static class En15316Part3PhysicalRuntime
{
    public const string Source = "BS EN 15316-3:2017; physical first-law / unit-checked selected scope";
    public enum Service { Heating, Cooling, DomesticHotWater }

    /// <summary>Positive heat is transferred FROM the circuit water TO its surroundings.
    /// A negative signed heat flux is a physical gain into the water, not a 'negative loss'
    /// to silently discard. Conditioned-space gain is returned separately.</summary>
    public sealed record PipeSection(string Id, string ZoneId, Service Service,
        double PsiWattsPerMetreKelvin, double LengthMetres,
        double EquivalentLengthMetres, double MeanWaterCelsius,
        double AmbientCelsius, double OperationHours, bool IsConditionedSpace,
        string Provenance);

    public sealed record PipeResult(string Id, string ZoneId, Service Service,
        double HeatWaterToAmbientKwh, double HeatWaterToConditionedZoneKwh,
        double HeatWaterToExternalKwh, double CoolingPenaltyInZoneKwh);

    public sealed record DistributionLedger(IReadOnlyList<PipeResult> Sections,
        double HeatWaterToAmbientKwh, double HeatWaterToConditionedZoneKwh,
        double HeatWaterToExternalKwh, double CoolingPenaltyInZoneKwh,
        double FirstLawResidualKwh);

    public sealed record PumpDevice(string DeviceId, double FlowCubicMetresPerHour,
        double HeadKilopascals, double ElectricalPowerWatts, double RunningHours,
        string Provenance);

    /// <summary>The owner of the ONE electrical posting is Distribution. Heat returned
    /// to water, to the conditioned zone and to an external sink must be explicitly
    /// sourced and sum to unity. Zero heating/cooling feedback is not assumed.</summary>
    public sealed record PumpHeatFractions(double ToWater, double ToConditionedZone,
        double ToExternal, string Provenance);

    public sealed record PumpResult(string DeviceId, string ElectricityOwner,
        double HydraulicEnergyKwh, double ElectricalEnergyKwh,
        double ToWaterKwh, double ToConditionedZoneKwh,
        double ToExternalKwh, double FirstLawResidualKwh);

    private static double Finite(double x, string name)
    {
        if (!double.IsFinite(x)) throw new InvalidOperationException("EN3-PHYS-001: " + name + " must be finite");
        return x;
    }
    private static double Positive(double x, string name)
    {
        Finite(x,name);
        if (x <= 0d) throw new InvalidOperationException("EN3-PHYS-002: " + name + " must be positive");
        return x;
    }
    private static double Nonnegative(double x, string name)
    {
        Finite(x,name);
        if (x < 0d) throw new InvalidOperationException("EN3-PHYS-003: " + name + " must be nonnegative");
        return x;
    }
    private static void Require(bool ok, string code, string detail)
    {
        if(!ok) throw new InvalidOperationException("EN3-PHYS-" + code + ": " + detail);
    }
    private static bool Close(double a,double b,double tolerance=1e-9) =>
        Math.Abs(a-b)<=tolerance*Math.Max(1d,Math.Abs(a)+Math.Abs(b));
    private static bool ProvenanceIsSourced(string? x) =>
        !string.IsNullOrWhiteSpace(x) &&
        (x.StartsWith("PRODUCT:",StringComparison.Ordinal) ||
         x.StartsWith("MEASURED:",StringComparison.Ordinal) ||
         x.StartsWith("MODEL:",StringComparison.Ordinal) ||
         x.StartsWith("STANDARD:",StringComparison.Ordinal));

    /// <summary>EN 15316-3 Eq. (3), insulation + external film in series;
    /// returns Ψ [W/(m K)]. Both diameters are OUTER boundaries of the
    /// relevant resistance layers, so 'inner' is the pipe exterior before insulation.</summary>
    public static double InsulatedPipePsiWattsPerMetreKelvin(
        double diameterBeforeInsulationM, double diameterAfterInsulationM,
        double insulationConductivityWmK, double ExternalHeatTransferWm2K)
    {
        double d1=Positive(diameterBeforeInsulationM,nameof(diameterBeforeInsulationM));
        double d2=Positive(diameterAfterInsulationM,nameof(diameterAfterInsulationM));
        double lambda=Positive(insulationConductivityWmK,nameof(insulationConductivityWmK));
        double h=Positive(ExternalHeatTransferWm2K,nameof(ExternalHeatTransferWm2K));
        Require(d2>=d1,"004","insulated pipe external diameter smaller than internal boundary");
        return 1d/(Math.Log(d2/d1)/(2d*Math.PI*lambda)+1d/(Math.PI*d2*h));
    }

    /// <summary>EN 15316-3 Eq. (5); bare pipe wall and outside film are in series.</summary>
    public static double BarePipePsiWattsPerMetreKelvin(double PipeInnerDiameterM,
        double PipeOuterDiameterM,double PipeConductivityWmK,double ExternalHeatTransferWm2K)
    {
        var di=Positive(PipeInnerDiameterM,nameof(PipeInnerDiameterM));
        var da=Positive(PipeOuterDiameterM,nameof(PipeOuterDiameterM));
        var lambda=Positive(PipeConductivityWmK,nameof(PipeConductivityWmK));
        var h=Positive(ExternalHeatTransferWm2K,nameof(ExternalHeatTransferWm2K));
        Require(da>=di,"005","bare pipe outer diameter smaller than inner diameter");
        return 1d/(Math.Log(da/di)/(2d*Math.PI*lambda)+1d/(Math.PI*da*h));
    }

    /// <summary>Eq. (7), (17)-(19). Retain the ALGEBRAIC heat direction:
    /// heating pipe T_water exceeds T_ambient yields positive water-to-zone heat;
    /// cooling T_water below T_ambient yields negative water-to-zone heat and positive
    /// additional room cooling requirement. No abs(), max(0) or duplicate credit.</summary>
    public static DistributionLedger EvaluatePipes(IReadOnlyList<PipeSection> sections)
    {
        ArgumentNullException.ThrowIfNull(sections);
        var seen=new HashSet<string>(StringComparer.Ordinal);
        var output=new List<PipeResult>(sections.Count);
        foreach(var s in sections)
        {
            ArgumentNullException.ThrowIfNull(s);
            Require(!string.IsNullOrWhiteSpace(s.Id)&&seen.Add(s.Id) &&
                !string.IsNullOrWhiteSpace(s.ZoneId)&&ProvenanceIsSourced(s.Provenance),
                "006","unique sourced pipe section and ZoneId required");
            Nonnegative(s.PsiWattsPerMetreKelvin,nameof(s.PsiWattsPerMetreKelvin));
            Nonnegative(s.LengthMetres,nameof(s.LengthMetres));
            Nonnegative(s.EquivalentLengthMetres,nameof(s.EquivalentLengthMetres));
            Finite(s.MeanWaterCelsius,nameof(s.MeanWaterCelsius));
            Finite(s.AmbientCelsius,nameof(s.AmbientCelsius));
            Nonnegative(s.OperationHours,nameof(s.OperationHours));
            double signed=s.PsiWattsPerMetreKelvin*(s.LengthMetres+s.EquivalentLengthMetres)*
                (s.MeanWaterCelsius-s.AmbientCelsius)*s.OperationHours/1000d;
            Require(double.IsFinite(signed),"007","pipe heat exchange overflow");
            double inside=s.IsConditionedSpace?signed:0d;
            double outside=s.IsConditionedSpace?0d:signed;
            double cooling=s.Service==Service.Cooling&&s.IsConditionedSpace ? -signed:0d;
            output.Add(new PipeResult(s.Id,s.ZoneId,s.Service,signed,inside,outside,cooling));
        }
        double all=output.Sum(x=>x.HeatWaterToAmbientKwh);
        double inner=output.Sum(x=>x.HeatWaterToConditionedZoneKwh);
        double outer=output.Sum(x=>x.HeatWaterToExternalKwh);
        double coolingTotal=output.Sum(x=>x.CoolingPenaltyInZoneKwh);
        Require(Close(all,inner+outer),"008","water/conditioned/external heat conservation failed");
        return new DistributionLedger(output.AsReadOnly(),all,inner,outer,coolingTotal,all-inner-outer);
    }

    /// <summary>Physically consistent temperature relaxation behind Eq. (11)-(13).
    /// The PDF's Eq. (12) identifies cp with wrong units and qi is W/m while
    /// heat capacities are kWh/K; convert W×h to kWh by /1000 ONCE.
    /// Uses the actual pipe + water total capacitance, without dividing by
    /// (T_initial - T_ambient), so equal temperatures remain well-posed.</summary>
    public static double CoolPipeAfterHours(double InitialC,double AmbientC,
        double PsiWattsPerMetreKelvin,double LengthMetres,double DurationHours,
        double WaterMassKg,double WaterSpecificHeatKwhKgK,
        double PipeMassKg,double PipeSpecificHeatKwhKgK)
    {
        Finite(InitialC,nameof(InitialC));Finite(AmbientC,nameof(AmbientC));
        Nonnegative(PsiWattsPerMetreKelvin,nameof(PsiWattsPerMetreKelvin));
        Nonnegative(LengthMetres,nameof(LengthMetres));
        Nonnegative(DurationHours,nameof(DurationHours));
        Nonnegative(WaterMassKg,nameof(WaterMassKg));
        Nonnegative(WaterSpecificHeatKwhKgK,nameof(WaterSpecificHeatKwhKgK));
        Nonnegative(PipeMassKg,nameof(PipeMassKg));
        Nonnegative(PipeSpecificHeatKwhKgK,nameof(PipeSpecificHeatKwhKgK));
        double capacity=WaterMassKg*WaterSpecificHeatKwhKgK+PipeMassKg*PipeSpecificHeatKwhKgK;
        double conductance=PsiWattsPerMetreKelvin*LengthMetres;
        Require(double.IsFinite(capacity)&&double.IsFinite(conductance),"009","nonfinite pipe heat capacity / conductance");
        if(DurationHours==0||conductance==0)return InitialC;
        Require(capacity>0,"010","nonzero heat exchange requires physical pipe/water heat capacity");
        double exponent=-conductance*DurationHours/(1000d*capacity);
        return AmbientC+(InitialC-AmbientC)*Math.Exp(exponent);
    }

    /// <summary>EN 15316-3 Eqs (8)-(9): each tap expels the stub volume of
    /// hot water. Specific heat must be expressed in kWh/(kg K), not Wh/(kg K).
    /// Signed heat from water to ambient may be negative if water is colder.</summary>
    public static double DhwOpenStubHeatKwh(double StubVolumeM3,
        double TapEventsPerHour,double WaterDensityKgM3,
        double WaterSpecificHeatKwhKgK,double HotWaterC,double AmbientC,
        double IntervalHours)
    {
        Nonnegative(StubVolumeM3,nameof(StubVolumeM3));
        Nonnegative(TapEventsPerHour,nameof(TapEventsPerHour));
        Positive(WaterDensityKgM3,nameof(WaterDensityKgM3));
        Positive(WaterSpecificHeatKwhKgK,nameof(WaterSpecificHeatKwhKgK));
        Finite(HotWaterC,nameof(HotWaterC));Finite(AmbientC,nameof(AmbientC));
        Nonnegative(IntervalHours,nameof(IntervalHours));
        double q=StubVolumeM3*TapEventsPerHour*WaterDensityKgM3*
            WaterSpecificHeatKwhKgK*(HotWaterC-AmbientC)*IntervalHours;
        Require(double.IsFinite(q),"011","nonfinite DHW tapping enthalpy");
        return q;
    }

    /// <summary>One source of truth for pump electricity: measured/product
    /// power is PRIMARY in Stage 4C.3 and is never added to an independent
    /// EN 15316-3 expenditure-factor pump estimate. Fractions are explicit,
    /// physical and exhaustive; no guessed motor/rotor heat distribution.</summary>
    public static PumpResult EvaluatePump(PumpDevice pump,PumpHeatFractions heat)
    {
        ArgumentNullException.ThrowIfNull(pump);
        ArgumentNullException.ThrowIfNull(heat);
        Require(!string.IsNullOrWhiteSpace(pump.DeviceId)&&ProvenanceIsSourced(pump.Provenance)&&
            ProvenanceIsSourced(heat.Provenance),"012","pump, fractions and provenance required");
        Nonnegative(pump.FlowCubicMetresPerHour,nameof(pump.FlowCubicMetresPerHour));
        Nonnegative(pump.HeadKilopascals,nameof(pump.HeadKilopascals));
        Nonnegative(pump.ElectricalPowerWatts,nameof(pump.ElectricalPowerWatts));
        Nonnegative(pump.RunningHours,nameof(pump.RunningHours));
        double fw=Nonnegative(heat.ToWater,nameof(heat.ToWater));
        double fz=Nonnegative(heat.ToConditionedZone,nameof(heat.ToConditionedZone));
        double fe=Nonnegative(heat.ToExternal,nameof(heat.ToExternal));
        Require(Close(fw+fz+fe,1d),"013","pump electric-to-thermal fractions must sum to exactly 1");
        double hydraulicW=pump.HeadKilopascals*pump.FlowCubicMetresPerHour/3.6d;
        double electricW=pump.ElectricalPowerWatts;
        Require(double.IsFinite(hydraulicW)&&hydraulicW<=electricW+1e-8*Math.Max(1,electricW),
            "014","pump hydraulic power exceeds electric input (eta > 1)");
        if(pump.RunningHours>0&&hydraulicW>0)Require(electricW>0,"015","flow/head without electric work");
        // Every joule of pump hydraulic work ultimately dissipates in the closed
        // water circuit; motor waste heat may additionally enter water or zones.
        if(electricW>0)Require(fw+1e-9 >= hydraulicW/electricW,"018",
            "pump-to-water thermal fraction below measured hydraulic work fraction");
        double hydraulic=hydraulicW*pump.RunningHours/1000d;
        double electrical=electricW*pump.RunningHours/1000d;
        double qw=electrical*fw,qz=electrical*fz,qe=electrical*fe;
        Require(Close(electrical,qw+qz+qe),"016","pump first law failed");
        return new PumpResult(pump.DeviceId,"DISTRIBUTION",hydraulic,electrical,qw,qz,qe,
            electrical-qw-qz-qe);
    }

    /// <summary>Whole-building DeviceId uniqueness, shared pump counted exactly
    /// ONCE independent of number of rooms or pipe sections. Never posts H505x.</summary>
    public static IReadOnlyList<PumpResult> EvaluateUniquePumps(
        IReadOnlyList<(PumpDevice Pump,PumpHeatFractions Heat)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var ids=new HashSet<string>(StringComparer.Ordinal);
        var result=new List<PumpResult>(rows.Count);
        foreach(var row in rows)
        {
            ArgumentNullException.ThrowIfNull(row.Pump);
            Require(ids.Add(row.Pump.DeviceId),"017",
                "duplicate distribution pump DeviceId across zones or plants");
            result.Add(EvaluatePump(row.Pump,row.Heat));
        }
        return result.AsReadOnly();
    }
}
