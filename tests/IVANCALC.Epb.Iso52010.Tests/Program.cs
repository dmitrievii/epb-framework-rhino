using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52010;

int pass=0;
void Ok(bool c,string n){if(!c)throw new Exception("FAIL "+n);pass++;}
void Near(double a,double b,double t,string n){var tol=Math.Max(t,1e-10);if(double.IsNaN(a)||Math.Abs(a-b)>tol)throw new Exception($"FAIL {n}: {a:R} vs {b:R}, tol={tol}");pass++;}
void Throws<T>(Action a,string n)where T:Exception{try{a();throw new Exception("FAIL no throw "+n);}catch(T){pass++;}}
EpbSourceReference S()=>new("TEST","test",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);

Ok(Iso52010Standard.Descriptor.Modules.Single().ToString()=="M1-13","M1-13 owner");
Ok(Iso52010NormativeCoverage.Items.Count(x=>x.Id.StartsWith("EQ-"))==43,"43 equations coverage");
Ok(Iso52010NormativeCoverage.Items.Any(x=>x.Status==Iso52010CoverageStatus.SourceIssuePreserved),"source issues preserved");
Ok(Iso52010Standard.SourceIssuePerezK=="ISO52010-SRC-001","SRC001 id");
Ok(Iso52010Standard.SourceIssueEquationReferences=="ISO52010-SRC-002","SRC002 id");

Near(Iso52010Equations.EarthOrbitDeviationDeg(1),360.0/365.0,1e-12,"Eq2 day1");
Near(Iso52010Equations.EarthOrbitDeviationDeg(365),360,1e-12,"Eq2 day365");
Near(Iso52010Equations.EarthOrbitDeviationDeg(366),360.0/365.0*366,1e-12,"Eq2 leap");
Throws<ArgumentOutOfRangeException>(()=>Iso52010Equations.EarthOrbitDeviationDeg(0),"Eq2 invalid");
Near(Iso52010Equations.SolarDeclinationDeg(Iso52010Equations.EarthOrbitDeviationDeg(81)),0.3747681176557637,1e-12,"Eq1 equinox");
Near(Iso52010Equations.SolarDeclinationDeg(Iso52010Equations.EarthOrbitDeviationDeg(172)),23.441411089641345,1e-12,"Eq1 summer");
Near(Iso52010Equations.SolarDeclinationDeg(Iso52010Equations.EarthOrbitDeviationDeg(359)),-23.423262700123697,1e-12,"Eq1 winter");

var eotExpected=new Dictionary<int,double>{{20,11.4},{21,11.563949342601127},{135,-3.7083831394311817},{136,-3.5949608216715023},{240,1.3894449097630768},{241,0.6556332646290208},{335,-11.32766599766118},{336,-10.35},{1,3.04},{306,-16.3},{359,0}};
foreach(var kv in eotExpected)Near(Iso52010Equations.EquationOfTimeMinutes(kv.Key),kv.Value,1e-12,$"Eq3-7 day{kv.Key}");
Near(Iso52010Equations.TimeShiftHours(2,10),1.3333333333333335,1e-12,"Eq8 source example");
Near(Iso52010Equations.SolarTimeHours(12,0,1),11,1e-12,"Eq9");
Near(Iso52010Equations.SolarHourAngleDeg(12.5),0,1e-12,"Eq10 midpoint");
Near(Iso52010Equations.SolarHourAngleDeg(.4),-178.5,1e-12,"Eq10 wrap1");
Near(Iso52010Equations.SolarHourAngleDeg(25),172.5,1e-12,"Eq10 wrap2");
Near(Iso52010Equations.SolarAltitudeDeg(0,0,0),90,1e-12,"Eq11 zenith");
Near(Iso52010Equations.SolarAltitudeDeg(0,0,180),0,1e-12,"Eq11 night clamp");
Near(Iso52010Equations.SolarZenithDeg(30),60,1e-12,"Eq12");

