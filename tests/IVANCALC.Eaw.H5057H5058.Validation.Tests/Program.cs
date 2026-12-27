using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Core.Calculation;
using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

var ref9w = Environment.GetEnvironmentVariable("REF9W_SOURCE_FIXTURE") == "1";
var failed = new List<string>();
var checkCount = 0;
void Check(string name, bool ok)
{
    checkCount++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} | {name}");
    if (!ok) failed.Add(name);
}
void Near(string name, double actual, double expected, double tol = 1e-10) =>
    Check(name, Math.Abs(actual - expected) <= tol);

// B10F source-exact annual LE scalar tests with explicitly typed periods, no fitting.
var b10fCalendar=new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
var b10fPeriods=b10fCalendar.Select((d,m)=>{var h=m<4||m>=9?d:0;return new H5057OperatingPeriodMonthResult(d,d,h,h,d-h,h,d-h);}).ToArray();
var b10fPeriod=new H5057ZoneOperatingPeriodResult(new ZoneId("B10F"),b10fPeriods,true,"SYNTHETIC","Explicit test period");
var b10fNo=H5057ResidentialAnnualFan.Calculate(1000,.38,24,1250,750,false,380,b10fPeriod);
var b10fYes=H5057ResidentialAnnualFan.Calculate(1000,.38,16,1250,750,true,1500,b10fPeriod);
var b10fDays=H5057ResidentialAnnualFan.AnnexANightDays();
Near("B10F Annex A calendar days",b10fDays.Sum(),55);
for(int m=0;m<12;m++)
{
    var h=b10fPeriods[m].HeatingDays!.Value;var d=b10fCalendar[m];
    Near($"B10F no night heating {m+1}",b10fNo.Heating[m],380*2000/3600000d*24*h);
    Near($"B10F no night cooling {m+1}",b10fNo.Cooling[m],380*2000/3600000d*24*(d-h));
    Near($"B10F shared design Eq39 heating {m+1}",b10fYes.Heating[m],1500*2000/3600000d*16*h);
    Near($"B10F shared design Eq48/49 cooling {m+1}",b10fYes.Cooling[m],1500*2000/3600000d*(16*(d-h)+8*b10fDays[m]));
    Near($"B10F fan receipt energy {m+1}",b10fYes.Receipts[m].SupplyEnergy+b10fYes.Receipts[m].ExtractEnergy,b10fYes.Heating[m]+b10fYes.Cooling[m]);
}
void B10fReject(string name,Action a){var rejected=false;try{a();}catch(ArgumentException){rejected=true;}Check(name,rejected);}
B10fReject("B10F overlapping 24+8 hours",()=>H5057ResidentialAnnualFan.Calculate(1000,.38,24,1250,750,true,1500,b10fPeriod));
B10fReject("B10F insufficient night flow capacity",()=>H5057ResidentialAnnualFan.Calculate(1000,.38,16,1250,750,true,1499,b10fPeriod));
B10fReject("B10F unresolved H5056 period",()=>H5057ResidentialAnnualFan.Calculate(1000,.38,16,1250,750,true,1500,b10fPeriod with {SourceInputsClosed=false}));
B10fReject("B10F negative SFP",()=>H5057ResidentialAnnualFan.Calculate(1000,.38,16,-1,750,true,1500,b10fPeriod));
B10fReject("B10F calendar conflicting heating",()=>H5057ResidentialAnnualFan.Calculate(1000,.38,16,1250,750,true,1500,b10fPeriod with {Months=b10fPeriods.Select((p,i)=>i==6?p with {RltCoolingDays=0}:p).ToArray()}));

// Scalar/source controls retained from alpha.12. These do not constitute H 5057-2/H 5058-2 acceptance.
Near("H5057 Eq10 LE monthly ACH", H5057EquationKernel.Eq10AirRenewalMonthlyAirChange(2.0, 14.0, 23.0, 31.0), 2.0 * 14.0 * 23.0 / (24.0 * 31.0));
Near("H5057 Eq11 night ACH", H5057EquationKernel.Eq11NightMonthlyAirChange(1.5, 8.0, 23.0, 31.0), 1.5 * 8.0 * 23.0 / (24.0 * 31.0));
Near("H5057 Eq36/37 SFP unit conversion", H5057EquationKernel.Eq36To37FanPowerKilowatts(1000.0, 1000.0), 1000.0 * 1000.0 / (3600.0 * 1000.0));
Near("H5057 pressure fan power", H5057EquationKernel.FanPowerFromPressureKilowatts(1000.0, 1000.0, 0.70), 1000.0 / 3600.0 * 1000.0 / 0.70 / 1000.0);
Near("H5057 VVS fraction endpoints 0", H5057EquationKernel.VariableFanPowerFraction(0.0, 0.4), 0.0);
Near("H5057 VVS fraction endpoints 1", H5057EquationKernel.VariableFanPowerFraction(1.0, 0.4), 1.0);
Near("H5057 Eq1 dH,RLT = dHeiz", H5057EquationKernel.Eq1RltHeatingDays(18.0, 30.0), 18.0);
Near("H5057 Eq2 dC,RLT = d-dHeiz", H5057EquationKernel.Eq2RltCoolingDays(18.0, 30.0), 12.0);
Near("H5057 Eq3 dNutz,h", H5057EquationKernel.Eq3UsageDaysHeating(20.0, 18.0, 30.0), 12.0);
Near("H5057 Eq4 dNutz,c", H5057EquationKernel.Eq4UsageDaysCooling(20.0, 18.0, 30.0), 8.0);
Near("H5057 reference floor area gross-factor convention", B8110ReferenceGeometryConventions.ReferenceFloorAreaFromGrossFloorArea(1000.0), 800.0);
Near("H5057/B8110 ventilation reference volume convention", B8110ReferenceGeometryConventions.VentilationReferenceVolumeFromReferenceFloorArea(800.0), 2080.0);
Near("H5057 Table2 NWG plain supply SFP", H5057NormativeDefaults.DefaultSpecificFanPower(H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres, false, false) ?? double.NaN, 3000.0);
Near("H5057 Table2 NWG conditioned supply SFP", H5057NormativeDefaults.DefaultSpecificFanPower(H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres, true, false) ?? double.NaN, 4500.0);
Near("H5057 Table2 NWG extract SFP", H5057NormativeDefaults.DefaultSpecificFanPower(H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres, true, true) ?? double.NaN, 3000.0);
var leProbeVolume = B8110ReferenceGeometryConventions.VentilationReferenceVolumeFromReferenceFloorArea(800.0);
var leProbeFlow = leProbeVolume * 1.05;
Near("H5057 LE fan uses full hygienic flow and RLT hours", H5057EquationKernel.Eq36To37FanPowerKilowatts(leProbeFlow, 6000.0) * 14.0 * 23.0, leProbeFlow / 3600.0 * 6000.0 / 1000.0 * 14.0 * 23.0);
Near("H5058 Eq1 corrected cooling demand", H5058EquationKernel.Eq1CorrectedCoolingDemand(100.0, 1.25), 125.0);
Near("H5058 Eq2 static share outside cooling period", H5058EquationKernel.Eq2To3StaticCoolingShare(125.0, 20.0, 0.0, true), 0.0);
Near("H5058 Eq3 static share inside cooling period", H5058EquationKernel.Eq2To3StaticCoolingShare(125.0, 20.0, 10.0, true), 105.0);
Near("H5058 Eq9 RLT room cooling outside period", H5058EquationKernel.Eq9To10RltRoomCooling(30.0, 0.0), 0.0);
Near("H5058 Eq10 RLT room cooling inside period", H5058EquationKernel.Eq9To10RltRoomCooling(30.0, 10.0), 30.0);
Near("H5058 Eq11/12 implicit RLT total", H5058EquationKernel.Eq11To12RltTotalUsefulCooling(90.0, 0.1), 100.0);
Near("H5058 Eq12 duct loss", H5058EquationKernel.Eq12AirDistributionLoss(100.0, 0.2), 20.0);
Near("H5058 Eq13 RLT generator useful", H5058EquationKernel.Eq13RltGeneratorUsefulCooling(100.0, 16.0, 5.0, 0.0), 121.0);
Near("H5058 Eq14 RLT emission loss", H5058EquationKernel.Eq14RltEmissionLoss(100.0, 0.90, 0.94), 16.0);
Near("H5058 Eq15 distribution loss", H5058EquationKernel.Eq15RltDistributionLoss(100.0, 0.95), 5.0);
Near("H5058 Eq16 static generator useful", H5058EquationKernel.Eq16StaticGeneratorUsefulCooling(100.0, 13.0, 10.0, 0.0), 123.0);
Near("H5058 Eq17 static emission loss", H5058EquationKernel.Eq17StaticEmissionLoss(100.0, 1.0, 0.87), 13.0);
Near("H5058 Eq18 static distribution loss", H5058EquationKernel.Eq18StaticDistributionLoss(100.0, 0.90), 10.0);
Near("H5058 Table2 inside duct factor", H5058NormativeDefaults.AirDistributionLossFactor(H5058AirDistributionKind.InsideConditionedInsulated), 0.0);
Near("H5058 Table3 6/12 tolerance sensible efficiency", H5058NormativeDefaults.RltEfficiencies(H5058RltCoolingMediumKind.ChilledWater6_12, H5058HumidityRequirement.WithTolerance, H5058DistributionLocation.InsideBuilding).SensibleEfficiency, 0.94);
Near("H5058 Table4 direct expansion sensible efficiency", H5058NormativeDefaults.StaticEfficiencies(H5058StaticCoolingSystemKind.DirectExpansion).SensibleEfficiency, 0.87);
Near("H5058 compression final energy", H5058EquationKernel.CompressionFinalEnergy(90.0, 3.0), 30.0);
Near("H5058 absorption final heat", H5058EquationKernel.AbsorptionFinalHeat(70.0, 0.7), 100.0);
Near("H5057 Tables7-18 Jan variant1 qH20", H5057MonthlyProcessCharacteristicCatalog.Get(0, 1).HeatingAt20CWhPerCubicMetrePerHour, 2807.0);
Near("H5057 Tables7-18 Jan variant24 steam", H5057MonthlyProcessCharacteristicCatalog.Get(0, 24).SteamHumidificationWhPerCubicMetrePerHour, 1180.0);
Check("H5057 Tables7-18 closed", H5057NormativeCoverage.AreTables7To18MonthlyCharacteristicsClosed);
Near("H5058 curve D 10 percent", H5058PartLoadCatalog.FactorAtBin(H5058PartLoadControlKind.OnOffSingleZoneD, 1), 1.34);
Near("H5058 curve II 40 percent", H5058PartLoadCatalog.FactorAtBin(H5058PartLoadControlKind.PistonScrollMultistageII, 4), 1.20);
Near("H5058 curve V 70 percent", H5058PartLoadCatalog.FactorAtBin(H5058PartLoadControlKind.ScrewSlideSingleStageV, 7), 1.05);
Near("H5058 curve VII 30 percent", H5058PartLoadCatalog.FactorAtBin(H5058PartLoadControlKind.LibrAbsorptionVII, 3), 1.00);
Check("H5058 complete part-load matrix closed", H5058NormativeCoverage.IsFullPartLoadMatrixClosed);
Near("H5058 R717 screw 27/33 6/0 EER", H5058NormativeDefaults.WaterCooledEer(H5058Refrigerant.R717, H5058CompressorKind.Screw, H5058CoolingWaterTemperaturePair.C27_33, H5058ChilledWaterTemperaturePair.C6_0), 4.6);
Near("H5058 R407C piston 40/45 6/0 EER", H5058NormativeDefaults.WaterCooledEer(H5058Refrigerant.R407C, H5058CompressorKind.PistonScroll, H5058CoolingWaterTemperaturePair.C40_45, H5058ChilledWaterTemperaturePair.C6_0), 3.0);
Near("H5058 MultiSplit EER", H5058NormativeDefaults.RoomUnitEer(H5058RoomUnitKind.MultiSplit), 2.8);
Near("H5058 LiBr validation COP", H5058NormativeDefaults.LibrAbsorptionThermalCoefficient80C_27_33_14C, 0.71);
Near("H5058 Table12 D office static PLVav", H5058GenerationCatalog.AirCooledPartLoad(H5058PartLoadControlKind.OnOffSingleZoneD, false, false, H5058BuildingUseKind.Office).PartLoadFactor, 1.29);
var v2PartLoadProbe = H5058GenerationCatalog.WaterCooledPartLoad(H5058PartLoadControlKind.ScrewSlideSingleStageV, true, true, H5058CoolingWaterOperationKind.VariableEvaporative);
Near("H5058 Table9 V2 PLVav", v2PartLoadProbe.PartLoadFactor, 0.95);
Near("H5058 Table9 V2 fR", v2PartLoadProbe.HeatRejectionPartLoadFactor ?? double.NaN, 0.93);
var v3StaticPartLoadProbe = H5058GenerationCatalog.WaterCooledPartLoad(H5058PartLoadControlKind.PistonScrollMultistageII, false, false, H5058CoolingWaterOperationKind.VariableDry);
var v3RltPartLoadProbe = H5058GenerationCatalog.WaterCooledPartLoad(H5058PartLoadControlKind.PistonScrollMultistageII, true, true, H5058CoolingWaterOperationKind.VariableDry);
Near("H5058 Table9 V3 static PLVav", v3StaticPartLoadProbe.PartLoadFactor, 1.74);
Near("H5058 Table9 V3 RLT PLVav", v3RltPartLoadProbe.PartLoadFactor, 1.74);
Near("H5058 Table9 V3 static fR", v3StaticPartLoadProbe.HeatRejectionPartLoadFactor ?? double.NaN, 0.63);
Near("H5058 Table9 V3 RLT fR", v3RltPartLoadProbe.HeatRejectionPartLoadFactor ?? double.NaN, 0.71);
var v4PartLoadProbe = H5058GenerationCatalog.WaterCooledPartLoad(H5058PartLoadControlKind.LibrAbsorptionVII, false, false, H5058CoolingWaterOperationKind.VariableEvaporative);
Near("H5058 Table9 V4 PLVav", v4PartLoadProbe.PartLoadFactor, 1.20);
Near("H5058 Table9 V4 fR", v4PartLoadProbe.HeatRejectionPartLoadFactor ?? double.NaN, 0.31);
Near("H5058 Table8 V4 zeta", H5058NormativeDefaults.AbsorptionThermalRatio(H5058CoolingWaterTemperaturePair.C27_33, H5058ChilledWaterTemperaturePair.C14_8, H5058HeatingMediumInletTemperature.C80), 0.71);
Near("H5058 Eq19 annual generator useful", H5058EquationKernel.Eq19AnnualGeneratorUsefulCooling(Enumerable.Repeat(10.0, 12).ToArray(), Enumerable.Repeat(5.0, 12).ToArray()), 180.0);
var eq20Probe = H5058EquationKernel.Eq20NominalCapacityAllocation(new[] { 100.0, 300.0 });
Near("H5058 Eq20 first capacity fraction", eq20Probe[0], 0.25);
Near("H5058 Eq20 second capacity fraction", eq20Probe[1], 0.75);
Near("H5058 Eq21 annual compression", H5058EquationKernel.Eq21CompressionAnnualFinalEnergy(280.0, 2.8, 1.25), 80.0);
Near("H5058 Eq22 nominal EER", H5058EquationKernel.Eq22NominalEnergyEfficiencyRatio(200.0, 50.0), 4.0);
Near("H5058 Eq23 annual absorption", H5058EquationKernel.Eq23AbsorptionAnnualFinalHeat(85.2, 0.71, 1.20), 100.0);
Near("H5058 Eq24 nominal zeta", H5058EquationKernel.Eq24NominalAbsorptionThermalRatio(71.0, 100.0), 0.71);
Near("H5058 Eq25 district cooling", H5058EquationKernel.Eq25DistrictCoolingAnnualFinalEnergy(100.0), 104.0);
Near("H5058 Table6 evaporative closed", H5058NormativeDefaults.RejectionSpecificElectricityRatio(H5058HeatRejectionKind.EvaporativeClosed, false), 0.033);
Near("H5058 Table6 evaporative open", H5058NormativeDefaults.RejectionSpecificElectricityRatio(H5058HeatRejectionKind.EvaporativeOpen, false), 0.018);
Near("H5058 Table6 dry cooler", H5058NormativeDefaults.RejectionSpecificElectricityRatio(H5058HeatRejectionKind.Dry, false), 0.045);
var drySilencerRejected = false;
try { _ = H5058NormativeDefaults.RejectionSpecificElectricityRatio(H5058HeatRejectionKind.Dry, true); } catch (ArgumentException) { drySilencerRejected = true; }
Check("H5058 Table6 dry cooler with silencer has no normative row", drySilencerRejected);
Near("H5058 Eq28 compression nominal rejection", H5058EquationKernel.Eq28CompressionNominalHeatRejectionCapacity(200.0, 4.0), 250.0);
Near("H5058 Eq29 absorption nominal rejection", H5058EquationKernel.Eq29AbsorptionNominalHeatRejectionCapacity(200.0, 0.8), 450.0);
Near("H5058 Eq26 annual rejection", H5058EquationKernel.Eq26AnnualHeatRejectionElectricity(250.0, 0.033, 0.31, 1000.0), 2557.5);
Near("H5058 Eq27 silent cooling rejection", H5058EquationKernel.Eq27SilentCoolingAnnualHeatRejectionElectricity(10000.0, 0.033), 330.0);
Near("H5058 Eq30 annual operating hours", H5058EquationKernel.Eq30AnnualHeatRejectionOperatingHours(Enumerable.Repeat(100.0, 12)), 1200.0);
Near("H5058 Table15 fully automatic hours", H5058EquationKernel.FullyAutomaticCoolingOperatingHours(14.0, 22.0, 0.5), 154.0);
Near("H5058 Eq31 room fan", H5058EquationKernel.Eq31RoomFanElectricity(0.04, 10000.0, 14.0, 22.0), 123.2);

Near("H5058 Table14 plate evaporator", H5058NormativeDefaults.PumpComponentPressureDropKilopascal(H5058PumpComponent.PlateEvaporator), 40.0);
Near("H5058 Table14 central air cooler", H5058NormativeDefaults.PumpComponentPressureDropKilopascal(H5058PumpComponent.CentralAirCooler), 35.0);
Near("H5058 Table14 throttle on/off", H5058NormativeDefaults.PumpControlValvePressureDropKilopascal(H5058PumpValveKind.ThrottleOnOff, 35.0), 10.0);
Near("H5058 Eq42 continuous valve", H5058EquationKernel.Eq42ContinuousThrottleValvePressureDrop(30.0), 20.0);
Near("H5058 Eq40 static pressure", H5058EquationKernel.Eq40StaticDesignPressure(1000.0, 40.0, 10.0, 35.0), 120.0 * 95.0 * 1.3 + 85000.0);
Near("H5058 Eq41 RLT pressure", H5058EquationKernel.Eq41RltDesignPressure(1000.0, 40.0, 10.0, 35.0), 120.0 * 30.0 * 1.3 + 85000.0);
Near("H5058 Eq43 design flow m3/s", H5058EquationKernel.Eq43StaticDesignVolumeFlow(251.0, 6.0), 251.0 / (6.0 * 4.19 * 1000.0));
Near("H5058 Eq38 hydraulic power", H5058EquationKernel.Eq38StaticHydraulicPower(100000.0, 0.01), 1.0);
Near("H5058 Eq49 nominal static split", H5058EquationKernel.Eq49StaticNominalCapacity(200.0, 60.0, 100.0), 120.0);
Near("H5058 Eq50 nominal RLT split", H5058EquationKernel.Eq50RltNominalCapacity(200.0, 40.0, 100.0), 80.0);
Near("H5058 Eq51 load factor", H5058EquationKernel.Eq51StaticLoadFactor(1000.0, 100.0, 20.0), 0.5);
Near("H5058 Eq53 overflow load factor", H5058EquationKernel.Eq53StaticOverflowAdjustedLoadFactor(0.5, 0.002, 0.01), 0.6);
var pumpControlled = H5058NormativeDefaults.PumpControlCoefficients(H5058PumpControlKind.Controlled);
Near("H5058 Table16 controlled CP1", pumpControlled.CP1, 0.85);
Near("H5058 Table16 controlled CP2", pumpControlled.CP2, 0.15);
Near("H5058 Eq55 effort", H5058EquationKernel.Eq55StaticDistributionEffortFactor(2.0, 0.85, 0.15, 0.5), 2.3);
Near("H5058 Eq36 hydraulic energy", H5058EquationKernel.Eq36StaticHydraulicEnergy(1.0, 100.0, 0.5, 1.0), 50.0);
Near("H5058 Eq34 pump electricity", H5058EquationKernel.Eq34StaticPumpElectricity(50.0, 2.3), 115.0);
Near("H5058 Eq57 known pump efficiency", H5058EquationKernel.Eq57StaticPumpEfficiencyFactor(2.0, 1.0), 2.0);
Near("H5058 Eq59 default pump efficiency", H5058EquationKernel.Eq59StaticDefaultPumpEfficiencyFactor(1.0, 1.0, 1.2), (1.25 + Math.Sqrt(0.2)) * 1.2);
Near("H5058 Eq61 monthly QKEB", H5058EquationKernel.Eq61MonthlyCoolingEnergyDemand(1,2,3,4,5,6,7,8), 36.0);
Near("H5058 Eq61 annual QKEB", H5058EquationKernel.Eq61AnnualCoolingEnergyDemand(10,20,30,40,50,60,70,80), 360.0);
Near("H5058 Eq62 KEBBGF", H5058EquationKernel.Eq62SpecificAnnualCoolingEnergyDemand(360.0, 120.0), 3.0);
Near("H5058 Eq63 QKTEB identity", H5058EquationKernel.Eq63AnnualCoolingTechnologyEnergyDemand(360.0), 360.0);
Near("H5058 Eq64 KTEBBGF", H5058EquationKernel.Eq64SpecificAnnualCoolingTechnologyEnergyDemand(360.0, 120.0), 3.0);

Check("H5050 six scenario enum", Enum.GetValues<H5050ScenarioKind>().Length == 6);

// Alpha.32 source control: B 8110-5 Annex C is materialized independently of H 5056 dHeiz.
var annexConst = B8110_5SemiSyntheticTemperatureCalculator.Materialize(
    Enumerable.Repeat(10.0, 12).ToArray(),
    Enumerable.Repeat(2.0, 12).ToArray(),
    Enumerable.Repeat(3.0, 12).ToArray());
Check("B8110 Annex C complete 365-day materialization", annexConst.IsComplete);
Near("B8110 Annex C constant-climate monthly slope", annexConst.Months[0].LinearSlopeKelvinPerDay, 0.0);
Near("B8110 Annex C Eq C2 modified amplitude", annexConst.Months[0].ModifiedMonthlyAmplitudeKelvin, 3.0);
var annexDay = annexConst.Months[0].DailyMeanOutdoorTemperatureCelsius[0];
var annexHourlyMean = Enumerable.Range(1, 24).Average(h => B8110_5SemiSyntheticTemperatureCalculator.HourlyMeanOutdoorTemperatureCelsius(annexDay, 2.0, h));
Near("B8110 Annex C hourly cosine has zero daily mean", annexHourlyMean, annexDay, 1e-12);
var slopeProbeTemperatures = Enumerable.Range(0, 12).Select(x => (double)x).ToArray();
var slopeProbe = B8110_5SemiSyntheticTemperatureCalculator.SolveCyclicMonthlySlopes(slopeProbeTemperatures);
var slopeResidual = Enumerable.Range(0, 12).Max(i => Math.Abs(
    (B8110_5SemiSyntheticTemperatureCalculator.CalendarDaysPerMonth[i] - 15.0) * slopeProbe[i] + 15.0 * slopeProbe[(i + 1) % 12] -
    (slopeProbeTemperatures[(i + 1) % 12] - slopeProbeTemperatures[i])));
Near("B8110 Annex C cyclic interpolation residual", slopeResidual, 0.0, 1e-12);

var catalogProbe = new H5057RltDefinition(new VentilationId("V"), H5057SystemKind.VariableVolumeProcess,
    H5057ConditioningKind.HeatingHumidificationCooling, "E5D4B", HeatRecoveryKind:H5057HeatRecoveryKind.HeatAndMoisture,
    HeatRecoveryFraction:0.75, MoistureRecoveryFraction:0.50);
Check("E5D4B unequal recovery catalog prohibited", !H5057NormativeDefaults.IsCatalogMoistureRecoveryCompatible(catalogProbe));
Check("E5D4B equal recovery catalog allowed", H5057NormativeDefaults.IsCatalogMoistureRecoveryCompatible(catalogProbe with { MoistureRecoveryFraction=0.75 }));
Check("E5D4B missing recovery fraction catalog prohibited", !H5057NormativeDefaults.IsCatalogMoistureRecoveryCompatible(catalogProbe with { MoistureRecoveryFraction=null }));

// N1.2: runtime ownership is explicit; the residential fan contract must not become a
// hygienic, night, or cooling schedule.
var authorityProfiles = new At2025UsageProfileService(new At2025ClimateDataRepository());
var authorityProfile = authorityProfiles.Resolve(authorityProfiles.List().First().Id);
var residentialAuthority = VentilationOperatingAuthority.Resolve(
    new H5057RltDefinition(new VentilationId("N1.2"), H5057SystemKind.AirRenewal,
        H5057ConditioningKind.None, "N1.2", DailyRltHoursOverride:24.0,
        DailyNightVentilationHoursOverride:8.0), authorityProfile);
Check("N1.2 residential fan owns explicit 24h runtime", residentialAuthority.ResidentialHeatingFanDailyHours == 24.0);
Check("N1.2 hygienic runtime is profile-owned", residentialAuthority.HygienicDailyHours == authorityProfile.DailyUsageHours);
Check("N1.2 night runtime is independent", residentialAuthority.NightDailyHours == 8.0);
Check("N1.2 cooling runtime is profile-owned", residentialAuthority.CoolingDailyHours == (authorityProfile.DailyRltHours ?? authorityProfile.DailyCoolingHours ?? authorityProfile.DailyUsageHours));
var processAuthority = VentilationOperatingAuthority.Resolve(
    new H5057RltDefinition(new VentilationId("N1.2-P"), H5057SystemKind.VariableVolumeProcess,
        H5057ConditioningKind.Heating, "N1.2-P", DailyRltHoursOverride:12.0), authorityProfile);
Check("N1.2 process runtime owns its explicit schedule", processAuthority.ProcessDailyHours == 12.0);
Check("N1.2 process runtime does not alter hygiene", processAuthority.HygienicDailyHours == authorityProfile.DailyUsageHours);
if (Environment.GetEnvironmentVariable("REF11C_TARGETED") == "1")
    Run("REF11C coupled night execution", RunRef11CTargeted);
if (Environment.GetEnvironmentVariable("REF11B_TARGETED") == "1")
    Run("REF11B rated KVS and source alternatives", RunRef11BTargeted);
if (Environment.GetEnvironmentVariable("REF11A_TARGETED") == "1")
    Run("REF11A zero-load cooling fan and H5050 carrier handoff", RunRef11ATargeted);
if (Environment.GetEnvironmentVariable("REF9Y_TARGETED") == "1")
    Run("REF9Y characteristic and allocation boundary", RunRef9YTargeted);
if (Environment.GetEnvironmentVariable("REF9X_TARGETED") == "1")
    Run("REF9X KVS and cooling runtime boundary", RunRef9XTargeted);
if (Environment.GetEnvironmentVariable("E5D4B_TARGETED") == "1")
    Run("E5D4B source and feedback qualification", RunE5D4BTargeted);
if (Environment.GetEnvironmentVariable("E5D4B2_TARGETED") == "1")
    Run("E5D4B2 fan, site and hydraulic qualification", RunE5D4B2Targeted);
if (Environment.GetEnvironmentVariable("E5D4B3_TARGETED") == "1")
    Run("E5D4B3 monthly VVS and coupled diagnostic", RunE5D4B3Targeted);
if (Environment.GetEnvironmentVariable("E5D5A3_TRACE") == "1")
    Run("E5D5A3 process boundary discrimination", RunE5D5A3);
if (Environment.GetEnvironmentVariable("E5D5A4_TRACE") == "1")
    Run("E5D5A4 national boundary audit", RunE5D5A4);
if (Environment.GetEnvironmentVariable("E5D5B_TRACE") == "1")
    Run("E5D5B downstream transfer audit", RunE5D5B);
if (Environment.GetEnvironmentVariable("E5D5A5_TRACE") == "1")
    Run("E5D5A5 final boundary audit", RunE5D5A5);
if (Environment.GetEnvironmentVariable("E5D5A2_TRACE") == "1")
    Run("E5D5A2 reference state and DHW reconciliation", RunE5D5A2);
if (Environment.GetEnvironmentVariable("REF11I_SETTLEMENT_PATH") is { } ref11iPath)
    Run("REF11I recovered physical topology and independently authored benchmark execution", () => RunRef11I(ref11iPath));
if (Environment.GetEnvironmentVariable("REF11H_SETTLEMENT_PATH") is { } ref11hPath)
    Run("REF11H independent actual carrier settlement", () => RunRef11H(ref11hPath));
if (Environment.GetEnvironmentVariable("REF12H14_BINDING_PATH") is { } h14Path)
    Run("REF12H14 exact prior cooling fixture binding", () => RunRef12H14(h14Path));
if (Environment.GetEnvironmentVariable("REF11F_TRACE_PATH") is { } ref11fPath)
    Run("REF11F AP-equivalent orchestration route", () => RunRef11F(ref11fPath));
if (Environment.GetEnvironmentVariable("REF11E_TRACE_PATH") is { } ref11ePath)
    Run("REF11E direct intermediate-state comparison", () => RunRef11E(ref11ePath));
if (string.Equals(Environment.GetEnvironmentVariable("H5057_H5058_NUMERICAL_CLOSURE"), "1", StringComparison.Ordinal))
{
    if (Environment.GetEnvironmentVariable("E5D5A_TRACE") == "1")
        Run("E5D5A matched upstream trace", RunE5D5AUpstreamTrace);
    Run("H5057-2 validation fixture n50 = 0.60 h-1", CheckH5057FixtureN50);
    Run("B8110-6-2 NWG V1 reference cooling regression", RunB8110NwgV1CoolingRegression);
    Run("H5057-2 compiled 4/4 numerical closure", RunH5057NumericalClosure);
    Run("H5058-2 compiled 4/4 numerical closure", RunH5058NumericalClosure);
}

if (string.Equals(Environment.GetEnvironmentVariable("H5058_PHASE319_BASELINE"), "1", StringComparison.Ordinal))
{
    Run("H5058 Phase 3.19 compiled baseline replay", RunH5058Phase319Baseline);
}

if (string.Equals(Environment.GetEnvironmentVariable("H5058_PHASE320_EQ1_18"), "1", StringComparison.Ordinal))
{
    Run("H5058 Phase 3.20 Eq. (1)-(18) compiled replay", RunH5058Phase320Eq1To18);
}

if (string.Equals(Environment.GetEnvironmentVariable("H5058_PHASE321_EQ19_25"), "1", StringComparison.Ordinal))
{
    Run("H5058 Phase 3.21 Eq. (19)-(25) compiled replay", RunH5058Phase321Eq19To25);
}

if (string.Equals(Environment.GetEnvironmentVariable("H5058_PHASE322_EQ26_31"), "1", StringComparison.Ordinal))
{
    Run("H5058 Phase 3.22 Eq. (26)-(31) compiled replay", RunH5058Phase322Eq26To31);
}

if (string.Equals(Environment.GetEnvironmentVariable("H5058_PHASE323_EQ32_60"), "1", StringComparison.Ordinal))
{
    Run("H5058 Phase 3.23 Eq. (32)-(60) compiled replay", RunH5058Phase323Eq32To60);
}

if (string.Equals(Environment.GetEnvironmentVariable("H5058_PHASE324_EQ61_64"), "1", StringComparison.Ordinal))
{
    Run("H5058 Phase 3.24 Eq. (61)-(64) compiled replay", RunH5058Phase324Eq61To64);
}

Console.WriteLine($"scalarChecks={checkCount} failed={failed.Count}");
if (failed.Count != 0)
{
    Console.WriteLine("FAILED: " + string.Join(" || ", failed));
    return 1;
}
return 0;

