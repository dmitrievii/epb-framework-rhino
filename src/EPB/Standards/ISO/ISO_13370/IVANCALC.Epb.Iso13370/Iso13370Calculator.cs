using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Iso13370;

public sealed record Iso13370SlabOnGroundInput(
    EpbGroundContactGeometry Geometry,
    EpbGroundProperties Ground,
    double WallThicknessMetres,
    double FloorResistanceSquareMetreKelvinPerWatt,
    double InternalSurfaceResistanceSquareMetreKelvinPerWatt = 0.17,
    double ExternalSurfaceResistanceSquareMetreKelvinPerWatt = 0.04,
    EpbGroundThermalBridge? WallFloorThermalBridge = null,
    EpbGroundEdgeInsulation? EdgeInsulation = null);

public sealed record Iso13370MonthlyClimateInput(
    IReadOnlyList<double> MonthlyInternalTemperaturesCelsius,
    IReadOnlyList<double> MonthlyExternalTemperaturesCelsius,
    double AnnualInternalTemperatureCelsius,
    double AnnualExternalTemperatureCelsius,
    double InternalTemperatureAmplitudeKelvin,
    double ExternalTemperatureAmplitudeKelvin,
    double MinimumExternalTemperatureMonth = 1.0);

public sealed record Iso13370PeriodicResult(
    double InternalPeriodicCoefficientWattsPerKelvin,
    double ExternalPeriodicCoefficientWattsPerKelvin,
    double AlphaMonths,
    double BetaMonths,
    double PenetrationDepthMetres,
    IReadOnlyList<double> MonthlyHeatFlowWatts,
    IReadOnlyList<double> MonthlyGroundHeatTransferCoefficientsWattsPerKelvin,
    double HeatingSeasonAdjustedGroundCoefficientWattsPerKelvin,
    double CoolingSeasonAdjustedGroundCoefficientWattsPerKelvin);

public sealed record Iso13370SuspendedFloorInput(
    EpbGroundContactGeometry Geometry,
    EpbGroundProperties Ground,
    double WallThicknessMetres,
    double SuspendedFloorThermalTransmittanceWattsPerSquareMetreKelvin,
    double GroundBaseInsulationResistanceSquareMetreKelvinPerWatt,
    double UnderfloorWallThermalTransmittanceWattsPerSquareMetreKelvin,
    double VentilationOpeningAreaSquareMetresPerPerimeterMetre,
    double WindSpeedMetresPerSecond,
    double WindShieldingFactor,
    EpbGroundThermalBridge? WallFloorThermalBridge = null,
    double InternalSurfaceResistanceSquareMetreKelvinPerWatt = 0.17,
    double ExternalSurfaceResistanceSquareMetreKelvinPerWatt = 0.04);

public sealed record Iso13370HeatedBasementInput(
    EpbGroundContactGeometry Geometry,
    EpbGroundProperties Ground,
    double WallThicknessMetres,
    double BasementFloorResistanceSquareMetreKelvinPerWatt,
    double BasementWallResistanceSquareMetreKelvinPerWatt,
    EpbGroundThermalBridge? WallFloorThermalBridge = null,
    double InternalSurfaceResistanceSquareMetreKelvinPerWatt = 0.17,
    double ExternalSurfaceResistanceSquareMetreKelvinPerWatt = 0.04);

public sealed record Iso13370UnheatedBasementInput(
    Iso13370HeatedBasementInput GroundEnvelope,
    double FloorBetweenInternalAndBasementUValue,
    double BasementWallHeightAboveGroundMetres,
    double BasementWallAboveGroundUValue,
    double VentilationRateAirChangesPerHour = 0.30,
    double BasementAirVolumeCubicMetres = 0.0);

public static class Iso13370Calculator
{
    public static EpbGroundProperties GroundPropertiesFromTable(EpbGroundSoilCategory category)
    {
        var row = Iso13370Tables.Ground(category);
        return new EpbGroundProperties(row.LambdaGround, row.VolumetricHeatCapacity, Iso13370Standard.Source("6.4.1", table: "Table 7"), category);
    }

