using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Serialization;

var failures = new List<string>();
Run("Equation 66 glazing area", () => Nearly(Calculate(Project()).Result!.TransparentElements.Single().GlazingAreaSquareMetres, 7.0));
Run("Residential equations 69 and 70", () =>
{
    var r = Calculate(Project()).Result!.TransparentElements.Single();
    Nearly(r.CollectorAreaHeatingSquareMetres, 7.0 * 1.0 * 0.6 * 0.882);
    Nearly(r.SolarGainsHeating.January, 100.0 * r.CollectorAreaHeatingSquareMetres);
    Nearly(r.SolarGainsCooling.AnnualSum, 0.0);
});
Run("Non-residential equations 72 to 75", () =>
{
    var p = NonResidential(Project(), ShadingControlMode.NormativeAutomatic, 0.15);
    var r = Calculate(p).Result!.TransparentElements.Single();
    Nearly(r.ShadingActivationFractionCooling.January, 0.8);
    Nearly(r.EffectiveSolarEnergyTransmittanceCooling.January, 0.15 * 0.8 + 0.6 * 0.2);
    Nearly(r.SolarGainsCooling.January, 100.0 * r.CollectorAreaCoolingSquareMetres.January);
});
Run("Table 18 precautionary manual", () =>
{
    var p = NonResidential(Project(), ShadingControlMode.NormativePrecautionaryManual, 0.15);
    Nearly(Calculate(p).Result!.TransparentElements.Single().ShadingActivationFractionCooling.January, 0.5);
});
Run("Table 18 reactive manual", () =>
{
    var p = NonResidential(Project(), ShadingControlMode.NormativeReactiveManual, 0.15);
    Nearly(Calculate(p).Result!.TransparentElements.Single().ShadingActivationFractionCooling.January, 0.25);
});
Run("User-defined monthly activation", () =>
{
    var p = NonResidential(Project(), ShadingControlMode.UserDefinedSchedule, 0.15, new MonthlyValues<DimensionlessFraction>(new[]{0.2,0.3,0.4,0.5,0.6,0.7,0.8,0.9,1.0,0.0,0.1,0.2}));
    Nearly(Calculate(p).Result!.TransparentElements.Single().ShadingActivationFractionCooling.January, 0.2);
});
Run("Detailed Table 12 exact south node", () =>
{
    var p=Project(); var id=p.TransparentElements.Single().Id;
    var opt=new SolarHeatGainCalculationOptions(PermanentShadingFactorMethod.DetailedTables12To14,true,true,true);
    var r=Calculate(p,new[]{new DetailedPermanentShadingInput(id,40.0,0.0,0.0,"test")},options:opt).Result!.TransparentElements.Single();
    Nearly(r.PermanentShadingFactorHeating,0.40);
    Nearly(r.PermanentShadingFactorCooling,0.76);
});
Run("Detailed linear orientation interpolation", () =>
{
    var p=Project() with { TransparentElements=new[]{Project().TransparentElements.Single() with { AzimuthDegrees=135.0 }} };
    var id=p.TransparentElements.Single().Id;
    var opt=new SolarHeatGainCalculationOptions(PermanentShadingFactorMethod.DetailedTables12To14,true,true,true);
    var r=Calculate(p,new[]{new DetailedPermanentShadingInput(id,40.0,0.0,0.0,"test")},options:opt).Result!.TransparentElements.Single();
    Nearly(r.PermanentShadingFactorHeating,(0.40+0.50)/2.0);
});
Run("Overhang threshold at 30 degrees", () =>
{
    var p=Project(); var id=p.TransparentElements.Single().Id;
    var opt=new SolarHeatGainCalculationOptions(PermanentShadingFactorMethod.DetailedTables12To14,true,true,true);
    var r=Calculate(p,new[]{new DetailedPermanentShadingInput(id,0.0,30.0,30.0,"test")},options:opt).Result!.TransparentElements.Single();
    Nearly(r.PermanentShadingFactorHeating,1.0); Nearly(r.PermanentShadingFactorCooling,1.0);
});
Run("Simplified single-family factor", () =>
{
    var opt=new SolarHeatGainCalculationOptions(PermanentShadingFactorMethod.SimplifiedSection93122,true,true,true);
    var r=Calculate(Project(),options:opt).Result!.TransparentElements.Single(); Nearly(r.PermanentShadingFactorHeating,0.65); Nearly(r.PermanentShadingFactorCooling,1.0);
});
Run("Simplified multi-family 3 to 10", () =>
{
    var p=Project() with { RegulatoryContext=Project().RegulatoryContext with { BuildingCategory=BuildingCategory.MultiFamilyHouse }, Building=Project().Building with { NumberOfDwellingUnits=6 } };
    var opt=new SolarHeatGainCalculationOptions(PermanentShadingFactorMethod.SimplifiedSection93122,true,true,true);
    Nearly(Calculate(p,options:opt).Result!.TransparentElements.Single().PermanentShadingFactorHeating,0.50);
});
Run("Simplified multi-family over 10", () =>
{
    var p=Project() with { RegulatoryContext=Project().RegulatoryContext with { BuildingCategory=BuildingCategory.MultiFamilyHouse }, Building=Project().Building with { NumberOfDwellingUnits=12 } };
    var opt=new SolarHeatGainCalculationOptions(PermanentShadingFactorMethod.SimplifiedSection93122,true,true,true);
    Nearly(Calculate(p,options:opt).Result!.TransparentElements.Single().PermanentShadingFactorHeating,0.40);
});
Run("Simplified non-residential area threshold", () =>
{
    var opt=new SolarHeatGainCalculationOptions(PermanentShadingFactorMethod.SimplifiedSection93122,true,true,true);
    Nearly(Calculate(NonResidential(Project(),ShadingControlMode.None,null),options:opt).Result!.TransparentElements.Single().PermanentShadingFactorHeating,0.50);
    var p=NonResidential(Project(),ShadingControlMode.None,null);
    var c=new B8110SolarFactorCatalog();
    Nearly(c.ResolveSimplifiedHeatingShadingFactor(p.Building with { ConditionedGrossFloorAreaSquareMetres=1001.0 },BuildingCategory.NonResidentialBuilding),0.40);
});
Run("Equation 76 opaque gains", () =>
{
    var p=NonResidential(Project(),ShadingControlMode.None,null);
    var wall=p.OpaqueElements.First(x=>x.BoundaryType==BoundaryType.OutdoorAir);
    var r=Calculate(p,opaque:new[]{new OpaqueSolarGainInput(wall.Id,0.54,0.9,"table")}).Result!;
    Nearly(r.OpaqueSolarGainsCooling.January,wall.ThermalTransmittanceWattsPerSquareMetreKelvin*wall.AreaSquareMetres*0.54*0.9);
});
Run("Table 16 exact-node catalog", () =>
{
    var c=new B8110SolarFactorCatalog(); Nearly(c.ResolveOpaqueOrientationTiltFactorExact(90.0,0.0),0.54); Nearly(c.ResolveOpaqueOrientationTiltFactorExact(0.0,123.0),2.06);
});
Run("Table 17 exact-node catalog", () =>
{
    var c=new B8110SolarFactorCatalog(); Nearly(c.ResolveOpaqueIrradiationCorrectionExact(OpaqueSurfaceSolarCategory.VerticalOrNearVertical,OpaqueSurfaceColour.Black),2.2);
});
Run("Equation 71 glazed porch utility", () => Nearly(new B8110SolarHeatGainCalculator().CalculateGlazedPorchCombinedSolarEnergyTransmittance(0.6,0.5,0.85),0.6*0.5*0.882*0.85));
Run("Additional transparent-insulation transfer", () =>
{
    var p=Project(); var t=new ZoneAdditionalSolarGainTransfer(p.UseZones.Single().Id,Month(20),Month(30),"prepared");
    var r=Calculate(p,additional:new[]{t}).Result!; Nearly(r.AdditionalSolarGainsHeating.January,20); Nearly(r.TotalSolarGainsHeating.January,r.TransparentSolarGainsHeating.January+20);
});
Run("Negative prepared solar transfer is blocked", () =>
{
    var p=Project(); var t=new ZoneAdditionalSolarGainTransfer(p.UseZones.Single().Id,Month(-1),Month(0),"prepared");
    var c=Calculate(p,additional:new[]{t}); Assert(c.Result is null,"Negative prepared solar transfer unexpectedly calculated."); HasDiagnostic(c,"EAW-SGAIN-017",DiagnosticSeverity.Error);
});
Run("Missing climate surface is blocked", () =>
{
    var c=Calculate(Project(),climate:Climate(Project(),includeSurface:false)); Assert(c.Result is null,"Missing surface unexpectedly calculated."); HasDiagnostic(c,"EAW-SGAIN-004",DiagnosticSeverity.Error);
});
Run("g_tot below 0.1 requires justification", () =>
{
    var p=NonResidential(Project(),ShadingControlMode.NormativeAutomatic,0.05); var c=Calculate(p); Assert(c.Result is null,"Unjustified low g_tot unexpectedly calculated."); HasDiagnostic(c,"EAW-SHADE-011",DiagnosticSeverity.Error);
});
Run("justified g_tot below 0.1 is accepted", () =>
{
    var p=NonResidential(Project(),ShadingControlMode.NormativeAutomatic,0.05);
    var w=p.TransparentElements.Single();
    p=p with { TransparentElements=new[]{w with { Shading=w.Shading with { LowTotalSolarEnergyTransmittanceJustification="Product-specific EN ISO 52022-3 calculation." } }} };
    var c=Calculate(p); Assert(c.Result is not null,"Justified low g_tot was rejected."); HasDiagnostic(c,"EAW-SHADE-012",DiagnosticSeverity.Warning);
});
Run("Deterministic solar result", () =>
{
    var p=NonResidential(Project(),ShadingControlMode.NormativeAutomatic,0.15); var a=Calculate(p).Result!; var b=Calculate(p).Result!;
    Assert(EawJson.ComputeCanonicalSha256(a)==EawJson.ComputeCanonicalSha256(b),"Solar result is not deterministic.");
});
Run("Trace identifies equations 66 to 76", () =>
{
    var p=NonResidential(Project(),ShadingControlMode.NormativeAutomatic,0.15); var wall=p.OpaqueElements.First(x=>x.BoundaryType==BoundaryType.OutdoorAir);
    var r=Calculate(p,opaque:new[]{new OpaqueSolarGainInput(wall.Id,0.54,0.9,"table")}).Result!;
    var equations=string.Join(";",r.Trace.Entries.Select(x=>x.NormReference.Equation)); Assert(equations.Contains("(75)")&&equations.Contains("(76)"),"Trace missing solar equations.");
});

