using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Iso52016;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.En16798;

// P3 native smoke gate. Full resolved-model/geometry and Windows Rhino acceptance
// require separate integration validation; these tests deliberately do not claim it.
var count = 0;
static void Check(bool condition, string message)
{
    if (!condition) throw new Exception("P3 MONTHLY TEST FAIL: " + message);
}
var monthly = Enumerable.Range(1, 12)
    .Select(m => new Sia2024CanonicalOperatingMonth(m, 720, 200, 20, 26,
        40, 20, 10, 80, 5, 1000, 30, 180_000)).ToArray();
var operating = new Sia2024CanonicalMonthlyOperatingInputs("ZONE-A", "SIA2024-Test", monthly, "UNIT_TEST");
Check(operating.Months.Count == 12, "twelve months"); count++;
Check(operating.Months.Select(x=>x.Month).SequenceEqual(Enumerable.Range(1,12)), "chronological months"); count++;
Check(Math.Abs(operating.Months[0].SensibleGainsKWh-70) < 1e-10,
    "process electricity must not be counted as zone sensible gains"); count++;
Check(Math.Abs(operating.Months.Sum(x=>x.ProcessElectricityKWh)-960) < 1e-10,
    "process electricity remains separate in source contract"); count++;
Check(operating.Months.All(x=>x.DurationHours>0), "positive monthly time basis"); count++;
var a = Iso52016MonthlyBalanceKernel.NumericalParameter(1,40,15);
Check(a>1, "positive numerical parameter"); count++;
var heating = Iso52016MonthlyBalanceKernel.CalculateHeating(600,200,200d/600,a);
Check(heating.NeedKilowattHours>=0 && heating.NeedKilowattHours<600,
    "monthly gain utilization reduces heating demand"); count++;
var cooling = Iso52016MonthlyBalanceKernel.CalculateCoolingUnadjusted(200,600,600d/200,a);
Check(cooling.UnadjustedNeedKilowattHours>=0,
    "monthly unadjusted cooling demand nonnegative"); count++;
Check(Sia2024CanonicalMonthlyThermalSolver.ProfileId.Contains("MONTHLY",StringComparison.Ordinal),
    "P3 monthly solver declares its method"); count++;
// HF4: admit only explicitly adiabatic interior/party boundaries, never an
// unresolved temperature or a different thermal treatment.
bool MonthlyZero(BoundaryConditionKind kind,ThermalBoundaryTreatment treatment)=>
    Sia2024CanonicalMonthlyThermalSolver.IsAdiabaticMonthlyBoundary(kind,treatment);
Check(MonthlyZero(BoundaryConditionKind.InteriorUnmodelledSpace,ThermalBoundaryTreatment.Adiabatic),"HF4 internal junction is zero-normal-flux");count++;
Check(MonthlyZero(BoundaryConditionKind.AdjacentBuilding,ThermalBoundaryTreatment.Adiabatic),"HF4 explicit adiabatic adjacent building");count++;
foreach(var condition in new[]{BoundaryConditionKind.Unresolved,BoundaryConditionKind.Outdoors,BoundaryConditionKind.Ground,BoundaryConditionKind.AdjacentZone})
{Check(!MonthlyZero(condition,ThermalBoundaryTreatment.Adiabatic),"HF4 reject unrelated adiabatic shortcut: "+condition);count++;}
Check(!MonthlyZero(BoundaryConditionKind.InteriorUnmodelledSpace,ThermalBoundaryTreatment.Unresolved),"HF4 unowned internal temperature still held");count++;
Check(!MonthlyZero(BoundaryConditionKind.AdjacentBuilding,ThermalBoundaryTreatment.External),"HF4 adjacent building without explicit adiabatic treatment still held");count++;
// P3 Hotfix 3: window shading is resolved from source-owned monthly factors, not silently Fs=1.
var geometry = new EawWindowFixedShadingGeometry("FIN-A", "SideFin", "LEFT", 0.4d,
    0.1d, null, null, null, null, "PARAMETRIC_TEST");
var geometricOverride = new EawWindowEnvelopeOverride("WINDOW-TEST")
{
    FixedShadingGeometry = new[] { geometry }
};
var resolvedFactors = new Dictionary<string, (double HeatingFactor, double CoolingFactor)>(StringComparer.Ordinal)
{
    ["WINDOW-TEST"] = (0.75d, 0.52d)
};
var shaded = Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyFixedShading(
    "WINDOW-TEST", geometricOverride, resolvedFactors);
