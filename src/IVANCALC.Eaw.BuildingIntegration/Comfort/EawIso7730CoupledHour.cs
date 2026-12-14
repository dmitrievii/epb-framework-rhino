using System;
using System.Collections.Generic;
using System.Linq;
using Ivancalc.Epb.Iso7730;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>Explicit configuration for replacement, never additive, of the frozen
/// SIA people gains and frozen Stage J2 zone vapor source. All non-human water
/// sources (plants/processes) must be supplied independently in kg/h, including
/// their source IDs. Absent values are not silently interpreted as zero.</summary>
public sealed record EawIso7730CouplingSettings(
    IReadOnlyDictionary<string,IReadOnlyList<double>> NonHumanMoistureKgHByZone,
    IReadOnlyDictionary<string,string> NonHumanMoistureSourceByZone,
    int MaximumIterations = 40,
    double TemperatureToleranceK = 1e-4,
    double HumidityRatioToleranceKgKg = 1e-8,
    double GainToleranceW = 0.05,
    double Relaxation = 0.6,
    double HumanBodyAreaM2 = 1.85)
{
    public void Validate(IReadOnlyCollection<string> zoneIds,int expectedPreparedHours)
    {
        if(NonHumanMoistureKgHByZone is null||NonHumanMoistureSourceByZone is null ||
           !NonHumanMoistureKgHByZone.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(zoneIds) ||
           !NonHumanMoistureSourceByZone.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(zoneIds))
            throw new InvalidOperationException("WP013-R2-HOLD: complete non-human humidity owner is mandatory for every zone");
        foreach(var zone in zoneIds)
        {
            if(NonHumanMoistureKgHByZone[zone] is not { } a ||a.Count!=expectedPreparedHours ||
               a.Any(x=>!double.IsFinite(x)||x<0) ||
               string.IsNullOrWhiteSpace(NonHumanMoistureSourceByZone[zone]) ||
               !NonHumanMoistureSourceByZone[zone].StartsWith("MODEL:",StringComparison.Ordinal) &&
               !NonHumanMoistureSourceByZone[zone].StartsWith("MEASURED:",StringComparison.Ordinal))
                throw new InvalidOperationException("WP013-R2-HOLD: incomplete physical non-human moisture schedule or provenance for "+zone);
        }
        if(MaximumIterations is <2 or >200 ||
            !double.IsFinite(TemperatureToleranceK)||TemperatureToleranceK<=0 ||
            !double.IsFinite(HumidityRatioToleranceKgKg)||HumidityRatioToleranceKgKg<=0 ||
            !double.IsFinite(GainToleranceW)||GainToleranceW<=0 ||
            !double.IsFinite(Relaxation)||Relaxation<=0||Relaxation>1 ||
            !double.IsFinite(HumanBodyAreaM2)||HumanBodyAreaM2<=0)
            throw new ArgumentOutOfRangeException(nameof(MaximumIterations),"Invalid nonlinear convergence or body-area settings");
    }
}

public sealed record EawHumanHeatMoistureFlux(
    double MeanClothingClo,double RelativeAirVelocityMS,
    double ConvectiveGainW,double RadiantGainW,double LatentHeatW,
    double WaterVaporKgH,double MetabolicHeatAfterWorkW,double BodyStorageResidualW,
    double? Pmv,double? PpdPercent);

/// <summary>The steady-state 7730 heat-loss terms are reused to generate
/// an EAW provisional source model. ISO 7730 alone does NOT normatively qualify
/// zone water emission, sweating rate or transient body heat storage. The
/// residual is kept explicit: it is never silently converted to evaporation.</summary>
public static class EawIso7730HumanSourceModel
{
    public const string MoistureGap = "GAP-7730-PERSON-MOISTURE-001";
    public const string ClothingRule = "EAW_SIA_HEATING_COOLING_CLO_LINEAR_AIR_T_INTERPOLATION";
    public const string VelocityRule = "SIA2024_USER_CODE_TEMPERATURE_POLYNOMIAL_NOT_NORMATIVELY_QUALIFIED";
    private const double MetToWM2 = 58.15;
    private const double EvaporationEnthalpyJoulesKg = 2.43e6; // Original user SIA Python source assumption.