void RunE5D4B3Targeted()
{
    var x=new H5057VvsMonthInput(30,20,12,8,10,10,1000,1500,900,200,100,20,26,35,17,0.5,5000,20,1000,1800,900,0.2,0.8);
    var r=H5057VvsMonthlyDiagnostic.Evaluate(x);
    Near("B3 Eq23",r.RequiredHeatingAch,1300*1000.0/(200*0.34*15*1000));
    Near("B3 Eq24",r.RequiredCoolingAch,800*1000.0/(200*0.34*9*1000));
    Near("B3 Eq21",r.HeatingMonthlyAch,r.OperatingHeatingFlow*120/(720*1000));
    Near("B3 Eq22",r.CoolingMonthlyAch,r.OperatingCoolingFlow*80/(720*1000));
    Near("B3 Eq66",r.IntegratedVolume,r.OperatingHeatingFlow*120+r.OperatingCoolingFlow*80+20000,1e-8);
    Near("B3 Eq67",r.CubicMoment,r.IntegratedVolume*Math.Pow(0.8*r.MeanFlow+1000,2),1e-3);
    Near("B3 Eq63",r.SupplyEnergy,1800*(0.2*r.IntegratedVolume+0.8*r.CubicMoment/25000000)/3600000,1e-8);
    Near("B3 Eq64",r.ExtractEnergy,900*(0.8*r.IntegratedVolume+0.2*r.CubicMoment/25000000)/3600000,1e-8);
    Near("B3 Eq29",r.HeatingOutletTemperature!.Value,35-1000*r.SupplyEnergy*0.6/(0.34*r.IntegratedVolume));
    Near("B3 Eq30",r.CoolingOutletTemperature!.Value,17-1000*r.SupplyEnergy*0.4/(0.34*r.IntegratedVolume));
    Near("B3 fan allocation closure",r.HeatingFanEnergy+r.CoolingFanEnergy,r.SupplyEnergy+r.ExtractEnergy);
    var extractChanged=H5057VvsMonthlyDiagnostic.Evaluate(x with { ExtractSfp=1800 });
    Near("B3 extract fan cannot heat supply",extractChanged.HeatingOutletTemperature!.Value,r.HeatingOutletTemperature.Value);
    Near("B3 extract fan cannot cool supply",extractChanged.CoolingOutletTemperature!.Value,r.CoolingOutletTemperature.Value);
    var idle=H5057VvsMonthlyDiagnostic.Evaluate(x with {HeatingDemand=0,CoolingDemand=0,HeatingLeEnergy=0,CoolingLeEnergy=0});
    Near("B3 hygiene floor",idle.OperatingHeatingFlow,500);
    var limited=H5057VvsMonthlyDiagnostic.Evaluate(x with { DesignFlow=1000 });
    Check("B3 capacity limit visible",limited.CapacityLimited && limited.HeatingEquivalentCapacityShortfall>0 && limited.CoolingEquivalentCapacityShortfall>0);
    var inactive=H5057VvsMonthlyDiagnostic.Evaluate(x with {HeatingUsageDays=0,CoolingUsageDays=20});
    Near("B3 period conflict exposed",inactive.HeatingResidualWithoutPeriod,1300);
    var zero=H5057VvsMonthlyDiagnostic.Evaluate(x with { UsageDays=0,HeatingUsageDays=0,CoolingUsageDays=0,HeatingDemand=0,CoolingDemand=0,NightHours=0 });
    Check("B3 zero flow no fabricated temperature",zero.IntegratedVolume==0 && zero.HeatingOutletTemperature is null && zero.CoolingOutletTemperature is null);
    try { H5057VvsMonthlyDiagnostic.Evaluate(x with { ZoneInletHeatingTemperature=20 }); Check("B3 invalid temperature rejected",false); }
    catch(ArgumentException) { Check("B3 invalid temperature rejected",true); }
    try { H5057VvsMonthlyDiagnostic.Evaluate(x with { UsageDays=0,HeatingUsageDays=0,CoolingUsageDays=0 }); Check("B3 load without operating time rejected",false); }
    catch(ArgumentException) { Check("B3 load without operating time rejected",true); }
    var row=new H5057CharacteristicValues(1000,10,10,10,10,10,10,50,500,-10,-10,-10);
    var coil=H5057VvsMonthlyDiagnostic.EvaluateConditioning(x,r,row,H5057HumidityRequirement.WithTolerance,true);
    Check("B3 explicit characteristic evaluated",coil.HeatingEnergy>0&&coil.CoolingEnergy>0&&coil.SteamEnergy>0);
    var noFan=H5057VvsMonthlyDiagnostic.Evaluate(x with {SupplySfp=0});
    var noFanCoil=H5057VvsMonthlyDiagnostic.EvaluateConditioning(x,noFan,row,H5057HumidityRequirement.WithTolerance,true);
    Check("B3 supply heat influences coil characteristics",coil.HeatingEnergy!=noFanCoil.HeatingEnergy&&coil.CoolingEnergy!=noFanCoil.CoolingEnergy);
    var night=new double[12]; night[6]=5;
    var (project,definition)=MaterializeH5057Project(LoadValidationProject(),4);
    definition=definition with { MonthlyNightVentilationDays=night,DailyNightVentilationHoursOverride=4,NightVentilationAirChangePerHourOverride=0.5 };
    // Existing LE characteristic candidate: same sensible recovery, independent air-renewal route; no published output is used.
    var le=ExecuteH5057Variant(4,ClimateBasis.Reference,d=>definition with { SystemKind=H5057SystemKind.AirRenewal,Conditioning=H5057ConditioningKind.None }).H5057Rlt!.Zones.Single();
    var request=CreateRequest(project,ClimateBasis.Reference,new[]{definition},Array.Empty<H5058CoolingDefinition>(),project.UseZones.Single().Id);
    var h=le.UsefulHeatingAirRenewal.ToArray(); var c=le.UsefulCoolingAirRenewal.ToArray();
    var result=H5057VvsCoupledDiagnostic.Run(request,h,c,"Existing RK air-renewal characteristic candidate; authored synthetic night calendar, not statutory",80);
    Check("B3 actual B8110 iteration executed",result.Iterations.Count>1 && result.FinalMonths.Count==12);
    Check("B3 diagnostic statutory HOLD",result.Admission=="DIAGNOSTIC_ONLY_STATUTORY_HOLD" && result.FinalConditioning is null);
    Check("B3 coupling convergence or explicit hold",result.Converged== (result.Iterations.Last().MaxAchResidual<=1e-8));
    var fullCandidate=H5057VvsCoupledDiagnostic.Run(request with {RltDefinitions=new[]{definition with {MonthlyProcessCharacteristics=Enumerable.Repeat(row,12).ToArray()}}},h,c,"Synthetic independent process rows; RK diagnostic LE",80,0.8);
    Check("B3 coupled explicit characteristics",fullCandidate.Converged && fullCandidate.FinalConditioning is {Count:12} && fullCandidate.FinalConditioning.Sum(x=>x.HeatingEnergy)>0 && fullCandidate.FinalConditioning.Sum(x=>x.CoolingEnergy)>0);
    Check("B3 relaxation sensitivity within ACH tolerance",fullCandidate.Converged && Enumerable.Range(0,12).All(m=>Math.Abs(fullCandidate.FinalInputHeatingAch[m]-result.FinalInputHeatingAch[m])<5e-8 && Math.Abs(fullCandidate.FinalInputCoolingAch[m]-result.FinalInputCoolingAch[m])<5e-8));
    var shortRun=H5057VvsCoupledDiagnostic.Run(request,h,c,"same diagnostic source",1);
    Check("B3 bounded nonconvergence retained",!shortRun.Converged && shortRun.Iterations.Count==1 && shortRun.Admission.Contains("HOLD"));
    try { H5057VvsCoupledDiagnostic.Run(request with {RltDefinitions=new[]{definition with {MonthlyNightVentilationDays=null}}},h,c,"missing calendar"); Check("B3 missing night calendar rejected",false); }
    catch(ArgumentException) { Check("B3 missing night calendar rejected",true); }
    Console.WriteLine($"B3 COUPLED | converged={result.Converged} iterations={result.Iterations.Count} residual={result.Iterations.Last().MaxAchResidual:G17} capacityMonths={result.Iterations.Last().CapacityLimitedMonths}");
    if(Environment.GetEnvironmentVariable("E5D4B3_AUDIT_PATH") is { } path)
        File.WriteAllText(path,JsonSerializer.Serialize(new{SyntheticInput=x,SyntheticReceipt=r,Coil=coil,NoFanCoil=noFanCoil,Coupled=result,ExplicitCharacteristicCandidate=fullCandidate,ShortRun=shortRun},new JsonSerializerOptions{WriteIndented=true}));
}

void RunE5D4B2Targeted()
{
    var days=new[]{31,28,31,30,31,30,31,31,30,31,30,31};
    var night=new double[12]; night[6]=5;
    var x=ExecuteH5057Variant(4,ClimateBasis.Reference,d=>d with {
        MonthlyNightVentilationDays=night, DailyNightVentilationHoursOverride=4, NightVentilationAirChangePerHourOverride=0.5,
        SupplySpecificFanPowerWattsPerCubicMetrePerSecond=1800,ExtractSpecificFanPowerWattsPerCubicMetrePerSecond=900,
        ConstantPressureFractionSupply=0.2,ConstantPressureFractionExtract=0.8 });
    var z=x.H5057Rlt!.Zones.Single();
    Check("E5D4B2 VVS unresolved load-dependent source",z.CoverageNote.Contains("VVS_LOAD_DEPENDENT_FLOW_EQ23_24"));
    for(int m=0;m<12;m++) {
        var f=z.MonthlyFanReceipts[m];
        var cubic=f.IntegratedVolume*Math.Pow(0.8*f.IntegratedVolume/(24*days[m])+0.2*f.DesignFlow,2);
        Near($"E5D4B2 cubic moment {m+1}",f.CubicFlowMoment,cubic,Math.Max(1,Math.Abs(cubic)*1e-12));
        var supply=1800*(0.2*f.IntegratedVolume+0.8*cubic/(f.DesignFlow*f.DesignFlow))/3600000;
        var extract=900*(0.8*f.IntegratedVolume+0.2*cubic/(f.DesignFlow*f.DesignFlow))/3600000;
        Near($"E5D4B2 supply {m+1}",f.SupplyEnergy,supply,1e-8);
        Near($"E5D4B2 extract {m+1}",f.ExtractEnergy,extract,1e-8);
        Near($"E5D4B2 heating {m+1}",z.FanFinalEnergyHeating[m],(supply+extract)*f.HeatingFraction,1e-8);
        Near($"E5D4B2 cooling {m+1}",z.FanFinalEnergyCooling[m],(supply+extract)*(1-f.HeatingFraction),1e-8);
        Near($"E5D4B2 night hours {m+1}",f.NightHours,m==6?20:0);
        Near($"E5D4B2 night volume {m+1}",f.NightVolume,m==6?20*0.5*z.EffectiveAirVolumeCubicMetres:0,1e-8);
    }
    var noSchedule=ExecuteH5057Variant(4,ClimateBasis.Reference).H5057Rlt!.Zones.Single();
    Check("E5D4B2 missing night calendar remains unresolved in every month",noSchedule.MonthlyFanReceipts.All(f=>!f.NightScheduleResolved));
    var site=H5057EquationKernel.SiteCharacteristicCandidate(6,22,20,31,197,1954,50);
    var gh=2*31*24.0; var gc=Math.Max(0,-5.250e-9*gh*gh*gh+1.214e-4*gh*gh-0.9496*gh+2529);
    Near("E5D4B2 Eq102",site.HeatingDegreeHours,gh); Near("E5D4B2 Eq103",site.CoolingDegreeHours,gc);
    Near("E5D4B2 Eq99",site.SiteHeatingEnergy!.Value,gh); Near("E5D4B2 Eq100",site.SiteCoolingEnergy!.Value,gc);
    Near("E5D4B2 Eq101",site.SiteSteamEnergy,50);
    Check("E5D4B2 zero cooling denominator held",H5057EquationKernel.SiteCharacteristicCandidate(0,22,20,31,100,0,50).SiteCoolingEnergy is null);
    Check("E5D4B2 negative heating degree-hours held",H5057EquationKernel.SiteCharacteristicCandidate(6,20,22,31,100,20,50).SiteHeatingEnergy is null);
    var siteZone=ExecuteH5057Variant(3,ClimateBasis.Site).H5057Rlt!.Zones.Single();
    Check("E5D4B2 site diagnostic twelve candidates",siteZone.SiteCharacteristicCandidates.Count==12 && !siteZone.SourceInputsClosed);
    var zeroPump=ExecuteH5058Variant(4,ClimateBasis.Reference,d=>d with {
        StaticPumpCircuit=d.StaticPumpCircuit! with { DeclaredDesignPressurePascal=0 } });
    Check("E5D4B2 positive cooling with zero hydraulic power diagnosed",
        zeroPump.H5058Cooling!.Diagnostics.Any(d=>d.Code=="EAW-H5058-PUMP-OPERATING-001") &&
        !zeroPump.H5058Cooling.Zones.Single().Eq32To60!.StaticCircuit.SourceInputsClosed);
    var auditRows=new List<object>();
    foreach(var v in Enumerable.Range(1,4)) foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site}) {
        var c=ExecuteH5058Variant(v,basis).H5058Cooling!.Zones.Single();
        var gen=c.Eq19To25!; var pump=c.Eq32To60!;
        foreach(var mach in gen.Machines) for(int m=0;m<12;m++) {
            var divisor=(mach.EnergyEfficiencyRatio??mach.AbsorptionThermalRatio)!.Value*mach.PartLoadFactor;
            Near($"E5D4B2 machine {v} {basis} {m+1}",mach.MonthlyFinalEnergy[m],mach.MonthlyAllocatedGeneratorUsefulCooling[m]/divisor,1e-8);
        }
        foreach(var p in new[]{pump.StaticCircuit,pump.RltCircuit}) {
            Near($"E5D4B2 pump design {v} {basis} {p.CircuitKind}",p.HydraulicPowerKilowatts,p.DesignPressurePascal*p.DesignVolumeFlowCubicMetresPerSecond/1000,1e-9);
            for(int m=0;m<12;m++) {
                var beta=p.MonthlyLoadFactor[m];
                var hydraulic=p.HydraulicPowerKilowatts*p.MonthlyOperatingHours[m]*beta*p.HydraulicBalancingFactor;
                var effort=beta>0?p.PumpEfficiencyFactor*(p.ControlCoefficient1+p.ControlCoefficient2/beta):0;
                Near($"E5D4B2 hydraulic {v} {basis} {p.CircuitKind} {m+1}",p.MonthlyHydraulicEnergy[m],hydraulic,1e-8);
                Near($"E5D4B2 effort {v} {basis} {p.CircuitKind} {m+1}",p.MonthlyDistributionEffortFactor[m],effort,1e-8);
                Near($"E5D4B2 electricity {v} {basis} {p.CircuitKind} {m+1}",p.MonthlyPumpElectricity[m],hydraulic*effort,1e-8);
            }
        }
        auditRows.Add(new {v,basis=basis.ToString(),generation=gen,pumps=pump});
    }
    if(Environment.GetEnvironmentVariable("E5D4B2_AUDIT_PATH") is { } path)
        File.WriteAllText(path,JsonSerializer.Serialize(new { fan=z.MonthlyFanReceipts,site=siteZone.SiteCharacteristicCandidates,cooling=auditRows },new JsonSerializerOptions {WriteIndented=true}));
}

void RunE5D4BTargeted()
{
    MonthlyValues<EnergyKWh> Constant(double value) => new(Enumerable.Repeat(value,12));
    var heated = ExecuteH5057Variant(2, ClimateBasis.Reference);
    var hz = heated.H5057Rlt!.Zones.Single();
    for (var m=0;m<12;m++) Near($"E5D4B heating only QC month {m+1}", hz.UsefulCoolingConditioning[m],0);
    Check("E5D4B steam remains positive",hz.UsefulHumidification.AnnualSum>0);
    Check("E5D4B missing NWG night schedule remains open",!hz.SourceInputsClosed);
    var invalid = ExecuteH5057Variant(3, ClimateBasis.Reference, d => d with {
        MonthlyNightVentilationDays = Enumerable.Range(0,12).Select(m=>m==6 ? 32.0 : 0.0).ToArray() });
    Check("E5D4B invalid schedule rejected even when inactive", invalid.H5057Rlt!.Diagnostics.Any(d=>d.Code=="EAW-H5057-EQ104-003"));
    var mismatch = ExecuteH5057Variant(4, ClimateBasis.Reference, d=>d with { HeatRecoveryFraction=0.75, ProcessCharacteristicVariantNumber=31 });
    Check("E5D4B explicit variant cannot bypass unequal recovery",mismatch.H5057Rlt!.Zones.Single().CoverageNote.Contains("MONTHLY_PROCESS_CHARACTERISTICS"));
    var cool = ExecuteH5058Variant(2,ClimateBasis.Reference).H5058Cooling!.Zones.Single();
    Check("E5D4B upstream RLT source open propagates through all cooling ledgers",!cool.SourceInputsClosed && !cool.Eq1To18!.SourceInputsClosed && !cool.Eq19To25!.SourceInputsClosed && !cool.Eq61To64!.SourceInputsClosed);
    var airRlt = hz with { UsefulHeatingConditioning=Constant(100), AirHeatingDemandCorrection=Constant(10),SourceInputsClosed=true };
    var airDef = catalogProbe with { AirHeating = new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect,
        EmissionEfficiency:0.90,TransferEfficiency:0.95,SourceInputsClosed:true) };
    var air=H5056AirHeatingCalculator.Resolve(airRlt,airDef);
    for(var m=0;m<12;m++) { Near($"E5D4B air indirect supply {m+1}",air.IndirectSupply[m],115); Near($"E5D4B air recovery {m+1}",air.RecoverableLoss[m],10); }
    try { H5056AirHeatingCalculator.Resolve(airRlt,airDef with { AirHeating=airDef.AirHeating! with { Topology=H5057AirHeatingTopology.CentralOutdoorAirDirect } }); Check("E5D4B direct topology blocked",false); }
    catch(InvalidOperationException e) { Check("E5D4B direct topology blocked",e.Message.Contains(H5056AirHeatingCalculator.QcorrConflictBlockerId)); }
    var abs = ExecuteH5058Variant(4,ClimateBasis.Reference);
    var baseHeating = abs.H5056HeatingDhw!;
    var h = baseHeating.Zones.Single();
    var c = abs.H5058Cooling!.Zones.Single();
    var feedback = abs.H5056AnnexBAbsorptionFeedback!.Zones.Single();
    // Construct a synthetic paired loss ledger: H share rises by 15, TW falls by 12.
    // The actual total incremental loss is 3, not 15.
    var baseline = baseHeating with { Zones = new[]{h with { Ledger=h.Ledger with { HeatingGenerationLosses=Constant(20),DhwGenerationLosses=Constant(30) } }} };
    var rerun = baseHeating with { Zones = new[]{h with { Ledger=h.Ledger with { HeatingGenerationLosses=Constant(35),DhwGenerationLosses=Constant(18) } }} };
    var raw = c with { Eq61To64 = c.Eq61To64! with { MonthlyAbsorptionMachineHeat=Constant(100),
        InterpretationProfile=H5058CoolingCalculator.Eq61To64InterpretationProfile } };
    var rawCooling=abs.H5058Cooling! with { Zones=new[]{raw} };
    var application=H5056AnnexBAbsorptionFeedbackCalculator.Apply(baseline,rerun,rawCooling);
    for(var m=0;m<12;m++) {
        var f=application.Feedback.Zones.Single();
        Near($"E5D4B Annex B total baseline {m+1}",f.BaselineHeatingGenerationLoss[m],50);
        Near($"E5D4B Annex B total rerun {m+1}",f.HeatingGenerationLossWithAbsorptionProvision[m],53);
        Near($"E5D4B Annex B incremental {m+1}",f.CoolingAttributedIncrementalGenerationLoss[m],3);
        Near($"E5D4B Annex B adjusted {m+1}",f.AdjustedAbsorptionHeatForCoolingDemand[m],108);
        Near($"E5D4B Annex B actual provision {m+1}",feedback.HeatProvisionIncludingDistributionAndHeatExchanger[m],1.05*feedback.H5058AbsorptionMachineHeat[m]);
    }
    try { H5056AnnexBAbsorptionFeedbackCalculator.BuildAdditionalGenerationHeat(application.Cooling); Check("E5D4B repeated feedback blocked",false); }
    catch(InvalidOperationException e) { Check("E5D4B repeated feedback blocked",e.Message.Contains("ANNEXB-003")); }
}

void RunRef11CTargeted()
{
    foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    foreach(var cooled in new[]{true,false})
    {
        var request=ExecuteH5057Variant(2,basis).Request;
        request=request with {Project=request.Project with {UseZones=request.Project.UseZones.Select(z=>z with {IsCooled=cooled}).ToArray()},
            CoupledNightCalendar=H5057NightCalendarMode.ComparativeBoundedProse};
        var r=new At2025EawCalculationOrchestrator().Calculate(request);
        var receipt=r.NightCalendarCoupling!;
        Check("REF11C actual cooling contract retained "+basis+cooled,r.EffectiveProject.UseZones.Single().IsCooled==cooled);
        Check("REF11C potential scope "+basis+cooled,receipt.UsedUncooledPotential==!cooled && receipt.ComparativeOnly);
        Check("REF11C actual no fabricated cooling "+basis+cooled,cooled||r.MonthlyDemand!.AnnualCoolingDemandKilowattHours==0);
        Check("REF11C no synthetic H5058 plant "+basis+cooled,r.Request.CoolingDefinitions.Count==0);
        Check("REF11C finite residual and bounded candidates "+basis+cooled,receipt.Iterations.Count>0 && receipt.Iterations.All(i=>double.IsFinite(i.ResidualDays)&&i.CandidateDays.Zip(i.AvailableDays,(a,b)=>a>=0&&a<=b+1e-9).All(x=>x)));
        if(receipt.Converged)
        {
            Check("REF11C applied evaluated calendar "+basis+cooled,receipt.AppliedDays!.SequenceEqual(receipt.Iterations.Last().InputDays));
            Check("REF11C convergence tolerance "+basis+cooled,receipt.Iterations.Last().ResidualDays<=1e-8);
            Check("REF11C no source promotion "+basis+cooled,r.H5057Rlt!.Zones.All(z=>!z.SourceInputsClosed));
            Check("REF11C no H5050 cross-state reuse "+basis+cooled,r.H5050FinalEnergy is null&&r.Diagnostics.Any(d=>d.Code=="REF11C_NIGHT_STATE_SCOPE_HOLD"));
            Check("REF11C persisted comparative provenance "+basis+cooled,r.Request.RltDefinitions.Single().IsComparativeNightCalendar&&r.Request.RltDefinitions.Single().IsCoupledNightCalendar);
            var replay=new At2025EawCalculationOrchestrator().Calculate(r.Request);
            Check("REF11C replay remains source open "+basis+cooled,replay.H5050FinalEnergy is null&&!replay.H5057Rlt!.SourceSurfaceClosed);
        }
        else Check("REF11C no nonconvergent calendar "+basis+cooled,receipt.AppliedDays is null && r.Request.RltDefinitions.Single().MonthlyNightVentilationDays is null);
        Console.WriteLine("REF11C_RESULT "+System.Text.Json.JsonSerializer.Serialize(new{basis,cooled,receipt,r.Exception?.Message,ActualCooling=r.MonthlyDemand?.AnnualCoolingDemandKilowattHours,FanCooling=r.H5057Rlt?.Zones.SingleOrDefault()?.FanFinalEnergyCooling.ToArray(),SourceClosed=r.H5057Rlt?.SourceSurfaceClosed}));
    }
    var strictRequest=ExecuteH5057Variant(2,ClimateBasis.Reference).Request with {CoupledNightCalendar=H5057NightCalendarMode.StrictPrintedAndProseAgreement};
    var strict=new At2025EawCalculationOrchestrator().Calculate(strictRequest);
    Check("REF11C strict conflicting denominators rejected",strict.NightCalendarCoupling?.State=="PRINTED_AND_ELIGIBLE_DENOMINATORS_DIFFER" && strict.Request.RltDefinitions.Single().MonthlyNightVentilationDays is null);
    var limited=H5057CoupledNightCalendar.Resolve(strictRequest with {CoupledNightCalendar=H5057NightCalendarMode.ComparativeBoundedProse},r=>new At2025EawCalculationOrchestrator().Calculate(r),maxIterations:1);
    Check("REF11C iteration limit does not apply calendar",limited.MaterializedRequest is null && limited.Evidence.State=="ITERATION_LIMIT_NO_CALENDAR_APPLIED");
    var vvs=ExecuteH5057Variant(4,ClimateBasis.Reference).Request with {CoupledNightCalendar=H5057NightCalendarMode.ComparativeBoundedProse};
    var x=new At2025EawCalculationOrchestrator().Calculate(vvs);
    Check("REF11C VVS independent hold",x.NightCalendarCoupling?.State=="VVS_REQUIRES_INDEPENDENT_FLOW_AND_CHARACTERISTICS" && x.H5057Rlt!.Zones.All(z=>!z.SourceInputsClosed));
}

void RunRef11BTargeted()
{
    var calendar=new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
    var available=calendar.Select((x,m)=>m==6?x:0).ToArray();
    var demand=calendar.Select((x,m)=>m==6?100d:m==5?30d:0d).ToArray();
    var a=H5057NightCalendarBoundary.Compare(demand,available,calendar);
    Check("REF11B denominator conflict",!a.DenominatorsAgree);
    Near("REF11B printed denominator",a.PrintedDays![6],55*100d/130);
    Near("REF11B prose denominator",a.ProseDays![6],55);
    Near("REF11B bounded prose days",a.BoundedProseDays![6],31);
    Check("REF11B cap remains non-normative",a.CapApplied && H5057NightCalendarBoundary.Resolve(demand,available,calendar).CandidateDays is null);
    foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        var r=ExecuteH5057Variant(2,basis);
        var z=r.H5057Rlt!.Zones.Single();var per=r.H5057Rlt.OperatingPeriods.Single();
        var p=H5057EquationKernel.Eq36To37FanPowerKilowatts(z.MonthlyFanReceipts[0].DesignFlow,7500);
        for(int m=0;m<12;m++)
        {
            Near("REF11B rated KVS heating "+basis+" "+m,z.FanFinalEnergyHeating[m],p*z.DailyRltRuntimeHours[m]*per.Months[m].UsageDaysHeating!.Value,1e-8);
            Near("REF11B rated KVS cooling "+basis+" "+m,z.FanFinalEnergyCooling[m],p*(z.DailyRltRuntimeHours[m]*per.Months[m].UsageDaysCooling!.Value+z.MonthlyFanReceipts[m].NightHours),1e-8);
        }
        var declared=ExecuteH5057Variant(2,basis,d=>d with {MonthlyNightVentilationDays=calendar.Select((x,m)=>m==6?10d:0d).ToArray()}).H5057Rlt!.Zones.Single();
        Near("REF11B declared night runtime "+basis,declared.MonthlyFanReceipts[6].NightHours,80,1e-8);
        Near("REF11B same rated fan with night "+basis,declared.FanFinalEnergyCooling[6],p*(z.DailyRltRuntimeHours[6]*per.Months[6].UsageDaysCooling!.Value+80),1e-8);
        var equal=ExecuteH5057Variant(4,basis,d=>d with {MoistureRecoveryFraction=.73}).H5057Rlt!.Zones.Single();
        Check("REF11B equal recovery interpolation "+basis,!equal.CoverageNote.Contains("MONTHLY_PROCESS_CHARACTERISTICS"));
        var unequal=ExecuteH5057Variant(4,basis).H5057Rlt!.Zones.Single();
        Check("REF11B unequal recovery still open "+basis,unequal.CoverageNote.Contains("MONTHLY_PROCESS_CHARACTERISTICS")&&!unequal.SourceInputsClosed);
    }
}

void RunRef11ATargeted()
{
    foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        var r=ExecuteH5057Variant(1,basis);
        var zero=MonthlyValues<EnergyKWh>.Zero;
        var demand=r.MonthlyDemand! with {CoolingDemand=zero,AnnualCoolingDemandKilowattHours=0,
            Zones=r.MonthlyDemand!.Zones.Select(z=>z with {CoolingDemand=zero,AnnualCoolingDemandKilowattHours=0}).ToArray()};
        var rz=r.H5057Rlt!.Zones.Single() with {UsefulCoolingConditioning=zero,
            FanFinalEnergyCooling=new MonthlyValues<EnergyKWh>(Enumerable.Repeat(10.0,12).ToArray())};
        var rlt=r.H5057Rlt with {Zones=new[]{rz}};
        var calculator=new H5058CoolingCalculator();
        var def=MaterializeH5058Definition(1,rz.ZoneId);
        var cooling=calculator.Calculate(r.EffectiveProject,new[]{def},demand,rlt,r.H5056HeatingDhw);
        Check("REF11A installed zero-load fan ledger "+basis,cooling.Zones.Count==1);
        var ledger=cooling.Zones.Single().Eq61To64!;
        Near("REF11A Eq61 annual QLF,c "+basis,ledger.AnnualAirTransportCoolingElectricityKilowattHours,120);
        for(int m=0;m<12;m++) Near("REF11A monthly QLF,c "+basis+" "+m,ledger.MonthlyAirTransportCoolingElectricity[m],10);
        var flows=calculator.ToH5050Transfer(cooling).CarrierResolvedFlows!;
        var ventilation=flows.Where(x=>x.Use==H5050EnergyUse.Ventilation).ToArray();
        Check("REF11A exactly one ventilation carrier row "+basis,ventilation.Length==1 && ventilation[0].Carrier==H5050EnergyCarrier.Electricity);
        Near("REF11A Eq93 ventilation annual "+basis,ventilation.Sum(x=>x.EnergyKilowattHours.AnnualSum),120);
        for(int m=0;m<12;m++) Near("REF11A Eq93 energy conservation "+basis+" "+m,flows.Sum(x=>x.EnergyKilowattHours[m]),ledger.MonthlyCoolingEnergyDemand[m],1e-8);
        var noPlant=calculator.Calculate(r.EffectiveProject,Array.Empty<H5058CoolingDefinition>(),demand,rlt,r.H5056HeatingDhw);
        Check("REF11A no fabricated plant "+basis,noPlant.Zones.Count==0);
    }
}

void RunRef9YTargeted()
{
    var row=new H5057CharacteristicValues(1000,10,10,10,10,10,10,50,100,30,20,10);
    var a=H5057EquationKernel.InspectCoolingCharacteristic(row,13,12,30,30,1000,H5057HumidityRequirement.WithTolerance);
    Near("REF9Y raw Eq82 sign",a.RawCharacteristic,-110);
    Check("REF9Y negative active characteristic held",a.Active&&!a.SourceSupported&&a.CandidateEnergy==0);
    var b=H5057EquationKernel.InspectCoolingCharacteristic(row,20,12,30,30,500,H5057HumidityRequirement.WithTolerance);
    Near("REF9Y actual operating flow scaling",b.CandidateEnergy,50);
    Check("REF9Y supported active temperature",b.Active&&b.SourceSupported);
    var c=H5057EquationKernel.InspectCoolingCharacteristic(row,29,12,30,30,500,H5057HumidityRequirement.WithTolerance);
    Check("REF9Y extrapolation held",!c.SourceSupported);
    var idle=H5057EquationKernel.InspectCoolingCharacteristic(row,13,12,0,30,1000,H5057HumidityRequirement.WithTolerance);
    Check("REF9Y inactive service",!idle.Active&&idle.SourceSupported&&idle.CandidateEnergy==0);
    var outside=H5058CoolingAllocationReceipt.Allocate(1,100,60,0,true,true);
    Near("REF9Y excluded period",outside.OutsidePeriodDemand,100); Near("REF9Y outside static",outside.StaticUseful,0); Near("REF9Y outside RLT",outside.RltRoom,0);
    var combined=H5058CoolingAllocationReceipt.Allocate(7,100,60,15,true,true);
    Near("REF9Y combined static remainder",combined.StaticUseful,40); Near("REF9Y combined unallocated",combined.Unallocated,0);
    var rltOnly=H5058CoolingAllocationReceipt.Allocate(7,100,60,15,true,false);
    Near("REF9Y active shortfall",rltOnly.InPeriodShortfall,40);
    var excess=H5058CoolingAllocationReceipt.Allocate(7,100,120,15,true,true);
    Near("REF9Y excess coil cooling",excess.ExcessRlt,20); Near("REF9Y no negative static",excess.StaticUseful,0);
    foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        var z=ExecuteH5057Variant(3,basis,d=>d with {UseCatalogSiteClimateConversion=true,UseLoadResolvedKvsCharacteristics=true}).H5057Rlt!.Zones.Single();
        Check("REF9Y monthly characteristic receipts "+basis,z.CoolingCharacteristicReceipts.Count==12 && z.CoolingCharacteristicReceipts.All(x=>x is not null));
        if(z.CoolingCharacteristicReceipts.Any(x=>x is {SourceSupported:false})) Check("REF9Y source HOLD "+basis,!z.SourceInputsClosed);
        Console.WriteLine("REF9Y KVS "+basis+" "+JsonSerializer.Serialize(z.CoolingCharacteristicReceipts));
        var cz=ExecuteH5058Variant(3,basis).H5058Cooling!.Zones.Single();
        var alloc=H5058CoolingAllocationReceipt.Create(cz);
        foreach(var m in alloc.Months) Near("REF9Y allocation balance "+basis+" "+m.Month,m.CorrectedDemand+m.ExcessRlt,m.RltRoom+m.StaticUseful+m.Unallocated,1e-7);
        Console.WriteLine("REF9Y allocation "+basis+" "+JsonSerializer.Serialize(alloc));
    }
}