var alt=Iso52010Equations.SolarAltitudeDeg(0,45,15);
var aux=Iso52010Equations.SolarAzimuthAuxiliaries(0,45,15,alt);
Near(aux.SinAux1,.3543493200069155,1e-12,"Eq13");
Near(aux.CosAux1,-.9351131265310294,1e-12,"Eq14");
Near(aux.Aux2Deg,20.753570983684824,1e-12,"Eq15");
Near(Iso52010Equations.SolarAzimuthDeg(0,45,15,alt),20.753570983684824,1e-12,"Eq16 east-positive");
Ok(Iso52010Equations.SolarAzimuthDeg(0,45,-15,Iso52010Equations.SolarAltitudeDeg(0,45,-15))<0,"Eq16 west-negative");
Throws<InvalidOperationException>(()=>Iso52010Equations.SolarAzimuthDeg(0,0,0,90),"Eq16 zenith undefined");
Near(Iso52010Equations.IncidenceAngleDeg(0,0,0,0,0),0,1e-12,"Eq17 horizontal");
Near(Iso52010Equations.IncidenceAngleDeg(0,0,90,0,0),90,1e-12,"Eq17 vertical");
Near(Iso52010Equations.SunSurfaceAzimuthDeg(170,-30),-160,1e-12,"Eq18 wrap");
Near(Iso52010Equations.SunSurfaceTiltDeg(30,100),-70,1e-12,"Eq19");
Near(Iso52010Equations.AirMass(30),2,1e-12,"Eq20");
Near(Iso52010Equations.AirMass(10),5.758770483143634,1e-12,"Eq20 boundary");
Near(Iso52010Equations.AirMass(9.999),5.5808586335425066,1e-12,"Eq21");
Near(Iso52010Equations.AirMass(0),36.51032450028875,1e-12,"Eq21 horizon");

Near(Iso52010Equations.DirectNormalFromHorizontalBeam(300,30),600,1e-10,"6.4.2 direct-horizontal to DNI");
Near(Iso52010Equations.DiffuseHorizontalFromGlobalAndBeam(800,600,30),500,1e-10,"Eq22");
Near(Iso52010Equations.DiffuseHorizontalFromGlobalAndBeam(100,300,30),-50,1e-10,"Eq22 signed not clipped");
Near(Iso52010Equations.ClearnessIndex(500,1000),.5,1e-12,"Eq24");
Near(Iso52010Equations.DiffuseHorizontalMethod1(.2,500),500*(1-.09*.2),1e-12,"Eq23 low");
var kt=.5;var frac=.9511-.1604*kt+4.388*Math.Pow(kt,2)-16.638*Math.Pow(kt,3)+12.336*Math.Pow(kt,4);
Near(Iso52010Equations.DiffuseHorizontalMethod1(kt,500),500*frac,1e-12,"Eq23 poly");
Near(Iso52010Equations.DiffuseHorizontalMethod1(.81,500),82.5,1e-12,"Eq23 clear");
Near(Iso52010Equations.DirectNormalFromGlobalAndDiffuse(500,100,30),800,1e-10,"Eq25");
Throws<InvalidOperationException>(()=>Iso52010Equations.DirectNormalFromGlobalAndDiffuse(500,100,0),"Eq25 horizon undefined");
Throws<InvalidOperationException>(()=>Iso52010Equations.DirectNormalFromHorizontalBeam(10,0),"6.4.2 direct-horizontal horizon undefined");
Near(Iso52010Equations.DirectIrradiance(800,60),400,1e-10,"Eq26");
Near(Iso52010Equations.DirectIrradiance(800,120),0,1e-12,"Eq26 backside");
Near(Iso52010Equations.ExtraterrestrialIrradianceWm2(1),1370*(1+.033*Math.Cos((360.0/365.0)*Math.PI/180)),1e-12,"Eq27");