    public static double InterpolateClothing(double airC,EpbSiaHumanPhysiology profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if(!double.IsFinite(airC)||!double.IsFinite(profile.HeatingReferenceC)||
           !double.IsFinite(profile.CoolingReferenceC)||
           profile.CoolingReferenceC<=profile.HeatingReferenceC||
           !double.IsFinite(profile.HeatingClothingClo)||!double.IsFinite(profile.CoolingClothingClo)||
           profile.HeatingClothingClo<0||profile.CoolingClothingClo<0)
            throw new InvalidOperationException("WP013-R2-HOLD: invalid/clashing SIA clothing reference endpoints");
        var alpha=Math.Clamp((airC-profile.HeatingReferenceC)/(profile.CoolingReferenceC-profile.HeatingReferenceC),0d,1d);
        return (1-alpha)*profile.HeatingClothingClo+alpha*profile.CoolingClothingClo;
    }

    // Historical user SIA calculation rounded the velocity to 0.001 m/s.
    // Keep it bit-compatible for established hourly/PMV evidence. That staircase
    // is NOT smooth: when fed back to a joint multizone Picard solver it can
    // generate a non-vanishing 1-3 W human sensible-heat oscillation at 1e-4 K.
    public static double SiaAirVelocity(double airC)
        => Math.Round(SiaAirVelocityContinuous(airC),3);

    // R6 physical iteration uses the EXACT SAME authored polynomial before
    // output quantization. This is an engineering numerical regularization,
    // not an additional normative velocity rule or invented airflow input.
    public static double SiaAirVelocityContinuous(double airC)
    {
        if(!double.IsFinite(airC))throw new ArgumentOutOfRangeException(nameof(airC));
        return airC>0 ? 0.001*airC*airC-0.036*airC+0.439 : 0d;
    }

    public static double RelativeHumidityFromHumidityRatio(double ratio,double airC,double pressurePa)
    {
        if(!double.IsFinite(ratio)||ratio<0||ratio>=.1 ||
           !double.IsFinite(airC)||airC < -20||airC>50 ||
           !double.IsFinite(pressurePa)||pressurePa<30000||pressurePa>115000)
            throw new InvalidOperationException("WP013-R2-HOLD: invalid physical pressure/temperature/humidity ratio");
        var vaporPa=pressurePa*ratio/(.62198+ratio);
        var saturationPa=611.21*Math.Exp((18.678-airC/234.5)*(airC/(257.14+airC)));
        var rh=100*vaporPa/saturationPa;
        if(rh>100.000001)throw new InvalidOperationException("WP013-R2-HOLD: supersaturation without independently owned condensation model");
        return Math.Min(100,rh);
    }