    public static EpbGroundThermalPerformance CalculateSlabOnGround(Iso13370SlabOnGroundInput input, Iso13370ChoiceSet? choices = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        choices ??= Iso13370ChoiceSet.InformativeAnnexB;
        if (!choices.AllowMethodC) throw new InvalidOperationException("The selected ISO 13370 choice set does not allow Clause 5.2 method c).");
        ValidateGeometry(input.Geometry);

        var a = input.Geometry.AreaSquareMetres;
        var p = input.Geometry.ExposedPerimeterMetres;
        var b = Iso13370Equations.Eq2CharacteristicDimension(a, p);
        var lambda = input.Ground.ThermalConductivityWattsPerMetreKelvin;
        var df = Iso13370Equations.Eq3SlabEquivalentThickness(input.WallThicknessMetres, lambda, input.InternalSurfaceResistanceSquareMetreKelvinPerWatt, input.FloorResistanceSquareMetreKelvinPerWatt, input.ExternalSurfaceResistanceSquareMetreKelvinPerWatt);
        var u0 = df < b
            ? Iso13370Equations.Eq4SlabUValueModerate(b, df, lambda)
            : Iso13370Equations.Eq5SlabUValueWellInsulated(b, df, lambda);

        var diagnostics = new List<string>();
        var u = u0;
        if (input.EdgeInsulation is not null)
        {
            if (!choices.AllowAnnexDEdgeInsulation) throw new InvalidOperationException("Annex D edge-insulation procedure is disabled by the selected choice set.");
            var addR = Iso13370Equations.D2AdditionalThermalResistance(input.EdgeInsulation.ThermalResistanceSquareMetreKelvinPerWatt, input.EdgeInsulation.InsulationThicknessMetres, lambda);
            var addD = Iso13370Equations.D1AdditionalEquivalentThickness(addR, lambda);
            var psiEd = input.EdgeInsulation.Kind switch
            {
                EpbGroundEdgeInsulationKind.Horizontal => Iso13370Equations.D5HorizontalEdgeInsulationPsi(input.EdgeInsulation.WidthOrDepthMetres, df, addD, lambda),
                EpbGroundEdgeInsulationKind.Vertical => Iso13370Equations.D6VerticalEdgeInsulationPsi(input.EdgeInsulation.WidthOrDepthMetres, df, addD, lambda),
                _ => 0.0,
            };
            u = Iso13370Equations.D4SlabUValueWithEdgeInsulation(u0, b, psiEd);
            diagnostics.Add($"ANNEX_D_EDGE_PSI={psiEd:R} W/(mK)");
        }

        double? hg = null;
        if (input.WallFloorThermalBridge?.LinearThermalTransmittanceWattsPerMetreKelvin is double psi)
        {
            hg = Iso13370Equations.Eq1SteadyStateGroundHeatTransferCoefficient(a, u, p, psi);
        }
        else
        {
            diagnostics.Add("ISO13370_WALL_FLOOR_PSI_PENDING_ISO14683_OR_EXPLICIT_INPUT");
        }

        var rEff = Iso13370Equations.Eq20EffectiveFloorResistance(u, input.InternalSurfaceResistanceSquareMetreKelvinPerWatt);
        return new EpbGroundThermalPerformance(
            EpbGroundContactType.SlabOnGround, a, p, b, u, hg,
            input.FloorResistanceSquareMetreKelvinPerWatt, rEff,
            null, null, null, null, null, null, null,
            Iso13370Standard.Source("7.1", note: "Slab-on-ground calculation using Clause 5.2 method c)."), diagnostics);
    }