Near(Iso52010Tables.PerezClearnessKRadNeg3,1.014,0,"Table9 normative K");
Near(Iso52010Tables.DemoSpreadsheetPerezKRadNeg3,1.104,0,"SRC001 demo K isolated");
Ok(Iso52010Tables.PerezCoefficients(1.064).Index==1,"Table8 class1");
Ok(Iso52010Tables.PerezCoefficients(1.065).Index==2,"Table8 boundary2");
Ok(Iso52010Tables.PerezCoefficients(6.2).Index==8,"Table8 clear");
Near(Iso52010Tables.PerezCoefficients(10).F23,.251,0,"Table8 coefficient");
Near(Iso52010Equations.PerezA(60),.5,1e-12,"Eq28");
Near(Iso52010Equations.PerezB(90),Math.Cos(85*Math.PI/180),1e-12,"Eq29 floor");
var ar=30*Math.PI/180;var term=1.014*Math.Pow(ar,3);Near(Iso52010Equations.PerezEpsilon(100,600,30),(((100+600d)/100)+term)/(1+term),1e-12,"Eq30");
Near(Iso52010Equations.PerezEpsilon(0,600,30),999,0,"Eq30 zero diffuse");
Near(Iso52010Equations.SkyBrightnessDelta(2,100,1000),.2,1e-12,"Eq31");
Near(Iso52010Equations.CircumsolarBrightnessF1(.678,-.327,-.25,.2,30),.678-.327*.2-.25*(30*Math.PI/180),1e-12,"Eq32");
Near(Iso52010Equations.CircumsolarBrightnessF1(-1,0,0,0,30),0,0,"Eq32 clipped");
Near(Iso52010Equations.HorizonBrightnessF2(.156,-1.377,.251,.2,30),.156-1.377*.2+.251*(30*Math.PI/180),1e-12,"Eq33");
var difExpected=100*((1-.2)*((1+Math.Cos(60*Math.PI/180))/2)+.2*(.5/.5)+.1*Math.Sin(60*Math.PI/180));
Near(Iso52010Equations.DiffuseIrradiance(100,.2,.1,.5,.5,60),difExpected,1e-12,"Eq34");
Near(Iso52010Equations.GroundReflectedDiffuse(100,600,30,.2,60),20,1e-12,"Eq35");
Near(Iso52010Equations.CircumsolarIrradiance(100,.2,.5,.5),20,1e-12,"Eq36");
Near(Iso52010Equations.TotalDirectIrradiance(300,20),320,1e-12,"Eq37");
Near(Iso52010Equations.TotalDiffuseIrradiance(90,20,10),80,1e-12,"Eq38");
Near(Iso52010Equations.TotalDiffuseIrradiance(10,20,0),-10,1e-12,"Eq38 signed");
Near(Iso52010Equations.TotalHemisphericalIrradiance(320,80),400,1e-12,"Eq39");
Near(Iso52010Equations.ShadedTotalIrradiance(.5,320,80),240,1e-12,"Eq40");
Near(Iso52010Equations.DirectShadingFactor(2,.5),.75,1e-12,"Eq41");
Near(Iso52010Equations.ObstacleShadowHeightM(6,1,4,45),1,1e-12,"Eq42");
Near(Iso52010Equations.GlobalIlluminanceLux(115,400),46000,1e-12,"Eq43");

var orient=EpbSolarSurfaceOrientation.FromNorthClockwise(90,90);
Near(orient.AzimuthFromSouthEastPositiveDeg,90,0,"orientation East");
Near(EpbSolarSurfaceOrientation.FromNorthClockwise(90,270).AzimuthFromSouthEastPositiveDeg,-90,0,"orientation West");
Near(EpbSolarSurfaceOrientation.FromNorthClockwise(90,180).AzimuthFromSouthEastPositiveDeg,0,0,"orientation South");
Near(EpbSolarSurfaceOrientation.FromNorthClockwise(90,0).AzimuthFromSouthEastPositiveDeg,180,0,"orientation North");
Throws<ArgumentOutOfRangeException>(()=>new EpbSolarSurfaceOrientation(181,0),"tilt 0..180");

