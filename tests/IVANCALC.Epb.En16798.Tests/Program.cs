using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.En16798;

var pass = 0;
void Ok(bool c, string n) { if (!c) throw new Exception("FAIL " + n); pass++; }
void Near(double a, double b, double t, string n) { if (double.IsNaN(a) || Math.Abs(a-b) > t) throw new Exception($"FAIL {n}: {a:R} vs {b:R}"); pass++; }
void Throws<T>(Action a, string n) where T:Exception { try { a(); throw new Exception("FAIL no throw " + n); } catch (T) { pass++; } }

Ok(En16798Standard.Descriptor.Modules.Single().ToString() == "M1-6", "M1-6 owner");
Ok(En16798NormativeCoverage.EquationProcedureCount == 11, "11 equation/procedure surfaces");
Ok(En16798NormativeCoverage.TableProfileSurfaceCount == 57, "57 table/profile surfaces");
Ok(En16798NormativeCoverage.Items.Any(x => x.Status == En16798CoverageStatus.NationalTemplateExternalChoice), "Annex A external choice");
Ok(En16798Standard.SourceIssueAnnexCXlsmOfficeSingle == "EN16798-SRC-001", "source issue id");

Near(En16798Equations.PerceivedAirQualityTotalVentilationLps(1, 7, 10, .7), 14, 1e-12, "Formula 1");
Near(En16798Equations.SubstanceDilutionVentilationM3s(100, 200, 100, 1), 1, 1e-12, "Formula 2");
Throws<InvalidOperationException>(() => En16798Equations.SubstanceDilutionVentilationM3s(100, 100, 100, 1), "Formula2 concentration difference");
Throws<ArgumentOutOfRangeException>(() => En16798Equations.PerceivedAirQualityTotalVentilationLps(-1, 7, 10, .7), "Formula1 negative");

Near(En16798Equations.RunningMeanOutdoorTemperatureC(new[]{20d,18d,16d}, .8), .2*(20+.8*18+.64*16), 1e-12, "B1");
Near(En16798Equations.ApproximateRunningMean7DayC(20,19,18,17,16,15,14), (20+.8*19+.6*18+.5*17+.4*16+.3*15+.2*14)/3.8, 1e-12, "B2");
Near(En16798Equations.OptimalOperativeTemperatureC(20), 25.4, 1e-12, "B3");
var adaptive = En16798Equations.AdaptiveTemperatureLimits(20, EpbIndoorEnvironmentCategory.II);
Near(adaptive.LowerOperativeTemperatureC!.Value, 21.4, 1e-12, "adaptive catII lower");
Near(adaptive.UpperOperativeTemperatureC!.Value, 28.4, 1e-12, "adaptive catII upper");
Ok(En16798Equations.AdaptiveTemperatureLimits(10, EpbIndoorEnvironmentCategory.II).Applicability == En16798AdaptiveApplicabilityStatus.OutsideRunningMeanRange, "adaptive strict lower applicability");
Throws<InvalidOperationException>(() => En16798Equations.AdaptiveTemperatureLimits(20, EpbIndoorEnvironmentCategory.IV), "adaptive category IV unavailable");
Near(En16798Equations.PredefinedDesignVentilationLps(2,7,20,.8), 16, 1e-12, "higher person area procedure");
Near(En16798Equations.ResidentialExtractAirflowByCategoryLps(20,1.4),28,1e-12,"extract multiplier procedure");