void RunRef9XTargeted()
{
    var days = new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
    var usage = Enumerable.Repeat(20.0,12).ToArray();
    var fractions = Enumerable.Range(0,12).Select(m=>m==6?1.0:m==5?0.5:0.0).ToArray();
    var def = MaterializeH5058Definition(3,new ZoneId("REF9X"));
    var rt = H5058OperatingTimeBoundary.Calculate(def with {CoolingOperatingTimeKind=H5058CoolingOperatingTimeKind.FullyAutomaticDemandControlled},8,usage,days,fractions,"explicit");
    Near("REF9X Table15 June partial",rt.OperatingHours[5],80);
    Near("REF9X Table15 July full",rt.OperatingHours[6],160);
    Near("REF9X Table15 annual",rt.OperatingHours.Sum(),240);
    Near("REF9X Table15 outside season",rt.OperatingHours[0],0);
    var season=H5058OperatingTimeBoundary.Calculate(def with {CoolingOperatingTimeKind=H5058CoolingOperatingTimeKind.SeasonalShutdown},8,usage,days,fractions,"explicit");
    Near("REF9X Table15 seasonal partial",season.OperatingHours[5],360);
    var year=H5058OperatingTimeBoundary.Calculate(def with {CoolingOperatingTimeKind=H5058CoolingOperatingTimeKind.YearRound},8,usage,days,fractions,"explicit");
    Near("REF9X Table15 annual all year",year.OperatingHours.Sum(),8760);
    var setbacks=def with {CoolingOperatingTimeKind=H5058CoolingOperatingTimeKind.SeasonalNightWeekendShutdown,NightSetbackHoursPerDay=8,WeekendSetbackHoursPerWeek=24};
    var sw=H5058OperatingTimeBoundary.Calculate(setbacks,8,usage,days,fractions,"explicit");
    Near("REF9X Table15 setback",sw.OperatingHours[5],360-80-15.0/7*24);
    B10fReject("REF9X invalid daily runtime",()=>H5058OperatingTimeBoundary.Calculate(def,25,usage,days,fractions,"invalid"));
    B10fReject("REF9X invalid calendar days",()=>H5058OperatingTimeBoundary.Calculate(def,8,days.Select(x=>x+1).ToArray(),days,fractions,"invalid"));
    B10fReject("REF9X invalid fraction",()=>H5058OperatingTimeBoundary.Calculate(def,8,usage,days,Enumerable.Repeat(1.1,12).ToArray(),"invalid"));
    foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        var r=ExecuteH5057Variant(3,climate,d=>d with {UseCatalogSiteClimateConversion=true,UseLoadResolvedKvsCharacteristics=true});
        var z=r.H5057Rlt!.Zones.Single();
        Check("REF9X KVS receipts "+climate,z.KvsTemperatureReceipts.Count==12 && z.KvsTemperatureReceipts.Any(x=>x is not null));
        for(int m=0;m<12;m++)
        {
            var fan=z.MonthlyFanReceipts[m];
            Near("REF9X supply energy split "+climate+" "+m,fan.SupplyHeatingEnergy+fan.SupplyCoolingEnergy,fan.SupplyEnergy,1e-8);
            if(z.KvsTemperatureReceipts[m] is {} t)
            {
                Near("REF9X Eq29 supply temperature "+climate+" "+m,t.ZoneHeating-t.HeatingFanRise,t.HeatingAhuOutlet,1e-8);
                Near("REF9X Eq30 supply temperature "+climate+" "+m,t.ZoneCooling-t.CoolingFanRise,t.CoolingAhuOutlet,1e-8);
            }
        }
        var c=ExecuteH5058Variant(3,climate);
        var cz=c.H5058Cooling!.Zones.Single();
        var rlt=c.H5057Rlt!.Zones.Single();
        var altered=rlt with {DailyRltRuntimeHours=Enumerable.Repeat(8.0,12).ToArray()};
        var cdef=c.Request.CoolingDefinitions.Single() with {CoolingOperatingTimeKind=H5058CoolingOperatingTimeKind.FullyAutomaticDemandControlled};
        var changed=new H5058CoolingCalculator().Calculate(c.EffectiveProject,new[]{cdef},c.MonthlyDemand!,c.H5057Rlt with {Zones=new[]{altered}},c.H5056HeatingDhw).Zones.Single();
        Near("REF9X physical override daily runtime "+climate,changed.Eq26To31!.DailyRltOperatingHours,8);
        for(int m=0;m<12;m++)
        {
            var actual=changed.Eq26To31.MonthlyCoolingOperatingHours[m];
            Near("REF9X shared calendar "+climate+" "+m,actual,8*altered.MonthlyUsageDays[m]*changed.Eq1To18!.CoolingPeriodFraction[m],1e-8);
            if(changed.Eq32To60!.StaticCircuit.Enabled) Near("REF9X static pump calendar "+climate+" "+m,changed.Eq32To60.StaticCircuit.MonthlyOperatingHours[m],actual,1e-8);
            if(changed.Eq32To60.RltCircuit.Enabled) Near("REF9X RLT pump calendar "+climate+" "+m,changed.Eq32To60.RltCircuit.MonthlyOperatingHours[m],actual,1e-8);
        }
    }
}

void RunH5057NumericalClosure()
{
    var targetPath = Find("validation/H5057_2_2025/h5057-2-alpha12-targets.json");
    var corpus = JsonSerializer.Deserialize<H5057Corpus>(File.ReadAllText(targetPath), JsonOptions())
        ?? throw new Exception("Could not deserialize H 5057-2 target corpus.");
    if (!corpus.ValidationOnly || corpus.Variants.Length != 4)
        throw new Exception("H 5057-2 validation corpus must contain four validation-only variants.");
    if (corpus.Variants.Any(x => !x.InputIdentityClosed))
        throw new Exception("H 5057-2 numerical closure requires all four exact input identities to be closed before execution.");

    var rows = new List<ValidationExecutionRow>();
    foreach (var v in corpus.Variants.OrderBy(x => x.Variant))
    {
        var climateRows = new List<ClimateExecutionRow>();
        foreach (var (name, basis, target) in EnumerateH5057Targets(v.Targets))
        {
            try
            {
                var r = ExecuteH5057Variant(v.Variant, basis);
                var z = r.H5057Rlt?.Zones.SingleOrDefault();
                var md = r.MonthlyDemand?.Zones.SingleOrDefault();
                if (z is null || md is null)
                {
                    var upstream = r.Exception is null ? "" : $" upstreamException={r.Exception.GetType().Name}:{r.Exception.Message};";
                    throw new Exception($"Required H 5057/B 8110 result was not materialized.{upstream} " + DescribeOutcome(r));
                }
                // H 5057-2 publishes Qh* as a heating-demand quantity explicitly augmented by
                // recoverable DHW-system internal gains according to H 5056-1. Raw B 8110 Qh is
                // therefore not accepted as a semantic substitute. Keep both plausible production
                // quantities as diagnostics until a typed 2025 Qh* contract is implemented.
                var h5056 = r.H5056HeatingDhw?.Zones.SingleOrDefault();
                var rawQhStarDelta = MaxFiniteDeltaDiagnostic("H5057", v.Variant, name, "RawB8110Qh_vs_published_QhStar", md.HeatingDemand.ToArray(), target.QhStar);
                var h5056QhStarDelta = h5056 is null
                    ? (double?)null
                    : MaxFiniteDeltaDiagnostic("H5057", v.Variant, name, "H5056HeatingEnergy_vs_published_QhStar", h5056.HeatingEnergyDemandKilowattHours.ToArray(), target.QhStar);

                var period = r.H5057Rlt?.OperatingPeriods.SingleOrDefault(x => x.ZoneId == z.ZoneId);
                var periodClosed = period?.SourceInputsClosed == true;
                var deltas = new Dictionary<string,double>(StringComparer.Ordinal)
                {
                    ["Qc"] = MaxFiniteDelta("H5057", v.Variant, name, "Qc", md.CoolingDemand.ToArray(), target.Qc),
                };
                if (periodClosed)
                {
                    deltas["QLFh"] = MaxFiniteDelta("H5057", v.Variant, name, "QLFh", z.FanFinalEnergyHeating.ToArray(), target.QLFh);
                    deltas["QLFc"] = MaxFiniteDelta("H5057", v.Variant, name, "QLFc", z.FanFinalEnergyCooling.ToArray(), target.QLFc);
                    deltas["QHrlt"] = MaxFiniteDelta("H5057", v.Variant, name, "QHrlt", z.UsefulHeatingConditioning.ToArray(), target.QHrlt);
                    deltas["QCrlt"] = MaxFiniteDelta("H5057", v.Variant, name, "QCrlt", z.UsefulCoolingConditioning.ToArray(), target.QCrlt);
                    deltas["QStrlt"] = MaxFiniteDelta("H5057", v.Variant, name, "QStrlt", z.UsefulHumidification.ToArray(), target.QStrlt);
                }
                else
                {
                    Console.WriteLine($"DIAGNOSTIC | H5057 variant={v.Variant} climate={name} | period-dependent acceptance skipped: source-closed H5056 dHeiz mapping is unavailable.");
                }
                H5057AugmentedHeatingDemandBoundary.Receipt? qhReceipt=null;
                if(ref9w)
                {
                    qhReceipt=H5057AugmentedHeatingDemandBoundary.Resolve(r,z.ZoneId);
                    deltas["QhStar"]=MaxFiniteDelta("H5057",v.Variant,name,"QhStar",qhReceipt.QhStar.ToArray(),target.QhStar);
                    Console.WriteLine($"REF9W_QHSTAR_LINEAGE | {v.Variant} | {name}");
                }
                var max = deltas.Values.Max();
                var status = periodClosed
                    ? (max <= 0.011 ? "BLOCKED_QHSTAR_MAPPING" : "FAIL_NORMATIVE_CALC_QHSTAR_MAPPING_OPEN")
                    : (max <= 0.011 ? "BLOCKED_QHSTAR_DHEIZ_MAPPING" : "FAIL_NORMATIVE_CALC_QHSTAR_DHEIZ_MAPPING_OPEN");
                if(ref9w)
                {
                    // Independent H5057 acceptance does not require the downstream H5050
                    // six-state report. An upstream or RLT failure still blocks the test.
                    var upstreamClosed=r.ModuleStatuses.TryGetValue(EawNormativeModule.B8110BuildingDemand,out var bm)&&bm.State==EawModuleExecutionState.Completed&&
                        r.ModuleStatuses.TryGetValue(EawNormativeModule.H5057Rlt,out var rm)&&rm.State==EawModuleExecutionState.Completed&&
                        r.H5057Rlt!.SourceSurfaceClosed && r.Diagnostics.All(x=>x.Severity!=IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error)&&
                        (r.Exception is null||r.Stage=="H 5050 six-scenario final aggregation");
                    status=max<=.011 && periodClosed && z.SourceInputsClosed && upstreamClosed ? "PASS" : max<=.011 ? "BLOCKED_SOURCE" : "FAIL_NORMATIVE_CALC";
                }
                var mapping = new ValidationMappingSnapshot(
                    PublishedQhStarMapped: qhReceipt is not null,
                    PublishedQhStarMeaning: qhReceipt?.Source ?? "H 5057-2 Qh* mapping not proven in legacy validation mode.",
                    RawB8110QhVsPublishedQhStarMaxDeltaKWh: rawQhStarDelta,
                    H5056HeatingEnergyVsPublishedQhStarMaxDeltaKWh: h5056QhStarDelta,
                    AcceptanceBlocked: status!="PASS");
                climateRows.Add(new(name, status, max, deltas, null, SnapshotB8110(md), SnapshotH5056(h5056), mapping, SnapshotInputs(r), SnapshotH5057Period(period))
                { Evidence = new { z.SourceInputsClosed, z.CoverageNote, Outcome = DescribeOutcome(r),
                    QLFh = z.FanFinalEnergyHeating.ToArray(), QLFc = z.FanFinalEnergyCooling.ToArray(),
                    QHrlt = z.UsefulHeatingConditioning.ToArray(), QCrlt = z.UsefulCoolingConditioning.ToArray(),
                    QStrlt = z.UsefulHumidification.ToArray(), Qcorr = z.AirHeatingDemandCorrection.ToArray(), z.MonthlyFanReceipts, z.SiteCharacteristicCandidates, z.KvsTemperatureReceipts } });
            }
            catch (Exception ex)
            {
                var error = $"H5057 variant={v.Variant} climate={name} | {ex.GetType().Name}: {ex.Message}";
                Console.WriteLine("DIAGNOSTIC | " + error);
                climateRows.Add(new(name, "BLOCKED_RUNTIME", null, new Dictionary<string,double>(), error));
            }
        }
        var variantPass = climateRows.All(x => x.Status == "PASS");
        var comparisonOnly=ref9w && Environment.GetEnvironmentVariable("E5D5A2_PRE2025_DHW")=="1";
        if(variantPass && comparisonOnly)Console.WriteLine($"REF9W_H5057_COMPARATIVE_MATCH | {v.Variant} | 2 climates, 168 monthly values; historical insulation hypothesis");
        rows.Add(new(v.Id, v.Variant, variantPass ? (comparisonOnly?"COMPARATIVE_MATCH":"PASS") : "FAIL", climateRows.ToArray()));
    }

    WriteResults(targetPath, "h5057-2-alpha32-production-results.json", "ÖNORM H 5057-2:2025-10", rows);
    var passed = rows.Count(x => x.Status == "PASS");
    if (passed != 4)
        throw new Exception($"H 5057-2 numerical closure is {passed}/4, not 4/4. See h5057-2-alpha32-production-results.json.");
}

void RunH5058NumericalClosure()
{
    var targetPath = Find("validation/H5058_2_2025/h5058-2-alpha12-targets.json");
    var corpus = JsonSerializer.Deserialize<H5058Corpus>(File.ReadAllText(targetPath), JsonOptions())
        ?? throw new Exception("Could not deserialize H 5058-2 target corpus.");
    if (!corpus.ValidationOnly || corpus.Variants.Length != 4)
        throw new Exception("H 5058-2 validation corpus must contain four validation-only variants.");
    if (corpus.Variants.Any(x => !x.InputIdentityClosed))
        throw new Exception("H 5058-2 numerical closure requires all four exact input identities to be closed before execution.");

    var rows = new List<ValidationExecutionRow>();
    foreach (var v in corpus.Variants.OrderBy(x => x.Variant))
    {
        var climateRows = new List<ClimateExecutionRow>();
        foreach (var (name, basis, target) in EnumerateH5058Targets(v.FinalTargets))
        {
            try
            {
                var r = ExecuteH5058Variant(v.Variant, basis);
                var z = r.H5058Cooling?.Zones.SingleOrDefault();
                var md = r.MonthlyDemand?.Zones.SingleOrDefault();
                if (z is null)
                {
                    var upstream = r.Exception is null ? "" : $" upstreamException={r.Exception.GetType().Name}:{r.Exception.Message};";
                    throw new Exception($"Required H 5058 result was not materialized.{upstream} " + DescribeOutcome(r));
                }
                var h5057Period = r.H5057Rlt?.OperatingPeriods.SingleOrDefault();
                if (h5057Period is not null && !h5057Period.SourceInputsClosed)
                {
                    var error = $"H5058 variant={v.Variant} climate={name} | H 5058 acceptance blocked because upstream H 5057 period-dependent inputs require source-closed H 5056 dHeiz.";
                    Console.WriteLine("DIAGNOSTIC | " + error);
                    climateRows.Add(new(name, "BLOCKED_UPSTREAM_H5057_DHEIZ", null, new Dictionary<string,double>(), error, SnapshotB8110(md), SnapshotH5056(r.H5056HeatingDhw?.Zones.SingleOrDefault()), null, SnapshotInputs(r), SnapshotH5057Period(h5057Period)));
                    continue;
                }
                var feedback = r.H5056AnnexBAbsorptionFeedback?.Zones.SingleOrDefault();
                var rawAbsorption = feedback?.H5058AbsorptionMachineHeat.ToArray();
                var rawQkeb = rawAbsorption is null ? null : Enumerable.Range(0,12).Select(m =>
                    z.CoolingFinalEnergy[m] - feedback!.AdjustedAbsorptionHeatForCoolingDemand[m] + rawAbsorption[m]).ToArray();
                // H5058-2 Table 1 footnote a uses direct electric provision at 100%.
                // Its absorption fixture is compared at the machine boundary, not with Annex B district-heating additions.
                var comparisonGeneration = rawAbsorption ?? z.GenerationInput.ToArray();
                var comparisonFinal = rawQkeb ?? z.CoolingFinalEnergy.ToArray();
                var deltas = new Dictionary<string,double>(StringComparer.Ordinal)
                {
                    ["QKKM"] = MaxFiniteDelta("H5058", v.Variant, name, "QKKM", comparisonGeneration, target.QKKM),
                    ["QRejection"] = MaxFiniteDelta("H5058", v.Variant, name, "QRejection", z.HeatRejection.ToArray(), target.QRejection),
                    ["QStaticPump"] = MaxFiniteDelta("H5058", v.Variant, name, "QStaticPump", z.StaticPump.ToArray(), target.QStaticPump),
                    ["QRltPump"] = MaxFiniteDelta("H5058", v.Variant, name, "QRltPump", z.RltPump.ToArray(), target.QRltPump),
                    ["QRoomFan"] = MaxFiniteDelta("H5058", v.Variant, name, "QRoomFan", z.RoomFan.ToArray(), target.QRoomFan),
                    ["QLFc"] = MaxFiniteDelta("H5058", v.Variant, name, "QLFc", z.FanCoolingEnergy.ToArray(), target.QLFc),
                    ["QKEB"] = MaxFiniteDelta("H5058", v.Variant, name, "QKEB", comparisonFinal, target.QKEB),
                };
                var max = deltas.Values.Max();
                var pass = max <= 0.011 && z.SourceInputsClosed && r.Exception is null;
                climateRows.Add(new(name, pass ? "PASS" : (max <= 0.011 ? "BLOCKED_SOURCE" : "FAIL_NORMATIVE_CALC"), max, deltas, null, SnapshotB8110(md), SnapshotH5056(r.H5056HeatingDhw?.Zones.SingleOrDefault()), null, SnapshotInputs(r), SnapshotH5057Period(h5057Period))
                { Evidence = new { z.SourceInputsClosed, z.CoverageNote, Outcome = DescribeOutcome(r),
                    Generation = z.GenerationInput.ToArray(), Final = z.CoolingFinalEnergy.ToArray(),
                    Rejection = z.HeatRejection.ToArray(), StaticPump = z.StaticPump.ToArray(), RltPump = z.RltPump.ToArray(),
                    RoomFan = z.RoomFan.ToArray(), FanCooling = z.FanCoolingEnergy.ToArray(),
                    OperatingCalendar = z.Eq26To31 is null ? null : new {z.Eq26To31.DailyRltOperatingHours,z.Eq26To31.MonthlyCoolingOperatingHours,z.Eq26To31.SourceNote},
                    StaticPumpHours = z.Eq32To60?.StaticCircuit.MonthlyOperatingHours, RltPumpHours = z.Eq32To60?.RltCircuit.MonthlyOperatingHours,
                    RawAbsorption = rawAbsorption, RawMachineBoundaryQkeb = rawQkeb,
                    ComparisonBoundary = rawAbsorption is null ? "H5058_FINAL" : "H5058_MACHINE_DIRECT_ELECTRIC_100_PERCENT",
                    IntegratedGenerationMaxDelta = MaxFiniteDelta("H5058", v.Variant, name, "IntegratedGeneration", z.GenerationInput.ToArray(), target.QKKM),
                    IntegratedFinalMaxDelta = MaxFiniteDelta("H5058", v.Variant, name, "IntegratedFinal", z.CoolingFinalEnergy.ToArray(), target.QKEB),
                    AnnexB = feedback is null ? null : new { feedback.SourceInputsClosed,
                        Provision = feedback.HeatProvisionIncludingDistributionAndHeatExchanger.ToArray(),
                        Baseline = feedback.BaselineHeatingGenerationLoss.ToArray(), Rerun = feedback.HeatingGenerationLossWithAbsorptionProvision.ToArray(),
                        Incremental = feedback.CoolingAttributedIncrementalGenerationLoss.ToArray(), Adjusted = feedback.AdjustedAbsorptionHeatForCoolingDemand.ToArray() } } });
            }
            catch (Exception ex)
            {
                var error = $"H5058 variant={v.Variant} climate={name} | {ex.GetType().Name}: {ex.Message}";
                Console.WriteLine("DIAGNOSTIC | " + error);
                climateRows.Add(new(name, "BLOCKED_RUNTIME", null, new Dictionary<string,double>(), error));
            }
        }
        var variantPass = climateRows.All(x => x.Status == "PASS");
        rows.Add(new(v.Id, v.Variant, variantPass ? "PASS" : "FAIL", climateRows.ToArray()));
    }

    WriteResults(targetPath, "h5058-2-alpha32-production-results.json", "ÖNORM H 5058-2:2025-10", rows);
    var passed = rows.Count(x => x.Status == "PASS");
    if (passed != 4)
        throw new Exception($"H 5058-2 numerical closure is {passed}/4, not 4/4. See h5058-2-alpha32-production-results.json.");
}

void RunH5058Phase319Baseline()
{
    var targetPath = Find("validation/H5058_2_2025/h5058-2-alpha12-targets.json");
    var corpus = JsonSerializer.Deserialize<H5058Corpus>(File.ReadAllText(targetPath), JsonOptions())
        ?? throw new Exception("Could not deserialize H 5058-2 target corpus.");
    if (!corpus.ValidationOnly || corpus.Variants.Length != 4 || corpus.Variants.Any(x => !x.InputIdentityClosed))
        throw new Exception("Phase 3.19 requires the four validation-only H 5058-2 input identities to be registered and closed.");

    var branches = new List<Phase319H5058BranchSnapshot>();
    foreach (var v in corpus.Variants.OrderBy(x => x.Variant))
    {
        foreach (var (climateName, basis, _) in EnumerateH5058Targets(v.FinalTargets))
        {
            var r = ExecuteH5058Variant(v.Variant, basis);
            var z = r.H5058Cooling?.Zones.SingleOrDefault()
                ?? throw new Exception($"H5058 variant={v.Variant} climate={climateName}: production cooling result was not materialized. {DescribeOutcome(r)}");
            var md = r.MonthlyDemand?.Zones.SingleOrDefault()
                ?? throw new Exception($"H5058 variant={v.Variant} climate={climateName}: monthly demand was not materialized. {DescribeOutcome(r)}");
            var h5057 = r.H5057Rlt?.Zones.SingleOrDefault();
            var h5056 = r.H5056HeatingDhw?.Zones.SingleOrDefault();
            var period = r.H5057Rlt?.OperatingPeriods.SingleOrDefault();

            branches.Add(new Phase319H5058BranchSnapshot(
                v.Id,
                v.Variant,
                climateName,
                v.Identity,
                z.SystemKind.ToString(),
                r.Exception is null ? "EXECUTED" : "EXECUTED_WITH_ORCHESTRATION_EXCEPTION",
                r.Exception?.GetType().Name + (r.Exception is null ? "" : ": " + r.Exception.Message),
                r.H5058Cooling?.SourceSurfaceClosed == true,
                z.SourceInputsClosed,
                z.CoverageNote,
                new Phase319H5058MonthlySnapshot(
                    md.HeatingDemand.ToArray(),
                    h5056?.HeatingEnergyDemandKilowattHours.ToArray() ?? new double[12],
                    md.CoolingDemand.ToArray(),
                    h5057?.FanFinalEnergyHeating.ToArray() ?? new double[12],
                    z.FanCoolingEnergy.ToArray(),
                    h5057?.UsefulHeatingConditioning.ToArray() ?? new double[12],
                    z.RltUsefulCoolingDemand.ToArray(),
                    h5057?.UsefulHumidification.ToArray() ?? new double[12],
                    z.GenerationInput.ToArray(),
                    z.HeatRejection.ToArray(),
                    z.StaticPump.ToArray(),
                    z.RltPump.ToArray(),
                    z.RoomFan.ToArray(),
                    z.CoolingFinalEnergy.ToArray(),
                    z.CoolingPeriod.ToArray(),
                    z.CoolingDays.ToArray()),
                period is null ? null : SnapshotH5057Period(period)));
        }
    }

    if (branches.Count != 8 || branches.Any(x => x.Monthly.Qc.Length != 12 || x.Monthly.QKEB.Length != 12))
        throw new Exception($"Phase 3.19 expected 8 executable H 5058 branches with twelve monthly cells; actual branches={branches.Count}.");

    var validationDirectory = Path.GetDirectoryName(targetPath)!;
    var repositoryRoot = Directory.GetParent(Directory.GetParent(validationDirectory)!.FullName)!.FullName;
    var artifactDirectory = Path.Combine(repositoryRoot, "artifacts", "phase3.19-h5058-source-baseline");
    Directory.CreateDirectory(artifactDirectory);
    var outputPath = Path.Combine(artifactDirectory, "h5058-phase3.19-compiled-production-snapshot.json");
    var output = new
    {
        schemaVersion = "1.0",
        phase = "3.19",
        baselineRelease = "0.6.0-alpha.54-phase3.18-h5056-profile-closure",
        standard = "ÖNORM H 5058-1/-2:2025-10",
        source = "compiled production At2025EawCalculationOrchestrator; no H 5058-2 expected output is passed into the production calculation",
        productionFormulaChanged = false,
        branchCount = branches.Count,
        branches
    };
    File.WriteAllText(outputPath, JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"PHASE319_SNAPSHOT | {outputPath} | branches={branches.Count}");
}


void RunH5058Phase320Eq1To18()
{
    var targetPath = Find("validation/H5058_2_2025/h5058-2-alpha12-targets.json");
    var corpus = JsonSerializer.Deserialize<H5058Corpus>(File.ReadAllText(targetPath), JsonOptions())
        ?? throw new Exception("Could not deserialize H 5058-2 target corpus.");
    if (!corpus.ValidationOnly || corpus.Variants.Length != 4 || corpus.Variants.Any(x => !x.InputIdentityClosed))
        throw new Exception("Phase 3.20 requires the four registered H 5058-2 validation input identities.");

    var branches = new List<Phase320H5058BranchSnapshot>();
    foreach (var v in corpus.Variants.OrderBy(x => x.Variant))
    {
        foreach (var (climateName, basis, _) in EnumerateH5058Targets(v.FinalTargets))
        {
            var r = ExecuteH5058Variant(v.Variant, basis);
            var z = r.H5058Cooling?.Zones.SingleOrDefault()
                ?? throw new Exception($"H5058 variant={v.Variant} climate={climateName}: production cooling result was not materialized. {DescribeOutcome(r)}");
            var ledger = z.Eq1To18
                ?? throw new Exception($"H5058 variant={v.Variant} climate={climateName}: Eq. (1)-(18) ledger was not materialized.");
            if (!ledger.SourceInputsClosed)
                throw new Exception($"H5058 variant={v.Variant} climate={climateName}: Eq. (1)-(18) typed source inputs are not closed. {ledger.SourceNote}");

            branches.Add(new Phase320H5058BranchSnapshot(
                v.Id,
                v.Variant,
                climateName,
                v.Identity,
                z.SystemKind.ToString(),
                r.Exception is null ? "EXECUTED" : "EXECUTED_WITH_ORCHESTRATION_EXCEPTION",
                r.Exception?.GetType().Name + (r.Exception is null ? "" : ": " + r.Exception.Message),
                ledger.SourceInputsClosed,
                ledger.InterpretationProfile,
                ledger.SourceNote,
                r.H5058Cooling?.Diagnostics.Select(x => x.Code).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray() ?? Array.Empty<string>(),
                new Phase320H5058MonthlySnapshot(
                    ledger.RawCoolingDemand.ToArray(),
                    ledger.RecoverableDhwGains.ToArray(),
                    ledger.RawCoolingGains.ToArray(),
                    ledger.ModifiedCoolingGains.ToArray(),
                    ledger.CoolingLosses.ToArray(),
                    ledger.CoolingNumericalParameter.ToArray(),
                    ledger.CoolingPeriodFraction.ToArray(),
                    ledger.CoolingDays.ToArray(),
                    ledger.CorrectedCoolingDemand.ToArray(),
                    ledger.RltCoolingAtSite.ToArray(),
                    ledger.RltRoomCooling.ToArray(),
                    ledger.RltAirEmissionLoss.ToArray(),
                    ledger.RltAirDistributionLoss.ToArray(),
                    ledger.RltTotalUsefulCooling.ToArray(),
                    ledger.StaticUsefulCooling.ToArray(),
                    ledger.UnallocatedCorrectedCooling.ToArray(),
                    ledger.RltWaterEmissionLoss.ToArray(),
                    ledger.RltWaterDistributionLoss.ToArray(),
                    ledger.RltStorageLoss.ToArray(),
                    ledger.RltGeneratorUsefulCooling.ToArray(),
                    ledger.StaticEmissionLoss.ToArray(),
                    ledger.StaticDistributionLoss.ToArray(),
                    ledger.StaticStorageLoss.ToArray(),
                    ledger.StaticGeneratorUsefulCooling.ToArray(),
                    ledger.TotalGeneratorUsefulCooling.ToArray(),
                    z.GenerationInput.ToArray(),
                    z.HeatRejection.ToArray(),
                    z.StaticPump.ToArray(),
                    z.RltPump.ToArray(),
                    z.RoomFan.ToArray(),
                    z.FanCoolingEnergy.ToArray(),
                    z.CoolingFinalEnergy.ToArray())));
        }
    }

    if (branches.Count != 8 || branches.Any(x => !x.Eq1To18SourceInputsClosed))
        throw new Exception($"Phase 3.20 expected 8/8 source-closed Eq. (1)-(18) branches; actual branches={branches.Count}, closed={branches.Count(x => x.Eq1To18SourceInputsClosed)}.");

    var validationDirectory = Path.GetDirectoryName(targetPath)!;
    var repositoryRoot = Directory.GetParent(Directory.GetParent(validationDirectory)!.FullName)!.FullName;
    var artifactDirectory = Path.Combine(repositoryRoot, "artifacts", "phase3.20-h5058-eq1-18");
    Directory.CreateDirectory(artifactDirectory);
    var outputPath = Path.Combine(artifactDirectory, "h5058-phase3.20-compiled-production-snapshot.json");
    var output = new
    {
        schemaVersion = "1.0",
        phase = "3.20",
        release = "0.6.0-alpha.56-phase3.20-h5058-eq1-18",
        standard = "ÖNORM H 5058-1:2025-10 Eq. (1)-(18)",
        source = "compiled production At2025EawCalculationOrchestrator; no H 5058-2 expected output is passed into the production calculation",
        productionFormulaChanged = true,
        changedRoute = "Eq. (1)-(18) only; generation, rejection, room-fan and hydraulic-pump algorithms remain downstream gates",
        branchCount = branches.Count,
        sourceClosedEq1To18Branches = branches.Count(x => x.Eq1To18SourceInputsClosed),
        branches
    };
    File.WriteAllText(outputPath, JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"PHASE320_SNAPSHOT | {outputPath} | branches={branches.Count} | eq1to18Closed={branches.Count(x => x.Eq1To18SourceInputsClosed)}");
}

void RunH5058Phase321Eq19To25()
{
    var targetPath = Find("validation/H5058_2_2025/h5058-2-alpha12-targets.json");
    var corpus = JsonSerializer.Deserialize<H5058Corpus>(File.ReadAllText(targetPath), JsonOptions())
        ?? throw new Exception("Could not deserialize H 5058-2 target corpus.");
    if (!corpus.ValidationOnly || corpus.Variants.Length != 4 || corpus.Variants.Any(x => !x.InputIdentityClosed))
        throw new Exception("Phase 3.21 requires the four registered H 5058-2 validation input identities.");

    var branches = new List<Phase321H5058BranchSnapshot>();
    foreach (var v in corpus.Variants.OrderBy(x => x.Variant))
    {
        foreach (var (climateName, basis, _) in EnumerateH5058Targets(v.FinalTargets))
        {
            var r = ExecuteH5058Variant(v.Variant, basis);
            var z = r.H5058Cooling?.Zones.SingleOrDefault()
                ?? throw new Exception($"H5058 variant={v.Variant} climate={climateName}: production cooling result was not materialized. {DescribeOutcome(r)}");
            var eq1 = z.Eq1To18
                ?? throw new Exception($"H5058 variant={v.Variant} climate={climateName}: Eq. (1)-(18) ledger was not materialized.");
            var eq19 = z.Eq19To25
                ?? throw new Exception($"H5058 variant={v.Variant} climate={climateName}: Eq. (19)-(25) ledger was not materialized.");
            if (!eq1.SourceInputsClosed || !eq19.SourceInputsClosed)
                throw new Exception($"H5058 variant={v.Variant} climate={climateName}: typed Eq. (1)-(25) source inputs are not closed. Eq1={eq1.SourceNote}; Eq19={eq19.SourceNote}");

            branches.Add(new Phase321H5058BranchSnapshot(
                v.Id,
                v.Variant,
                climateName,
                v.Identity,
                z.SystemKind.ToString(),
                r.Exception is null ? "EXECUTED" : "EXECUTED_WITH_ORCHESTRATION_EXCEPTION",
                r.Exception?.GetType().Name + (r.Exception is null ? "" : ": " + r.Exception.Message),
                eq1.SourceInputsClosed,
                eq19.SourceInputsClosed,
                eq19.InterpretationProfile,
                eq19.SourceNote,
                eq19.AnnualRltGeneratorUsefulCoolingKilowattHours,
                eq19.AnnualStaticGeneratorUsefulCoolingKilowattHours,
                eq19.AnnualTotalGeneratorUsefulCoolingKilowattHours,
                eq19.AnnualGenerationFinalEnergyKilowattHours,
                eq19.Machines.Select(x => new Phase321MachineSnapshot(
                    x.Id,
                    x.SystemKind.ToString(),
                    x.NominalCoolingCapacityKilowatts,
                    x.NominalCapacityAllocationFraction,
                    x.AnnualAllocatedGeneratorUsefulCoolingKilowattHours,
                    x.EnergyEfficiencyRatio,
                    x.AbsorptionThermalRatio,
                    x.PartLoadFactor,
                    x.HeatRejectionPartLoadFactor,
                    x.AnnualFinalEnergyKilowattHours,
                    x.NominalCoefficientSource,
                    x.PartLoadSource,
                    x.MonthlyAllocatedGeneratorUsefulCooling.ToArray(),
                    x.MonthlyFinalEnergy.ToArray())).ToArray(),
                eq1.TotalGeneratorUsefulCooling.ToArray(),
                eq19.MonthlyGenerationFinalEnergy.ToArray(),
                z.HeatRejection.ToArray(),
                z.StaticPump.ToArray(),
                z.RltPump.ToArray(),
                z.RoomFan.ToArray(),
                z.FanCoolingEnergy.ToArray(),
                z.CoolingFinalEnergy.ToArray(),
                r.H5058Cooling?.Diagnostics.Select(x => x.Code).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray() ?? Array.Empty<string>()));
        }
    }

    if (branches.Count != 8 || branches.Any(x => !x.Eq1To18SourceInputsClosed || !x.Eq19To25SourceInputsClosed))
        throw new Exception($"Phase 3.21 expected 8/8 source-closed Eq. (1)-(25) branches; actual={branches.Count}, Eq1-18={branches.Count(x => x.Eq1To18SourceInputsClosed)}, Eq19-25={branches.Count(x => x.Eq19To25SourceInputsClosed)}.");

    var multiMachineRun = ExecuteH5058Variant(1, ClimateBasis.Reference, x => x with
    {
        NominalCoolingCapacityKilowatts = 0.0,
        GeneratorMachines = new[]
        {
            new H5058GeneratorMachineDefinition("V1-MULTI-A", 80.0),
            new H5058GeneratorMachineDefinition("V1-MULTI-B", 120.0)
        }
    });
    var multiMachineLedger = multiMachineRun.H5058Cooling?.Zones.Single().Eq19To25
        ?? throw new Exception("Phase 3.21 multi-machine Eq. (20) probe did not materialize the generation ledger.");
    if (!multiMachineLedger.SourceInputsClosed || multiMachineLedger.Machines.Count != 2)
        throw new Exception("Phase 3.21 multi-machine Eq. (20) probe is not source-closed with two machines.");
    Near("H5058 Eq20 integrated machine A fraction", multiMachineLedger.Machines[0].NominalCapacityAllocationFraction, 0.4);
    Near("H5058 Eq20 integrated machine B fraction", multiMachineLedger.Machines[1].NominalCapacityAllocationFraction, 0.6);
    Near("H5058 Eq20 integrated useful allocation", multiMachineLedger.Machines.Sum(x => x.AnnualAllocatedGeneratorUsefulCoolingKilowattHours), multiMachineLedger.AnnualTotalGeneratorUsefulCoolingKilowattHours, 1e-8);
    Near("H5058 Eq20 integrated final-energy allocation", multiMachineLedger.Machines.Sum(x => x.AnnualFinalEnergyKilowattHours), multiMachineLedger.AnnualGenerationFinalEnergyKilowattHours, 1e-8);
    var multiMachineProbe = new
    {
        sourceInputsClosed = multiMachineLedger.SourceInputsClosed,
        machineCount = multiMachineLedger.Machines.Count,
        nominalCapacitiesKilowatts = multiMachineLedger.Machines.Select(x => x.NominalCoolingCapacityKilowatts).ToArray(),
        allocationFractions = multiMachineLedger.Machines.Select(x => x.NominalCapacityAllocationFraction).ToArray(),
        annualAllocatedUsefulCooling = multiMachineLedger.Machines.Select(x => x.AnnualAllocatedGeneratorUsefulCoolingKilowattHours).ToArray(),
        annualFinalEnergy = multiMachineLedger.Machines.Select(x => x.AnnualFinalEnergyKilowattHours).ToArray(),
        totalAnnualUsefulCooling = multiMachineLedger.AnnualTotalGeneratorUsefulCoolingKilowattHours,
        totalAnnualFinalEnergy = multiMachineLedger.AnnualGenerationFinalEnergyKilowattHours
    };

    var validationDirectory = Path.GetDirectoryName(targetPath)!;
    var repositoryRoot = Directory.GetParent(Directory.GetParent(validationDirectory)!.FullName)!.FullName;
    var artifactDirectory = Path.Combine(repositoryRoot, "artifacts", "phase3.21-h5058-eq19-25");
    Directory.CreateDirectory(artifactDirectory);
    var outputPath = Path.Combine(artifactDirectory, "h5058-phase3.21-compiled-production-snapshot.json");
    var output = new
    {
        schemaVersion = "1.0",
        phase = "3.21",
        release = "0.6.0-alpha.57-phase3.21-h5058-eq19-25",
        standard = "ÖNORM H 5058-1:2025-10 Eq. (19)-(25), Tables 7-12",
        source = "compiled production At2025EawCalculationOrchestrator; no H 5058-2 expected output is passed into production",
        changedRoute = "annual generator-useful aggregation, nominal-capacity allocation and direct 2025 EER/zeta/PLVav selectors",
        branchCount = branches.Count,
        sourceClosedEq1To18Branches = branches.Count(x => x.Eq1To18SourceInputsClosed),
        sourceClosedEq19To25Branches = branches.Count(x => x.Eq19To25SourceInputsClosed),
        multiMachineProbe,
        branches
    };
    File.WriteAllText(outputPath, JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"PHASE321_SNAPSHOT | {outputPath} | branches={branches.Count} | eq19to25Closed={branches.Count(x => x.Eq19To25SourceInputsClosed)}");
}