var station=new Iso52010Station("X","X",45,15,200,1,S());
var sample=new EpbWeatherSample(new DateTimeOffset(2026,6,21,12,0,0,TimeSpan.FromHours(1)),25,.5,700,600,100,2,180,350,.01,172,12,.2);
var hour=Iso52010Calculator.CalculateHour(station,null,sample,new EpbSolarSurfaceOrientation(90,0),Iso52010ChoiceSet.AnnexBDefault);
Ok(hour.TotalHemisphericalIrradianceWm2>0,"integrated hour positive");
Near(hour.TotalDirectIrradianceWm2+hour.TotalDiffuseIrradianceWm2,hour.TotalHemisphericalIrradianceWm2,1e-10,"Eq37+38 closure");
Near(hour.ShadedTotalIrradianceWm2,hour.TotalHemisphericalIrradianceWm2,1e-10,"AnnexB shading disabled");
Near(hour.GlobalIlluminanceLux,115*hour.TotalHemisphericalIrradianceWm2,1e-9,"AnnexB illuminance Method1");
Ok(hour.IrradianceComponentSource=="provided-DNI+DHI","input precedence");
var horizontalBeamSample=sample with{DirectNormalIrradianceWm2=null,DirectHorizontalIrradianceWm2=300,DiffuseHorizontalIrradianceWm2=100,GlobalHorizontalIrradianceWm2=null};
var horizontalResolved=Iso52010Calculator.ResolveIrradiance(horizontalBeamSample,30,1360,Iso52010ChoiceSet.AnnexBDefault);
Near(horizontalResolved.DirectNormalWm2,600,1e-10,"6.4.2 direct-horizontal source path");
Ok(horizontalResolved.Source.Contains("direct-horizontal",StringComparison.Ordinal),"direct-horizontal provenance");

var meta=new EpbWeatherDatasetMetadata("X","X",EpbWeatherSourceKind.CustomHourly,EpbClimateDataConstructionKind.Synthetic,1,172,172,null,EpbDaylightSavingTreatment.ApplicableDisregarded,false,EpbWeatherTimestampMeaning.HourNumberEnd,"test","test");
var dataset=new EpbClimateDataset("X","CUSTOM",45,15,200,new[]{sample,sample with{Timestamp=sample.Timestamp.AddHours(1),ClockHour=13}},S(),meta);
var climate=Iso52010Calculator.Calculate(dataset,new EpbSolarSurfaceOrientation(90,0));
Ok(climate.Hourly.Count==2,"dataset 2 hours");
Ok(climate.Daily.Count==1&&climate.Daily[0].DayOfYear==172,"daily aggregation");
Ok(climate.Monthly.Count==1,"monthly aggregation");
Near(climate.AnnualTotalHemisphericalIrradiationKWhM2,climate.Hourly.Sum(x=>x.TotalHemisphericalIrradianceWm2)/1000,1e-12,"annual sum");
Ok(climate.Status==Iso52010CalculationStatus.Calculated,"default calculation status");
var method2ButNoSplitNeeded=Iso52010Calculator.Calculate(dataset,new EpbSolarSurfaceOrientation(90,0),Iso52010ChoiceSet.AnnexBDefault with{BeamSplitMethod=Iso52010BeamSplitMethod.ExternalMethod2});
Ok(method2ButNoSplitNeeded.Status==Iso52010CalculationStatus.Calculated,"Method2 is not an external blocker when supplied DNI+DHI make splitting unnecessary");
Throws<ArgumentOutOfRangeException>(()=>Iso52010Calculator.CalculateHour(station,null,sample with{GlobalHorizontalIrradianceWm2=double.NaN},new EpbSolarSurfaceOrientation(90,0),Iso52010ChoiceSet.AnnexBDefault),"non-finite weather fail closed");

var compat=Iso52010ChoiceSet.AnnexBDefault with{PerezConstantMode=Iso52010PerezConstantMode.DemoSpreadsheetCompatibility};
var compatResult=Iso52010Calculator.Calculate(dataset,new EpbSolarSurfaceOrientation(90,0),compat);
Ok(compatResult.Status==Iso52010CalculationStatus.CalculatedWithWarnings,"demo K never normative status");
Ok(compatResult.Diagnostics.Any(x=>x.Contains("1.104")),"SRC001 diagnostic");