Ok(En16798Tables.IeqCategories[EpbIndoorEnvironmentCategory.II].PpdLimitPercent == 10, "B1 PPD");
Near(En16798Tables.GetDesignTemperature(En16798BuildingSpaceType.OfficeOrSimilar,EpbIndoorEnvironmentCategory.II).HeatingMinimumC,20,0,"B2 office heat");
Near(En16798Tables.GetDesignTemperature(En16798BuildingSpaceType.OfficeOrSimilar,EpbIndoorEnvironmentCategory.II).CoolingMaximumC!.Value,26,0,"B2 office cool");
Near(En16798Tables.LocalDiscomfort[EpbIndoorEnvironmentCategory.III].WarmWallLimitK,35,0,"B3 warm wall");
Near(En16798Tables.IncreasedAirSpeedTemperatureCorrectionC[.9],1.8,0,"B4 speed correction");
var htr=En16798Tables.GetHourlyTemperatureRange(En16798BuildingSpaceType.OfficeOrSimilar,EpbIndoorEnvironmentCategory.II);
Near(htr.HeatingRange.MinimumC,20,0,"B5 heat min"); Near(htr.HeatingRange.MaximumC,24,0,"B5 heat max"); Near(htr.CoolingRange!.Value.MaximumC,26,0,"B5 cool max");
Near(En16798Tables.PersonVentilation[EpbIndoorEnvironmentCategory.I].AirflowPerPersonLpsPerson,10,0,"B6");
Near(En16798Tables.GetBuildingEmissionVentilation(EpbIndoorEnvironmentCategory.II,EpbBuildingPollutionClass.LowPollutingLpb2),.7,0,"B7");
foreach(var pair in new[]{(EpbIndoorEnvironmentCategory.I,20d),(EpbIndoorEnvironmentCategory.II,14d),(EpbIndoorEnvironmentCategory.III,8d),(EpbIndoorEnvironmentCategory.IV,5.5d)})
    Near(En16798Tables.SingleOfficeExample[pair.Item1].TotalLps,pair.Item2,0,"B8 office "+pair.Item1);
Near(En16798Tables.NonResidentialCo2[EpbIndoorEnvironmentCategory.II].DeltaCo2AboveOutdoorPpm,800,0,"B9");
Near(En16798Tables.PredefinedOfficeVentilation[EpbIndoorEnvironmentCategory.II].LpsM2,1.4,0,"B10");
Near(En16798Tables.ResidentialSupplyVentilation[EpbIndoorEnvironmentCategory.III].TotalVentilationAch,.5,0,"B11");
Near(En16798Tables.ResidentialCo2[EpbIndoorEnvironmentCategory.II].BedroomDeltaCo2AboveOutdoorPpm!.Value,550,0,"B12");
Near(En16798Tables.GetResidentialExtractBaseRate(3,En16798ResidentialExtractRoomType.BathroomOrShower),15,0,"B13");
Near(En16798Tables.ResidentialExtractCategoryMultiplier[EpbIndoorEnvironmentCategory.IV],.5,0,"B14");
Near(En16798Tables.ResidentialExtractOpeningAreaCm2PerRoom,100,0,"B15 extract opening");
Near(En16798Tables.ResidentialSupplyOpeningAreaCm2PerRoom,60,0,"B15 supply opening");
Near(En16798Tables.Humidity[EpbIndoorEnvironmentCategory.II].DehumidificationRelativeHumidityPercent,60,0,"B16 dehumidification");
Near(En16798Tables.Humidity[EpbIndoorEnvironmentCategory.II].HumidificationRelativeHumidityPercent,25,0,"B16 humidification");
Near(En16798Tables.Humidity[EpbIndoorEnvironmentCategory.II].AbsoluteHumidityLimitGKg,12,0,"B16 abs humidity");
Near(En16798Tables.LowEmissionCriteria["formaldehyde"].VeryLowEmittingLimitUgM3!.Value,30,0,"B17");
Near(En16798Tables.Lighting["educational_classrooms"].MaintainedIlluminanceLux,500,0,"B18");
Ok(En16798Tables.DaylightAvailabilityThresholds.Count==4,"B19 rows");
Near(En16798Tables.IndoorSystemNoise["offices|small_offices"].CategoryIIDbA,35,0,"B20");
Ok(En16798Tables.IndoorSystemNoise.Count==24,"B20 count");
Ok(En16798Tables.PollutantGuidelines.Count==13,"B21 count");
Ok(En16798Tables.PollutantGuidelines["benzene"].NoSafeIndoorLevel,"B21 no-safe-level");
Near(En16798Tables.PollutantGuidelines["pm_2_5"].OutdoorLimits["annual_mean_ug_m3"],10,0,"B21 PM2.5");