void RunH5058Phase322Eq26To31()
{
    var targetPath = Find("validation/H5058_2_2025/h5058-2-alpha12-targets.json");
    var corpus = JsonSerializer.Deserialize<H5058Corpus>(File.ReadAllText(targetPath), JsonOptions())
        ?? throw new Exception("Could not deserialize H 5058-2 target corpus.");
    if (!corpus.ValidationOnly || corpus.Variants.Length != 4 || corpus.Variants.Any(x => !x.InputIdentityClosed))
        throw new Exception("Phase 3.22 requires the four registered H 5058-2 validation input identities.");

    var branches = new List<Phase322H5058BranchSnapshot>();
    foreach (var v in corpus.Variants.OrderBy(x => x.Variant))
    {
        foreach (var (climateName, basis, _) in EnumerateH5058Targets(v.FinalTargets))
        {
            var r = ExecuteH5058Variant(v.Variant, basis);
            var z = r.H5058Cooling?.Zones.SingleOrDefault()
                ?? throw new Exception($"H5058 variant={v.Variant} climate={climateName}: production cooling result was not materialized. {DescribeOutcome(r)}");
            var eq1 = z.Eq1To18 ?? throw new Exception("Eq. (1)-(18) ledger missing.");
            var eq19 = z.Eq19To25 ?? throw new Exception("Eq. (19)-(25) ledger missing.");
            var eq26 = z.Eq26To31 ?? throw new Exception("Eq. (26)-(31) ledger missing.");
            if (!eq1.SourceInputsClosed || !eq19.SourceInputsClosed || !eq26.SourceInputsClosed)
                throw new Exception($"H5058 variant={v.Variant} climate={climateName}: Eq. (1)-(31) source inputs are not closed. Eq26={eq26.SourceNote}");

            branches.Add(new Phase322H5058BranchSnapshot(
                v.Id, v.Variant, climateName, v.Identity, z.SystemKind.ToString(),
                r.Exception is null ? "EXECUTED" : "EXECUTED_WITH_ORCHESTRATION_EXCEPTION",
                r.Exception?.GetType().Name + (r.Exception is null ? "" : ": " + r.Exception.Message),
                eq1.SourceInputsClosed, eq19.SourceInputsClosed, eq26.SourceInputsClosed,
                eq26.InterpretationProfile, eq26.SourceNote,
                eq26.HeatRejectionKind.ToString(), eq26.HeatRejectionEquationMode.ToString(),
                eq26.SpecificHeatRejectionElectricityRatio, eq26.MonthlyCoolingOperatingHours.ToArray(),
                eq26.AnnualCoolingOperatingHours, eq26.TotalNominalHeatRejectionCapacityKilowatts,
                eq26.AnnualHeatRejectionElectricityKilowattHours, eq26.MonthlyHeatRejectionElectricity.ToArray(),
                eq26.RoomFanKind.ToString(), eq26.RoomFanSpecificEnergyRatio, eq26.DailyRltOperatingHours,
                eq26.MonthlyUsageDays.ToArray(), eq26.MonthlyRoomFanElectricity.ToArray(), eq26.AnnualRoomFanElectricityKilowattHours,
                eq26.HeatRejectionMachines.Select(x => new Phase322HeatRejectionMachineSnapshot(
                    x.Id, x.SystemKind.ToString(), x.NominalCoolingCapacityKilowatts, x.EnergyEfficiencyRatio,
                    x.AbsorptionThermalRatio, x.NominalHeatRejectionCapacityKilowatts, x.HeatRejectionPartLoadFactor,
                    x.AnnualHeatRejectionElectricityKilowattHours, x.CapacitySource, x.PartLoadSource)).ToArray(),
                eq1.TotalGeneratorUsefulCooling.ToArray(), eq19.MonthlyGenerationFinalEnergy.ToArray(),
                z.StaticPump.ToArray(), z.RltPump.ToArray(), z.FanCoolingEnergy.ToArray(), z.CoolingFinalEnergy.ToArray(),
                r.H5058Cooling?.Diagnostics.Select(x => x.Code).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray() ?? Array.Empty<string>()));
        }
    }

    if (branches.Count != 8 || branches.Any(x => !x.Eq26To31SourceInputsClosed))
        throw new Exception($"Phase 3.22 expected 8/8 source-closed Eq. (26)-(31) branches; actual={branches.Count}, closed={branches.Count(x => x.Eq26To31SourceInputsClosed)}.");

    var validationDirectory = Path.GetDirectoryName(targetPath)!;
    var repositoryRoot = Directory.GetParent(Directory.GetParent(validationDirectory)!.FullName)!.FullName;
    var artifactDirectory = Path.Combine(repositoryRoot, "artifacts", "phase3.22-h5058-eq26-31");
    Directory.CreateDirectory(artifactDirectory);
    var outputPath = Path.Combine(artifactDirectory, "h5058-phase3.22-compiled-production-snapshot.json");
    var output = new
    {
        schemaVersion = "1.0",
        phase = "3.22",
        release = "0.6.0-alpha.58-phase3.22-h5058-eq26-31",
        standard = "ÖNORM H 5058-1:2025-10 Eq. (26)-(31), Tables 6, 9, 12, 13 and 15",
        source = "compiled production At2025EawCalculationOrchestrator; H 5058-2 targets are used only to enumerate validation identities and are not passed into production",
        changedRoute = "nominal heat-rejection capacity, source operating time, direct fR, corrected Table 6 mapping, annual Eq. (26)/(27), reconciled monthly allocation and Eq. (31) room-fan electricity",
        branchCount = branches.Count,
        sourceClosedEq26To31Branches = branches.Count(x => x.Eq26To31SourceInputsClosed),
        branches
    };
    File.WriteAllText(outputPath, JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"PHASE322_SNAPSHOT | {outputPath} | branches={branches.Count} | eq26to31Closed={branches.Count(x => x.Eq26To31SourceInputsClosed)}");
}


void RunH5058Phase323Eq32To60()
{
    var targetPath = Find("validation/H5058_2_2025/h5058-2-alpha12-targets.json");
    var corpus = JsonSerializer.Deserialize<H5058Corpus>(File.ReadAllText(targetPath), JsonOptions()) ?? throw new Exception("Could not deserialize H 5058-2 target corpus.");
    if (!corpus.ValidationOnly || corpus.Variants.Length != 4 || corpus.Variants.Any(x => !x.InputIdentityClosed)) throw new Exception("Phase 3.23 requires the four registered H 5058-2 validation input identities.");
    var branches = new List<Phase323H5058BranchSnapshot>();
    foreach (var v in corpus.Variants.OrderBy(x => x.Variant))
    foreach (var (climateName, basis, _) in EnumerateH5058Targets(v.FinalTargets))
    {
        var r = ExecuteH5058Variant(v.Variant, basis);
        var z = r.H5058Cooling?.Zones.SingleOrDefault() ?? throw new Exception($"H5058 variant={v.Variant} climate={climateName}: production cooling result was not materialized. {DescribeOutcome(r)}");
        var eq1 = z.Eq1To18 ?? throw new Exception("Eq. (1)-(18) ledger missing."); var eq19 = z.Eq19To25 ?? throw new Exception("Eq. (19)-(25) ledger missing."); var eq26 = z.Eq26To31 ?? throw new Exception("Eq. (26)-(31) ledger missing."); var eq32 = z.Eq32To60 ?? throw new Exception("Eq. (32)-(60) ledger missing.");
        if (!eq1.SourceInputsClosed || !eq19.SourceInputsClosed || !eq26.SourceInputsClosed || !eq32.SourceInputsClosed) throw new Exception($"H5058 variant={v.Variant} climate={climateName}: Eq. (1)-(60) source inputs are not closed. Eq32={eq32.SourceNote}");
        Phase323PumpCircuitSnapshot Snap(H5058PumpCircuitLedger x) => new(x.CircuitKind.ToString(), x.Enabled, x.NominalMachineCapacityKilowatts, x.DesignCoolingCapacityKilowatts, x.TemperatureSpreadKelvin, x.DesignVolumeFlowCubicMetresPerSecond, x.DesignPressurePascal, x.ConditionedFloorAreaSquareMetres, x.GeneratorHeatExchangerPressureDropKilopascal, x.ControlValvePressureDropKilopascal, x.ConsumerHeatExchangerPressureDropKilopascal, x.HydraulicPowerKilowatts, x.HydraulicBalancingFactor, x.PumpEfficiencyFactor, x.UsedDeclaredNominalElectricalPower, x.DeclaredNominalElectricalPowerKilowatts, x.PumpAdaptationFactor, x.BuildingFactor, x.ControlCoefficient1, x.ControlCoefficient2, x.MonthlyOperatingHours.ToArray(), x.MonthlyGeneratorUsefulCooling.ToArray(), x.MonthlyLoadFactor.ToArray(), x.MonthlyDistributionEffortFactor.ToArray(), x.MonthlyHydraulicEnergy.ToArray(), x.MonthlyPumpElectricity.ToArray(), x.AnnualPumpElectricityKilowattHours, x.SourceInputsClosed, x.SourceNote);
        branches.Add(new Phase323H5058BranchSnapshot(v.Id, v.Variant, climateName, v.Identity, z.SystemKind.ToString(), r.Exception is null ? "EXECUTED" : "EXECUTED_WITH_ORCHESTRATION_EXCEPTION", r.Exception?.GetType().Name + (r.Exception is null ? "" : ": " + r.Exception.Message), eq1.SourceInputsClosed, eq19.SourceInputsClosed, eq26.SourceInputsClosed, eq32.SourceInputsClosed, eq32.InterpretationProfile, eq32.SourceNote, Snap(eq32.StaticCircuit), Snap(eq32.RltCircuit), eq32.AnnualStaticPumpElectricityKilowattHours, eq32.AnnualRltPumpElectricityKilowattHours, eq1.TotalGeneratorUsefulCooling.ToArray(), eq19.MonthlyGenerationFinalEnergy.ToArray(), eq26.MonthlyHeatRejectionElectricity.ToArray(), eq26.MonthlyRoomFanElectricity.ToArray(), z.StaticPump.ToArray(), z.RltPump.ToArray(), z.FanCoolingEnergy.ToArray(), z.CoolingFinalEnergy.ToArray(), r.H5058Cooling?.Diagnostics.Select(x => x.Code).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray() ?? Array.Empty<string>()));
    }
    if (branches.Count != 8 || branches.Any(x => !x.Eq32To60SourceInputsClosed)) throw new Exception($"Phase 3.23 expected 8/8 source-closed Eq. (32)-(60) branches; actual={branches.Count}, closed={branches.Count(x => x.Eq32To60SourceInputsClosed)}.");
    var validationDirectory = Path.GetDirectoryName(targetPath)!; var repositoryRoot = Directory.GetParent(Directory.GetParent(validationDirectory)!.FullName)!.FullName; var artifactDirectory = Path.Combine(repositoryRoot, "artifacts", "phase3.23-h5058-eq32-60"); Directory.CreateDirectory(artifactDirectory); var outputPath = Path.Combine(artifactDirectory, "h5058-phase3.23-compiled-production-snapshot.json");
    var output = new { schemaVersion="1.0", phase="3.23", release="0.6.0-alpha.59-phase3.23-h5058-eq32-60", standard="ÖNORM H 5058-1:2025-10 Eq. (32)-(60), Tables 14-16", source="compiled production At2025EawCalculationOrchestrator; H 5058-2 targets are used only to enumerate validation identities and are not passed into production", changedRoute="typed static/RLT pump circuits, Table 14 pressure losses, Table 15 operating time, Eq. (38)-(50) design pressure/flow/capacity, Eq. (51)-(60) load and pump-effort route", branchCount=branches.Count, sourceClosedEq32To60Branches=branches.Count(x=>x.Eq32To60SourceInputsClosed), branches };
    File.WriteAllText(outputPath, JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented=true })); Console.WriteLine($"PHASE323_SNAPSHOT | {outputPath} | branches={branches.Count} | eq32to60Closed={branches.Count(x=>x.Eq32To60SourceInputsClosed)}");
}


void RunH5058Phase324Eq61To64()
{
    var targetPath = Find("validation/H5058_2_2025/h5058-2-alpha12-targets.json");
    var corpus = JsonSerializer.Deserialize<H5058Corpus>(File.ReadAllText(targetPath), JsonOptions()) ?? throw new Exception("Could not deserialize H 5058-2 target corpus.");
    if (!corpus.ValidationOnly || corpus.Variants.Length != 4 || corpus.Variants.Any(x => !x.InputIdentityClosed)) throw new Exception("Phase 3.24 requires the four registered H 5058-2 validation input identities.");
    var branches = new List<Phase324H5058BranchSnapshot>();
    foreach (var v in corpus.Variants.OrderBy(x => x.Variant))
    foreach (var (climateName, basis, _) in EnumerateH5058Targets(v.FinalTargets))
    {
        var r = ExecuteH5058Variant(v.Variant, basis);
        var cooling = r.H5058Cooling ?? throw new Exception($"H5058 variant={v.Variant} climate={climateName}: production cooling result was not materialized. {DescribeOutcome(r)}");
        var z = cooling.Zones.SingleOrDefault() ?? throw new Exception($"H5058 variant={v.Variant} climate={climateName}: production zone result was not materialized.");
        var eq1 = z.Eq1To18 ?? throw new Exception("Eq. (1)-(18) ledger missing.");
        var eq19 = z.Eq19To25 ?? throw new Exception("Eq. (19)-(25) ledger missing.");
        var eq26 = z.Eq26To31 ?? throw new Exception("Eq. (26)-(31) ledger missing.");
        var eq32 = z.Eq32To60 ?? throw new Exception("Eq. (32)-(60) ledger missing.");
        var eq61 = z.Eq61To64 ?? throw new Exception("Eq. (61)-(64) ledger missing.");
        if (!eq1.SourceInputsClosed || !eq19.SourceInputsClosed || !eq26.SourceInputsClosed || !eq32.SourceInputsClosed || !eq61.SourceInputsClosed || !z.SourceInputsClosed || !cooling.SourceSurfaceClosed)
            throw new Exception($"H5058 variant={v.Variant} climate={climateName}: Eq. (1)-(64) source inputs are not closed. Eq61={eq61.SourceNote}");
        branches.Add(new Phase324H5058BranchSnapshot(
            v.Id, v.Variant, climateName, v.Identity, z.SystemKind.ToString(), cooling.ExecutionProfileId, z.ExecutionProfileId,
            r.Exception is null ? "EXECUTED" : "EXECUTED_WITH_ORCHESTRATION_EXCEPTION",
            r.Exception?.GetType().Name + (r.Exception is null ? "" : ": " + r.Exception.Message),
            eq1.SourceInputsClosed, eq19.SourceInputsClosed, eq26.SourceInputsClosed, eq32.SourceInputsClosed, eq61.SourceInputsClosed,
            z.SourceInputsClosed, cooling.SourceSurfaceClosed, eq61.InterpretationProfile, eq61.SourceNote,
            eq61.ConditionedGrossFloorAreaSquareMetres,
            eq61.MonthlyCompressionMachineElectricity.ToArray(), eq61.MonthlyAbsorptionMachineHeat.ToArray(),
            eq61.MonthlyHeatRejectionElectricity.ToArray(), eq61.MonthlyRltPumpElectricity.ToArray(),
            eq61.MonthlyStaticPumpElectricity.ToArray(), eq61.MonthlyRoomFanElectricity.ToArray(),
            eq61.MonthlyAirTransportCoolingElectricity.ToArray(), eq61.MonthlyDistrictCoolingEnergy.ToArray(),
            eq61.MonthlyCoolingEnergyDemand.ToArray(), eq61.MonthlyNonNormativeAuxiliaryEnergyExcluded.ToArray(),
            eq61.AnnualCompressionMachineElectricityKilowattHours, eq61.AnnualAbsorptionMachineHeatKilowattHours,
            eq61.AnnualHeatRejectionElectricityKilowattHours, eq61.AnnualRltPumpElectricityKilowattHours,
            eq61.AnnualStaticPumpElectricityKilowattHours, eq61.AnnualRoomFanElectricityKilowattHours,
            eq61.AnnualAirTransportCoolingElectricityKilowattHours, eq61.AnnualDistrictCoolingEnergyKilowattHours,
            eq61.AnnualCoolingEnergyDemandKilowattHours, eq61.SpecificAnnualCoolingEnergyDemandKilowattHoursPerSquareMetre,
            eq61.AnnualCoolingTechnologyEnergyDemandKilowattHours, eq61.SpecificAnnualCoolingTechnologyEnergyDemandKilowattHoursPerSquareMetre,
            eq19.MonthlyGenerationFinalEnergy.ToArray(), z.CoolingFinalEnergy.ToArray(),
            cooling.Diagnostics.Select(x => x.Code).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray()));
    }
    if (branches.Count != 8 || branches.Any(x => !x.Eq61To64SourceInputsClosed || !x.ZoneSourceInputsClosed || !x.CoolingSourceSurfaceClosed))
        throw new Exception($"Phase 3.24 expected 8/8 source-closed Eq. (61)-(64) branches; actual={branches.Count}, closed={branches.Count(x => x.Eq61To64SourceInputsClosed)}.");
    var validationDirectory = Path.GetDirectoryName(targetPath)!;
    var repositoryRoot = Directory.GetParent(Directory.GetParent(validationDirectory)!.FullName)!.FullName;
    var artifactDirectory = Path.Combine(repositoryRoot, "artifacts", "phase3.24-h5058-eq61-64");
    Directory.CreateDirectory(artifactDirectory);
    var outputPath = Path.Combine(artifactDirectory, "h5058-phase3.24-compiled-production-snapshot.json");
    var output = new { schemaVersion="1.0", phase="3.24", release="0.6.0-alpha.60-phase3.24-h5058-eq61-64", standard="ÖNORM H 5058-1:2025-10 Eq. (61)-(64)", source="compiled production At2025EawCalculationOrchestrator; H 5058-2 targets are validation-only and are not passed into production", changedRoute="typed monthly/annual Eq. (61) component ledger and Eq. (62)-(64) KEB/KTEB indicators", branchCount=branches.Count, sourceClosedEq61To64Branches=branches.Count(x=>x.Eq61To64SourceInputsClosed), sourceClosedCoolingBranches=branches.Count(x=>x.CoolingSourceSurfaceClosed), branches };
    File.WriteAllText(outputPath, JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented=true }));
    Console.WriteLine($"PHASE324_SNAPSHOT | {outputPath} | branches={branches.Count} | eq61to64Closed={branches.Count(x=>x.Eq61To64SourceInputsClosed)}");
}

void CheckH5057FixtureN50()
{
    var project = LoadValidationProject();
    var values = project.AirTightnessDefinitions.Select(x => x.AirChangeRateAt50PascalPerHour).ToArray();
    if (values.Length == 0 || values.Any(x => Math.Abs(x - 0.60) > 1e-12))
        throw new Exception("H 5057-2 validation fixture does not apply n50 = 0.60 h-1 to every airtightness definition.");
}

void RunE5D5B()
{
    var dir=Environment.GetEnvironmentVariable("E5D4B_EVIDENCE_DIR")!;
    var parent=Environment.GetEnvironmentVariable("E5D5B_PARENT_EVIDENCE")!;
    using var a3=JsonDocument.Parse(File.ReadAllText(Path.Combine(parent,"e5d5a3.json")));
    using var a4=JsonDocument.Parse(File.ReadAllText(Path.Combine(parent,"e5d5a4.json")));
    using var a5=JsonDocument.Parse(File.ReadAllText(Path.Combine(parent,"e5d5a5.json")));
    var corpus=JsonSerializer.Deserialize<H5058Corpus>(File.ReadAllText(Find("validation/H5058_2_2025/h5058-2-alpha12-targets.json")),JsonOptions())!;
    double[] A(JsonElement x,string n)=>x.GetProperty(n).EnumerateArray().Select(v=>v.GetDouble()).ToArray();
    JsonElement Branch(JsonDocument doc,int v,ClimateBasis c)=>doc.RootElement.EnumerateArray().Single(x=>x.GetProperty("variant").GetInt32()==v&&x.GetProperty("climate").GetString()==c.ToString());
    var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
    var rows=new List<object>();
    var b2rows=new List<object>();
    var b3rows=new List<object>();
    bool b3=Environment.GetEnvironmentVariable("E5D5B3_AIR_TRACE")=="1";
    bool b2=Environment.GetEnvironmentVariable("E5D5B2_TRACE")=="1";
    foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})foreach(var variant in Enumerable.Range(1,4))
    {
        var baseRun=ExecuteH5058Variant(variant,climate);
        var req=baseRun.Request;
        var rltVariant=variant==2?4:variant==3?3:0;
        var b=baseRun;H5057RltResult? frozen=baseRun.H5057Rlt;
        if(rltVariant!=0){
            var prev=Branch(a3,rltVariant,climate);var prev4=Branch(a4,rltVariant,climate);var prev5=Branch(a5,rltVariant,climate);
            var x=prev.GetProperty("rows").EnumerateArray().Single(r=>r.GetProperty("mode").GetString()==(rltVariant==4?"hygienic-moisture":"hygienic"));
            var h=A(x,"h");var c=A(x,"c");var phi=x.GetProperty("phi").GetDouble();
            var vent=req.Project.VentilationDefinitions.Single();
            if(rltVariant==4){
                var cr=prev4.GetProperty("coolingRows").EnumerateArray().Single(r=>r.GetProperty("basis").GetString()=="usage-recovered"&&r.GetProperty("coolingPhi").GetDouble()==phi&&r.GetProperty("ground").GetDouble()==0);
                c=A(cr,"conductance").Select(v=>v/(.34*prev.GetProperty("volume").GetDouble()*(1-phi)*(1-vent.GroundHeatExchangerEfficiencyCooling))).ToArray();
            }
            var candidateProject=rltVariant==4?req.Project with {VentilationDefinitions=new[]{vent with {HeatRecoveryTemperatureEfficiency=phi/vent.HeatRecoveryDuctCorrectionFactor}}}:req.Project;
            b=new At2025EawCalculationOrchestrator().Calculate(req with {Project=candidateProject,StopAfterBuildingDemandStage=11,PreBalanceTransfers=req.PreBalanceTransfers with {RltAirChangeTransfers=new[]{new IVANCALC.Eaw.Core.Calculation.Ventilation.NonResidentialRltAirChangeTransfer(vent.Id,new MonthlyValues<AirChangeRatePerHour>(h),new MonthlyValues<AirChangeRatePerHour>(c),"E5D5B matched frozen H5057 demand conductance")}}});
            var sel=prev5.GetProperty("selected");
            frozen=H5058CrossStandardTransferDiagnostic.Transfer(baseRun.H5057Rlt!,b.MonthlyDemand!,A(sel,"QhStar"),A(sel,"Qc"),A(sel,"QLFh"),A(sel,"QLFc"),A(sel,"QHrlt"),A(sel,"QCrlt"),A(sel,"QStrlt"));
            Check("B frozen H5057 not admitted",!frozen.SourceSurfaceClosed&&!frozen.H5057_2NumericallyAccepted&&!frozen.Zones.Single().SourceInputsClosed);
            try { H5058CrossStandardTransferDiagnostic.Transfer(baseRun.H5057Rlt!,b.MonthlyDemand!,new double[12],A(sel,"Qc"),A(sel,"QLFh"),A(sel,"QLFc"),A(sel,"QHrlt"),A(sel,"QCrlt"),A(sel,"QStrlt"));Check("B reject mismatch",false); }catch(ArgumentException){Check("B reject mismatch",true);}
            try { H5056AirHeatingCalculator.Resolve(frozen.Zones.Single(),req.RltDefinitions.Single());Check("B heating source-open rejected",false); }catch(InvalidOperationException ex){Check("B heating source-open rejected",ex.Message.Contains("EAW-H5057-XSTD-015"));}
        }
        var target=climate==ClimateBasis.Reference?corpus.Variants.Single(v=>v.Variant==variant).FinalTargets.Reference:corpus.Variants.Single(v=>v.Variant==variant).FinalTargets.Site;
        if(b2){
            var md=b.MonthlyDemand!;var pre=b.H5056DhwPreBalance!;var project=b.EffectiveProject;
            var definitions=new H5058AnnexACapacityResolver().Resolve(project,req.CoolingDefinitions,b.Transmission!,b.Ventilation!,b.ThermalStorage!,b.H5059Lighting,profiles).ResolvedDefinitions;
            H5058SiteBoundaryDiagnostic.TransferReceipt? transfer=null;
            if(rltVariant!=0){
                var prev5=Branch(a5,rltVariant,climate);
                transfer=H5058SiteBoundaryDiagnostic.Transfer(frozen!,A(prev5,"outdoor"),A(prev5,"days"),20);
                Check("B2 characteristic frozen",ReferenceEquals(transfer.Characteristic,frozen));
                if(b3){
                    foreach(double correctionFraction in new[]{0d,.1})foreach(double share in new[]{0d,.5,1d}){
                        var correction=transfer.Site.Zones.Single().UsefulHeatingConditioning.ToArray().Select(q=>q*correctionFraction).ToArray();
                        var receipts=H5056SiteHeatingTransferDiagnostic.Evaluate(transfer.Characteristic,transfer.Site,correction,share);
                        foreach(var r in receipts){
                            Near("B3 Eq178 site only",r.SiteUsefulHeatingKWh,transfer.Site.Zones.Single().UsefulHeatingConditioning[r.MonthNumber-1],1e-8);
                            Near("B3 Eq179 correction once",r.TotalLossKWh,r.EmissionLossKWh+r.DistributionLossKWh+r.TransferLossKWh+r.SyntheticCorrectionKWh,1e-8);
                            Near("B3 Eq189 cancellation",r.CombinedPreparedKWh,r.SiteUsefulHeatingKWh+r.EmissionLossKWh+r.DistributionLossKWh+r.TransferLossKWh,1e-8);
                            Check("B3 source/capacity/ownership HOLD",!r.Admitted);
                            Check("B3 negative indirect discriminator",r.NegativeIndirect==(share==1&&r.SyntheticCorrectionKWh>1e-9));
                        }
                        b3rows.Add(new{variant,climate=climate.ToString(),correctionFraction,share,receipts});
                    }
                    try{H5056SiteHeatingTransferDiagnostic.Evaluate(transfer.Characteristic,transfer.Characteristic,new double[12],0);Check("B3 reject characteristic as site",false);}catch(ArgumentException){Check("B3 reject characteristic as site",true);}
                }

                Check("B2 site gate",!transfer.Site.SourceSurfaceClosed&&!transfer.Site.Zones.Single().SourceInputsClosed);
                try{H5058SiteBoundaryDiagnostic.Transfer(transfer.Site,A(prev5,"outdoor"),A(prev5,"days"),20);Check("B2 reject double conversion",false);}catch(ArgumentException){Check("B2 reject double conversion",true);}
            }
            foreach(bool site in rltVariant!=0?new[]{false,true}:new[]{false})
            foreach(var period in Enum.GetValues<H5058DiagnosticCoolingPeriod>())
            foreach(bool omit in variant==1?new[]{false,true}:new[]{false})
            foreach(var pumpMode in period==H5058DiagnosticCoolingPeriod.PositiveDemandCalendar && site==(rltVariant!=0) && omit==(variant==1) && variant!=1 ? new[]{"inherited","BF","reference-hypothesis"}:new[]{"inherited"}){
                var input=site?transfer!.Site:frozen;
                var pumpDefs=pumpMode=="reference-hypothesis"&&variant==2?definitions.Select(d=>d with {RltPumpCircuit=d.RltPumpCircuit! with {ConsumerHeatExchanger=H5058PumpComponent.None,SourceNote="E5D5B2 hypothesis: omit central air-cooler pressure drop despite fixture declaration"}}).ToArray():definitions;
                var result=new H5058CoolingCalculator().CalculateDiagnostic(project,pumpDefs,md,input,pre,new(period,omit,pumpMode!="inherited",pumpMode=="reference-hypothesis"&&variant==4));
                var z=result.Zones.Single();var d=z.Eq1To18!;var g=z.Eq19To25!;var aux=z.Eq26To31!;var p=z.Eq32To60!;var f=z.Eq61To64!;
                Check("B2 nonposting",!result.SourceSurfaceClosed&&!result.FinalEnergyIntegrated&&!result.H5058_2NumericallyAccepted);
                for(int m=0;m<12;m++){
                    Near("B2 DHW once",d.ModifiedCoolingGains[m],d.RawCoolingGains[m]+pre.Zones.Single().RecoverableDhwLossesKilowattHours[m],1e-7);
                    Near("B2 generator sum",d.TotalGeneratorUsefulCooling[m],d.RltGeneratorUsefulCooling[m]+d.StaticGeneratorUsefulCooling[m],1e-7);
                    Near("B2 fan once",z.FanCoolingEnergy[m],input?.Zones.SingleOrDefault()?.FanFinalEnergyCooling[m]??0,1e-8);
                    Near("B2 final closure",f.MonthlyCoolingEnergyDemand[m],f.MonthlyCompressionMachineElectricity[m]+f.MonthlyAbsorptionMachineHeat[m]+f.MonthlyHeatRejectionElectricity[m]+f.MonthlyRltPumpElectricity[m]+f.MonthlyStaticPumpElectricity[m]+f.MonthlyRoomFanElectricity[m]+f.MonthlyAirTransportCoolingElectricity[m]+f.MonthlyDistrictCoolingEnergy[m],1e-7);
                    foreach(var circuit in new[]{p.StaticCircuit,p.RltCircuit})Near("B2 pump identity",circuit.MonthlyPumpElectricity[m],circuit.MonthlyHydraulicEnergy[m]*circuit.MonthlyDistributionEffortFactor[m],1e-7);
                    Check("B2 period bounded",d.CoolingPeriodFraction[m]>=0&&d.CoolingPeriodFraction[m]<=1);
                }
                var values=new Dictionary<string,double[]>{{"QKKM",z.GenerationInput.ToArray()},{"QRejection",z.HeatRejection.ToArray()},{"QStaticPump",z.StaticPump.ToArray()},{"QRltPump",z.RltPump.ToArray()},{"QRoomFan",z.RoomFan.ToArray()},{"QLFc",z.FanCoolingEnergy.ToArray()},{"QKEB",z.CoolingFinalEnergy.ToArray()}};
                bool selected=period==H5058DiagnosticCoolingPeriod.PositiveDemandCalendar && site==(rltVariant!=0) && omit==(variant==1) && pumpMode==(variant is 2 or 4?"reference-hypothesis":variant==3?"BF":"inherited");
                if(selected){
                    var published=JsonSerializer.SerializeToElement(target);
                    foreach(var pair in values){var expected=A(published,pair.Key);for(int m=0;m<12;m++)Near("B2 selected H5058 monthly reference",pair.Value[m],expected[m],.0050001);}
                    if(transfer is not null){
                        try{H5056AirHeatingCalculator.Resolve(transfer.Site.Zones.Single(),req.RltDefinitions.Single());Check("B2 site heating source-open rejected",false);}catch(InvalidOperationException ex){Check("B2 site heating source-open rejected",ex.Message.Contains("EAW-H5057-XSTD-015"));}
                    }
                }
                b2rows.Add(new{variant,climate=climate.ToString(),site,period=period.ToString(),omit,pumpMode,selected,values,target,d,g,aux,p,f,siteReceipts=transfer?.ClimateReceipts,characteristicHeating=transfer?.Characteristic.Zones.Single().UsefulHeatingConditioning.ToArray(),characteristicCooling=transfer?.Characteristic.Zones.Single().UsefulCoolingConditioning.ToArray(),siteHeating=transfer?.Site.Zones.Single().UsefulHeatingConditioning.ToArray(),siteCooling=transfer?.Site.Zones.Single().UsefulCoolingConditioning.ToArray()});
            }
        }
        foreach(var mode in new[]{"baseline","matched-demand","frozen-transfer"})
        {
            var run=mode=="baseline"?baseRun:b;var rlt=mode=="frozen-transfer"?frozen:baseRun.H5057Rlt;
            var md=run.MonthlyDemand!;var pre=run.H5056DhwPreBalance!;var project=run.EffectiveProject;
            var definitions=new H5058AnnexACapacityResolver().Resolve(project,req.CoolingDefinitions,run.Transmission!,run.Ventilation!,run.ThermalStorage!,run.H5059Lighting,profiles).ResolvedDefinitions;
            var calculator=new H5058CoolingCalculator();
            var result=calculator.CalculateDiagnostic(project,definitions,md,rlt,pre);
            Check("B nonposting gate",!result.FinalEnergyIntegrated&&!result.SourceSurfaceClosed&&!result.H5058_2NumericallyAccepted);
            var z=result.Zones.Single();var d=z.Eq1To18!;var g=z.Eq19To25!;var aux=z.Eq26To31!;var p=z.Eq32To60!;var f=z.Eq61To64!;
            var values=new Dictionary<string,double[]>{{"QKKM",z.GenerationInput.ToArray()},{"QRejection",z.HeatRejection.ToArray()},{"QStaticPump",z.StaticPump.ToArray()},{"QRltPump",z.RltPump.ToArray()},{"QRoomFan",z.RoomFan.ToArray()},{"QLFc",z.FanCoolingEnergy.ToArray()},{"QKEB",z.CoolingFinalEnergy.ToArray()}};
            for(int m=0;m<12;m++){
                Near("B DHW period once",d.ModifiedCoolingGains[m],d.RawCoolingGains[m]+pre.Zones.Single().RecoverableDhwLossesKilowattHours[m],1e-7);
                Near("B generator closure",d.TotalGeneratorUsefulCooling[m],d.RltTotalUsefulCooling[m]+d.RltWaterEmissionLoss[m]+d.RltWaterDistributionLoss[m]+d.RltStorageLoss[m]+d.StaticUsefulCooling[m]+d.StaticEmissionLoss[m]+d.StaticDistributionLoss[m]+d.StaticStorageLoss[m],1e-7);
                Near("B final closure",f.MonthlyCoolingEnergyDemand[m],f.MonthlyCompressionMachineElectricity[m]+f.MonthlyAbsorptionMachineHeat[m]+f.MonthlyHeatRejectionElectricity[m]+f.MonthlyRltPumpElectricity[m]+f.MonthlyStaticPumpElectricity[m]+f.MonthlyRoomFanElectricity[m]+f.MonthlyAirTransportCoolingElectricity[m]+f.MonthlyDistrictCoolingEnergy[m],1e-7);
                Near("B fan transfer exactly once",z.FanCoolingEnergy[m],rlt?.Zones.SingleOrDefault()?.FanFinalEnergyCooling[m]??0,1e-8);
                foreach(var circuit in new[]{p.StaticCircuit,p.RltCircuit}){
                    Near("B pump hydraulic electricity",circuit.MonthlyPumpElectricity[m],circuit.MonthlyHydraulicEnergy[m]*circuit.MonthlyDistributionEffortFactor[m],1e-7);
                    if(circuit.MonthlyGeneratorUsefulCooling[m]>0&&circuit.MonthlyOperatingHours[m]>0)Near("B pump beta",circuit.MonthlyLoadFactor[m],circuit.MonthlyGeneratorUsefulCooling[m]/(circuit.DesignCoolingCapacityKilowatts*circuit.MonthlyOperatingHours[m]),1e-9);
                }
            }
            foreach(var machine in g.Machines)Near("B machine annual allocation",machine.MonthlyFinalEnergy.AnnualSum,machine.AnnualFinalEnergyKilowattHours,1e-7);
            object? annex=null;
            if(variant==4){
                var extra=H5056AnnexBAbsorptionFeedbackCalculator.BuildAdditionalGenerationHeat(result);
                var heating=baseRun.H5056HeatingDhw!;
                var rerun=new H5056HeatingDhwCalculator().CompleteSystemCalculation(project,req.HeatingDhwDefinitions,pre,md,run.Climate!,profiles,run.H5056HeatingPeriods,run.Transmission,run.Ventilation,annexBAdditionalGenerationHeat:extra);
                var app=H5056AnnexBAbsorptionFeedbackCalculator.Apply(heating,rerun,result);
                var af=app.Feedback.Zones.Single();
                for(int m=0;m<12;m++){
                    Near("B Annex B provision",af.HeatProvisionIncludingDistributionAndHeatExchanger[m],1.05*f.MonthlyAbsorptionMachineHeat[m],1e-7);
                    Near("B Annex B adjustment",af.AdjustedAbsorptionHeatForCoolingDemand[m],af.HeatProvisionIncludingDistributionAndHeatExchanger[m]+af.CoolingAttributedIncrementalGenerationLoss[m],1e-7);
                }
                try {H5056AnnexBAbsorptionFeedbackCalculator.BuildAdditionalGenerationHeat(app.Cooling);Check("B duplicate Annex B rejected",false);}catch(InvalidOperationException){Check("B duplicate Annex B rejected",true);}
                annex=new {af,adjustedFinal=app.Cooling.Zones.Single().CoolingFinalEnergy.ToArray()};
            }
            rows.Add(new{variant,climate=climate.ToString(),mode,rltVariant,values,target,building=SnapshotB8110(md.Zones.Single()),preDhw=pre.Zones.Single().RecoverableDhwLossesKilowattHours.ToArray(),d,g,aux,p,f,annex,diagnostics=result.Diagnostics.Select(x=>x.Code).ToArray()});
        }
    }
    File.WriteAllText(Path.Combine(dir,"e5d5b.json"),JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
    if(b2)File.WriteAllText(Path.Combine(dir,"e5d5b2.json"),JsonSerializer.Serialize(b2rows,new JsonSerializerOptions{WriteIndented=true}));
    if(b3)File.WriteAllText(Path.Combine(dir,"e5d5b3-air.json"),JsonSerializer.Serialize(b3rows,new JsonSerializerOptions{WriteIndented=true}));
}