    public static Iso13370PeriodicResult CalculateSlabMonthly(
        Iso13370SlabOnGroundInput input,
        Iso13370MonthlyClimateInput climate,
        Iso13370ChoiceSet? choices = null)
    {
        var steady = CalculateSlabOnGround(input, choices);
        if (!steady.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin.HasValue)
            throw new Iso13370DependencyRequiredException("EN_ISO_14683", "Monthly method requires a complete wall/floor linear transmittance term. Supply explicit Psi_wf now or integrate ISO 14683.");
        ValidateTwelveMonths(climate);

        var lambda = input.Ground.ThermalConductivityWattsPerMetreKelvin;
        var delta = Iso13370Equations.H1PeriodicPenetrationDepth(lambda, input.Ground.VolumetricHeatCapacityJoulesPerCubicMetreKelvin);
        var df = Iso13370Equations.Eq3SlabEquivalentThickness(input.WallThicknessMetres, lambda, input.InternalSurfaceResistanceSquareMetreKelvinPerWatt, input.FloorResistanceSquareMetreKelvinPerWatt, input.ExternalSurfaceResistanceSquareMetreKelvinPerWatt);
        var hPi = Iso13370Equations.H2SlabInternalPeriodicCoefficient(input.Geometry.AreaSquareMetres, lambda, df, delta);
        var phase = input.EdgeInsulation is null
            ? Iso13370Tables.PhaseDifferenceTableH2("slab_no_edge_insulation")
            : input.EdgeInsulation.Kind == EpbGroundEdgeInsulationKind.Horizontal
                ? Iso13370Tables.PhaseDifferenceTableH2("slab_internal_horizontal_edge_insulation")
                : Iso13370Tables.PhaseDifferenceTableH2("slab_vertical_or_external_edge_insulation");

        double hPe;
        if (input.EdgeInsulation is null || input.EdgeInsulation.Kind == EpbGroundEdgeInsulationKind.None)
        {
            hPe = Iso13370Equations.H3SlabExternalPeriodicCoefficient(input.Geometry.ExposedPerimeterMetres, lambda, delta, df);
        }
        else
        {
            var addR = Iso13370Equations.D2AdditionalThermalResistance(input.EdgeInsulation.ThermalResistanceSquareMetreKelvinPerWatt, input.EdgeInsulation.InsulationThicknessMetres, lambda);
            var addD = Iso13370Equations.D1AdditionalEquivalentThickness(addR, lambda);
            hPe = input.EdgeInsulation.Kind == EpbGroundEdgeInsulationKind.Horizontal
                ? Iso13370Equations.H4HorizontalEdgeExternalPeriodicCoefficient(input.Geometry.ExposedPerimeterMetres, lambda, delta, df, addD, input.EdgeInsulation.WidthOrDepthMetres)
                : Iso13370Equations.H5VerticalEdgeExternalPeriodicCoefficient(input.Geometry.ExposedPerimeterMetres, lambda, delta, df, addD, input.EdgeInsulation.WidthOrDepthMetres);
        }

        var hg = steady.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin.Value;
        var flows = Enumerable.Range(1, 12).Select(m => Iso13370Equations.C3MonthlyHeatFlowSinusoidal(
            hg,
            climate.AnnualInternalTemperatureCelsius,
            climate.AnnualExternalTemperatureCelsius,
            hPi,
            climate.InternalTemperatureAmplitudeKelvin,
            hPe,
            climate.ExternalTemperatureAmplitudeKelvin,
            m,
            climate.MinimumExternalTemperatureMonth,
            phase.AlphaMonths,
            phase.BetaMonths)).ToArray();
        var monthlyHg = flows.Select(phi => Iso13370Equations.C10MonthlyGroundHeatTransferCoefficient(phi, climate.AnnualInternalTemperatureCelsius, climate.AnnualExternalTemperatureCelsius)).ToArray();
        var heatIdx = new[] { 9, 10, 11, 0, 1, 2 }; // Oct-Mar, northern hemisphere
        var coolIdx = new[] { 3, 4, 5, 6, 7, 8 }; // Apr-Sep
        var hAdj = Iso13370Equations.C11HeatingSeasonAdjustedGroundCoefficient(heatIdx.Select(i => monthlyHg[i]).ToArray(), heatIdx.Select(i => climate.MonthlyInternalTemperaturesCelsius[i]).ToArray(), heatIdx.Select(i => climate.MonthlyExternalTemperaturesCelsius[i]).ToArray(), climate.AnnualInternalTemperatureCelsius, climate.AnnualExternalTemperatureCelsius);
        var cAdj = Iso13370Equations.C12CoolingSeasonAdjustedGroundCoefficient(coolIdx.Select(i => monthlyHg[i]).ToArray(), coolIdx.Select(i => climate.MonthlyInternalTemperaturesCelsius[i]).ToArray(), coolIdx.Select(i => climate.MonthlyExternalTemperaturesCelsius[i]).ToArray(), climate.AnnualInternalTemperatureCelsius, climate.AnnualExternalTemperatureCelsius);
        return new Iso13370PeriodicResult(hPi, hPe, phase.AlphaMonths, phase.BetaMonths, delta, flows, monthlyHg, hAdj, cAdj);
    }