Ok(En16798Schedules.Profiles.Count==10,"10 Annex C profiles");
Ok(En16798Schedules.ProfileIds.Contains("office_single"),"office single profile");
var school=En16798Schedules.Get("school_classroom");
Near(school.OperationStartHour,8,0,"school start"); Near(school.MinimumVentilationRateLpsM2!.Value,3.8,0,"school vent");
Ok(school.LightingGainWm2 is null,"missing lighting stays missing");
Near(En16798Schedules.Factor("office_landscaped",EpbOperationalDayType.Weekday,"OCCUPANTS",9),.6,0,"office landscaped h9");
Near(En16798Schedules.Factor("restaurant",EpbOperationalDayType.Weekday,"LIGHTING",24),.3,0,"restaurant h24");
Near(En16798Schedules.Factor("residential_apartment",EpbOperationalDayType.Weekend,"OCCUPANTS",14),.8,0,"apartment weekend h14");
foreach(var p in En16798Schedules.Profiles.Values){Ok(p.Weekday.Occupants.Count==24&&p.Weekend.Lighting.Count==24,"24h "+p.Id);}
Near(En16798Schedules.AnnualOperationHoursFromDaysPerWeek(11,5),11*5*365d/7d,1e-12,"annual operation hours");
Throws<InvalidOperationException>(()=>En16798Schedules.Get("office_single").Select(EpbOperationalDayType.Holiday),"holiday requires calendar override");
var state=En16798Schedules.MaterializeHour("school_classroom",new DateOnly(2026,8,20),9);
Near(state.OccupantsDryGainWm2!.Value,13.8*.6,1e-12,"materialized dry gain"); Ok(state.LightingGainWm2 is null,"materialized missing lighting stays null");

var req=En16798Calculator.CalculatePerceivedAirQualityRequirement(EpbIndoorEnvironmentCategory.II,EpbBuildingPollutionClass.LowPollutingLpb2,1,10);
Near(req.DesignOutdoorAirflowLps,14,0,"calculator B8 formula"); Ok(!req.IsActualAirflow,"requirement is not actual airflow");
var health=En16798Calculator.CalculatePerceivedAirQualityRequirement(EpbIndoorEnvironmentCategory.IV,EpbBuildingPollutionClass.VeryLowPollutingLpb1,1,0);
Near(health.DesignOutdoorAirflowLps,4,0,"4 lps person health floor");
var m2=En16798Calculator.CalculateSubstanceDilutionRequirement(100,200,100,1); Near(m2.DesignOutdoorAirflowLps,1000,1e-12,"method2 lps conversion");
var m3=En16798Calculator.CalculatePredefinedOfficeRequirement(EpbIndoorEnvironmentCategory.II,1,10); Near(m3.DesignOutdoorAirflowLps,14,0,"method3 office");
Near(En16798Calculator.CalculateResidentialExtractRequirementLps(EpbIndoorEnvironmentCategory.I,1,En16798ResidentialExtractRoomType.Kitchen),28,0,"residential extract cat I");

var cond=En16798Calculator.BuildAnnexBDefaultConditions("office_single",EpbIndoorEnvironmentCategory.II,En16798BuildingSpaceType.OfficeOrSimilar,EpbThermalConditioningMode.MechanicallyHeatedAndCooled,EpbVentilationRequirementMethod.PerceivedAirQualityMethod1,EpbBuildingPollutionClass.LowPollutingLpb2,10,1);
Near(cond.DesignTemperature!.HeatingMinimumC,20,0,"conditions design heat"); Near(cond.HourlyTemperature!.HeatingRange.MaximumC,24,0,"conditions hourly heat max");
Near(cond.VentilationRequirement!.DesignOutdoorAirflowLps,14,0,"conditions ventilation"); Ok(cond.Diagnostics.Any(x=>x.Contains("informative defaults",StringComparison.OrdinalIgnoreCase)),"informative diagnostic");
Ok(En16798Reporting.Report(cond).Contains("Actual airflow: NOT CALCULATED",StringComparison.Ordinal),"report requirement/actual separation");
Throws<InvalidOperationException>(()=>En16798Calculator.BuildAnnexBDefaultConditions("office_single",EpbIndoorEnvironmentCategory.II,En16798BuildingSpaceType.OfficeOrSimilar,EpbThermalConditioningMode.MechanicallyHeatedAndCooled,EpbVentilationRequirementMethod.SubstanceDilutionMethod2,EpbBuildingPollutionClass.LowPollutingLpb2,10,1),"method2 explicit inputs required");

var national=En16798NationalChoiceDataSheet.Empty("AT-project",En16798Standard.Source("Annex A",evidence:EpbSourceEvidenceStatus.NationalTemplate));
Ok(national.NumericValues.Count==0,"Annex A not silently populated");
Ok(En16798Standard.AnnexB("Table B.2").EvidenceStatus==EpbSourceEvidenceStatus.InformativeDefault,"Annex B provenance");

Console.WriteLine($"EN 16798-1 M1-6 TESTS PASS: {pass} checks");