void RunE5D5A5()
{
    var dir=Environment.GetEnvironmentVariable("E5D4B_EVIDENCE_DIR")!;
    using var p=JsonDocument.Parse(File.ReadAllText(Path.Combine(dir,"e5d5a4.json")));
    using var p3=JsonDocument.Parse(File.ReadAllText(Path.Combine(dir,"e5d5a3.json")));
    double[] A(JsonElement e,string n)=>e.GetProperty(n).EnumerateArray().Select(v=>v.GetDouble()).ToArray();
    double D(JsonElement e,string n)=>e.GetProperty(n).GetDouble();
    var output=new List<object>();
    foreach(bool numerical in new[]{false,true})foreach(bool source in new[]{false,true})foreach(bool cap in new[]{false,true})foreach(bool owner in new[]{false,true})
        Check("A5 conjunctive gate",H5057FinalReconciliationDiagnostic.Admission(numerical,source,cap,owner).Admitted==(numerical&&source&&cap&&owner));
    try { H5057FinalReconciliationDiagnostic.CoolingConductance(1000,.5,.1,.5,-1.01,true);Check("A5 invalid EWT rejected",false); } catch(ArgumentException){Check("A5 invalid EWT rejected",true);}
    var signedProbe=H5057FinalReconciliationDiagnostic.Site(6,20,21,31,0,100);
    Check("A5 signed site independent cooling",signedProbe.Heating==null&&signedProbe.Cooling>0);
    foreach(var a in p.RootElement.EnumerateArray())
    {
        int variant=a.GetProperty("variant").GetInt32();var climate=Enum.Parse<ClimateBasis>(a.GetProperty("climate").GetString()!);
        var old=p3.RootElement.EnumerateArray().Single(r=>r.GetProperty("variant").GetInt32()==variant&&r.GetProperty("climate").GetString()==climate.ToString());
        var days=A(a,"days");var usage=A(a,"usage");var h=A(a,"h");var outdoor=A(a,"outdoor");var volume=D(a,"volume");var phi=D(a,"phi");var daily=D(a,"daily");var target=a.GetProperty("target");
        var cooling=new List<object>();var coils=new List<object>();var fans=new List<object>();var nightFans=new List<object>();var vvsCoils=new List<object>();var allocation=new List<object>();
        var oldRow=old.GetProperty("rows").EnumerateArray().Single(r=>r.GetProperty("mode").GetString()==(variant==1?"baseline":variant==4?"hygienic-moisture":"hygienic"));
        var selected=new Dictionary<string,double[]> { ["QhStar"]=A(a,"qh"),["Qc"]=A(a,"qc"),["QLFh"]=A(oldRow,"fanH"),["QLFc"]=A(oldRow,"fanC"),["QHrlt"]=A(oldRow,"coilH"),["QCrlt"]=A(oldRow,"coilC"),["QStrlt"]=A(oldRow,"steam") };
        if(variant is 2 or 3)foreach(var k in a.GetProperty("kvsRows").EnumerateArray().Where(r=>r.GetProperty("siteMode").GetString()=="site-LE-only")){
            int m=k.GetProperty("month").GetInt32()-1;selected["QHrlt"][m]=D(k,"ch");
        }
        if(variant==4)selected["Qc"]=A(a.GetProperty("coolingRows").EnumerateArray().Single(r=>r.GetProperty("basis").GetString()=="usage-recovered"&&D(r,"coolingPhi")==phi&&D(r,"ground")==0),"qc");
        var actualCapacityMet=true;
        if(variant==2){
            var b=ExecuteH5057Variant(variant,climate);var req=b.Request;var vent=req.Project.VentilationDefinitions.Single();
            foreach(var signed in new[]{-.15,0.0,.15})foreach(var basis in new[]{"usage","calendar"})foreach(var recovered in new[]{true,false}){
                var n=days.Select((d,m)=>D(a,"nightAch")*D(a,"nightHours")*(basis=="usage"?usage[m]:d)/(24*d)).ToArray();
                var l=days.Select((d,m)=>H5057FinalReconciliationDiagnostic.CoolingConductance(volume,h[m],n[m],phi,signed,recovered)).ToArray();
                var c=l.Select(v=>v/(.34*volume*(1-phi)*(1-vent.GroundHeatExchangerEfficiencyCooling))).ToArray();
                var r=new At2025EawCalculationOrchestrator().Calculate(req with {StopAfterBuildingDemandStage=11,PreBalanceTransfers=req.PreBalanceTransfers with {RltAirChangeTransfers=new[]{new IVANCALC.Eaw.Core.Calculation.Ventilation.NonResidentialRltAirChangeTransfer(vent.Id,new MonthlyValues<AirChangeRatePerHour>(h),new MonthlyValues<AirChangeRatePerHour>(c),"A5 signed EWT discriminator")}}});
                var q=r.MonthlyDemand!.Zones.Single();var v=r.Ventilation!.Zones.Single();
                for(int m=0;m<12;m++){Near("A5 frozen heating",q.HeatingDemand[m],A(a,"qh")[m],1e-6);Near("A5 signed conductance",v.MechanicalConductanceCooling[m],l[m],1e-7);}
                cooling.Add(new{signed,basis,recovered,n,l,qc=q.CoolingDemand.ToArray()});
                if(signed==-.15&&basis=="usage"&&recovered){
                    selected["Qc"]=q.CoolingDemand.ToArray();
                    var avail=A(a,"available");var schedule=H5057NationalBoundaryAudit.NightDays(q.CoolingDemand.ToArray(),avail);
                    var source=a.GetProperty("fanRows").EnumerateArray().Where(z=>z.GetProperty("calendar").GetString()=="eligible").ToArray();
                    for(int m=0;m<12;m++){
                        Near("A5 V2 cooling reference",q.CoolingDemand[m],A(target,"Qc")[m],.0050001);
                        var nd=Math.Min(avail[m],schedule.EligiblePeriodDays[m]);var power=D(source[m],"power");var hdays=D(source[m],"hdays");var cdays=D(source[m],"cdays");
                        var fh=power*daily*hdays;var fc=power*(daily*cdays+nd*D(a,"nightHours"));
                        Near("A5 V2 heating fan",fh,A(target,"QLFh")[m],.0050001);Near("A5 V2 cooling fan",fc,A(target,"QLFc")[m],.0050001);
                        selected["QLFh"][m]=fh;selected["QLFc"][m]=fc;
                        nightFans.Add(new{month=m+1,rawDays=schedule.EligiblePeriodDays[m],available=avail[m],nd,power,hdays,cdays,fh,fc});
                    }
                }
            }
        }
        if(variant==3){
            foreach(var k in a.GetProperty("kvsRows").EnumerateArray().Where(r=>r.GetProperty("siteMode").GetString()=="site-LE-only")){
                int m=k.GetProperty("month").GetInt32()-1;var row=k.GetProperty("row").Deserialize<H5057CharacteristicValues>()!;
                var cdays=D(k,"cdays");if(cdays==0){selected["QCrlt"][m]=0;Near("A5 V3 inactive cooling",0,A(target,"QCrlt")[m],.0050001);continue;}
                var t=D(k.GetProperty("tr"),"CoolingAhuOutlet");var rec=H5057FinalReconciliationDiagnostic.CoolingCharacteristic(row,t);
                var f=H5057EquationKernel.ApplyOperatingTime(1,daily,cdays,days[m],H5057OperatingTimeCorrectionKind.CoolingWithHumidityTolerance)*D(old,"process")*volume/1000;
                var literal=rec.LiteralNonnegative*f;var sensible=rec.SensibleSignNonnegative*f;
                Near("A5 literal characteristic",rec.LiteralNonnegative,H5057EquationKernel.ProcessCoolingAtSupplyTemperature(row,t),1e-9);
                Near("A5 opposite sign reference",sensible,A(target,"QCrlt")[m],.0050001);
                selected["QCrlt"][m]=sensible;
                coils.Add(new{month=m+1,t,row,rec,f,literal,sensible,cdays});
            }
        }
        if(variant==4){
            var fixedInputs=old.GetProperty("vvs").GetProperty("fixedInputs").EnumerateArray().Select(e=>e.Deserialize<H5057VvsMonthInput>()!).ToArray();
            foreach(var k in a.GetProperty("fanRows").EnumerateArray().Where(r=>r.GetProperty("qcBasis").GetString()=="usage-recovered"&&!r.GetProperty("floor").GetBoolean()&&!r.GetProperty("cap").GetBoolean()&&r.GetProperty("literal").GetBoolean()&&r.GetProperty("nightBasis").GetString()=="eq5-explicit-cap"&&r.GetProperty("leBasis").GetString()=="site")){
                int m=k.GetProperty("month").GetInt32()-1;var x=k.GetProperty("input").Deserialize<H5057VvsMonthInput>()!;
                foreach(var effective in new[]{false,true})foreach(var signedSite in new[]{false,true})foreach(var cap in new[]{false,true}){
                    var factor=effective?(1-phi)/(1-D(old,"phi")):1;
                    var b=fixedInputs[m];var site=H5057FinalReconciliationDiagnostic.Site(m,b.RoomHeatingTemperature,outdoor[m],days[m],b.HeatingLeEnergy*factor,b.CoolingLeEnergy*factor);
                    var input=x with {HeatingLeEnergy=site.Heating??b.HeatingLeEnergy*factor,CoolingLeEnergy=(signedSite?site.Cooling:H5057EquationKernel.SiteCharacteristicCandidate(m,b.RoomHeatingTemperature,outdoor[m],days[m],b.HeatingLeEnergy*factor,b.CoolingLeEnergy*factor,0).SiteCoolingEnergy)??b.CoolingLeEnergy*factor};
                    var fan=H5057NationalBoundaryAudit.Fan(input,true,cap,false);
                    Near("A5 fan balance",fan.HeatingEnergy+fan.CoolingEnergy,fan.SupplyEnergy+fan.ExtractEnergy,1e-7);
                    if(effective&&signedSite&&!cap){Near("A5 VVS H reference",fan.HeatingEnergy,A(target,"QLFh")[m],.0050001);Near("A5 VVS C reference",fan.CoolingEnergy,A(target,"QLFc")[m],.0050001);}
                    fans.Add(new{month=m+1,effective,signedSite,cap,factor,site,input,fan});
                    if(effective&&signedSite&&!cap){
                        selected["QLFh"][m]=fan.HeatingEnergy;selected["QLFc"][m]=fan.CoolingEnergy;
                        actualCapacityMet &= fan.RequestedOperatingCapMet;
                        var flow=H5057VvsMonthlyDiagnostic.Evaluate(input);
                        foreach(var proxy in new[]{.50,.73,.81})foreach(var limit in new[]{false,true}){
                            double lo=proxy<=.60?.45:proxy<=.75?.60:.75,hi=proxy<=.60?.60:proxy<=.75?.75:.90;
                            var l=H5057MonthlyProcessCharacteristicCatalog.GetYear(H5057NormativeDefaults.ResolveProcessVariant(H5057HumidityRequirement.WithTolerance,H5057HumidifierKind.Steam,H5057HeatRecoveryKind.HeatAndMoisture,lo))[m];
                            var u=H5057MonthlyProcessCharacteristicCatalog.GetYear(H5057NormativeDefaults.ResolveProcessVariant(H5057HumidityRequirement.WithTolerance,H5057HumidifierKind.Steam,H5057HeatRecoveryKind.HeatAndMoisture,hi))[m];
                            double I(double a,double b)=>H5057EquationKernel.InterpolateRecovery(a,b,lo,hi,proxy);
                            var row=new H5057CharacteristicValues(I(l.HeatingAt20CWhPerCubicMetrePerHour,u.HeatingAt20CWhPerCubicMetrePerHour),I(l.HeatingGradient10,u.HeatingGradient10),I(l.HeatingGradient14,u.HeatingGradient14),I(l.HeatingGradient28,u.HeatingGradient28),I(l.HeatingGradient35,u.HeatingGradient35),I(l.HeatingGradient42,u.HeatingGradient42),I(l.HeatingGradient50,u.HeatingGradient50),I(l.SteamHumidificationWhPerCubicMetrePerHour,u.SteamHumidificationWhPerCubicMetrePerHour),I(l.CoolingAt20CWhPerCubicMetrePerHour,u.CoolingAt20CWhPerCubicMetrePerHour),I(l.CoolingGradient10,u.CoolingGradient10),I(l.CoolingGradient14,u.CoolingGradient14),I(l.CoolingGradient28,u.CoolingGradient28));
                            var hFlow=Math.Max(input.HygienicAch,flow.RequiredHeatingAch)*volume;var cFlow=Math.Max(input.HygienicAch,flow.RequiredCoolingAch)*volume;
                            if(limit){hFlow=Math.Min(hFlow,input.DesignFlow);cFlow=Math.Min(cFlow,input.DesignFlow);}
                            var th=35-1000*fan.HeatingSupplyEnergy/(.34*fan.TransportedVolume);var tc=17-1000*fan.CoolingSupplyEnergy/(.34*fan.TransportedVolume);
                            var qh=H5057EquationKernel.ApplyOperatingTime(H5057EquationKernel.ProcessHeatingAtSupplyTemperature(row,th),daily,input.HeatingUsageDays,days[m],H5057OperatingTimeCorrectionKind.Heating)*hFlow/1000;
                            var qc=H5057EquationKernel.ApplyOperatingTime(H5057FinalReconciliationDiagnostic.CoolingCharacteristic(row,tc).SensibleSignNonnegative,daily,input.CoolingUsageDays,days[m],H5057OperatingTimeCorrectionKind.CoolingWithHumidityTolerance)*cFlow/1000;
                            var qs=H5057EquationKernel.ApplyOperatingTime(row.SteamHumidificationWhPerCubicMetrePerHour,daily,input.HeatingUsageDays,days[m],H5057OperatingTimeCorrectionKind.Humidification)*hFlow/1000;
                            Check("A5 unequal recovery not admitted",!H5057NationalBoundaryAudit.EqualRecoveryCatalogAdmissible(.73,.5));
                            if(proxy==.81&&limit){selected["QHrlt"][m]=qh;selected["QCrlt"][m]=qc;selected["QStrlt"][m]=qs;}
                            vvsCoils.Add(new{month=m+1,proxy,limit,hFlow,cFlow,th,tc,qh,qc,qs,row});
                        }
                    }
                }
            }
        }
        foreach(var k in a.GetProperty("corrRows").EnumerateArray()){
            var receipt=k.GetProperty("corr");var corr=D(receipt,"LiteralMonthlyMean");var useful=D(k,"useful");
            foreach(var share in new[]{0.0,.25,.5,.75,1.0}){
                var loss=H5056NormativeEquationKernel.Eq179AirHeatingLoss(0,0,0,corr);
                var direct=H5056NormativeEquationKernel.Eq187DirectSecondStageSupply(share,useful,loss,corr,0);
                var indirect=H5056NormativeEquationKernel.Eq188IndirectAirHeatingSupply(useful,loss,corr,direct);
                var total=H5056NormativeEquationKernel.Eq189CombinedAirHeatingSupply(indirect,direct);
                Near("A5 Eq179/187/188 cancellation",total,useful,1e-7);
                Check("A5 direct/combined gate rejects",!H5057FinalReconciliationDiagnostic.Admission(true,false,true,share==0).Admitted);
                allocation.Add(new{month=k.GetProperty("month").GetInt32(),share,corr,useful,loss,direct,indirect,total});
            }
        }
        bool numericalPass=true;
        foreach(var quantity in selected)for(int m=0;m<12;m++){
            var error=Math.Abs(quantity.Value[m]-A(target,quantity.Key)[m]);numericalPass &= error<=.0050001;
            Near($"A5 complete selected {variant} {climate} {quantity.Key} {m+1}",quantity.Value[m],A(target,quantity.Key)[m],.0050001);
        }
        var gate=H5057FinalReconciliationDiagnostic.Admission(numericalPass,false,actualCapacityMet,variant==1);
        Check("A5 source-open branch not admitted",!gate.Admitted);
        output.Add(new{variant,climate=climate.ToString(),days,usage,h,outdoor,volume,phi,daily,target,cooling,coils,fans,nightFans,vvsCoils,allocation,selected,gate});
    }
    File.WriteAllText(Path.Combine(dir,"e5d5a5.json"),JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));
}

void RunE5D5A4()
{
    var dir=Environment.GetEnvironmentVariable("E5D4B_EVIDENCE_DIR")!;
    using var parent=JsonDocument.Parse(File.ReadAllText(Path.Combine(dir,"e5d5a3.json")));
    var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
    var output=new List<object>();
    double[] A(JsonElement e,string name)=>e.GetProperty(name).EnumerateArray().Select(v=>v.GetDouble()).ToArray();
    double D(JsonElement e,string name)=>e.GetProperty(name).GetDouble();
    var noNight=H5057NationalBoundaryAudit.NightDays(new double[12],new double[12]);
    Check("A4 zero night no divide",noNight.EligiblePeriodDays.Sum()==0&&noNight.EligibleCalendarFeasible);
    var onlyJuly=new double[12];onlyJuly[6]=100;var availJuly=new double[12];availJuly[6]=31;
    var infeasible=H5057NationalBoundaryAudit.NightDays(onlyJuly,availJuly);
    Check("A4 infeasible night no silent clipping",infeasible.EligiblePeriodDays[6]==55&&!infeasible.EligibleCalendarFeasible);
    Check("A4 equal catalog admitted",H5057NationalBoundaryAudit.EqualRecoveryCatalogAdmissible(.73,.73));
    Check("A4 unequal catalog withheld",!H5057NationalBoundaryAudit.EqualRecoveryCatalogAdmissible(.73,.50));
    foreach(var a in parent.RootElement.EnumerateArray())
    {
        int variant=a.GetProperty("variant").GetInt32();var climate=Enum.Parse<ClimateBasis>(a.GetProperty("climate").GetString()!);
        var baseline=ExecuteH5057Variant(variant,climate);var request=baseline.Request;var vent=request.Project.VentilationDefinitions.Single();
        var zone=baseline.EffectiveProject.UseZones.Single();var profile=zone.ResolveUsageProfile(profiles);var d=request.RltDefinitions.Single();
        var period=baseline.H5056HeatingPeriods!.Zones.Single();var days=A(a,"day");var usage=A(a,"usage");var heatingDays=period.MonthlyHeatingDays!.ToArray();var available=days.Select((v,i)=>v-heatingDays[i]).ToArray();
        var outdoor=baseline.Climate!.MonthlyOutdoorTemperatureCelsius.ToArray();var volume=D(a,"volume");var daily=D(a,"daily");var target=a.GetProperty("target");
        var mode=variant==1?"baseline":variant==4?"hygienic-moisture":"hygienic";
        var row=a.GetProperty("rows").EnumerateArray().Single(r=>r.GetProperty("mode").GetString()==mode);
        var demand=row.GetProperty("demand");var qh=A(demand,"HeatingDemand");var qc=A(demand,"CoolingDemand");var h=A(row,"h");var phi=D(row,"phi");
        var night=H5057NationalBoundaryAudit.NightDays(qc,available);
        var nightAch=D(a,"nightAch");var nightHours=D(a,"nightHours");var process=D(a,"process");var hyg=D(a,"hygienic");
        if(night.EligibleCoolingEnergy>0)Near("A4 Eq5 eligible sum",night.EligiblePeriodDays.Sum(),55,1e-9);
        var coolingRows=new List<object>(); double[]? reconciledCooling=null;
        if(variant is 2 or 4){
            // Building night conductance is a separate hypothesis from the Eq5 fan schedule.
            // Hold heating-side effective recovery fixed; test sensible/latent recovery on cooling separately.
            foreach(var basis in new[]{"usage-recovered","usage-unrecovered","calendar-recovered","calendar-unrecovered","eq5-recovered","eq5-unrecovered"})
            foreach(var coolingPhi in new[]{phi,D(a,"phi")}.Distinct())
            foreach(var ground in (variant==2?new[]{0.0,.15}:new[]{0.0})){
                double[] nightDays=basis.StartsWith("usage")?usage:basis.StartsWith("calendar")?days:night.EligiblePeriodDays;
                if(basis.StartsWith("eq5")&&!night.EligibleCalendarFeasible)continue;
                var factor=(1-phi)*(1-vent.GroundHeatExchangerEfficiencyCooling);
                var rawNight=days.Select((v,i)=>nightAch*nightHours*nightDays[i]/(24*v)).ToArray();
                var conductance=days.Select((v,i)=>.34*volume*(h[i]*(1-coolingPhi)*(1-ground)+rawNight[i]*(basis.EndsWith("unrecovered")?1:(1-coolingPhi)*(1-ground)))).ToArray();
                var c=conductance.Select(v=>v/(.34*volume*factor)).ToArray();
                var candidateProject=request.Project with {VentilationDefinitions=new[]{vent with {HeatRecoveryTemperatureEfficiency=phi/vent.HeatRecoveryDuctCorrectionFactor}}};
                var b=new At2025EawCalculationOrchestrator().Calculate(request with {Project=candidateProject,StopAfterBuildingDemandStage=11,PreBalanceTransfers=request.PreBalanceTransfers with {RltAirChangeTransfers=new[]{new IVANCALC.Eaw.Core.Calculation.Ventilation.NonResidentialRltAirChangeTransfer(vent.Id,new MonthlyValues<AirChangeRatePerHour>(h),new MonthlyValues<AirChangeRatePerHour>(c),"E5D5A4 conductance discriminator")}}});
                var md=b.MonthlyDemand!.Zones.Single();var v=b.Ventilation!.Zones.Single();
                for(int m=0;m<12;m++){
                    Near("A4 frozen Qh",md.HeatingDemand[m],qh[m],1e-6);
                    Near("A4 equivalent cooling conductance",v.MechanicalConductanceCooling[m],conductance[m],1e-7);
                }
                coolingRows.Add(new{basis,coolingPhi,ground,nightDays,conductance,qc=md.CoolingDemand.ToArray()});
                if(variant==4&&basis=="usage-recovered"&&coolingPhi==phi&&ground==0)reconciledCooling=md.CoolingDemand.ToArray();
            }
        }
        var fanRows=new List<object>();var kvsRows=new List<object>();var corrRows=new List<object>();
        if(variant is 2 or 3){
            var ks=row.GetProperty("kvs").EnumerateArray().ToArray();
            for(int m=0;m<12;m++){
                var k=ks[m];var r=k.GetProperty("row").Deserialize<H5057CharacteristicValues>()!;
                var leH=D(k,"leH");var leC=D(k,"leC");var hours=24*days[m];
                var siteLe=H5057EquationKernel.SiteCharacteristicCandidate(m,D(k,"roomH"),outdoor[m],days[m],leH,leC,0);
                var hdays=D(k,"hdays");var cdays=D(k,"cdays");var n=night.EligibleCalendarFeasible?night.EligiblePeriodDays[m]:0;
                var ordinary=D(k,"ordinary");var nightMean=nightAch*nightHours*n*volume/hours;
                // Use actual supply SFP for additional night operation; ordinary supply fan receipt inherited from A3.
                var sfp=H5057NormativeDefaults.DefaultSpecificFanPower(d.SfpUsageClass,true,false)!.Value;
                var nightFan=variant==2?H5057EquationKernel.Eq36To37FanPowerKilowatts(process*volume,sfp)*nightHours*n:0;
                var fh=D(k,"fh");var fc=D(k,"fc")+nightFan;
                foreach(var siteMode in new[]{"table-unscaled","site-LE-only","site-LE-and-coil"}){
                    if(siteMode!="table-unscaled"&&!siteLe.SiteHeatingEnergy.HasValue&&hdays>0)continue;
                    var tr=H5057ProcessBoundaryDiagnostic.KvsTemperature(qh[m],qc[m],siteMode=="table-unscaled"?leH:siteLe.SiteHeatingEnergy??0,siteMode=="table-unscaled"?leC:siteLe.SiteCoolingEnergy??leC,ordinary,ordinary+nightMean,days[m],D(k,"roomH"),D(k,"roomC"),D(k,"maxH"),D(k,"minC"),fh,fc);
                    double? ch=hdays==0?0:tr.HeatingAhuOutlet<10||tr.HeatingAhuOutlet>50?null:H5057EquationKernel.ApplyOperatingTime(H5057EquationKernel.ProcessHeatingAtSupplyTemperature(r,tr.HeatingAhuOutlet),daily,hdays,days[m],H5057OperatingTimeCorrectionKind.Heating)*process*volume/1000;
                    double? cc=variant==2||cdays==0?0:tr.CoolingAhuOutlet<10||tr.CoolingAhuOutlet>28?null:H5057EquationKernel.ApplyOperatingTime(H5057EquationKernel.ProcessCoolingAtSupplyTemperature(r,tr.CoolingAhuOutlet),daily,cdays,days[m],H5057OperatingTimeCorrectionKind.CoolingWithHumidityTolerance)*process*volume/1000;
                    if(siteMode!="table-unscaled"&&!siteLe.SiteCoolingEnergy.HasValue&&variant==3&&cdays>0)cc=null;
                    if(siteMode=="site-LE-and-coil"&&ch.HasValue&&cc.HasValue){var scaled=H5057EquationKernel.SiteCharacteristicCandidate(m,D(k,"roomH"),outdoor[m],days[m],ch.Value,cc.Value,0);ch=scaled.SiteHeatingEnergy;cc=scaled.SiteCoolingEnergy;}
                    Near("A4 fan H rise",(tr.ZoneHeating-tr.HeatingAhuOutlet)*hours*.34*(ordinary+nightMean),1000*fh,1e-6);
                    Near("A4 fan C rise",(tr.ZoneCooling-tr.CoolingAhuOutlet)*hours*.34*(ordinary+nightMean),1000*fc,1e-6);
                    kvsRows.Add(new{month=m+1,siteMode,tr,ch,cc,leH,leC,siteLe,hdays,cdays,ordinary,nightMean,fh,fc,row=r});
                    if(siteMode=="site-LE-only"&&ch.HasValue) Near("A4 KVS heating LE-site discriminator",ch.Value,A(target,"QHrlt")[m],.0050001);
                }
                if(hdays>0){var corr=H5057NationalBoundaryAudit.Correction(ordinary,h[m]*volume,nightMean,process*volume,hyg*volume,days[m],daily,hdays,D(k,"roomH"),outdoor[m],D(a,"phi"),A(row,"coilH")[m],0,.5);
                    Near("A4 literal H5056 cancellation",corr.LiteralCombined,A(row,"coilH")[m],1e-7);Near("A4 candidate correction difference",corr.SingleCountCandidate-corr.LiteralCombined,corr.LiteralMonthlyMean,1e-7);Check("A4 direct allocation HOLD",!corr.DirectAllocationClosed);
                    corrRows.Add(new{month=m+1,ordinary,hygienicMean=h[m]*volume,nightMean,processOperating=process*volume,hygienicOperating=hyg*volume,hdays,useful=A(row,"coilH")[m],corr});}
            }
        }
        if(variant==2){
            var supply=H5057NormativeDefaults.DefaultSpecificFanPower(d.SfpUsageClass,true,false)!.Value;
            var extract=H5057NormativeDefaults.DefaultSpecificFanPower(d.SfpUsageClass,true,true)!.Value;
            foreach(var calendar in new[]{"eligible","annual","eligible-explicit-cap"}){
                var schedule=calendar=="annual"?night.LiteralAnnualDenominatorDays:night.EligiblePeriodDays;
                for(int m=0;m<12;m++){
                    var n=calendar=="eligible-explicit-cap"?Math.Min(schedule[m],available[m]):schedule[m];
                    var hdays=usage[m]*heatingDays[m]/days[m];var cdays=usage[m]-hdays;
                    var power=H5057EquationKernel.Eq36To37FanPowerKilowatts(process*volume,supply+extract);
                    var heat=power*daily*hdays;var cool=power*(daily*cdays+nightHours*n);
                    Near("A4 KVS fixed power heat",heat,A(row,"fanH")[m],1e-7);
                    fanRows.Add(new{month=m+1,calendar,n,hdays,cdays,power,heat,cool,feasible=n<=available[m]+1e-9});
                }
            }
        }
        if(variant==4){
            var vvs=a.GetProperty("vvs").GetProperty("fixedInputs").EnumerateArray().Select(e=>e.Deserialize<H5057VvsMonthInput>()!).ToArray();
            foreach(var qcBasis in new[]{"a3","usage-recovered"})foreach(var floor in new[]{true,false})foreach(var cap in new[]{true,false})foreach(var literal in new[]{false,true})foreach(var nightBasis in new[]{"zero","eq5","eq5-annual","eq5-explicit-cap"})foreach(var leBasis in new[]{"table","site"}){
                var vvsNight=qcBasis=="a3"?night:H5057NationalBoundaryAudit.NightDays(reconciledCooling!,available);
                if(nightBasis=="eq5"&&!vvsNight.EligibleCalendarFeasible)continue;
                for(int m=0;m<12;m++){
                    var n=nightBasis=="zero"?0:nightBasis=="eq5-annual"?vvsNight.LiteralAnnualDenominatorDays[m]:nightBasis=="eq5-explicit-cap"?Math.Min(available[m],vvsNight.EligiblePeriodDays[m]):vvsNight.EligiblePeriodDays[m];
                    var site=H5057EquationKernel.SiteCharacteristicCandidate(m,vvs[m].RoomHeatingTemperature,outdoor[m],days[m],vvs[m].HeatingLeEnergy,vvs[m].CoolingLeEnergy,0);
                    var x=vvs[m] with {CoolingDemand=qcBasis=="a3"?vvs[m].CoolingDemand:reconciledCooling![m],NightHours=n*nightHours,NightFlow=nightBasis=="zero"?0:nightAch*volume,HeatingLeEnergy=leBasis=="site"?site.SiteHeatingEnergy??vvs[m].HeatingLeEnergy:vvs[m].HeatingLeEnergy,CoolingLeEnergy=leBasis=="site"?site.SiteCoolingEnergy??vvs[m].CoolingLeEnergy:vvs[m].CoolingLeEnergy};
                    var f=H5057NationalBoundaryAudit.Fan(x,literal,cap,floor);
                    Near("A4 fan total service",f.HeatingEnergy+f.CoolingEnergy,f.SupplyEnergy+f.ExtractEnergy,1e-7);
                    Near("A4 supply service",f.HeatingSupplyEnergy+f.CoolingSupplyEnergy,f.SupplyEnergy,1e-7);
                    fanRows.Add(new{month=m+1,cap,literal,nightBasis,leBasis,qcBasis,floor,siteCoolingSupported=site.SiteCoolingEnergy.HasValue,input=x,fan=f});
                }
            }
        }
        for(int m=0;m<12;m++)Near("A4 A3 heating reference control",qh[m],A(target,"QhStar")[m],.0050001);
        output.Add(new{variant,climate=climate.ToString(),days,usage,available,outdoor,volume,daily,nightAch,nightHours,phi,h,qh,qc,target,night,coolingRows,fanRows,kvsRows,corrRows});
    }
    File.WriteAllText(Path.Combine(dir,"e5d5a4.json"),JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));
}