    public static EawHumanHeatMoistureFlux Calculate(double airC,double mrtC,double humidityRatio,
        double pressurePa,double persons,EpbSiaHumanPhysiology profile,double bodyAreaM2,
        bool useContinuousVelocityForNonlinearSolver=false)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if(string.IsNullOrWhiteSpace(profile.IndependentSource)||!profile.IndependentSource.StartsWith("MODEL:",StringComparison.Ordinal) ||
           !double.IsFinite(persons)||persons<0 || !double.IsFinite(bodyAreaM2)||bodyAreaM2<=0 ||
           !double.IsFinite(profile.MetabolicRateMet)||profile.MetabolicRateMet<.8||profile.MetabolicRateMet>4 ||
           !double.IsFinite(profile.ExternalWorkMet)||profile.ExternalWorkMet<0||profile.ExternalWorkMet>profile.MetabolicRateMet)
            throw new InvalidOperationException("WP013-R2-HOLD: physical person schedule/metabolic source is incomplete");
        var rh=RelativeHumidityFromHumidityRatio(humidityRatio,airC,pressurePa);
        var clo=InterpolateClothing(airC,profile);
        var velocity=useContinuousVelocityForNonlinearSolver?SiaAirVelocityContinuous(airC):SiaAirVelocity(airC);
        if(persons==0)
            return new(clo,velocity,0d,0d,0d,0d,0d,0d,null,null);
        var comfort=Iso7730Calculator.Calculate(new PmvInput(airC,mrtC,velocity,rh,null,
            profile.MetabolicRateMet,clo,profile.ExternalWorkMet));
        var met=profile.MetabolicRateMet*MetToWM2;
        var mw=(profile.MetabolicRateMet-profile.ExternalWorkMet)*MetToWM2;
        var pa=comfort.WaterVapourPressurePa;
        var fcl=comfort.ClothingAreaFactor;
        var clothingK=(comfort.ClothingSurfaceTemperatureC+273d)/100d;
        var radiantK=(mrtC+273d)/100d;
        var radiant=3.96*fcl*(Math.Pow(clothingK,4)-Math.Pow(radiantK,4));
        var convective=fcl*comfort.ConvectiveHeatTransferCoefficientWM2K*(comfort.ClothingSurfaceTemperatureC-airC);
        var dryBreathing=.0014*met*(34-airC);
        var diffusive=3.05e-3*(5733-6.99*mw-pa);
        var sweating=mw>58.15 ? .42*(mw-58.15):0d;
        var latentBreathing=1.7e-5*met*(5867-pa);
        var sensibleConv=persons*bodyAreaM2*(convective+dryBreathing);
        var sensibleRad=persons*bodyAreaM2*radiant;
        var latent=persons*bodyAreaM2*(diffusive+sweating+latentBreathing);
        if(latent < -1e-9 || !double.IsFinite(latent))
            throw new InvalidOperationException("WP013-R2-HOLD: human water emission would be negative/outside source model");
        var metabolic=persons*bodyAreaM2*mw;
        var stored=metabolic-sensibleConv-sensibleRad-latent;
        var water=latent*3600d/EvaporationEnthalpyJoulesKg;
        if(new[]{sensibleConv,sensibleRad,latent,metabolic,stored,water}.Any(x=>!double.IsFinite(x)))
            throw new InvalidOperationException("WP013-R2-HOLD: non-finite human energy or water balance");
        return new(clo,velocity,sensibleConv,sensibleRad,latent,water,metabolic,stored,
            comfort.Pmv,comfort.PpdPercent);
    }
}

public sealed record EawCoupledHumanHourReceipt(
    string ZoneId,int StepIndex,int Iterations,double Persons,
    double AirTemperatureC,double SolverMrtC,double RelativeHumidityPercent,
    double EndHumidityRatio,double NonHumanWaterKgH,
    EawHumanHeatMoistureFlux Human,string SolverProvenance,
    string MoistureMethodGap,EawIso7730CoupledStatus Status);

public enum EawIso7730CoupledStatus { Converged }