var shading=new Iso52010DistantShadingGeometry(1,2,new[]{new Iso52010DistantObstacleSegment("south",-45,45,6,4)});
var shadeChoices=Iso52010ChoiceSet.AnnexBDefault with{ShadingMethod=Iso52010ShadingMethod.SimplifiedDirectDistantObjects};
var shaded=Iso52010Calculator.CalculateHour(station,null,sample,new EpbSolarSurfaceOrientation(90,0),shadeChoices,shading);
Ok(shaded.DirectShadingFactor>=0&&shaded.DirectShadingFactor<=1,"simplified shading factor range");
var tooManySegments=new Iso52010DistantShadingGeometry(1,2,Enumerable.Range(0,16).Select(i=>new Iso52010DistantObstacleSegment($"s{i}",-180+i*10,-170+i*10,1,1)).ToArray());
Throws<ArgumentOutOfRangeException>(()=>Iso52010Calculator.CalculateHour(station,null,sample,new EpbSolarSurfaceOrientation(90,0),shadeChoices,tooManySegments),"Annex A.8 skyline maximum enforced");
Ok(shaded.ShadedTotalIrradianceWm2<=shaded.TotalHemisphericalIrradianceWm2+1e-9,"simplified shading only removes direct");

var detailedChoices=Iso52010ChoiceSet.AnnexBDefault with{ShadingMethod=Iso52010ShadingMethod.DetailedDirectAndDiffuseExternalIso52016};
var detailed=Iso52010Calculator.Calculate(dataset,new EpbSolarSurfaceOrientation(90,0),detailedChoices);
Ok(detailed.Status==Iso52010CalculationStatus.ExternalMethodRequired,"detailed shading external ISO52016");

// Minimal EPW provider regression. File adapter is explicitly external-source semantics, not ISO15927-4 certification.
var epw=Path.Combine(Path.GetTempPath(),"ivancalc_iso52010_minimal.epw");
File.WriteAllLines(epw,new[]{
"LOCATION,Graz,Styria,AUT,TEST,0,46.983,15.45,1.0,342",
"DESIGN CONDITIONS,0","TYPICAL/EXTREME PERIODS,0","GROUND TEMPERATURES,0","HOLIDAYS/DAYLIGHT SAVINGS,No,0,0,0","COMMENTS 1,test","COMMENTS 2,test","DATA PERIODS,1,1,Data,Sunday,1/1,12/31",
"2026,6,21,12,60,0,25,10,50,101325,0,0,350,700,600,100,0,0,0,0,180,2,0,0,0,0,0,0,0,0,0,0,0,0,0"
});
var epwDs=new Iso52010EpwProvider().Load(epw);
Near(epwDs.LatitudeDeg,46.983,1e-12,"EPW latitude");Near(epwDs.LongitudeDeg,15.45,1e-12,"EPW longitude");Near(epwDs.Metadata!.TimeZoneHours,1,1e-12,"EPW timezone");
Ok(epwDs.Metadata.SourceKind==EpbWeatherSourceKind.EpwExternal,"EPW source kind");Ok(epwDs.Metadata.SourceKind!=EpbWeatherSourceKind.Iso15927_4Prepared,"EPW no fake ISO15927 claim");
Ok(epwDs.Samples.Single().ClockHour==12,"EPW hour number preserved");Near(epwDs.Samples.Single().RelativeHumidityFraction!.Value,.5,1e-12,"EPW RH fraction");
File.Delete(epw);

// Interval-end calendar aggregation: EPW hour 24 belongs to the source day/month, not the next midnight month.
var dec31End=new EpbWeatherSample(new DateTimeOffset(2027,1,1,0,0,0,TimeSpan.Zero),0,.5,0,0,0,0,0,300,.005,365,24,.2);
var decMeta=meta with{TimeZoneHours=0,FirstDayOfYear=365,LastDayOfYear=365,TimestampMeaning=EpbWeatherTimestampMeaning.HourNumberEnd};
var decDs=new EpbClimateDataset("DEC31","EPW_EXTERNAL",45,0,0,new[]{dec31End},S(),decMeta);
var decResult=Iso52010Calculator.Calculate(decDs,new EpbSolarSurfaceOrientation(90,0));
Ok(decResult.Monthly.Single().Month==12,"hour24 aggregation remains in source month");