    public static EpbGroundThermalPerformance CalculateSuspendedFloor(Iso13370SuspendedFloorInput input, Iso13370ChoiceSet? choices = null)
    {
        ArgumentNullException.ThrowIfNull(input); choices ??= Iso13370ChoiceSet.InformativeAnnexB; ValidateGeometry(input.Geometry);
        var a=input.Geometry.AreaSquareMetres; var p=input.Geometry.ExposedPerimeterMetres; var b=Iso13370Equations.Eq2CharacteristicDimension(a,p);
        var lambda=input.Ground.ThermalConductivityWattsPerMetreKelvin;
        var dg=Iso13370Equations.Eq9SuspendedGroundEquivalentThickness(input.WallThicknessMetres,lambda,input.InternalSurfaceResistanceSquareMetreKelvinPerWatt,input.GroundBaseInsulationResistanceSquareMetreKelvinPerWatt,input.ExternalSurfaceResistanceSquareMetreKelvinPerWatt);
        var ug=input.Geometry.BasementDepthMetres > 0.5
            ? throw new Iso13370DependencyRequiredException("EN_ISO_13370_CLAUSE_7_3", "Underfloor base deeper than 0.5 m requires the basement-analogous G.2 route with basement floor/wall properties.")
            : Iso13370Equations.Eq10SuspendedGroundUValue(b,dg,lambda);
        var ux=Iso13370Equations.Eq11UnderfloorExternalExchangeUValue(input.Geometry.FloorHeightAboveGroundMetres,input.UnderfloorWallThermalTransmittanceWattsPerSquareMetreKelvin,b,input.VentilationOpeningAreaSquareMetresPerPerimeterMetre,input.WindSpeedMetresPerSecond,input.WindShieldingFactor);
        var u=Iso13370Equations.Eq8SuspendedFloorUValue(input.SuspendedFloorThermalTransmittanceWattsPerSquareMetreKelvin,ug,ux);
        var diagnostics=new List<string>(); double? hg=null;
        if(input.WallFloorThermalBridge?.LinearThermalTransmittanceWattsPerMetreKelvin is double psi) hg=Iso13370Equations.Eq1SteadyStateGroundHeatTransferCoefficient(a,u,p,psi);
        else diagnostics.Add("ISO13370_WALL_FLOOR_PSI_PENDING_ISO14683_OR_EXPLICIT_INPUT");
        return new EpbGroundThermalPerformance(EpbGroundContactType.SuspendedFloor,a,p,b,u,hg,null,Iso13370Equations.Eq20EffectiveFloorResistance(u,input.InternalSurfaceResistanceSquareMetreKelvinPerWatt),null,null,null,null,null,null,null,Iso13370Standard.Source("7.2"),diagnostics);
    }