/// <summary>Picard fixed point on the SAME beginning-of-hour ISO thermal state
/// and SAME pending Stage J2 supply state. Controller/network commits are
/// forbidden within the iteration; a single final state is returned for the
/// parent executor to commit once. No second MRT method is implemented.</summary>
public static class EawIso7730CoupledHour
{
    public static (Iso52016HourlySolverResult Thermal,EawCoupledHumanHourReceipt Receipt,
        Iso52016HourlySolverInput ExecutedInput) Solve(
        int step,string zoneId,Iso52016HourlySolverInput baseOne,
        double legacyHumanDryW,double peopleCount,EpbSiaHumanPhysiology profile,
        double nonHumanWaterKgH,double previousHumidityRatio,double pressurePa,
        Func<double,double> previewEndHumidity,
        EawIso7730CouplingSettings settings)
    {
        ArgumentNullException.ThrowIfNull(baseOne);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(previewEndHumidity);
        if(baseOne.Boundary.Count!=1 || baseOne.InitializationHours!=0||baseOne.AnnualHours!=1||
           (baseOne.InteractiveInternalGainsController is not null &&
            baseOne.InteractiveInternalGainsController is not IEawHourlyLightingController) ||
           (baseOne.InteractiveTransparentStateController is not null &&
            baseOne.InteractiveTransparentStateController is not EawSimpleSolarProtectionHourController { IsPreviewOnly: true }) ||
           baseOne.InteractiveDetailedTransparentStateController is not null ||
           baseOne.DynamicDetailedTransparentStatesByElementId is not null ||
           baseOne.DynamicTransparentStatesByElementId is not null)
            throw new InvalidOperationException("WP013-R4-HOLD: trial solve permits only the reviewed non-committing simple solar and daylight lighting controllers; advanced Stage E needs its own transaction gate");
        // Enforce this at the canonical physical solver boundary as well as at
        // EAW materialization: direct callers must not treat active gTot as tau-v.
        if(baseOne.InteractiveInternalGainsController is IEawHourlyLightingController &&
           baseOne.InteractiveTransparentStateController is EawSimpleSolarProtectionHourController solar &&
           !solar.HasActivatedVisibleTransmittanceForAllOpenings)
            throw new InvalidOperationException("WP013-R4-HOLD: coupled daylight and simple solar protection requires independently sourced activated tau-v for every opening");
        if(!double.IsFinite(legacyHumanDryW)||legacyHumanDryW<0 ||
           !double.IsFinite(peopleCount)||peopleCount<0 ||
           !double.IsFinite(nonHumanWaterKgH)||nonHumanWaterKgH<0)
            throw new InvalidOperationException("WP013-R2-HOLD: invalid replacement gain ownership");
        var b=baseOne.Boundary;
        var otherGain=b.InternalHeatGainsWatts[0]-legacyHumanDryW;
        if(otherGain < -1e-6)
            throw new InvalidOperationException("WP013-R2-HOLD: legacy people gain exceeds the complete sourced internal gain; replacement identity ambiguous");
        otherGain=Math.Max(0,otherGain);
        var initialAir=baseOne.InitialStateSnapshot is {Count:>0} snapshot ? snapshot[0] : baseOne.InitialStateTemperatureCelsius;
        var guessedAir=initialAir;
        var guessedMrt=initialAir;
        var guessedRatio=previousHumidityRatio;
        var prevConv=double.NaN;var prevRad=double.NaN;
        Iso52016HourlySolverResult? solved=null;
        EawHumanHeatMoistureFlux? human=null;
        double endRatio=0,rh=0;
        for(int iteration=1;iteration<=settings.MaximumIterations;iteration++)
        {
            human=EawIso7730HumanSourceModel.Calculate(guessedAir,guessedMrt,guessedRatio,
                pressurePa,peopleCount,profile,settings.HumanBodyAreaM2);
            var totalWater=nonHumanWaterKgH+human.WaterVaporKgH;
            endRatio=previewEndHumidity(totalWater);
            var altered=b with
            {
                InternalHeatGainsWatts=new[]{otherGain},
                AdditionalSystemConvectiveHeatWatts=new[]{(b.AdditionalSystemConvectiveHeatWatts?[0]??0d)+human.ConvectiveGainW},
                AdditionalSystemRadiantHeatWatts=new[]{(b.AdditionalSystemRadiantHeatWatts?[0]??0d)+human.RadiantGainW}
            };
            solved=Iso52016HourlySolver.Calculate(baseOne with {Boundary=altered});
            var outAir=solved.AirTemperatureCelsius[0];
            var outMrt=solved.MeanRadiantTemperatureCelsius[0];
            rh=EawIso7730HumanSourceModel.RelativeHumidityFromHumidityRatio(endRatio,outAir,pressurePa);
            var convDiff=double.IsNaN(prevConv)?double.PositiveInfinity:Math.Abs(human.ConvectiveGainW-prevConv);
            var radDiff=double.IsNaN(prevRad)?double.PositiveInfinity:Math.Abs(human.RadiantGainW-prevRad);
            if(iteration>1 && Math.Max(Math.Abs(outAir-guessedAir),Math.Abs(outMrt-guessedMrt))<=settings.TemperatureToleranceK &&
               Math.Abs(endRatio-guessedRatio)<=settings.HumidityRatioToleranceKgKg &&
               Math.Max(convDiff,radDiff)<=settings.GainToleranceW)
            {
                var receipt=new EawCoupledHumanHourReceipt(zoneId,step,iteration,peopleCount,
                    outAir,outMrt,rh,endRatio,nonHumanWaterKgH,human,
                    "MODEL:ISO52016:EXISTING-AREA-WEIGHTED-MRT",EawIso7730HumanSourceModel.MoistureGap,
                    EawIso7730CoupledStatus.Converged);
                return (solved,receipt,baseOne with { Boundary=altered });
            }
            prevConv=human.ConvectiveGainW;prevRad=human.RadiantGainW;
            guessedAir+=settings.Relaxation*(outAir-guessedAir);
            guessedMrt+=settings.Relaxation*(outMrt-guessedMrt);
            guessedRatio+=settings.Relaxation*(endRatio-guessedRatio);
        }
        throw new InvalidOperationException($"WP013-R2-HOLD: temperature/people/humidity fixed point did not converge for {zoneId} at hour {step}; no state was committed");
    }
}