Ok(Iso52010ChoiceSet.AnnexBDefault.BeamSplitMethod==Iso52010BeamSplitMethod.DefaultMethod1,"AnnexB split Method1");
Near(Iso52010ChoiceSet.AnnexBDefault.FixedGroundReflectivity,.2,0,"AnnexB albedo .2");
Ok(Iso52010ChoiceSet.AnnexBDefault.ShadingMethod==Iso52010ShadingMethod.Disabled,"AnnexB shading no");
Ok(Iso52010ChoiceSet.AnnexBDefault.SkylineSegmentMaximum==15&&!Iso52010ChoiceSet.AnnexBDefault.SkylineSegmentsFixedWidth,"AnnexB skyline 15 flexible");
Ok(Iso52010ChoiceSet.AnnexBDefault.IlluminanceMethod==Iso52010IlluminanceMethod.DefaultGlobalLuminousEfficacy,"AnnexB illuminance Method1");

// P2 shared-sky regression: exact orientation identities and all 12 calendar bins.
// Baseline is the existing full ISO 52010 hourly API, not a second approximate oracle.
var sharedAngles = new[]
{
    EpbSolarSurfaceOrientation.FromNorthClockwise(0, 0),
    EpbSolarSurfaceOrientation.FromNorthClockwise(90, 0),
    EpbSolarSurfaceOrientation.FromNorthClockwise(90, 90),
    EpbSolarSurfaceOrientation.FromNorthClockwise(90, 180),
    EpbSolarSurfaceOrientation.FromNorthClockwise(72.7382, 167.8765),
    EpbSolarSurfaceOrientation.FromNorthClockwise(72.7382, 167.8765000001),
};
var miniBatch = Iso52010Calculator.CalculateMonthlySharedSky(dataset, sharedAngles,
    new[] { 6, 6 }, new[] { 1d, 1d });
for (var surfaceIdx = 0; surfaceIdx < sharedAngles.Length; surfaceIdx++)
{
    var reference = Iso52010Calculator.Calculate(dataset, sharedAngles[surfaceIdx]).Hourly
        .Sum(h => Math.Max(0d, h.TotalHemisphericalIrradianceWm2)) / 1000d;
    Near(miniBatch[surfaceIdx][5], reference, 1e-9, $"shared sky short parity {surfaceIdx}");
    Ok(miniBatch[surfaceIdx].Length == 12, $"shared sky twelve months {surfaceIdx}");
}
Throws<ArgumentException>(() => Iso52010Calculator.CalculateMonthlySharedSky(dataset,
    sharedAngles, new[] { 6 }, new[] { 1d, 1d }), "shared sky missing month evidence HOLD");

var yearSamples = new List<EpbWeatherSample>(8760);
var yearMonths = new int[8760];
var yearDurations = Enumerable.Repeat(1d, 8760).ToArray();
var yearEpoch = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(1));
for (var h = 0; h < yearMonths.Length; h++)
{
    var date = yearEpoch.AddHours(h);
    var isSun = h % 24 >= 7 && h % 24 <= 18;
    yearSamples.Add(sample with
    {
        Timestamp = date, DayOfYear = date.DayOfYear, ClockHour = h % 24 + 1,
        GlobalHorizontalIrradianceWm2 = isSun ? 500 : 0,
        DirectNormalIrradianceWm2 = isSun ? 380 : 0,
        DiffuseHorizontalIrradianceWm2 = isSun ? 120 : 0
    });
    yearMonths[h] = date.Month;
}
var yearDs = new EpbClimateDataset("P2_SHINED", "CUSTOM", 45, 15, 200,
    yearSamples, S(), meta);
var yearBatch = Iso52010Calculator.CalculateMonthlySharedSky(yearDs, sharedAngles,
    yearMonths, yearDurations);
for (var surfaceIdx = 0; surfaceIdx < sharedAngles.Length; surfaceIdx++)
{
    var referenceHours = Iso52010Calculator.Calculate(yearDs, sharedAngles[surfaceIdx]).Hourly;
    for (var m = 1; m <= 12; m++)
    {
        var baseline = Enumerable.Range(0, referenceHours.Count)
            .Where(i => yearMonths[i] == m)
            .Sum(i => Math.Max(0d, referenceHours[i].TotalHemisphericalIrradianceWm2) * yearDurations[i]) / 1000d;
        Near(yearBatch[surfaceIdx][m - 1], baseline, 1e-8,
            $"shared sky 8760h month {m} orientation {surfaceIdx}");
    }
}