    public static EpbGroundThermalPerformance CalculateHeatedBasement(Iso13370HeatedBasementInput input, Iso13370ChoiceSet? choices = null)
    {
        ArgumentNullException.ThrowIfNull(input); choices ??= Iso13370ChoiceSet.InformativeAnnexB; ValidateGeometry(input.Geometry);
        var a=input.Geometry.AreaSquareMetres; var p=input.Geometry.ExposedPerimeterMetres; var z=input.Geometry.BasementDepthMetres;
        if(z<=0) throw new ArgumentOutOfRangeException(nameof(input),"Heated-basement route requires z > 0; use slab-on-ground when z=0.");
        var b=Iso13370Equations.Eq2CharacteristicDimension(a,p); var lambda=input.Ground.ThermalConductivityWattsPerMetreKelvin;
        var df=Iso13370Equations.Eq12BasementFloorEquivalentThickness(input.WallThicknessMetres,lambda,input.InternalSurfaceResistanceSquareMetreKelvinPerWatt,input.BasementFloorResistanceSquareMetreKelvinPerWatt,input.ExternalSurfaceResistanceSquareMetreKelvinPerWatt);
        var uf=(df+0.5*z)<b?Iso13370Equations.Eq13BasementFloorUValueModerate(b,df,z,lambda):Iso13370Equations.Eq14BasementFloorUValueWellInsulated(b,df,z,lambda);
        var dwb=Iso13370Equations.Eq15BasementWallEquivalentThickness(lambda,input.InternalSurfaceResistanceSquareMetreKelvinPerWatt,input.BasementWallResistanceSquareMetreKelvinPerWatt,input.ExternalSurfaceResistanceSquareMetreKelvinPerWatt);
        var uw=Iso13370Equations.Eq16BasementWallUValue(z,df,dwb,lambda);
        var ueff=Iso13370Equations.Eq17WholeHeatedBasementEffectiveUValue(a,uf,z,p,uw);
        var diagnostics=new List<string>{$"Ufg;b={uf:R}", $"Uwg;b={uw:R}"}; double? hg=null;
        if(input.WallFloorThermalBridge?.LinearThermalTransmittanceWattsPerMetreKelvin is double psi) hg=Iso13370Equations.Eq18HeatedBasementGroundHeatTransferCoefficient(a,uf,z,p,uw,psi);
        else diagnostics.Add("ISO13370_WALL_FLOOR_PSI_PENDING_ISO14683_OR_EXPLICIT_INPUT");
        return new EpbGroundThermalPerformance(EpbGroundContactType.HeatedBasement,a,p,b,ueff,hg,input.BasementFloorResistanceSquareMetreKelvinPerWatt,Iso13370Equations.Eq20EffectiveFloorResistance(ueff,input.InternalSurfaceResistanceSquareMetreKelvinPerWatt),null,null,null,null,null,null,null,Iso13370Standard.Source("7.3"),diagnostics);
    }