void RunE5D5A3()
{
    var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
    var corpus=JsonSerializer.Deserialize<H5057Corpus>(File.ReadAllText(Find("validation/H5057_2_2025/h5057-2-alpha12-targets.json")),JsonOptions())!;
    var output=new List<object>();
    try { H5057ProcessBoundaryDiagnostic.MoistureAdjustedRecovery(.99,.9,1); Check("A3 reject invalid recovery",false); } catch(ArgumentException){Check("A3 reject invalid recovery",true);}
    try { H5057ProcessBoundaryDiagnostic.Evaluate(100,1,2,12,14,31,31,1.5,12,31,.5,0,0,false); Check("A3 reject impossible duty",false); } catch(ArgumentException){Check("A3 reject impossible duty",true);}
    try { H5057ProcessBoundaryDiagnostic.KvsTemperature(1,1,0,0,0,0,31,20,26,35,17,0,0); Check("A3 reject undefined temperature denominator",false); } catch(ArgumentException){Check("A3 reject undefined temperature denominator",true);}
    foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    foreach(var variant in Enumerable.Range(1,4))
    {
        var baseline=ExecuteH5057Variant(variant,climate);
        var request=baseline.Request;
        var zone=baseline.EffectiveProject.UseZones.Single(); var vent=baseline.EffectiveProject.VentilationDefinitions.Single();
        var d=request.RltDefinitions.Single(); var profile=zone.ResolveUsageProfile(profiles);
        var vd=baseline.Ventilation!.Zones.Single(); var rlt=baseline.H5057Rlt!.Zones.Single();
        var period=baseline.H5056HeatingPeriods!.Zones.Single();
        var originalPre=new H5057RltCalculator().CalculatePreBalance(baseline.EffectiveProject,request.RltDefinitions,profiles);
        var volume=vd.MechanicallyVentilatedVolumeCubicMetres;
        var day=Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray();
        var usage=profile.MonthlyUsageDays.ToArray(); var daily=d.DailyRltHoursOverride??profile.DailyRltHours??profile.DailyUsageHours;
        var process=profile.RltAirChangePerHour??profile.HygienicAirChangePerHour;
        var nightAch=vent.NightVentilationAvailable?(profile.NightAirChangePerHour??0):0;
        var nightHours=vent.NightVentilationAvailable?(profile.DailyNightVentilationHours??0):0;
        // Counterfactual all non-heating calendar days, not source-admitted.
        var nightDays=day.Select((v,m)=>vent.NightVentilationAvailable?v-period.MonthlyHeatingDays![m]:0).ToArray();
        var rec=Enumerable.Range(0,12).Select(m=>H5057ProcessBoundaryDiagnostic.Evaluate(volume,profile.HygienicAirChangePerHour,process,profile.DailyUsageHours,daily,usage[m],day[m],nightAch,nightHours,nightDays[m],vd.EffectiveHeatRecoveryTemperatureEfficiency,vent.GroundHeatExchangerEfficiencyHeating,vent.GroundHeatExchangerEfficiencyCooling,vent.SummerBypassAvailable)).ToArray();
        var t=climate==ClimateBasis.Reference?corpus.Variants.Single(x=>x.Variant==variant).Targets.Reference:corpus.Variants.Single(x=>x.Variant==variant).Targets.Site;
        var rows=new List<object>();
        double[]? frozenH=null,frozenC=null;
        foreach(var mode in new[]{"baseline","hygienic","process-no-night","process-plus-night","hygienic-plus-night","hygienic-usage-night","hygienic-moisture"})
        {
            if(variant==1 && mode!="baseline" || mode=="hygienic-moisture"&&variant!=4 || mode=="hygienic-usage-night"&&variant!=2) continue;
            var h=mode=="baseline"?vd.MechanicalAirChangeRatesHeating.ToArray():rec.Select(x=>mode.StartsWith("hygienic")?x.HygienicMonthlyAch:x.ProcessMonthlyAch).ToArray();
            var c=mode=="baseline"?vd.MechanicalAirChangeRatesCooling.ToArray():rec.Select(x=>(mode.StartsWith("hygienic")||variant==2?x.HygienicMonthlyAch:x.ProcessMonthlyAch)+(mode.EndsWith("plus-night")?x.NightMonthlyAch:0)).ToArray();
            if(mode=="hygienic-usage-night") c=c.Select((x,m)=>x+nightAch*nightHours*usage[m]/(24*day[m])).ToArray();
            var phi=mode=="hygienic-moisture"?H5057ProcessBoundaryDiagnostic.MoistureAdjustedRecovery(vent.HeatRecoveryTemperatureEfficiency??0,vent.HeatRecoveryMoistureEfficiency??0,vent.HeatRecoveryDuctCorrectionFactor):vd.EffectiveHeatRecoveryTemperatureEfficiency;
            var candidateProject=mode=="hygienic-moisture"?request.Project with {VentilationDefinitions=new[]{request.Project.VentilationDefinitions.Single() with {HeatRecoveryTemperatureEfficiency=phi/vent.HeatRecoveryDuctCorrectionFactor}}}:request.Project;
            var b=mode=="baseline"?baseline:new At2025EawCalculationOrchestrator().Calculate(request with {Project=candidateProject,StopAfterBuildingDemandStage=11,PreBalanceTransfers=request.PreBalanceTransfers with {RltAirChangeTransfers=new[]{new IVANCALC.Eaw.Core.Calculation.Ventilation.NonResidentialRltAirChangeTransfer(vent.Id,new MonthlyValues<AirChangeRatePerHour>(h),new MonthlyValues<AirChangeRatePerHour>(c),"E5D5A3 non-posting hypothesis "+mode)}}});
            var md=b.MonthlyDemand!.Zones.Single(); var v=b.Ventilation!.Zones.Single();
            if(mode=="hygienic-moisture"){frozenH=md.HeatingDemand.ToArray();frozenC=md.CoolingDemand.ToArray();}
            var schedules=new[]{new H5057OperatingPeriodSchedule(zone.Id,day,usage,period.MonthlyHeatingDays!,true,"Frozen integrated period; diagnostic only").Validate()};
            var post=new H5057RltCalculator().CompletePostBalance(baseline.EffectiveProject,request.RltDefinitions,originalPre,b.MonthlyDemand!,b.Climate!,profiles,schedules).Zones.Single();
            for(int m=0;m<12;m++){
                Near("A3 Eq42 mechanical heating conductance",v.MechanicalConductanceHeating[m],.34*volume*h[m]*(1-phi)*(1-vent.GroundHeatExchangerEfficiencyHeating),1e-7);
                Near("A3 Eq43 mechanical cooling conductance",v.MechanicalConductanceCooling[m],.34*volume*c[m]*(1-(vent.SummerBypassAvailable?0:phi))*(1-vent.GroundHeatExchangerEfficiencyCooling),1e-7);
                Near("A3 fixed fan H",post.FanFinalEnergyHeating[m],rlt.FanFinalEnergyHeating[m],1e-7);
                Near("A3 fixed fan C",post.FanFinalEnergyCooling[m],rlt.FanFinalEnergyCooling[m],1e-7);
                Near("A3 fixed process H",post.UsefulHeatingConditioning[m],rlt.UsefulHeatingConditioning[m],1e-7);
                Near("A3 fixed process C",post.UsefulCoolingConditioning[m],rlt.UsefulCoolingConditioning[m],1e-7);
                Near("A3 fixed steam",post.UsefulHumidification[m],rlt.UsefulHumidification[m],1e-7);
                if(variant==1){Near("A3 frozen V1 Qh",md.HeatingDemand[m],t.QhStar[m],.0050001);Near("A3 frozen V1 Qc",md.CoolingDemand[m],t.Qc[m],.0050001);}
            }
            object? kvs=null;
            if(mode=="hygienic" && variant is 2 or 3){
                var le=ExecuteH5057Variant(variant,climate,x=>x with {SystemKind=H5057SystemKind.AirRenewal,Conditioning=H5057ConditioningKind.None}).H5057Rlt!.Zones.Single();
                var supplySfp=H5057NormativeDefaults.DefaultSpecificFanPower(d.SfpUsageClass,true,false)!.Value;
                var temperatures=Enumerable.Range(0,12).Select(m=>{
                    var hdays=usage[m]*period.MonthlyHeatingDays![m]/day[m];var cdays=usage[m]-hdays;
                    var fh=process*volume*daily*hdays*supplySfp/3.6e6;
                    var fc=(variant==2?profile.HygienicAirChangePerHour:process)*volume*daily*cdays*supplySfp/3.6e6;
                    var ordinary=rec[m].ProcessMonthlyAch*volume;
                    var tr=H5057ProcessBoundaryDiagnostic.KvsTemperature(md.HeatingDemand[m],md.CoolingDemand[m],le.UsefulHeatingAirRenewal[m],le.UsefulCoolingAirRenewal[m],ordinary,ordinary,day[m],profile.HeatingSetpointCelsius,profile.CoolingSetpointCelsius!.Value,d.HeatingSupplyTemperatureLimitCelsius,d.CoolingSupplyTemperatureLimitCelsius,fh,fc);
                    Near("A3 KVS fan H temperature balance",(tr.ZoneHeating-tr.HeatingAhuOutlet)*24*day[m]*.34*ordinary,1000*fh,1e-6);
                    Near("A3 KVS fan C temperature balance",(tr.ZoneCooling-tr.CoolingAhuOutlet)*24*day[m]*.34*ordinary,1000*fc,1e-6);
                    // Interpolation of source-defined sensible recovery support rows, no target fitting.
                    double lo=variant==2?.45:.60,hi=variant==2?.60:.75;
                    var loRow=H5057MonthlyProcessCharacteristicCatalog.GetYear(H5057NormativeDefaults.ResolveProcessVariant(d.HumidityRequirement,d.HumidifierKind,H5057HeatRecoveryKind.Heat,lo))[m];
                    var hiRow=H5057MonthlyProcessCharacteristicCatalog.GetYear(H5057NormativeDefaults.ResolveProcessVariant(d.HumidityRequirement,d.HumidifierKind,H5057HeatRecoveryKind.Heat,hi))[m];
                    double I(double x,double y)=>H5057EquationKernel.InterpolateRecovery(x,y,lo,hi,d.HeatRecoveryFraction!.Value);
                    var row=new H5057CharacteristicValues(I(loRow.HeatingAt20CWhPerCubicMetrePerHour,hiRow.HeatingAt20CWhPerCubicMetrePerHour),I(loRow.HeatingGradient10,hiRow.HeatingGradient10),I(loRow.HeatingGradient14,hiRow.HeatingGradient14),I(loRow.HeatingGradient28,hiRow.HeatingGradient28),I(loRow.HeatingGradient35,hiRow.HeatingGradient35),I(loRow.HeatingGradient42,hiRow.HeatingGradient42),I(loRow.HeatingGradient50,hiRow.HeatingGradient50),I(loRow.SteamHumidificationWhPerCubicMetrePerHour,hiRow.SteamHumidificationWhPerCubicMetrePerHour),I(loRow.CoolingAt20CWhPerCubicMetrePerHour,hiRow.CoolingAt20CWhPerCubicMetrePerHour),I(loRow.CoolingGradient10,hiRow.CoolingGradient10),I(loRow.CoolingGradient14,hiRow.CoolingGradient14),I(loRow.CoolingGradient28,hiRow.CoolingGradient28));
                    double? coilH=hdays==0?0:tr.HeatingAhuOutlet<10||tr.HeatingAhuOutlet>50?null:H5057EquationKernel.ApplyOperatingTime(H5057EquationKernel.ProcessHeatingAtSupplyTemperature(row,tr.HeatingAhuOutlet),daily,hdays,day[m],H5057OperatingTimeCorrectionKind.Heating)*process*volume/1000;
                    double? coilC=variant==2||cdays==0?0:tr.CoolingAhuOutlet<10||tr.CoolingAhuOutlet>28?null:H5057EquationKernel.ApplyOperatingTime(H5057EquationKernel.ProcessCoolingAtSupplyTemperature(row,tr.CoolingAhuOutlet),daily,cdays,day[m],H5057OperatingTimeCorrectionKind.CoolingWithHumidityTolerance)*process*volume/1000;
                    var siteCandidate=coilH.HasValue&&coilC.HasValue?H5057EquationKernel.SiteCharacteristicCandidate(m,profile.HeatingSetpointCelsius,baseline.Climate!.MonthlyOutdoorTemperatureCelsius[m],day[m],coilH.Value,coilC.Value,rlt.UsefulHumidification[m]):null;
                    return new {tr,ordinary,fh,fc,row,coilH,coilC,siteCandidate,leH=le.UsefulHeatingAirRenewal[m],leC=le.UsefulCoolingAirRenewal[m],roomH=profile.HeatingSetpointCelsius,roomC=profile.CoolingSetpointCelsius!.Value,maxH=d.HeatingSupplyTemperatureLimitCelsius,minC=d.CoolingSupplyTemperatureLimitCelsius,hdays,cdays};
                }).ToArray();
                kvs=temperatures;
            }
            rows.Add(new{mode,h,c,phi,kvs,lh=v.MechanicalConductanceHeating.ToArray(),lc=v.MechanicalConductanceCooling.ToArray(),demand=SnapshotB8110(md),fanH=post.FanFinalEnergyHeating.ToArray(),fanC=post.FanFinalEnergyCooling.ToArray(),coilH=post.UsefulHeatingConditioning.ToArray(),coilC=post.UsefulCoolingConditioning.ToArray(),steam=post.UsefulHumidification.ToArray()});
        }
        object? vvs=null;
        if(variant==4){
            var le=ExecuteH5057Variant(variant,climate,x=>x with {SystemKind=H5057SystemKind.AirRenewal,Conditioning=H5057ConditioningKind.None}).H5057Rlt!.Zones.Single();
            var def=d with {MonthlyNightVentilationDays=new double[12],DailyNightVentilationHoursOverride=0,NightVentilationAirChangePerHourOverride=0};
            var result=H5057VvsCoupledDiagnostic.Run(request with {RltDefinitions=new[]{def}},le.UsefulHeatingAirRenewal.ToArray(),le.UsefulCoolingAirRenewal.ToArray(),"RK LE characteristic candidate; zero-night counterfactual",80);
            Check("A3 VVS bounded result",result.Iterations.Count<=80&&result.FinalMonths.Count==12&&result.Admission.Contains("HOLD"));
            var fixedInputs=Enumerable.Range(0,12).Select(m=>result.FinalInputs[m] with {HeatingDemand=frozenH![m],CoolingDemand=frozenC![m],HeatingUsageDays=usage[m]*period.MonthlyHeatingDays![m]/day[m],CoolingUsageDays=usage[m]*(1-period.MonthlyHeatingDays![m]/day[m])}).ToArray();
            var fixedMonths=fixedInputs.Select(H5057VvsMonthlyDiagnostic.Evaluate).ToArray();
            for(int m=0;m<12;m++){
                Near("A3 fixed VVS fan allocation",fixedMonths[m].HeatingFanEnergy+fixedMonths[m].CoolingFanEnergy,fixedMonths[m].SupplyEnergy+fixedMonths[m].ExtractEnergy,1e-7);
                Check("A3 fixed VVS flow cap",fixedMonths[m].OperatingHeatingFlow<=40000 && fixedMonths[m].OperatingCoolingFlow<=40000);
            }
            vvs=new{coupled=result,fixedInputs,fixedMonths};
        }
        output.Add(new{variant,climate=climate.ToString(),volume,usage,day,daily,dailyUsage=profile.DailyUsageHours,hygienic=profile.HygienicAirChangePerHour,process,nightAch,nightHours,nightDays,phi=vd.EffectiveHeatRecoveryTemperatureEfficiency,groundH=vent.GroundHeatExchangerEfficiencyHeating,groundC=vent.GroundHeatExchangerEfficiencyCooling,vent.SummerBypassAvailable,rec,rows,target=t,vvs});
    }
    var path=Environment.GetEnvironmentVariable("E5D4B_EVIDENCE_DIR")!; Directory.CreateDirectory(path);
    File.WriteAllText(Path.Combine(path,"e5d5a3.json"),JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));
}

void RunE5D5A2()
{
    var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
    var corpus=JsonSerializer.Deserialize<H5057Corpus>(File.ReadAllText(Find("validation/H5057_2_2025/h5057-2-alpha12-targets.json")),JsonOptions())!;
    var output=new List<object>();
    foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        H5050IndependentHeatingMonthDiagnostic.ZoneReceipt? first=null;
        foreach(var module in new[]{"H5057","H5058"})
        foreach(var variant in Enumerable.Range(1,4))
        {
            var r=module=="H5057"?ExecuteH5057Variant(variant,climate):ExecuteH5058Variant(variant,climate);
            var state=H5050IndependentHeatingMonthDiagnostic.Calculate(r,profiles);
            var rz=state.Zones.Single();
            if(first is null) first=rz;
            var zone=r.EffectiveProject.UseZones.Single();
            var profile=zone.ResolveUsageProfile(profiles);
            var pre=r.H5056DhwPreBalance!.Zones.Single();
            var md=r.MonthlyDemand!.Zones.Single();
            var period=r.H5056HeatingPeriods!.Zones.Single();
            var row=H5056DhwLossCatalog.Resolve(pre.Preset);
            H5056DhwLossDiagnostics Loss(H5056DhwLossInput input)=>H5056DhwLossCalculator.Calculate(pre.Preset,input,pre.GrossFloorAreaSquareMetres,pre.ReferenceFloorAreaSquareMetres,profile.MonthlyUsageDays.ToArray(),profile.DailyHeatingHours,r.Climate!.MonthlyOutdoorTemperatureCelsius.ToArray(),profile.HeatingSetpointCelsius);
            var current=Loss(row);
            var legacy=Loss(row with {DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025});
            double[] Reconstruct(H5056DhwLossDiagnostics d)=>Enumerable.Range(0,12).Select(m=>{
                double g=md.HeatGainsHeating[m]-pre.RecoverableDhwLossesKilowattHours[m]+d.RecoverableLosses[m];
                double l=md.HeatTransferHeating[m];
                double gamma=Math.Abs(l)>1e-12?g/l:g>0?double.MaxValue:0;
                return IVANCALC.Epb.Iso52016.Iso52016MonthlyBalanceKernel.CalculateHeating(l,g,gamma,md.NumericalParameterHeating[m],IVANCALC.Epb.Iso52016.Iso52016MonthlyBalanceKernel.HeatingGammaZeroPolicy.RejectUndefined,1e-12).NeedKilowattHours;
            }).ToArray();
            var qCurrent=Reconstruct(current); var qLegacy=Reconstruct(legacy);
            for(int m=0;m<12;m++){
                Near("E5D5A2 independent reference transfer invariant",rz.HeatTransferKWh[m],first.HeatTransferKWh[m],1e-7);
                Near("E5D5A2 independent reference gains invariant",rz.GainsKWh[m],first.GainsKWh[m],1e-7);
                Near("E5D5A2 independent reference demand invariant",rz.HeatingDemandKWh[m],first.HeatingDemandKWh[m],1e-7);
                Near("E5D5A2 reference month state invariant",rz.CalendarHeatingDays[m],first.CalendarHeatingDays[m]);
                Near("E5D5A2 exact Eq21 components",current.RecoverableLosses[m],current.EmissionLosses[m]+current.ConditionedDistributionLosses[m]+current.BranchTemperatureChangeLosses[m]+current.ConditionedStorageLosses[m],1e-7);
                Near("E5D5A2 prebalance recoverable transfer",current.RecoverableLosses[m],pre.RecoverableDhwLossesKilowattHours[m],1e-7);
                Near("E5D5A2 current Qh reconstruction",qCurrent[m],md.HeatingDemand[m],1e-7);
                Near("E5D5A2 old insulation conditioned pipe increase",legacy.ConditionedDistributionLosses[m],1.2*current.ConditionedDistributionLosses[m],1e-7);
                Check("E5D5A2 older insulation cannot increase Qh",qLegacy[m]<=qCurrent[m]+1e-7);
            }
            double[]? target=module=="H5057"?(climate==ClimateBasis.Reference?corpus.Variants.Single(v=>v.Variant==variant).Targets.Reference.QhStar:corpus.Variants.Single(v=>v.Variant==variant).Targets.Site.QhStar):null;
            object? replay=null;
            if(r.Request.RltDefinitions.Count>0){
                var rp=H5050IndependentHeatingMonthDiagnostic.ReplayRltPeriod(r,profiles,state);
                var old=r.H5057Rlt!.Zones.Single(); var z=rp.Zones.Single();
                for(int m=0;m<12;m++){
                    Near("E5D5A2 prebalance heating ACH unchanged",z.HeatingAirChangeRates[m],old.HeatingAirChangeRates[m],1e-10);
                    Near("E5D5A2 prebalance cooling ACH unchanged",z.CoolingAirChangeRates[m],old.CoolingAirChangeRates[m],1e-10);
                }
                replay=new {oldHeating=old.FanFinalEnergyHeating.ToArray(),newHeating=z.FanFinalEnergyHeating.ToArray(),oldCooling=old.FanFinalEnergyCooling.ToArray(),newCooling=z.FanFinalEnergyCooling.ToArray(),oldCoil=old.UsefulHeatingConditioning.ToArray(),newCoil=z.UsefulHeatingConditioning.ToArray(),oldCoolingCoil=old.UsefulCoolingConditioning.ToArray(),newCoolingCoil=z.UsefulCoolingConditioning.ToArray(),oldSteam=old.UsefulHumidification.ToArray(),newSteam=z.UsefulHumidification.ToArray(),diagnostics=rp.Diagnostics.Select(d=>d.Code).ToArray()};
            }
            output.Add(new {module,variant,climate=climate.ToString(),state, existingDays=period.MonthlyHeatingDays, fraction=period.MonthlyHeatingFractions, qCurrent,qLegacy,target,heatTransfer=md.HeatTransferHeating.ToArray(),baseGains=Enumerable.Range(0,12).Select(m=>md.HeatGainsHeating[m]-pre.RecoverableDhwLossesKilowattHours[m]).ToArray(),a=md.NumericalParameterHeating.ToArray(),bf=pre.ReferenceFloorAreaSquareMetres,bgf=pre.GrossFloorAreaSquareMetres,usageDays=profile.MonthlyUsageDays.ToArray(),dailyHours=profile.DailyHeatingHours,room=profile.HeatingSetpointCelsius,emission=current.EmissionLosses.ToArray(),branch=current.BranchTemperatureChangeLosses.ToArray(),conditioned=current.ConditionedDistributionLosses.ToArray(),unconditioned=current.UnconditionedDistributionLosses.ToArray(),storage=current.ConditionedStorageLosses.ToArray(),gain=current.RecoverableLosses.ToArray(),legacyGain=legacy.RecoverableLosses.ToArray(),replay});
        }
    }
    var path=Environment.GetEnvironmentVariable("E5D4B_EVIDENCE_DIR")??throw new Exception("Set E5D4B_EVIDENCE_DIR");
    Directory.CreateDirectory(path); File.WriteAllText(Path.Combine(path,"e5d5a2.json"),JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));
}

void RunE5D5AUpstreamTrace()
{
    var rows = new List<object>();
    var good=H5056UpstreamDemandDiagnostic.Evaluate(1000,300,100,100,150,250,3,1000-300*(1-Math.Pow(.3,3))/(1-Math.Pow(.3,4)),31,1,31);
    Check("E5D5A synthetic ownership / demand",good.GainOwnershipClosed&&good.AdjustedDemandClosed);
    var duplicate=H5056UpstreamDemandDiagnostic.Evaluate(1000,300,100,100,150,350,3,good.ReportedUsefulHeatingKWh,31,1,31);
    Check("E5D5A duplicated DHW gain rejected",!duplicate.GainOwnershipClosed);
    var badPre=H5056UpstreamDemandDiagnostic.Evaluate(1000,300,100,200,150,250,3,good.ReportedUsefulHeatingKWh,31,1,31);
    Check("E5D5A inconsistent Eq21 transfer rejected",!badPre.GainOwnershipClosed);
    var badDemand=H5056UpstreamDemandDiagnostic.Evaluate(1000,300,100,100,150,250,3,good.ReportedUsefulHeatingKWh+1,31,1,31);
    Check("E5D5A inconsistent useful demand rejected",!badDemand.AdjustedDemandClosed);
    foreach (var climate in new[]{ClimateBasis.Reference, ClimateBasis.Site})
    foreach (var module in new[]{"H5057", "H5058"})
    foreach(var variant in Enumerable.Range(1,4))
    {
        var r = module == "H5057" ? ExecuteH5057Variant(variant, climate) : ExecuteH5058Variant(variant, climate);
        var md = r.MonthlyDemand?.Zones.Single() ?? throw new Exception("Missing B8110 monthly result");
        var ig = r.InternalGains!.Zones.Single();
        var pre = r.H5056DhwPreBalance!.Zones.Single();
        var total = r.TotalGains!.Zones.Single();
        var period = r.H5056HeatingPeriods?.Zones.Single();
        var receipts = Enumerable.Range(0,12).Select(m => H5056UpstreamDemandDiagnostic.Evaluate(
            md.HeatTransferHeating[m], md.HeatGainsHeating[m], ig.RecoverableDomesticHotWaterGains[m],
            pre.RecoverableDhwLossesKilowattHours[m], ig.NormativeInternalGainsHeating[m], ig.AdjustedInternalGainsHeating[m],
            md.NumericalParameterHeating[m], md.HeatingDemand[m], period?.Months[m].HeatingDays,
            period?.Months[m].HeatingFraction, DateTime.DaysInMonth(2025,m+1))).ToArray();
        for(int m=0;m<12;m++) {
            var receipt=receipts[m];
            Check("E5D5A single DHW gain posting / adjusted balance",receipt.GainOwnershipClosed && receipt.AdjustedDemandClosed);
            Near("E5D5A total heating gain transfer",md.HeatGainsHeating[m],ig.AdjustedInternalGainsHeating[m]+total.SolarGainsHeating[m]+total.AppliedTransmissionGainHeating[m],1e-7);
            Near("E5D5A total cooling gain transfer",md.HeatGainsCooling[m],ig.AdjustedInternalGainsCooling[m]+total.SolarGainsCooling[m],1e-7);
        }
        rows.Add(new { module,variant,climate=climate.ToString(), timeBasis=r.Request.Policies.InternalGainTimeBasis.ToString(),
            monthHours=ig.MonthDurationHours.ToArray(), baseHeating=ig.OccupancyEquipmentAndBaseGainsHeating.ToArray(),baseCooling=ig.OccupancyEquipmentAndBaseGainsCooling.ToArray(),
            lightingHeating=ig.LightingGainsHeating.ToArray(),lightingCooling=ig.LightingGainsCooling.ToArray(),
            solarHeating=r.SolarGains!.TotalSolarGainsHeating.ToArray(),solarCooling=r.SolarGains.TotalSolarGainsCooling.ToArray(),transmissionGainHeating=total.AppliedTransmissionGainHeating.ToArray(),
            demand=SnapshotB8110(md), h5056=SnapshotH5056(r.H5056HeatingDhw?.Zones.SingleOrDefault()), receipts });
    }
    var output=Environment.GetEnvironmentVariable("E5D4B_EVIDENCE_DIR") ?? throw new Exception("Set E5D4B_EVIDENCE_DIR");
    Directory.CreateDirectory(output);
    File.WriteAllText(Path.Combine(output,"e5d5a-upstream.json"),JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
}

void RunB8110NwgV1CoolingRegression()
{
    var expectedPath = Find("validation/B8110_6_2_2025/B8110_6_2_NWG_V1.json");
    using var doc = JsonDocument.Parse(File.ReadAllText(expectedPath));
    var expected = doc.RootElement.GetProperty("expected").GetProperty("coolingDemand")
        .GetProperty("monthlyCoolingDemandKWh").EnumerateArray().Select(x => x.GetDouble()).ToArray();

    // H 5058 validation variants 1/4 use the unconditioned NWG V1 building with
    // natural/night ventilation. Its B 8110 stage is an independent production
    // execution of the published B 8110-6-2 NWG V1 reference-cooling vector.
    var r = ref9w ? ExecuteIndependentB8110Cooling() : ExecuteH5058Variant(1, ClimateBasis.Reference);
    var md = r.MonthlyDemand?.Zones.SingleOrDefault()
        ?? throw new Exception("B 8110 NWG V1 reference cooling regression did not materialize monthly demand.");
    var delta = MaxFiniteDelta("B8110", 1, "reference", "Qc", md.CoolingDemand.ToArray(), expected);
    const double displayedTolerance = 0.0050001;
    if (delta > displayedTolerance)
        throw new Exception($"B 8110-6-2 NWG V1 reference cooling regression max monthly delta is {delta:G17} kWh, above displayed-value tolerance {displayedTolerance:G17} kWh.");
}

EawOrchestrationResult ExecuteIndependentB8110Cooling()
{
    var p=EawJson.DeserializeProject(File.ReadAllText(Find("validation/B8110_6_2_2025/execution/projects/B8110_6_2_NWG_V1/cooling.json")));
    var request=new EawCalculationRequest(p,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(p,null,null),Array.Empty<EawLightingSystemDefinition>(),
        Array.Empty<H5056HeatingDhwDefinition>(),EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault) with
        {InternalGainTimeBasis=MonthlyTimeBasisPolicy.CalendarMonthHours},stopAfterBuildingDemandStage:11);
    return new At2025EawCalculationOrchestrator().Calculate(request);
}