// P3-H5 hourly solar materialization: independent reference is the unchanged
// single-surface CalculateHour pipeline. Require exact time-axis, direct/diffuse
// ownership and orientation distinction, including a full 8760-hour chronology.
var shortSplitFlags = new[] { false, true, true, false, true, true };
var sharedHourly = Iso52010Calculator.CalculateHourlySharedSky(dataset, sharedAngles, shortSplitFlags);
Ok(sharedHourly.Total.Length==sharedAngles.Length && sharedHourly.SolarPosition.Length==dataset.Samples.Count,
    "hourly shared sky short chronology shape");
for(var j=0;j<sharedAngles.Length;j++)
{
    var oldHours=Iso52010Calculator.Calculate(dataset,sharedAngles[j]).Hourly;
    Ok(sharedHourly.Total[j].Length==oldHours.Count,$"hourly shared sky samples {j}");
    for(var i=0;i<oldHours.Count;i++)
    {
        Near(sharedHourly.Total[j][i],oldHours[i].TotalHemisphericalIrradianceWm2,1e-9,
            $"hourly shared sky total surface {j} hour {i}");
        if(shortSplitFlags[j])
        {
            Near(sharedHourly.TotalDirect[j]![i],oldHours[i].TotalDirectIrradianceWm2,1e-9,
                $"hourly shared sky beam surface {j} hour {i}");
            Near(sharedHourly.TotalDiffuse[j]![i],oldHours[i].TotalDiffuseIrradianceWm2,1e-9,
                $"hourly shared sky diffuse surface {j} hour {i}");
        }
    }
    Ok(shortSplitFlags[j] == (sharedHourly.TotalDirect[j] is not null)
        && shortSplitFlags[j] == (sharedHourly.TotalDiffuse[j] is not null),
        $"hourly shared sky split allocation {j}");
}
var baselineHorizontal = Iso52010Calculator.Calculate(dataset,sharedAngles[0]).Hourly;
for(var i=0;i<baselineHorizontal.Count;i++)
{
    Near(sharedHourly.SolarPosition[i].SolarAltitudeDeg,
        baselineHorizontal[i].SolarPosition.SolarAltitudeDeg,1e-12,"hourly shared sky altitude parity");
    Ok(sharedHourly.SolarPosition[i].SolarAzimuthDeg==baselineHorizontal[i].SolarPosition.SolarAzimuthDeg,
        "hourly shared sky azimuth parity");
}
Throws<ArgumentException>(()=>Iso52010Calculator.CalculateHourlySharedSky(dataset,
    sharedAngles,new[]{true}),"hourly shared sky mismatched split flags fail closed");
var yearHourly = Iso52010Calculator.CalculateHourlySharedSky(yearDs,sharedAngles,shortSplitFlags);
Ok(yearHourly.Total.Length==sharedAngles.Length && yearHourly.SolarPosition.Length==8760,
    "hourly shared sky full-year shape");
for(var j=0;j<sharedAngles.Length;j++)
{
    var oldYear=Iso52010Calculator.Calculate(yearDs,sharedAngles[j]).Hourly;
    for(var i=0;i<oldYear.Count;i++)
    {
        Near(yearHourly.Total[j][i],oldYear[i].TotalHemisphericalIrradianceWm2,1e-9,
            $"hourly shared sky full-year surface {j} hour {i}");
        if(shortSplitFlags[j])
        {
            Near(yearHourly.TotalDirect[j]![i],oldYear[i].TotalDirectIrradianceWm2,1e-9,
                $"hourly shared sky full-year direct surface {j} hour {i}");
            Near(yearHourly.TotalDiffuse[j]![i],oldYear[i].TotalDiffuseIrradianceWm2,1e-9,
                $"hourly shared sky full-year diffuse surface {j} hour {i}");
        }
    }
}

Console.WriteLine($"ISO 52010-1 M1-13 TESTS PASS: {pass} checks");