Check(shaded.HeatingFactor == 0.75d && shaded.CoolingFactor == 0.52d,
    "source-owned monthly shading factors must not be overwritten by Fs=1"); count++;
var missingFactorsHeld=false;
try { _=Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyFixedShading("WINDOW-TEST",geometricOverride,null); }
catch(InvalidOperationException e) { missingFactorsHeld=e.Message.Contains("P3-MONTHLY-HOLD",StringComparison.Ordinal); }
Check(missingFactorsHeld, "geometry without monthly factor resolution must fail closed"); count++;
var activeOverride=geometricOverride with { ActivatedSolarEnergyTransmittance=0.1d, SolarProtectionHourlyControl="IRRADIANCE" };
var activeHeld=false;
try { _=Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyCoolingSolarTransmittance("WINDOW-TEST",activeOverride,0.6d); }
catch(InvalidOperationException e) { activeHeld=e.Message.Contains("P3-MONTHLY-HOLD",StringComparison.Ordinal); }
Check(activeHeld, "hourly solar protection without authored monthly control must remain HOLD"); count++;
var manualOverride = new EawWindowEnvelopeOverride("WINDOW-MANUAL",FixedShadingFactorHeating:0.8d,FixedShadingFactorCooling:0.55d);
var manual = Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyFixedShading("WINDOW-MANUAL",manualOverride,null);
Check(manual.HeatingFactor==0.8d && manual.CoolingFactor==0.55d,
    "declared fixed monthly shading pair must be retained"); count++;
var invalidHeld=false;
try { _=Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyFixedShading(
    "WINDOW-TEST",geometricOverride,
    new Dictionary<string,(double HeatingFactor,double CoolingFactor)> {{"WINDOW-TEST",(1.1d,0.5d)}}); }
catch(InvalidOperationException e) { invalidHeld=e.Message.Contains("P3-MONTHLY-HOLD",StringComparison.Ordinal); }
Check(invalidHeld,"out-of-range monthly shading factors must fail closed"); count++;


// P3 Hotfix 4: independent movable-shading monthly activation follows the existing
// B 8110 Table 18 source rather than averaging hourly control outputs.
var automaticOverride=activeOverride with { SolarProtectionControl="AUTOMATIC" };
var automaticG=Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyCoolingSolarTransmittance(
    "WINDOW-TEST",automaticOverride,0.6d);
Check(Math.Abs(automaticG-(0.2d))<1e-12,
    "AUTOMATIC Table 18 activation 0.80, g=0.6, gTot=0.1 => gEffective=0.2"); count++;
var manualProtection=activeOverride with { SolarProtectionControl="MANUAL" };
var manualG=Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyCoolingSolarTransmittance(
    "WINDOW-TEST",manualProtection,0.6d);
Check(Math.Abs(manualG-(0.475d))<1e-12,
    "MANUAL Table 18 activation 0.25, g=0.6, gTot=0.1 => gEffective=0.475"); count++;
var noneProtection=activeOverride with { SolarProtectionControl="NONE" };
var noneG=Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyCoolingSolarTransmittance(
    "WINDOW-TEST",noneProtection,0.6d);
Check(Math.Abs(noneG-0.6d)<1e-12,"NONE control preserves unshaded g"); count++;
var fixedStill= Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyFixedShading(
    "WINDOW-TEST",automaticOverride,resolvedFactors);
Check(fixedStill.HeatingFactor==0.75d && fixedStill.CoolingFactor==0.52d,
    "fixed shading remains independent of movable-protection control"); count++;
Check(Math.Abs(automaticG*fixedStill.CoolingFactor-0.104d)<1e-12,
    "cooling collector combines movable activated g and fixed Fs,c exactly once"); count++;
var hourlyOff=automaticOverride with { SolarProtectionHourlyControl="OFF" };
Check(Math.Abs(Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyCoolingSolarTransmittance(
    "WINDOW-TEST",hourlyOff,0.6d)-automaticG)<1e-12,
    "MONTHLY control is independent of the separate hourly-controller toggle"); count++;