void RunRef11I(string path)
{
    var snapshots=new List<object>();
    EawCalculationRequest Physical(EawCalculationRequest r,string evidence) => r with {
        EnableApEquivalentRltCoolingComparison=true, EnableApEquivalentH5050Settlement=true,
        RltDefinitions=r.RltDefinitions.Select(d=>d.Conditioning==H5057ConditioningKind.None?d:d with {
            AirHeating=new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect,
                H5057AirDistributionLossKind.InsideConditionedZone,EmissionEfficiency:1,TransferEfficiency:.95,
                SourceInputsClosed:true,SourceNote:evidence+"; AP RH_Index=1, indirect, conditioned zone; transfer efficiency normative default (not recovered AP field)")}).ToArray()};
    foreach(var standard in new[]{5057,5058})
    foreach(var variant in Enumerable.Range(1,4))
    {
        var b=standard==5057?ExecuteH5057Variant(variant,ClimateBasis.Reference):ExecuteH5058Variant(variant,ClimateBasis.Reference);
        var key=$"{standard} V{variant}";
        var request=Physical(b.Request,$"REF11D AP rlt_records.csv ProjSequNr {(standard==5057?2321+variant:2325+variant)}");
        var orchestrator=new At2025EawCalculationOrchestrator();
        var result=orchestrator.Calculate(request);
        var receipt=result.ApEquivalentH5050Settlement!;
        Check(key+" no implicit benchmark",!receipt.SixComparativeLedgersCalculated&&receipt.States.Count(x=>x.Ledger is null)==4);
        foreach(var state in receipt.States.Where(x=>x.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate))
        {
            Check(key+" "+state.Scenario+" actual service ledger",state.Ledger is not null);
            Check(key+" "+state.Scenario+" physical H5056",state.ComparativeHeating is not null);
            Check(key+" "+state.Scenario+" nonstatutory",!state.StatutoryAdmission&&!state.CompleteBuildingSettlement&&result.H5050FinalEnergy is null);
            if(state.ComparativeHeating is {} h&&state.Ledger is {} l)
            {
                for(int m=0;m<12;m++)Near(key+" H5056 carrier "+state.Scenario+" "+m,l.Flows.Where(x=>x.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary).Sum(x=>x.EnergyKilowattHours[m]),h.Zones.Sum(x=>x.HeatingEnergyDemandKilowattHours[m]),1e-8);
                if(request.RltDefinitions.Any(d=>d.AirHeating is not null))
                {
                    var air=h.Zones.Single().AirHeating;
                    Check(key+" "+state.Scenario+" indirect physical topology",air is not null&&air.IndirectSupply.AnnualSum>0&&!air.SourceClosed);
                    if(air is not null)for(int m=0;m<12;m++)Near(key+" Eq104 "+state.Scenario+" "+m,air.AirHeatingCorrection[m],state.HeatingCorrection![m],1e-8);
                }
            }
            if(state.ComparativeLedgerIndicators is {} indicators)
            {
                Check(key+" REF11J partial indicators not statutory",!indicators.IsComplete && state.IndicatorHold is null);
                Check(key+" REF11J same carrier ledger",ReferenceEquals(indicators.Ledger,state.Ledger));
                // Independent sum for the no-generation RLT/cooling fixtures. H5050 §8 and
                // Eq.(78)/(81)/(83) keep humidification outside EEB, inside PEB/CO2.
                Check(key+" REF11J no on-site generation fixture",state.Ledger!.Flows.All(f=>!f.IsExport));
                for(int m=0;m<12;m++)
                {
                    var flows=state.Ledger.Flows.Where(f=>!f.IsExport).ToArray();
                    Near(key+" REF11J ledger EEB "+m,indicators.FinalEnergyDemand[m],flows.Where(f=>f.Use!=H5050EnergyUse.Humidification && !f.ResidentialCoolingFanOutsideNormativeScope).Sum(f=>f.EnergyKilowattHours[m]),1e-6);
                    Near(key+" REF11J ledger PEB "+m,indicators.PrimaryEnergyDemand[m],flows.Where(f=>!f.ResidentialCoolingFanOutsideNormativeScope).Sum(f=>f.EnergyKilowattHours[m]*H5050ConversionFactorCatalog.Resolve(f.Carrier).PrimaryTotal),1e-6);
                    Near(key+" REF11J ledger CO2 "+m,indicators.CarbonDioxideEquivalentKilograms[m],flows.Where(f=>!f.ResidentialCoolingFanOutsideNormativeScope).Sum(f=>f.EnergyKilowattHours[m]*H5050ConversionFactorCatalog.Resolve(f.Carrier).CarbonDioxideEquivalentGramsPerKilowattHour/1000),1e-6);
                }
            }
            else Check(key+" REF11J explicit indicator hold",!string.IsNullOrWhiteSpace(state.IndicatorHold));
            snapshots.Add(new {standard,variant,scope="AP_ACTUAL_TOPOLOGY",state});
        }
        if(standard!=5058||variant!=2)continue;
        // Separately authored synthetic benchmark plants, not H5050-2 targets.
        var le=MaterializeH5057Project(LoadValidationProject(),1);
        var natural=MaterializeNaturalNightVentilationProject(LoadValidationProject());
        var z=request.Project.UseZones.Single().Id;
        var zulProject=natural with {OpaqueElements=natural.OpaqueElements.Select(x=>x with {ThermalTransmittanceWattsPerSquareMetreKelvin=x.ThermalTransmittanceWattsPerSquareMetreKelvin*.8}).ToArray()};
        H5050ComparativePlantDefinition Plant(string source,EawProject project,H5057RltDefinition[] rlt,double capacity) => new(source,project,
            new[]{CreateValidationDhw(z) with {SourceId=source+" heat/DHW"}},rlt,
            new[]{MaterializeH5058Definition(1,z) with {SourceId=source+" DX",NominalCoolingCapacityKilowatts=capacity}},
            CreateRequest(project,ClimateBasis.Reference,rlt,Array.Empty<H5058CoolingDefinition>(),z).LightingDefinitions,Array.Empty<OpaqueSolarGainInput>());
        var reference=Plant("REF11I synthetic independent REF",le.Project,new[]{le.Definition},200);
        var allowable=Plant("REF11I synthetic independent ZUL",zulProject,Array.Empty<H5057RltDefinition>(),180);
        var full=orchestrator.Calculate(request with {ComparativeReferencePlant=reference,ComparativeAllowablePlant=allowable});
        var six=full.ApEquivalentH5050Settlement!;
        Check("REF11I synthetic six ledgers",six.SixComparativeLedgersCalculated&&six.States.Select(x=>x.Scenario).Distinct().Count()==6);
        Check("REF11I synthetic six no statutory",!six.CompleteSixStateSettlement&&!six.StatutoryAdmission&&full.H5050FinalEnergy is null&&six.States.All(x=>!x.StatutoryAdmission&&!x.CompleteBuildingSettlement));
        foreach(var state in six.States)
        {
            Check("REF11I synthetic "+state.Scenario+" heat/DHW",state.ComparativeHeating is not null);
            Check("REF11I synthetic "+state.Scenario+" monthly thermal",state.UsefulHeatingDemand is not null&&state.UsefulCoolingDemand is not null);
            snapshots.Add(new {standard,variant,scope="SYNTHETIC_SIX",state});
        }
        var referenceOnly=orchestrator.Calculate(request with {ComparativeReferencePlant=reference}).ApEquivalentH5050Settlement!;
        Check("REF11I absent Zul remains HOLD",!referenceOnly.SixComparativeLedgersCalculated&&referenceOnly.States.Where(x=>x.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate).All(x=>x.Ledger is null));
        var tampered=reference with {Project=reference.Project with {ExternalBalanceTransfers=new ExternalBalanceTransfers(new[]{new ZoneExternalBalanceTransfer(z,new MonthlyValues<EnergyKWh>(Enumerable.Repeat(1d,12)),MonthlyValues<EnergyKWh>.Zero,"not an independent input")})}};
        var rejected=orchestrator.Calculate(request with {ComparativeReferencePlant=tampered}).ApEquivalentH5050Settlement!;
        Check("REF11I cached external gains refused",rejected.States.Where(x=>x.Scenario is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate).All(x=>x.Ledger is null));
        var changedReference=reference with {Project=reference.Project with {OpaqueElements=reference.Project.OpaqueElements.Select(x=>x with {ThermalTransmittanceWattsPerSquareMetreKelvin=x.ThermalTransmittanceWattsPerSquareMetreKelvin*1.1}).ToArray()}};
        var changed=orchestrator.Calculate(request with {ComparativeReferencePlant=changedReference,ComparativeAllowablePlant=allowable}).ApEquivalentH5050Settlement!;
        foreach(var state in six.States)
        {
            var next=changed.States.Single(x=>x.Scenario==state.Scenario);
            if(state.UsefulHeatingDemand is null||next.UsefulHeatingDemand is null){Check("REF11I perturbation state "+state.Scenario,false);continue;}
            var diff=state.UsefulHeatingDemand.ToArray().Zip(next.UsefulHeatingDemand.ToArray(),(x,y)=>Math.Abs(x-y)).Max();
            Check("REF11I reference-only perturbation "+state.Scenario,state.Scenario is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate?diff>1e-6:diff<1e-10);
        }
        var duplicateRejected=false;try{orchestrator.Calculate(request with {ComparativeReferencePlant=reference,ComparativeAllowablePlant=reference});}catch(InvalidOperationException){duplicateRejected=true;}
        Check("REF11I duplicate benchmark authority refused",duplicateRejected);
    }
    File.WriteAllText(path,JsonSerializer.Serialize(snapshots,new JsonSerializerOptions{WriteIndented=true}));
}

void RunRef11H(string path)
{
    var snapshots=new List<object>();
    foreach(var standard in new[]{5057,5058})
    foreach(var variant in Enumerable.Range(1,4))
    {
        var b=standard==5057?ExecuteH5057Variant(variant,ClimateBasis.Reference):ExecuteH5058Variant(variant,ClimateBasis.Reference);
        var request=b.Request with {EnableApEquivalentRltCoolingComparison=true,EnableApEquivalentH5050Settlement=true};
        var orchestrator=new At2025EawCalculationOrchestrator();
        var r=orchestrator.Calculate(request);
        var receipt=r.ApEquivalentH5050Settlement??throw new InvalidOperationException("Missing settlement receipt");
        var key=$"{standard} V{variant}";
        Check(key+" six distinct identities",receipt.States.Select(x=>x.Scenario).Distinct().Count()==6);
        Check(key+" statutory boundary",r.H5050FinalEnergy is null&&!receipt.StatutoryAdmission&&!receipt.CompleteSixStateSettlement&&receipt.States.All(x=>!x.StatutoryAdmission&&!x.CompleteBuildingSettlement));
        Check(key+" reference/allowable no installed copy",receipt.States.Where(x=>x.Scenario is not (H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)).All(x=>x.Ledger is null&&x.Status=="REFERENCE_PLANT_HOLD"));
        foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
        {
            var state=receipt.States.Single(x=>x.Scenario==(climate==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate));
            var independent=orchestrator.Calculate(request with {ClimateBasis=climate,EnableApEquivalentH5050Settlement=false});
            var a=independent.ApEquivalentRltCoolingComparison!;
            var z=a.Rlt?.Zones.SingleOrDefault();var c=a.Cooling?.Zones.SingleOrDefault();
            Check(key+" "+climate+" ledger",state.Status=="PARTIAL_SERVICE_LEDGER"&&state.Ledger is not null);
            if(state.Ledger is null){snapshots.Add(new {standard,variant,climate=climate.ToString(),state});continue;}
            var flows=state.Ledger.Flows;
            for(int m=0;m<12;m++)
            {
                var fan=(z?.FanFinalEnergyHeating[m]??0)+(z?.FanFinalEnergyCooling[m]??0);
                Near(key+" "+climate+" fan ownership "+(m+1),flows.Where(x=>x.Use==H5050EnergyUse.Ventilation).Sum(x=>x.EnergyKilowattHours[m]),fan,1e-8);
                var cooling=flows.Where(x=>x.Use==H5050EnergyUse.Cooling).Sum(x=>x.EnergyKilowattHours[m]);
                Near(key+" "+climate+" cooling ownership "+(m+1),cooling,(c?.CoolingFinalEnergy[m]??0)-(c?.FanCoolingEnergy[m]??0),1e-8);
                Near(key+" "+climate+" Eq104 handoff "+(m+1),state.HeatingCorrection![m],z?.AirHeatingDemandCorrection[m]??0,1e-8);
                Near(key+" "+climate+" heat useful handoff "+(m+1),state.HeatingConditioning![m],z?.UsefulHeatingConditioning[m]??0,1e-8);
                Near(key+" "+climate+" humidifier carrier "+(m+1),flows.Where(x=>x.Use==H5050EnergyUse.Humidification).Sum(x=>x.EnergyKilowattHours[m]),state.HumidificationFinalEnergy![m],1e-8);
                if(c?.Eq61To64 is {} final)
                {
                    Near(key+" "+climate+" cooling electricity "+(m+1),flows.Where(x=>x.Use==H5050EnergyUse.Cooling&&x.Carrier==H5050EnergyCarrier.Electricity).Sum(x=>x.EnergyKilowattHours[m]),final.MonthlyCompressionMachineElectricity[m]+final.MonthlyHeatRejectionElectricity[m]+final.MonthlyRltPumpElectricity[m]+final.MonthlyStaticPumpElectricity[m]+final.MonthlyRoomFanElectricity[m]+(c.FinalEnergyCarrier==H5050EnergyCarrier.Electricity?final.MonthlyAbsorptionMachineHeat[m]:0),1e-8);
                    Near(key+" "+climate+" cooling other carriers "+(m+1),flows.Where(x=>x.Use==H5050EnergyUse.Cooling&&x.Carrier!=H5050EnergyCarrier.Electricity).Sum(x=>x.EnergyKilowattHours[m]),final.MonthlyDistrictCoolingEnergy[m]+(c.FinalEnergyCarrier==H5050EnergyCarrier.Electricity?0:final.MonthlyAbsorptionMachineHeat[m]),1e-8);
                }
            }
            if(state.ComparativeHeating is {} heating)
            {
                Check(key+" "+climate+" nonstatutory heating context",!heating.CompleteHeatingEnergyDemandCalculated&&!heating.H5056_2NumericallyAccepted);
                for(int m=0;m<12;m++)Near(key+" "+climate+" H5056 carrier settlement "+(m+1),flows.Where(x=>x.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary).Sum(x=>x.EnergyKilowattHours[m]),heating.Zones.Sum(x=>x.HeatingEnergyDemandKilowattHours[m]),1e-8);
            }
            else Check(key+" "+climate+" no heating/DHW final-energy masquerade",flows.All(x=>x.Use is not (H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater)));
            snapshots.Add(new {standard,variant,climate=climate.ToString(),state});
        }
        if(standard==5057&&variant==2)
        {
            var indirect=request with {RltDefinitions=request.RltDefinitions.Select(x=>x with {AirHeating=new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true,SourceNote:"REF11H explicitly authored synthetic topology; not original fixture")}).ToArray()};
            var ir=orchestrator.Calculate(indirect).ApEquivalentH5050Settlement!;
            foreach(var state in ir.States.Where(x=>x.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate))
            {
                var h=state.ComparativeHeating;
                Check("REF11H synthetic indirect "+state.Scenario+" ledger",h is not null&&state.Ledger is not null);
                if(h?.Zones.Single().AirHeating is {} air)
                {
                    Check("REF11H synthetic indirect nonstatutory "+state.Scenario,!air.SourceClosed&&!h.CompleteHeatingEnergyDemandCalculated&&air.IndirectSupply.AnnualSum>0);
                    for(int m=0;m<12;m++)Near("REF11H synthetic indirect Eq104 "+state.Scenario+" "+m,air.AirHeatingCorrection[m],state.HeatingCorrection![m],1e-8);
                }
                else Check("REF11H synthetic indirect air result "+state.Scenario,false);
                snapshots.Add(new {standard,variant,climate=state.Scenario.ToString(),synthetic=true,state});
            }
        }
        if(standard==5057&&variant==1)
        {
            bool rejected=false;try{orchestrator.Calculate(request with {EnableApEquivalentRltCoolingComparison=false});}catch(InvalidOperationException){rejected=true;}
            Check("REF11H explicit comparison authority required",rejected);
            rejected=false;try{orchestrator.Calculate(request with {ExternalSystemEnergy=new H5050ExternalSystemEnergy(VentilationFinalEnergy:new MonthlyValues<EnergyKWh>(Enumerable.Repeat(1d,12)))});}catch(InvalidOperationException){rejected=true;}
            Check("REF11H competing external fan rejected",rejected);
        }
    }
    File.WriteAllText(path,JsonSerializer.Serialize(snapshots,new JsonSerializerOptions{WriteIndented=true}));
}

// Reuse the exact REF11F/G validation fixture builders. Targets never enter Calculate.
void RunRef12H14(string path)
{
    var rows=new List<object>();
    var options=new JsonSerializerOptions{NumberHandling=System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals};
    var solver=new At2025EawCalculationOrchestrator();
    foreach(var variant in Enumerable.Range(1,4))
    foreach(var alternate in variant==2?new[]{false,true}:new[]{false})
    foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        var req=ExecuteH5058Variant(variant,climate).Request;
        if(alternate) req=req with {CoolingDefinitions=req.CoolingDefinitions.Select(d=>d with {RltPumpCircuit=d.RltPumpCircuit! with {ConsumerHeatExchanger=H5058PumpComponent.None,SourceNote="REF11G AP2327 alternate: no consumer heat exchanger"}}).ToArray()};
        var legacy=solver.Calculate(req with {EnableApEquivalentRltCoolingComparison=true});
        var bound=H5050InstalledAirServiceSelection.FromAuthoredRequest(req,"Explicit prior REF11F/G physical equipment convention");
        var direct=solver.Calculate(req);
        var a=legacy.ApEquivalentRltCoolingComparison;var b=direct.ApEquivalentRltCoolingComparison;
        if(b is null)Console.WriteLine($"AUTO HOLD stage={direct.Stage} demand={direct.MonthlyDemand is not null} exception={direct.Exception?.Message}; diagnostics={string.Join(";",direct.Diagnostics.Select(x=>x.Code+":"+x.Message))}");
        var key=$"REF12H14 V{variant} {climate} alternate={alternate}";
        Check(key+" automatic physical dispatch",H5050InstalledAirServiceSelection.CanAutoBind(req));
        Check(key+" component receipt",a?.Cooling is not null&&b?.Cooling is not null);
        Check(key+" exact component parity",a is not null&&b is not null&&JsonSerializer.Serialize(a,options)==JsonSerializer.Serialize(b,options));
        Check(key+" no statutory promotion",direct.ApEquivalentH5050Settlement is {StatutoryAdmission:false}&&direct.H5050FinalEnergy?.SourceSurfaceClosed!=true);
        var c=b?.Cooling?.Zones.SingleOrDefault();var rz=b?.Rlt?.Zones.SingleOrDefault();
        rows.Add(new {variant,alternate,climate=climate.ToString(),ExactComponentParity=JsonSerializer.Serialize(a,options)==JsonSerializer.Serialize(b,options),
            Published=direct.H5050FinalEnergy?.Scenarios.Count??0,
            Components=c is null?null:new {QKEB=c.CoolingFinalEnergy.ToArray(),Generation=c.GenerationInput.ToArray(),RoomFan=c.RoomFan.ToArray(),StaticPump=c.StaticPump.ToArray(),RltPump=c.RltPump.ToArray(),Rejection=c.HeatRejection.ToArray(),FanH=rz?.FanFinalEnergyHeating.ToArray(),FanC=rz?.FanFinalEnergyCooling.ToArray()}});
        if(rows.Count==1)
        {
            void Reject(string name,Action f){bool rejected=false;try{f();}catch(InvalidOperationException){rejected=true;}Check("REF12H14 reject "+name,rejected);}
            Reject("duplicate source",()=>H5050InstalledAirServiceSelection.FromAuthoredRequest(bound,"duplicate"));
            Reject("missing source",()=>H5050InstalledAirServiceSelection.FromAuthoredRequest(req," "));
            Reject("competing owner",()=>solver.Calculate(bound with {CoolingDefinitions=req.CoolingDefinitions}));
            Check("REF12H15 no auto for open inputs",!H5050InstalledAirServiceSelection.CanAutoBind(req with {CoolingDefinitions=req.CoolingDefinitions.Select(d=>d with {SourceInputsClosed=false}).ToArray()}));
            Check("REF12H15 no auto for competing owners",!H5050InstalledAirServiceSelection.CanAutoBind(bound));
            Check("REF12H15 no auto for internal stage",!H5050InstalledAirServiceSelection.CanAutoBind(req with {StopAfterBuildingDemandStage=11}));
            var renamed=req with {CoolingDefinitions=req.CoolingDefinitions.Select(d=>d with {SourceId="Independent engineering equipment label"}).ToArray()};
            Check("REF12H15 no source-text dispatch",H5050InstalledAirServiceSelection.CanAutoBind(renamed));
        }
    }
    File.WriteAllText(path,JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
}

void RunRef11F(string path)
{
    object Snapshot(EawOrchestrationResult r)
    {
        var v=r.Ventilation!.Zones.Single(); var h=r.HeatTransfer!.Zones.Single(); var b=r.MonthlyDemand!.Zones.Single();
        return new {B8110=SnapshotB8110(b),LvH=v.TotalConductanceHeating.ToArray(),LvC=v.TotalConductanceCooling.ToArray(),QtH=h.TransmissionHeatTransferHeating.ToArray(),QtC=h.TransmissionHeatTransferCooling.ToArray(),QvH=h.VentilationHeatTransferHeating.ToArray(),QvC=h.VentilationHeatTransferCooling.ToArray()};
    }
    var rows=new List<object>();
    foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    foreach(var standard in new[]{5057,5058})
    foreach(var variant in Enumerable.Range(1,4))
    {
        var b=standard==5057?ExecuteH5057Variant(variant,climate):ExecuteH5058Variant(variant,climate);
        var req=b.Request;
        // Explicit alternative physical configuration, NOT a production case-ID dispatch.
        // H5058-2 V2 specifies a central air cooler; AP record 2327 has a different consumer enum
        // from record 2328. Its enum-to-component mapping remains unverified.
        if(standard==5058 && variant==2 && Environment.GetEnvironmentVariable("REF11G_AP_V2_ZERO_CONSUMER_DROP_TRIAL")=="1")
            req=req with {CoolingDefinitions=req.CoolingDefinitions.Select(d=>d with {RltPumpCircuit=d.RltPumpCircuit! with {ConsumerHeatExchanger=H5058PumpComponent.None,SourceNote="REF11G explicit zero consumer pressure-drop comparison; not normative V2 configuration"}}).ToArray()};
        var r=new At2025EawCalculationOrchestrator().Calculate(req with {EnableApEquivalentRltCoolingComparison=true});
        var a=r.ApEquivalentRltCoolingComparison??throw new InvalidOperationException("Missing REF11F receipt");
        Check("REF11F thermal "+standard+variant+climate,r.MonthlyDemand is not null&&r.Exception is null);
        Check("REF11F nonposting "+standard+variant+climate,r.H5050FinalEnergy is null&&r.H5058Cooling is null&&r.H5056HeatingDhw is null&&a.Rlt?.SourceSurfaceClosed!=true&&a.Cooling?.SourceSurfaceClosed!=true);
        var z=a.Rlt?.Zones.SingleOrDefault();var c=a.Cooling?.Zones.SingleOrDefault();
        rows.Add(new {standard,variant,climate=climate.ToString(),baseline=Snapshot(b),candidate=Snapshot(r),dx=Array.Empty<object>(),a.State,a.EffectiveRecovery,a.NightDays,a.OpenAssumptions,a.VvsMonths,a.CoolingSiteTransfer,Outdoor=r.Climate!.MonthlyOutdoorTemperatureCelsius.ToArray(),
            rlt=z is null?null:new {fanH=z.FanFinalEnergyHeating.ToArray(),fanC=z.FanFinalEnergyCooling.ToArray(),heat=z.UsefulHeatingConditioning.ToArray(),cool=z.UsefulCoolingConditioning.ToArray(),humid=z.UsefulHumidification.ToArray(),z.SiteCharacteristicCandidates,z.KvsTemperatureReceipts,z.CoolingCharacteristicReceipts,z.HeatingOperatingVolumeFlowCubicMetresPerHour,correction=z.AirHeatingDemandCorrection.ToArray(),daily=z.DailyRltRuntimeHours,usage=z.MonthlyUsageDays,diagnostics=a.Rlt!.Diagnostics.Select(d=>d.Code+":"+d.Message).ToArray()},
            cooling=c is null?null:new {days=c.Eq1To18?.CoolingDays.ToArray(),generation=c.GenerationInput.ToArray(),roomFan=c.RoomFan.ToArray(),staticPump=c.StaticPump.ToArray(),rltPump=c.RltPump.ToArray(),rejection=c.HeatRejection.ToArray(),fanCooling=c.FanCoolingEnergy.ToArray(),final=c.CoolingFinalEnergy.ToArray(),c.Eq1To18,c.Eq19To25,c.Eq26To31,c.Eq32To60,c.Eq61To64,diagnostics=a.Cooling!.Diagnostics.Select(d=>d.Code+":"+d.Message).ToArray()}});
    }
    File.WriteAllText(path,JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
}

// Comparative thermal-boundary candidate using existing compatibility ingress.
// AP monthly results are not inputs. No full-system posting is permitted.
void RunRef11E(string path)
{
    var profiles = new At2025UsageProfileService(new At2025ClimateDataRepository());
    object Snapshot(EawOrchestrationResult r)
    {
        var v = r.Ventilation!.Zones.Single(); var h = r.HeatTransfer!.Zones.Single();
        var b = r.MonthlyDemand!.Zones.Single(); var c = r.H5058Cooling?.Zones.SingleOrDefault();
        return new { r.Stage, Error = r.Exception?.Message, B8110 = SnapshotB8110(b),
            Volume=v.EffectiveAirVolumeCubicMetres, LvH=v.TotalConductanceHeating.ToArray(), LvC=v.TotalConductanceCooling.ToArray(),
            AchH=v.MechanicalAirChangeRatesHeating.ToArray(), AchC=v.MechanicalAirChangeRatesCooling.ToArray(),
            QtH=h.TransmissionHeatTransferHeating.ToArray(), QtC=h.TransmissionHeatTransferCooling.ToArray(),
            QvH=h.VentilationHeatTransferHeating.ToArray(), QvC=h.VentilationHeatTransferCooling.ToArray(),
            Dhw=r.H5056DhwPreBalance?.Zones.Single().RecoverableDhwLossesKilowattHours.ToArray(),
            CoolingDays=c?.Eq1To18?.CoolingDays.ToArray(), CorrectedCooling=c?.Eq1To18?.CorrectedCoolingDemand.ToArray(),
            StaticUseful=c?.Eq1To18?.StaticUsefulCooling.ToArray(), GeneratorUseful=c?.Eq1To18?.TotalGeneratorUsefulCooling.ToArray(),
            Generation=c?.GenerationInput.ToArray(), RoomFan=c?.RoomFan.ToArray(), Final=c?.CoolingFinalEnergy.ToArray(),
            FullH5050Materialized=r.H5050FinalEnergy is not null };
    }
    var rows = new List<object>();
    foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    foreach(var standard in new[]{5057,5058})
    foreach(var variant in Enumerable.Range(1,4))
    {
        var b = standard==5057 ? ExecuteH5057Variant(variant,climate) : ExecuteH5058Variant(variant,climate);
        var req=b.Request; var v=req.Project.VentilationDefinitions.Single();
        EawOrchestrationResult? candidate=null;
        if(v.Mode!=VentilationMode.Natural)
        {
            var p=req.Project.UseZones.Single().ResolveUsageProfile(profiles);
            var days=Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray();
            var h=Enumerable.Range(0,12).Select(m=>H5057EquationKernel.Eq10AirRenewalMonthlyAirChange(p.HygienicAirChangePerHour,p.DailyUsageHours,p.MonthlyUsageDays[m],days[m])).ToArray();
            var c=h.Select((x,m)=>x+(v.NightVentilationAvailable?H5057EquationKernel.Eq11NightMonthlyAirChange(p.NightAirChangePerHour??0,p.DailyNightVentilationHours??0,p.MonthlyUsageDays[m],days[m]):0)).ToArray();
            var phi=Math.Min(1,(v.HeatRecoveryTemperatureEfficiency??0)+.16*(v.HeatRecoveryMoistureEfficiency??0));
            var candidateProject=req.Project with { VentilationDefinitions=new[]{v with {HeatRecoveryTemperatureEfficiency=phi,HeatRecoveryDuctCorrectionFactor=1}} };
            var transfer=new IVANCALC.Eaw.Core.Calculation.Ventilation.NonResidentialRltAirChangeTransfer(v.Id,new MonthlyValues<AirChangeRatePerHour>(h),new MonthlyValues<AirChangeRatePerHour>(c),"REF11E comparative hygienic/enthalpy hypothesis; no AP outputs");
            candidate=new At2025EawCalculationOrchestrator().Calculate(req with {Project=candidateProject,
                RltDefinitions=req.RltDefinitions.Select(x=>x with {SourceInputsClosed=false}).ToArray(),
                StopAfterBuildingDemandStage=11,
                PreBalanceTransfers=req.PreBalanceTransfers with {RltAirChangeTransfers=new[]{transfer}}});
            Check("REF11E candidate thermal result "+standard+variant+climate,candidate.MonthlyDemand is not null && candidate.Exception is null);
            Check("REF11E candidate nonposting "+standard+variant+climate,candidate.H5050FinalEnergy is null&&candidate.H5058Cooling is null&&candidate.H5056HeatingDhw is null);
        }
        var dx = new List<object>();
        if(standard==5058 && variant==1)
        {
            var project=b.EffectiveProject; var definitions=new H5058AnnexACapacityResolver().Resolve(project,req.CoolingDefinitions,b.Transmission!,b.Ventilation!,b.ThermalStorage!,b.H5059Lighting,profiles).ResolvedDefinitions;
            foreach(var period in Enum.GetValues<H5058DiagnosticCoolingPeriod>())
            foreach(var omit in new[]{false,true})
            {
                var result=new H5058CoolingCalculator().CalculateDiagnostic(project,definitions,b.MonthlyDemand!,null,b.H5056DhwPreBalance!,new(period,omit));
                var z=result.Zones.Single();
                Check("REF11E DX nonposting "+climate+period+omit,!result.SourceSurfaceClosed&&!result.FinalEnergyIntegrated&&!result.H5058_2NumericallyAccepted);
                dx.Add(new {period=period.ToString(),omit,days=z.Eq1To18!.CoolingDays.ToArray(),corrected=z.Eq1To18!.CorrectedCoolingDemand.ToArray(),generation=z.GenerationInput.ToArray(),roomFan=z.RoomFan.ToArray(),final=z.CoolingFinalEnergy.ToArray()});
            }
        }
        rows.Add(new {standard,variant,climate=climate.ToString(),baseline=Snapshot(b),candidate=candidate is null?null:Snapshot(candidate),dx});
    }
    File.WriteAllText(path,JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
}

EawOrchestrationResult ExecuteH5057Variant(int variant, ClimateBasis climate, Func<H5057RltDefinition,H5057RltDefinition>? transform = null)
{
    var baseProject = LoadValidationProject();
    var (project, rlt) = MaterializeH5057Project(baseProject, variant);
    rlt = transform?.Invoke(rlt) ?? rlt;
    var zone = project.UseZones.Single();
    var request = CreateRequest(project, climate, new[] { rlt }, Array.Empty<H5058CoolingDefinition>(), zone.Id);
    return new At2025EawCalculationOrchestrator().CalculateMonthlyBasis(request);
}

EawOrchestrationResult ExecuteH5058Variant(int variant, ClimateBasis climate, Func<H5058CoolingDefinition, H5058CoolingDefinition>? coolingTransform = null)
{
    var baseProject = LoadValidationProject();
    EawProject project;
    H5057RltDefinition[] rlt;
    if (variant == 2)
    {
        var m = MaterializeH5057Project(baseProject, 4); project = m.Project; rlt = new[] { m.Definition };
    }
    else if (variant == 3)
    {
        var m = MaterializeH5057Project(baseProject, 3); project = m.Project; rlt = new[] { m.Definition };
    }
    else
    {
        project = MaterializeNaturalNightVentilationProject(baseProject); rlt = Array.Empty<H5057RltDefinition>();
    }
    var zone = project.UseZones.Single();
    var cooling = MaterializeH5058Definition(variant, zone.Id);
    cooling = coolingTransform?.Invoke(cooling) ?? cooling;
    var request = CreateRequest(project, climate, rlt, new[] { cooling }, zone.Id);
    return new At2025EawCalculationOrchestrator().CalculateMonthlyBasis(request);
}

EawCalculationRequest CreateRequest(EawProject project, ClimateBasis climate, IReadOnlyList<H5057RltDefinition> rlt,
    IReadOnlyList<H5058CoolingDefinition> cooling, ZoneId zoneId) => new(
        project,
        climate,
        Array.Empty<OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        ref9w ? new[]{ new EawLightingSystemDefinition(new H5059LightingDefinition(zoneId,H5059LightingMethod.Benchmark,1.0,H5059LuminaireType.RasterPrismatic,H5059LampType.LedUnspecified,H5059OccupancyControl.ManualOnOff,H5059ConstantLightSystem.NonDimmable,false,null,null,"H5059 office benchmark"),1.0,"NWG lighting") } : Array.Empty<EawLightingSystemDefinition>(),
        new[] { CreateValidationDhw(zoneId) },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault) with
        { InternalGainTimeBasis = ref9w || Environment.GetEnvironmentVariable("E5D5A_CALENDAR_GAINS") == "1" ? MonthlyTimeBasisPolicy.CalendarMonthHours : At2025MonthlyTimeBasis.InternalGainsProduction },
        rltDefinitions: rlt,
        coolingDefinitions: cooling);

H5056HeatingDhwDefinition CreateValidationDhw(ZoneId zoneId)
{
    var definition=new H5056HeatingDhwDefinition(zoneId,H5056HeatingDhwPreset.NwgDistrictHeating60_35,"H5057/H5058 validation upstream DHW");
    if(Environment.GetEnvironmentVariable("E5D5A2_PRE2025_DHW")!="1") return definition;
    // Explicit source-era hypothesis only; do not change the catalog or declare a known installation year.
    var row=H5056DhwLossCatalog.Resolve(definition.Preset) with {
        DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,
        RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,
        SourceTranscribed=false, ProjectDeclaredAndValidated=false,
        Source="H5056-2 Table 42 3/3 insulation; Table 10 pre-2025 equal-diameter hypothesis; installation year not given" };
    return definition with { DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,
        "E5D5A2-FW-"+zoneId.Value,"Diagnostic fixture hypothesis only") };
}