    public static EpbGroundThermalPerformance CalculateUnheatedBasement(Iso13370UnheatedBasementInput input, Iso13370ChoiceSet? choices = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        var heated=CalculateHeatedBasement(input.GroundEnvelope,choices);
        var a=input.GroundEnvelope.Geometry.AreaSquareMetres; var p=input.GroundEnvelope.Geometry.ExposedPerimeterMetres; var z=input.GroundEnvelope.Geometry.BasementDepthMetres;
        // Recover separately recorded component U-values from the heated-basement diagnostic surface. Recalculate deterministically to avoid parsing diagnostics.
        var g=input.GroundEnvelope; var lambda=g.Ground.ThermalConductivityWattsPerMetreKelvin; var b=Iso13370Equations.Eq2CharacteristicDimension(a,p);
        var df=Iso13370Equations.Eq12BasementFloorEquivalentThickness(g.WallThicknessMetres,lambda,g.InternalSurfaceResistanceSquareMetreKelvinPerWatt,g.BasementFloorResistanceSquareMetreKelvinPerWatt,g.ExternalSurfaceResistanceSquareMetreKelvinPerWatt);
        var ufg=(df+0.5*z)<b?Iso13370Equations.Eq13BasementFloorUValueModerate(b,df,z,lambda):Iso13370Equations.Eq14BasementFloorUValueWellInsulated(b,df,z,lambda);
        var dwb=Iso13370Equations.Eq15BasementWallEquivalentThickness(lambda,g.InternalSurfaceResistanceSquareMetreKelvinPerWatt,g.BasementWallResistanceSquareMetreKelvinPerWatt,g.ExternalSurfaceResistanceSquareMetreKelvinPerWatt);
        var uwg=Iso13370Equations.Eq16BasementWallUValue(z,df,dwb,lambda);
        var u=Iso13370Equations.Eq19UnheatedBasementUValue(a,input.FloorBetweenInternalAndBasementUValue,ufg,z,p,uwg,input.BasementWallHeightAboveGroundMetres,input.BasementWallAboveGroundUValue,Iso13370Tables.AirSpecificHeatWattHoursPerKgKelvin,Iso13370Tables.AirDensityKgPerCubicMetre,input.VentilationRateAirChangesPerHour,input.BasementAirVolumeCubicMetres);
        var diagnostics=new List<string> {$"Ufg;b={ufg:R}", $"Uwg;b={uwg:R}"}; double? hg=null;
        if(g.WallFloorThermalBridge?.LinearThermalTransmittanceWattsPerMetreKelvin is double psi) hg=Iso13370Equations.Eq1SteadyStateGroundHeatTransferCoefficient(a,u,p,psi); else diagnostics.Add("ISO13370_WALL_FLOOR_PSI_PENDING_ISO14683_OR_EXPLICIT_INPUT");
        return new EpbGroundThermalPerformance(EpbGroundContactType.UnheatedBasement,a,p,b,u,hg,null,Iso13370Equations.Eq20EffectiveFloorResistance(u,g.InternalSurfaceResistanceSquareMetreKelvinPerWatt),null,null,null,null,null,null,null,Iso13370Standard.Source("7.4"),diagnostics);
    }

    public static double ComponentResistanceFromIso6946(EpbConstructionThermalPerformance construction, EpbHeatFlowDirection direction)
    {
        ArgumentNullException.ThrowIfNull(construction);
        if(!string.Equals(construction.StandardId,"EN_ISO_6946",StringComparison.Ordinal)) throw new ArgumentException("ISO 13370 construction-resistance adapter expects an EN ISO 6946 result.",nameof(construction));
        return construction.For(direction).ComponentResistanceSquareMetreKelvinPerWatt;
    }

    public static EpbGroundThermalPerformance WithMonthlyPerformance(EpbGroundThermalPerformance steady, Iso13370PeriodicResult periodic) => steady with
    {
        MonthlyGroundHeatTransferCoefficientsWattsPerKelvin = periodic.MonthlyGroundHeatTransferCoefficientsWattsPerKelvin,
        HeatingSeasonAdjustedGroundCoefficientWattsPerKelvin = periodic.HeatingSeasonAdjustedGroundCoefficientWattsPerKelvin,
        CoolingSeasonAdjustedGroundCoefficientWattsPerKelvin = periodic.CoolingSeasonAdjustedGroundCoefficientWattsPerKelvin,
        InternalPeriodicHeatTransferCoefficientWattsPerKelvin = periodic.InternalPeriodicCoefficientWattsPerKelvin,
        ExternalPeriodicHeatTransferCoefficientWattsPerKelvin = periodic.ExternalPeriodicCoefficientWattsPerKelvin,
    };

    private static void ValidateGeometry(EpbGroundContactGeometry g)
    {
        if (!(g.AreaSquareMetres > 0) || !(g.ExposedPerimeterMetres > 0)) throw new ArgumentOutOfRangeException(nameof(g), "ISO 13370 method c requires positive floor area and exposed perimeter.");
        if (g.BasementDepthMetres < 0 || g.FloorHeightAboveGroundMetres < 0) throw new ArgumentOutOfRangeException(nameof(g));
    }

    private static void ValidateTwelveMonths(Iso13370MonthlyClimateInput c)
    {
        if (c.MonthlyInternalTemperaturesCelsius.Count != 12 || c.MonthlyExternalTemperaturesCelsius.Count != 12) throw new ArgumentException("Monthly ISO 13370 climate input must contain exactly 12 months.");
    }
}