if(failures.Count>0){Console.Error.WriteLine($"B 8110 SOLAR HEAT-GAIN TESTS FAILED: {failures.Count}");foreach(var f in failures)Console.Error.WriteLine(f);return 1;}
Console.WriteLine("B 8110 SOLAR HEAT-GAIN TESTS PASS: 24 cases"); return 0;

void Run(string name,Action a){try{a();Console.WriteLine($"PASS {name}");}catch(Exception ex){failures.Add($"FAIL {name}: {ex.Message}");}}
SolarHeatGainCalculation Calculate(EawProject p,IReadOnlyList<DetailedPermanentShadingInput>? detailed=null,IReadOnlyList<OpaqueSolarGainInput>? opaque=null,IReadOnlyList<ZoneAdditionalSolarGainTransfer>? additional=null,SolarHeatGainCalculationOptions? options=null,ClimateResult? climate=null)
{var prepared=EawProjectPreparationService.Prepare(p,EawProjectValidationOptions.Strict);return new B8110SolarHeatGainCalculator().Calculate(prepared,climate??Climate(p,true),detailed,opaque,additional,options);}
EawProject Project(){var p=EawJson.DeserializeProject(File.ReadAllText(Find("examples/minimal-project.contract-example.json")));var w=p.TransparentElements.Single();return p with{SchemaVersion=new SchemaVersion("1.5.0"),Building=p.Building with{NumberOfDwellingUnits=1},TransparentElements=new[]{w with{EffectiveGlazingFraction=.35,SolarEnergyTransmittance=.6,AzimuthDegrees=180,TiltDegrees=90,Shading=new SolarShadingDefinition(ShadingControlMode.None,1,1)}}};}
EawProject NonResidential(EawProject p,ShadingControlMode mode,double? gtot,MonthlyValues<DimensionlessFraction>? schedule=null){var w=p.TransparentElements.Single() with{Shading=new SolarShadingDefinition(mode,1,1,gtot,schedule)};var z=p.UseZones.Single() with{UsageProfileId=new UsageProfileId("OFFICE"),IsCooled=true,ConditionedNetFloorAreaSquareMetres=64};return p with{RegulatoryContext=p.RegulatoryContext with{BuildingCategory=BuildingCategory.NonResidentialBuilding},Building=p.Building with{ReferenceFloorAreaBasis=ReferenceFloorAreaBasis.ConditionedNetFloorArea,ConditionedNetFloorAreaSquareMetres=64,NumberOfDwellingUnits=null},UseZones=new[]{z},TransparentElements=new[]{w}};}
ClimateResult Climate(EawProject p,bool includeSurface){var surfaces=includeSurface?p.TransparentElements.Where(x=>x.BoundaryType==BoundaryType.OutdoorAir).Select(x=>new SurfaceIrradiationResult(new SurfaceOrientation(x.Id,x.AzimuthDegrees,x.TiltDegrees),new MonthlyValues<IrradiationKWhPerSquareMetre>(Enumerable.Repeat(100.0,12)),new SurfaceInterpolationTrace("test",0,0,0,0,90,90,0,null))).ToArray():Array.Empty<SurfaceIrradiationResult>();return new ClimateResult(ClimateBasis.Reference,new MonthlyValues<TemperatureCelsius>(Enumerable.Repeat(5.0,12)),new MonthlyValues<IrradiationKWhPerSquareMetre>(Enumerable.Repeat(50.0,12)),null,null,-13,null,"REFERENCE",new ResolvedClimateLocation(null,null,null,null,null,null),surfaces,new ClimateDatasetProvenance(new NormativeProfileId("AT-OIB6-2025"),"test",new[]{new DatasetId("TEST")}));}
MonthlyValues<EnergyKWh> Month(double jan)=>new(new[]{jan,0d,0,0,0,0,0,0,0,0,0,0});
string Find(string rel){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null){var p=Path.Combine(d.FullName,rel.Replace('/',Path.DirectorySeparatorChar));if(File.Exists(p))return p;d=d.Parent;}throw new FileNotFoundException(rel);}
void HasDiagnostic(SolarHeatGainCalculation c,string code,DiagnosticSeverity severity)=>Assert(c.Diagnostics.Any(x=>x.Code==code&&x.Severity==severity),$"Missing {code}/{severity}");
void Nearly(double a,double e,double tol=1e-9){if(!double.IsFinite(a)||Math.Abs(a-e)>tol*Math.Max(1,Math.Abs(e)))throw new InvalidOperationException($"Expected {e:G17}, got {a:G17}");}
void Assert(bool c,string m){if(!c)throw new InvalidOperationException(m);}