EawProject LoadValidationProject()
{
    var p = EawJson.DeserializeProject(File.ReadAllText(Find("validation/B8110_6_2_2025/execution/projects/B8110_6_2_NWG_V1/heating-1.json")));

    // H 5057-2 uses the B 8110-6-2 NWG V1 building and the site climate ZA at 750 m.
    // The historical materialized project stored municipality/region/elevation but omitted the cadastral
    // lookup key required by the current production climate service. Resolve that key exclusively from
    // the production B 8110-5 location dataset; no validation output is used.
    var repository = new At2025ClimateDataRepository();
    var locations = repository.FindLocationsByName(p.Location.Municipality)
        .Where(x => x.ClimateRegionCode == "ZA"
                    && p.Location.ElevationMetres >= x.ElevationMinimumMetres
                    && p.Location.ElevationMetres <= x.ElevationMaximumMetres)
        .ToArray();
    if (locations.Length != 1)
        throw new Exception($"Validation site '{p.Location.Municipality}' / ZA / {p.Location.ElevationMetres:G17} m did not resolve to exactly one production climate location.");

    return p with
    {
        ExternalBalanceTransfers=ref9w?ExternalBalanceTransfers.Empty:p.ExternalBalanceTransfers,
        Location = p.Location with { CadastralCommunityNumber = locations[0].CadastralCommunityNumber },
        AirTightnessDefinitions = p.AirTightnessDefinitions.Select(x => x with { AirChangeRateAt50PascalPerHour = 0.60 }).ToArray()
    };
}

(EawProject Project, H5057RltDefinition Definition) MaterializeH5057Project(EawProject p, int variant)
{
    var v = p.VentilationDefinitions.Single();
    var heat = variant switch { 2 => 0.50, 3 => 0.67, 4 => 0.73, _ => 0.0 };
    var moisture = variant == 4 ? 0.50 : 0.0;
    var ewtH = variant == 2 ? 0.15 : 0.0;
    var night = variant is 2 or 4;
    var project = p with
    {
        VentilationDefinitions = new[]
        {
            v with
            {
                Mode = VentilationMode.Mechanical,
                HeatRecoveryTemperatureEfficiency = heat,
                HeatRecoveryMoistureEfficiency = moisture,
                GroundHeatExchangerEfficiencyHeating = ewtH,
                // B 8110-6-1:2025 Table 10: known EWT has +15% heating, -15% cooling.
                GroundHeatExchangerEfficiencyCooling = -ewtH,
                NightVentilationAvailable = night,
                SummerBypassAvailable = false,
                MechanicalVentilatedVolumeFraction = 1.0
            }
        }
    };

    var def = variant switch
    {
        1 => new H5057RltDefinition(v.Id, H5057SystemKind.AirRenewal, H5057ConditioningKind.None,
            "H 5057-2:2025-10 Variante 1", SourceInputsClosed: true,
            SfpUsageClass: H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres, UseNormativeDefaultSfp: true),
        2 => new H5057RltDefinition(v.Id, H5057SystemKind.ConstantVolumeProcess, H5057ConditioningKind.Heating,
            "H 5057-2:2025-10 Variante 2", SourceInputsClosed: true,
            Humidifier: new H5057HumidifierDefinition(H5057HumidifierKind.Steam, H5057HumidityRequirement.WithTolerance,
                SteamTechnology: H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance, SourceInputsClosed: true),
            HeatRecoveryKind: H5057HeatRecoveryKind.Heat, HeatRecoveryFraction: 0.50,
            GroundHeatExchangerHeatingEfficiency: 0.15, GroundHeatExchangerCoolingEfficiency: -0.15,
            SfpUsageClass: H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres, UseNormativeDefaultSfp: true),
        3 => new H5057RltDefinition(v.Id, H5057SystemKind.ConstantVolumeProcess, H5057ConditioningKind.HeatingHumidificationCooling,
            "H 5057-2:2025-10 Variante 3", SourceInputsClosed: true,
            Humidifier: new H5057HumidifierDefinition(H5057HumidifierKind.Evaporative, H5057HumidityRequirement.WithTolerance,
                H5057EvaporativeHumidifierType.RecirculatingSpray, H5057EvaporativeControlKind.SpeedControlled, 6.0, SourceInputsClosed: true),
            HeatRecoveryKind: H5057HeatRecoveryKind.Heat, HeatRecoveryFraction: 0.67,
            SfpUsageClass: H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres, UseNormativeDefaultSfp: true),
        4 => new H5057RltDefinition(v.Id, H5057SystemKind.VariableVolumeProcess, H5057ConditioningKind.HeatingHumidificationCooling,
            "H 5057-2:2025-10 Variante 4", MaximumVolumeFlowCubicMetresPerHour: 40000.0, SourceInputsClosed: true,
            Humidifier: new H5057HumidifierDefinition(H5057HumidifierKind.Steam, H5057HumidityRequirement.WithTolerance,
                SteamTechnology: H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance, SourceInputsClosed: true),
            HeatRecoveryKind: H5057HeatRecoveryKind.HeatAndMoisture, HeatRecoveryFraction: 0.73, MoistureRecoveryFraction: 0.50,
            SfpUsageClass: H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres, UseNormativeDefaultSfp: true),
        _ => throw new ArgumentOutOfRangeException(nameof(variant))
    };
    if(ref9w && variant is 2 or 3)def=def with {UseCatalogSiteClimateConversion=true,UseLoadResolvedKvsCharacteristics=true};
    return (project, def);
}

EawProject MaterializeNaturalNightVentilationProject(EawProject p)
{
    var v = p.VentilationDefinitions.Single();
    return p with
    {
        VentilationDefinitions = new[]
        {
            v with
            {
                Mode = VentilationMode.Natural,
                HeatRecoveryTemperatureEfficiency = null,
                HeatRecoveryMoistureEfficiency = null,
                GroundHeatExchangerEfficiencyHeating = 0.0,
                GroundHeatExchangerEfficiencyCooling = 0.0,
                NightVentilationAvailable = true,
                SummerBypassAvailable = false,
                MechanicalVentilatedVolumeFraction = 0.0
            }
        }
    };
}

H5058CoolingDefinition MaterializeH5058Definition(int variant, ZoneId zoneId) => variant switch
{
    1 => new H5058CoolingDefinition(new[] { zoneId }, H5058CoolingSystemKind.AirCooledRoomCompression,
        "H 5058-2:2025-10 Kühlvariante 1", FinalEnergyCarrier: H5050EnergyCarrier.Electricity,
        SourceInputsClosed: true, UseNormativeGenerationDefaults: true,
        RoomUnitKind: H5058RoomUnitKind.MultiSplit, PartLoadControlKind: H5058PartLoadControlKind.OnOffSingleZoneD,
        RoomFanKind: H5058RoomFanKind.ChilledWaterFanCoil6C,
        CoolingTopology: H5058CoolingTopology.StaticOrDecentralOnly,
        StaticCoolingSystem: H5058StaticCoolingSystemKind.DirectExpansion,
        NominalCoolingCapacityKilowatts: 200.0,
        CoolingWaterOperation: H5058CoolingWaterOperationKind.Unspecified,
        BuildingUse: H5058BuildingUseKind.Office),
    2 => new H5058CoolingDefinition(new[] { zoneId }, H5058CoolingSystemKind.WaterCooledCentralCompression,
        "H 5058-2:2025-10 Kühlvariante 2", FinalEnergyCarrier: H5050EnergyCarrier.Electricity,
        SourceInputsClosed: true, UseNormativeGenerationDefaults: true,
        Refrigerant: H5058Refrigerant.R717, CompressorKind: H5058CompressorKind.Screw,
        CoolingWaterTemperatures: H5058CoolingWaterTemperaturePair.C27_33, ChilledWaterTemperatures: H5058ChilledWaterTemperaturePair.C6_0,
        PartLoadControlKind: H5058PartLoadControlKind.ScrewSlideSingleStageV,
        HeatRejectionKind: H5058HeatRejectionKind.EvaporativeClosed,
        CoolingTopology: H5058CoolingTopology.RltOnly,
        AirDistributionKind: H5058AirDistributionKind.InsideConditionedInsulated,
        RltCoolingMedium: H5058RltCoolingMediumKind.ChilledWater6_12,
        RltHumidityRequirement: H5058HumidityRequirement.WithTolerance,
        RltDistributionLocation: H5058DistributionLocation.InsideBuilding,
        NominalCoolingCapacityKilowatts: 200.0,
        CoolingWaterOperation: H5058CoolingWaterOperationKind.VariableEvaporative,
        BuildingUse: H5058BuildingUseKind.Office,
        RltHeatRecoveryPresent: true,
        RltPumpCircuit: new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator,
            H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.CentralAirCooler,
            SourceNote: "H 5058-2:2025-10 Table 1, Kühlvariante 2, RLT chilled-water circuit")),
    3 => new H5058CoolingDefinition(new[] { zoneId }, H5058CoolingSystemKind.RltPlusFanCoilCompression,
        "H 5058-2:2025-10 Kühlvariante 3", FinalEnergyCarrier: H5050EnergyCarrier.Electricity,
        SourceInputsClosed: true, UseNormativeGenerationDefaults: true,
        Refrigerant: H5058Refrigerant.R407C, CompressorKind: H5058CompressorKind.PistonScroll,
        CoolingWaterTemperatures: H5058CoolingWaterTemperaturePair.C40_45, ChilledWaterTemperatures: H5058ChilledWaterTemperaturePair.C6_0,
        PartLoadControlKind: H5058PartLoadControlKind.PistonScrollMultistageII,
        HeatRejectionKind: H5058HeatRejectionKind.Dry,
        CoolingTopology: H5058CoolingTopology.CombinedRltAndStatic,
        AirDistributionKind: H5058AirDistributionKind.InsideConditionedInsulated,
        RltCoolingMedium: H5058RltCoolingMediumKind.ChilledWater6_12,
        RltHumidityRequirement: H5058HumidityRequirement.WithTolerance,
        RltDistributionLocation: H5058DistributionLocation.InsideBuilding,
        StaticCoolingSystem: H5058StaticCoolingSystemKind.ChilledWater6_12,
        NominalCoolingCapacityKilowatts: 200.0,
        CoolingWaterOperation: H5058CoolingWaterOperationKind.VariableDry,
        BuildingUse: H5058BuildingUseKind.Office,
        RltHeatRecoveryPresent: true,
        StaticPumpCircuit: new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator,
            H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.CoolingCeilingOrConvector,
            SourceNote: "H 5058-2:2025-10 Table 1, Kühlvariante 3, static fan-coil circuit"),
        RltPumpCircuit: new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator,
            H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.CentralAirCooler,
            SourceNote: "H 5058-2:2025-10 Table 1, Kühlvariante 3, RLT chilled-water circuit")),
    4 => new H5058CoolingDefinition(new[] { zoneId }, H5058CoolingSystemKind.AbsorptionActivatedSlab,
        "H 5058-2:2025-10 Kühlvariante 4", FinalEnergyCarrier: H5050EnergyCarrier.DistrictHeatRenewable,
        SourceInputsClosed: true, UseNormativeGenerationDefaults: true,
        CoolingWaterTemperatures: H5058CoolingWaterTemperaturePair.C27_33, ChilledWaterTemperatures: H5058ChilledWaterTemperaturePair.C14_8,
        PartLoadControlKind: H5058PartLoadControlKind.LibrAbsorptionVII,
        HeatRejectionKind: H5058HeatRejectionKind.EvaporativeClosed,
        CoolingTopology: H5058CoolingTopology.StaticOrDecentralOnly,
        StaticCoolingSystem: H5058StaticCoolingSystemKind.ActivatedSlab18_20,
        NominalCoolingCapacityKilowatts: 200.0,
        CoolingWaterOperation: H5058CoolingWaterOperationKind.VariableEvaporative,
        BuildingUse: H5058BuildingUseKind.Office,
        AbsorptionHeatingMediumInletTemperature: H5058HeatingMediumInletTemperature.C80,
        StaticPumpCircuit: new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator,
            H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.None,
            SourceNote: "H 5058-2:2025-10 Table 1, Kühlvariante 4, activated-slab circuit")),
    _ => throw new ArgumentOutOfRangeException(nameof(variant))
};


B8110DiagnosticSnapshot? SnapshotB8110(IVANCALC.Eaw.Core.Calculation.Demand.ZoneMonthlyDemandResult? z)
{
    if (z is null) return null;
    return new B8110DiagnosticSnapshot(
        z.HeatTransferHeating.ToArray(),
        z.HeatTransferCooling.ToArray(),
        z.HeatGainsHeating.ToArray(),
        z.HeatGainsCooling.ToArray(),
        z.GainLossRatioHeating.ToArray(),
        z.GainLossRatioCooling.ToArray(),
        z.NumericalParameterHeating.ToArray(),
        z.NumericalParameterCooling.ToArray(),
        z.UtilizationFactorHeating.ToArray(),
        z.UtilizationFactorCooling.ToArray(),
        z.CoolingCorrectionFactor.ToArray(),
        z.HeatingDemand.ToArray(),
        z.CoolingDemand.ToArray(),
        z.HeatingBranchByMonth.ToArray(),
        z.CoolingBranchByMonth.ToArray());
}

H5056DiagnosticSnapshot? SnapshotH5056(H5056ZoneHeatingDhwSystemResult? z)
{
    if (z is null) return null;
    return new H5056DiagnosticSnapshot(
        z.UsefulSpaceHeatingDemandKilowattHours.ToArray(),
        z.RecoverableDhwLossesKilowattHours.ToArray(),
        z.HeatingEnergyDemandKilowattHours.ToArray(),
        z.Ledger.HeatingEmissionLosses.ToArray(),
        z.Ledger.HeatingDistributionLosses.ToArray(),
        z.Ledger.HeatingStorageLosses.ToArray(),
        z.Ledger.HeatingGenerationLosses.ToArray(),
        z.CompleteHeatingEnergyDemandCalculated,
        z.ValidationCaseNumericallyAccepted,
        z.CoverageNote);
}

H5057OperatingPeriodSnapshot? SnapshotH5057Period(H5057ZoneOperatingPeriodResult? period)
{
    if (period is null) return null;
    return new H5057OperatingPeriodSnapshot(
        period.Months.Select(x => x.CalendarDays).ToArray(),
        period.Months.Select(x => x.UsageDays).ToArray(),
        period.Months.Select(x => x.HeatingDays).ToArray(),
        period.Months.Select(x => x.RltHeatingDays).ToArray(),
        period.Months.Select(x => x.RltCoolingDays).ToArray(),
        period.Months.Select(x => x.UsageDaysHeating).ToArray(),
        period.Months.Select(x => x.UsageDaysCooling).ToArray(),
        period.SourceInputsClosed,
        period.MappingState,
        period.SourceNote);
}

ValidationInputSnapshot SnapshotInputs(EawOrchestrationResult r)
{
    var n50 = r.EffectiveProject.AirTightnessDefinitions.Select(x => x.AirChangeRateAt50PascalPerHour).Distinct().ToArray();
    return new ValidationInputSnapshot(
        n50.Length == 1 ? n50[0] : null,
        r.EffectiveProject.RegulatoryContext.BuildingCategory.ToString(),
        r.EffectiveProject.VentilationDefinitions.SingleOrDefault()?.Mode.ToString());
}

string DescribeOutcome(EawOrchestrationResult r)
{
    var errors = r.Diagnostics
        .Where(x => x.Severity == IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error)
        .Select(x => $"{x.Code}:{x.Message}")
        .ToArray();
    var modules = r.ModuleStatuses.Values
        .OrderBy(x => x.Module.ToString(), StringComparer.Ordinal)
        .Select(x => $"{x.Module}={x.State}({x.Detail})")
        .ToArray();
    return $"stage={r.Stage}; exception={(r.Exception is null ? "none" : r.Exception.GetType().Name + ":" + r.Exception.Message)}; " +
        $"H5057Zones={r.H5057Rlt?.Zones.Count ?? -1}; H5057Transfers={r.H5057Rlt?.AirChangeTransfers.Count ?? -1}; " +
        $"monthlyDemandZones={r.MonthlyDemand?.Zones.Count ?? -1}; H5058Zones={r.H5058Cooling?.Zones.Count ?? -1}; " +
        $"errors=[{string.Join(" || ", errors)}]; modules=[{string.Join(" || ", modules)}]";
}

IEnumerable<(string Name, ClimateBasis Basis, H5057Target Target)> EnumerateH5057Targets(H5057Targets targets)
{
    yield return ("reference", ClimateBasis.Reference, targets.Reference);
    yield return ("site", ClimateBasis.Site, targets.Site);
}
IEnumerable<(string Name, ClimateBasis Basis, H5058Target Target)> EnumerateH5058Targets(H5058Targets targets)
{
    yield return ("reference", ClimateBasis.Reference, targets.Reference);
    yield return ("site", ClimateBasis.Site, targets.Site);
}

static double MaxFiniteDelta(string standard, int variant, string climate, string component, IReadOnlyList<double> actual, IReadOnlyList<double> expected)
{
    if (actual.Count != 12)
        throw new InvalidOperationException($"{standard} variant={variant} climate={climate} component={component}: production monthly count={actual.Count}, expected 12.");
    if (expected.Count != 12)
        throw new InvalidOperationException($"{standard} variant={variant} climate={climate} component={component}: oracle monthly count={expected.Count}, expected 12.");

    var max = 0.0;
    var maxMonth = 0;
    var maxActual = 0.0;
    var maxExpected = 0.0;
    for (var i = 0; i < 12; i++)
    {
        if (!double.IsFinite(actual[i]))
            throw new InvalidOperationException($"{standard} variant={variant} climate={climate} component={component} month={i + 1}: non-finite production value={FormatNumber(actual[i])}; oracle={FormatNumber(expected[i])}.");
        if (!double.IsFinite(expected[i]))
            throw new InvalidOperationException($"{standard} variant={variant} climate={climate} component={component} month={i + 1}: non-finite oracle value={FormatNumber(expected[i])}.");
        var delta = Math.Abs(actual[i] - expected[i]);
        if (delta > max)
        {
            max = delta;
            maxMonth = i + 1;
            maxActual = actual[i];
            maxExpected = expected[i];
        }
    }
    if (max > 0.011)
        Console.WriteLine($"NUMERICAL_DELTA | {standard} variant={variant} climate={climate} component={component} month={maxMonth} actual={maxActual:G17} expected={maxExpected:G17} absDelta={max:G17}");
    return max;
}

static double MaxFiniteDeltaDiagnostic(string standard, int variant, string climate, string component, IReadOnlyList<double> actual, IReadOnlyList<double> expected)
{
    if (actual.Count != 12 || expected.Count != 12)
        throw new InvalidOperationException($"{standard} variant={variant} climate={climate} component={component}: diagnostic vectors must both have 12 values.");
    var max = 0.0;
    var maxMonth = 0;
    var maxActual = 0.0;
    var maxExpected = 0.0;
    for (var i = 0; i < 12; i++)
    {
        if (!double.IsFinite(actual[i]) || !double.IsFinite(expected[i]))
            throw new InvalidOperationException($"{standard} variant={variant} climate={climate} component={component} month={i + 1}: non-finite diagnostic value.");
        var delta = Math.Abs(actual[i] - expected[i]);
        if (delta > max)
        {
            max = delta;
            maxMonth = i + 1;
            maxActual = actual[i];
            maxExpected = expected[i];
        }
    }
    Console.WriteLine($"DIAGNOSTIC_DELTA | {standard} variant={variant} climate={climate} component={component} month={maxMonth} actual={maxActual:G17} expected={maxExpected:G17} absDelta={max:G17} | NOT_USED_FOR_ACCEPTANCE");
    return max;
}

static string FormatNumber(double value) => double.IsNaN(value) ? "NaN" : double.IsPositiveInfinity(value) ? "+Infinity" : double.IsNegativeInfinity(value) ? "-Infinity" : value.ToString("G17", System.Globalization.CultureInfo.InvariantCulture);

void WriteResults(string targetPath, string fileName, string standard, IReadOnlyList<ValidationExecutionRow> rows)
{
    var output = new
    {
        schemaVersion = "1.0",
        release = "WP23_R7H6_E5D4B",
        standard,
        source = "compiled production At2025EawCalculationOrchestrator; validation targets used only after production execution",
        toleranceMonthlyAbsoluteKWh = 0.011,
        passedVariants = rows.Count(x => x.Status == "PASS"),
        totalVariants = rows.Count,
        allVariantsPassed = rows.All(x => x.Status == "PASS"),
        results = rows
    };
    var evidenceDir = Environment.GetEnvironmentVariable("E5D4B_EVIDENCE_DIR") ?? Path.GetDirectoryName(targetPath)!;
    Directory.CreateDirectory(evidenceDir);
    File.WriteAllText(Path.Combine(evidenceDir, fileName),
        JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true }));
}

JsonSerializerOptions JsonOptions() => new() { PropertyNameCaseInsensitive = true };
void Run(string name, Action action)
{
    try { action(); Console.WriteLine("PASS | " + name); }
    catch (Exception ex) { failed.Add("FAIL | " + name + ": " + ex.Message); Console.WriteLine("FAIL | " + name + ": " + ex.Message); }
}
string Find(string relative)
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null)
    {
        var p = Path.Combine(d.FullName, relative.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(p)) return p;
        d = d.Parent;
    }
    throw new FileNotFoundException(relative);
}

sealed record H5057Corpus(bool ValidationOnly, H5057Variant[] Variants);
sealed record H5057Variant(string Id, int Variant, bool InputIdentityClosed, H5057Targets Targets);
sealed record H5057Targets(H5057Target Reference, H5057Target Site);
sealed record H5057Target(double[] QhStar, double[] Qc, double[] QLFh, double[] QLFc, double[] QHrlt, double[] QCrlt, double[] QStrlt);
sealed record H5058Corpus(bool ValidationOnly, H5058Variant[] Variants);
sealed record H5058Variant(string Id, int Variant, bool InputIdentityClosed, string Identity, H5058Targets FinalTargets);
sealed record H5058Targets(H5058Target Reference, H5058Target Site);
sealed record H5058Target(double[] QKKM, double[] QRejection, double[] QStaticPump, double[] QRltPump, double[] QRoomFan, double[] QLFc, double[] QKEB);
sealed record ValidationExecutionRow(string Id, int Variant, string Status, ClimateExecutionRow[] Climates);
sealed record ClimateExecutionRow(
    string Climate,
    string Status,
    double? MaxMonthlyAbsoluteDeltaKWh,
    IReadOnlyDictionary<string,double> ComponentMaxDeltasKWh,
    string? Error,
    B8110DiagnosticSnapshot? B8110 = null,
    H5056DiagnosticSnapshot? H5056 = null,
    ValidationMappingSnapshot? ValidationMapping = null,
    ValidationInputSnapshot? ValidationInputs = null,
    H5057OperatingPeriodSnapshot? H5057OperatingPeriod = null)
{ public object? Evidence { get; init; } }
sealed record B8110DiagnosticSnapshot(
    double[] HeatTransferHeating,
    double[] HeatTransferCooling,
    double[] HeatGainsHeating,
    double[] HeatGainsCooling,
    double[] GainLossRatioHeating,
    double[] GainLossRatioCooling,
    double[] NumericalParameterHeating,
    double[] NumericalParameterCooling,
    double[] UtilizationFactorHeating,
    double[] UtilizationFactorCooling,
    double[] CoolingCorrectionFactor,
    double[] HeatingDemand,
    double[] CoolingDemand,
    string[] HeatingBranchByMonth,
    string[] CoolingBranchByMonth);
sealed record H5056DiagnosticSnapshot(
    double[] UsefulSpaceHeatingDemand,
    double[] RecoverableDhwLosses,
    double[] HeatingEnergyDemandCandidate,
    double[] HeatingEmissionLosses,
    double[] HeatingDistributionLosses,
    double[] HeatingStorageLosses,
    double[] HeatingGenerationLosses,
    bool CompleteHeatingEnergyDemandCalculated,
    bool H5056_2NumericallyAccepted,
    string CoverageNote);
sealed record ValidationMappingSnapshot(
    bool PublishedQhStarMapped,
    string PublishedQhStarMeaning,
    double RawB8110QhVsPublishedQhStarMaxDeltaKWh,
    double? H5056HeatingEnergyVsPublishedQhStarMaxDeltaKWh,
    bool AcceptanceBlocked);
sealed record H5057OperatingPeriodSnapshot(
    double[] CalendarDays,
    double[] UsageDays,
    double?[] HeatingDays,
    double?[] RltHeatingDays,
    double?[] RltCoolingDays,
    double?[] UsageDaysHeating,
    double?[] UsageDaysCooling,
    bool SourceInputsClosed,
    string MappingState,
    string SourceNote);
sealed record ValidationInputSnapshot(
    double? AirChangeRateAt50PascalPerHour,
    string BuildingCategory,
    string? VentilationMode);
sealed record Phase319H5058BranchSnapshot(
    string Id,
    int Variant,
    string Climate,
    string InputIdentity,
    string SystemKind,
    string ExecutionStatus,
    string? OrchestrationException,
    bool ResultSourceSurfaceClosed,
    bool ZoneSourceInputsClosed,
    string CoverageNote,
    Phase319H5058MonthlySnapshot Monthly,
    H5057OperatingPeriodSnapshot? H5057OperatingPeriod);
sealed record Phase319H5058MonthlySnapshot(
    double[] RawB8110Qh,
    double[] H5056HeatingEnergyCandidate,
    double[] Qc,
    double[] QLFh,
    double[] QLFc,
    double[] QHrlt,
    double[] QCrlt,
    double[] QStrlt,
    double[] GenerationInput,
    double[] QRejection,
    double[] QStaticPump,
    double[] QRltPump,
    double[] QRoomFan,
    double[] QKEB,
    double[] CoolingPeriodFraction,
    double[] CoolingDays);

sealed record Phase320H5058BranchSnapshot(
    string Id,
    int Variant,
    string Climate,
    string InputIdentity,
    string SystemKind,
    string ExecutionStatus,
    string? OrchestrationException,
    bool Eq1To18SourceInputsClosed,
    string InterpretationProfile,
    string SourceNote,
    string[] DiagnosticCodes,
    Phase320H5058MonthlySnapshot Monthly);
sealed record Phase320H5058MonthlySnapshot(
    double[] RawQc,
    double[] RecoverableDhwGains,
    double[] RawCoolingGains,
    double[] ModifiedCoolingGains,
    double[] CoolingLosses,
    double[] CoolingNumericalParameter,
    double[] CoolingPeriodFraction,
    double[] CoolingDays,
    double[] CorrectedQc,
    double[] QCrltAtSite,
    double[] QCrltRoom,
    double[] QARltAir,
    double[] QVRltAir,
    double[] QCrltGes,
    double[] QCkon,
    double[] UnallocatedCorrectedQc,
    double[] QARltWater,
    double[] QVRltWater,
    double[] QSRlt,
    double[] QCStarRlt,
    double[] QAKon,
    double[] QVKon,
    double[] QSKon,
    double[] QCStarKon,
    double[] QCStarBer,
    double[] GenerationInput,
    double[] QRejection,
    double[] QStaticPump,
    double[] QRltPump,
    double[] QRoomFan,
    double[] QLFc,
    double[] QKEB);

sealed record Phase322H5058BranchSnapshot(
    string Id,
    int Variant,
    string Climate,
    string InputIdentity,
    string SystemKind,
    string ExecutionStatus,
    string? OrchestrationException,
    bool Eq1To18SourceInputsClosed,
    bool Eq19To25SourceInputsClosed,
    bool Eq26To31SourceInputsClosed,
    string InterpretationProfile,
    string SourceNote,
    string HeatRejectionKind,
    string HeatRejectionEquationMode,
    double SpecificHeatRejectionElectricityRatio,
    double[] MonthlyCoolingOperatingHours,
    double AnnualCoolingOperatingHours,
    double TotalNominalHeatRejectionCapacityKilowatts,
    double AnnualHeatRejectionElectricity,
    double[] MonthlyHeatRejectionElectricity,
    string RoomFanKind,
    double RoomFanSpecificEnergyRatio,
    double DailyRltOperatingHours,
    double[] MonthlyUsageDays,
    double[] MonthlyRoomFanElectricity,
    double AnnualRoomFanElectricity,
    Phase322HeatRejectionMachineSnapshot[] HeatRejectionMachines,
    double[] MonthlyGeneratorUsefulCooling,
    double[] MonthlyGenerationFinalEnergy,
    double[] QStaticPump,
    double[] QRltPump,
    double[] QLFc,
    double[] QKEB,
    string[] DiagnosticCodes);
sealed record Phase322HeatRejectionMachineSnapshot(
    string Id,
    string SystemKind,
    double NominalCoolingCapacityKilowatts,
    double? EnergyEfficiencyRatio,
    double? AbsorptionThermalRatio,
    double NominalHeatRejectionCapacityKilowatts,
    double HeatRejectionPartLoadFactor,
    double AnnualHeatRejectionElectricity,
    string CapacitySource,
    string PartLoadSource);


sealed record Phase324H5058BranchSnapshot(
    string Id,int Variant,string Climate,string InputIdentity,string SystemKind,string CoolingExecutionProfileId,string ZoneExecutionProfileId,string ExecutionStatus,string? OrchestrationException,
    bool Eq1To18SourceInputsClosed,bool Eq19To25SourceInputsClosed,bool Eq26To31SourceInputsClosed,bool Eq32To60SourceInputsClosed,bool Eq61To64SourceInputsClosed,
    bool ZoneSourceInputsClosed,bool CoolingSourceSurfaceClosed,string InterpretationProfile,string SourceNote,double ConditionedGrossFloorAreaSquareMetres,
    double[] QCompression,double[] QAbsorption,double[] QRejection,double[] QRltPump,double[] QStaticPump,double[] QRoomFan,double[] QLFc,double[] QDistrictCooling,double[] QKEB,double[] QNonNormativeAuxiliaryExcluded,
    double AnnualCompression,double AnnualAbsorption,double AnnualRejection,double AnnualRltPump,double AnnualStaticPump,double AnnualRoomFan,double AnnualLFc,double AnnualDistrictCooling,
    double AnnualQKEB,double KEBBGF,double AnnualQKTEB,double KTEBBGF,double[] MonthlyGenerationFinalEnergy,double[] ZoneCoolingFinalEnergy,string[] DiagnosticCodes);

sealed record Phase323H5058BranchSnapshot(string Id,int Variant,string Climate,string InputIdentity,string SystemKind,string ExecutionStatus,string? OrchestrationException,bool Eq1To18SourceInputsClosed,bool Eq19To25SourceInputsClosed,bool Eq26To31SourceInputsClosed,bool Eq32To60SourceInputsClosed,string InterpretationProfile,string SourceNote,Phase323PumpCircuitSnapshot StaticCircuit,Phase323PumpCircuitSnapshot RltCircuit,double AnnualStaticPumpElectricity,double AnnualRltPumpElectricity,double[] MonthlyGeneratorUsefulCooling,double[] MonthlyGenerationFinalEnergy,double[] MonthlyHeatRejectionElectricity,double[] MonthlyRoomFanElectricity,double[] QStaticPump,double[] QRltPump,double[] QLFc,double[] QKEB,string[] DiagnosticCodes);
sealed record Phase323PumpCircuitSnapshot(string CircuitKind,bool Enabled,double NominalMachineCapacityKilowatts,double DesignCoolingCapacityKilowatts,double TemperatureSpreadKelvin,double DesignVolumeFlowCubicMetresPerSecond,double DesignPressurePascal,double ConditionedFloorAreaSquareMetres,double GeneratorHeatExchangerPressureDropKilopascal,double ControlValvePressureDropKilopascal,double ConsumerHeatExchangerPressureDropKilopascal,double HydraulicPowerKilowatts,double HydraulicBalancingFactor,double PumpEfficiencyFactor,bool UsedDeclaredNominalElectricalPower,double? DeclaredNominalElectricalPowerKilowatts,double PumpAdaptationFactor,double BuildingFactor,double ControlCoefficient1,double ControlCoefficient2,double[] MonthlyOperatingHours,double[] MonthlyGeneratorUsefulCooling,double[] MonthlyLoadFactor,double[] MonthlyDistributionEffortFactor,double[] MonthlyHydraulicEnergy,double[] MonthlyPumpElectricity,double AnnualPumpElectricity,bool SourceInputsClosed,string SourceNote);

sealed record Phase321H5058BranchSnapshot(
    string Id,
    int Variant,
    string Climate,
    string InputIdentity,
    string SystemKind,
    string ExecutionStatus,
    string? OrchestrationException,
    bool Eq1To18SourceInputsClosed,
    bool Eq19To25SourceInputsClosed,
    string InterpretationProfile,
    string SourceNote,
    double AnnualRltGeneratorUsefulCooling,
    double AnnualStaticGeneratorUsefulCooling,
    double AnnualTotalGeneratorUsefulCooling,
    double AnnualGenerationFinalEnergy,
    Phase321MachineSnapshot[] Machines,
    double[] MonthlyGeneratorUsefulCooling,
    double[] MonthlyGenerationFinalEnergy,
    double[] QRejection,
    double[] QStaticPump,
    double[] QRltPump,
    double[] QRoomFan,
    double[] QLFc,
    double[] QKEB,
    string[] DiagnosticCodes);
sealed record Phase321MachineSnapshot(
    string Id,
    string SystemKind,
    double NominalCoolingCapacityKilowatts,
    double NominalCapacityAllocationFraction,
    double AnnualAllocatedGeneratorUsefulCooling,
    double? EnergyEfficiencyRatio,
    double? AbsorptionThermalRatio,
    double PartLoadFactor,
    double? HeatRejectionPartLoadFactor,
    double AnnualFinalEnergy,
    string NominalCoefficientSource,
    string PartLoadSource,
    double[] MonthlyAllocatedGeneratorUsefulCooling,
    double[] MonthlyFinalEnergy);