var undefinedControlHeld=false;
try { _=Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyCoolingSolarTransmittance(
    "WINDOW-TEST",automaticOverride with { SolarProtectionControl="UNKNOWN" },0.6d); }
catch(InvalidOperationException e) { undefinedControlHeld=e.Message.Contains("P3-MONTHLY-HOLD",StringComparison.Ordinal); }
Check(undefinedControlHeld,"unrecognised monthly control must HOLD"); count++;
var invalidActiveHeld=false;
try { _=Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyCoolingSolarTransmittance(
    "WINDOW-TEST",automaticOverride with { ActivatedSolarEnergyTransmittance=0.8d },0.6d); }
catch(InvalidOperationException e) { invalidActiveHeld=e.Message.Contains("P3-MONTHLY-HOLD",StringComparison.Ordinal); }
Check(invalidActiveHeld,"activated gTot cannot exceed unshaded g"); count++;
var missingGTotHeld=false;
try { _=Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyCoolingSolarTransmittance(
    "WINDOW-TEST",automaticOverride with { ActivatedSolarEnergyTransmittance=null },0.6d); }
catch(InvalidOperationException e) { missingGTotHeld=e.Message.Contains("P3-MONTHLY-HOLD",StringComparison.Ordinal); }
Check(missingGTotHeld,"active monthly protection without active gTot must HOLD"); count++;
Check(Sia2024CanonicalMonthlyThermalSolver.ResolveMonthlyCoolingSolarTransmittance(
    "WINDOW-TEST",null,0.6d)==0.6d,"absent movable protection preserves glazing g"); count++;

// R7G R2: a calendar-independent week gives exactly 365 nominal days / 8760 hours;
// the schedule resolver's new explicit hour evaluation is numerically identical to
// the pre-existing EPW-bound resolver for the same explicitly selected day type/hour.
var weightedDays=Enumerable.Range(1,12).Sum(m=>
    Sia2024CanonicalMonthlyOperatingAdapter.StationaryWeekDays(m).WeekdayDays+
    Sia2024CanonicalMonthlyOperatingAdapter.StationaryWeekDays(m).WeekendDays);
Check(Math.Abs(weightedDays-365d)<1e-9,"R7G R2 stationary-week nominal year has 365 days"); count++;
Check(Math.Abs(weightedDays*24d-8760d)<1e-9,"R7G R2 calendar weights cover all 8760 nominal hours");count++;
var sixDays=Sia2024CanonicalMonthlyOperatingAdapter.StationaryWeekDays(1,6d);
Check(Math.Abs(sixDays.WeekdayDays-31d*6d/7d)<1e-12 && Math.Abs(sixDays.WeekendDays-31d/7d)<1e-12,"R7G R2 honors source six-day operating week");count++;
var office=En16798Schedules.Get("office_landscaped");
var officeDate=new DateOnly(2025,3,3); // verified Monday in the Gregorian calendar.
var sample=new EpbWeatherSample(new DateTimeOffset(2025,3,3,8,0,0,TimeSpan.Zero),10d,null,null,null,null,null);
var fromSample=EawHourlyOperatingProfileResolver.MaterializeHour(office,sample,EpbWeatherTimestampMeaning.IntervalStart);
var fromCalendar=EawHourlyOperatingProfileResolver.MaterializeCalendarHour(office,officeDate,EpbOperationalDayType.Weekday,9);
Check(Math.Abs(fromSample.OccupancyFactor-fromCalendar.OccupancyFactor)<1e-12,"R7G R2 source occupancy parity with EPW-bound schedule");count++;
Check(Math.Abs(fromSample.LightingFactor-fromCalendar.LightingFactor)<1e-12,"R7G R2 source lighting parity with EPW-bound schedule");count++;
Check(fromSample.MinOperativeTemperatureC==fromCalendar.MinOperativeTemperatureC,"R7G R2 source heating criterion parity");count++;
bool invalidCalendarMonth=false;
try { _=Sia2024CanonicalMonthlyOperatingAdapter.StationaryWeekDays(13); }
catch(ArgumentOutOfRangeException) { invalidCalendarMonth=true; }
Check(invalidCalendarMonth,"R7G R2 invalid month fails closed");count++;

Console.WriteLine($"P3-NATIVE-MONTHLY-SMOKE: {count}/{count} PASS (source-input contract and ISO monthly kernel only)");
