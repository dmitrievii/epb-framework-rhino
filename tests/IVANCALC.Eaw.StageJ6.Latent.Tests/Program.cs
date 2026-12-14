using IVANCALC.Eaw.BuildingIntegration;
using L=IVANCALC.Eaw.BuildingIntegration.ZoneLatentSurfaceCoupling;
using IVANCALC.Epb.Iso52016;
var passed=0;
void Ok(bool yes,string reason){if(!yes)throw new Exception("LATENT FAILED: "+reason);passed++;}
void Hold(Action work,string name){try{work();}catch(InvalidOperationException e)when(e.Message.StartsWith("STAGEJ6-LATENT-HOLD:",StringComparison.Ordinal)){passed++;return;}throw new Exception("LATENT HOLD MISSING: "+name);}
var sources=Enumerable.Range(0,8760).Select(h=>new L.ZoneFlux("Z1","SITE",h,"WALL1",h==0?-.2:h==1?.15:0,.68,.4,"MODEL:EXECUTED:SURFACE_CONDENSATE")).ToArray();
L New(IReadOnlyList<L.ZoneFlux>? f=null,double film=0,int pre=0)=>new(
   new Dictionary<string,IReadOnlyList<L.ZoneFlux>>{{"Z1",f??sources}},
   new Dictionary<string,double>{{"Z1",film}},new[]{"Z1"},pre,8760);
var physics=New();var a=physics.PrepareHour(0,1)["Z1"];
Ok(Math.Abs(a.SignedWaterToVaporKg+.2)<1e-12,"condensation removes water vapor");
Ok(Math.Abs(a.HeatToZoneKwh-.136)<1e-12,"surface latent heat released to room");
Ok(Math.Abs(a.ConvectiveWatts-54.4)<1e-9,"source-verified convective portion reaches ISO");
Ok(Math.Abs(a.RadiantWatts-81.6)<1e-9,"source-verified radiant portion reaches ISO");
Ok(Math.Abs(a.LiquidFilmKgAfter-.2)<1e-12,"surface liquid inventory increases");
Hold(()=>physics.PrepareHour(1,1),"cannot skip uncommitted latent thermal step");
physics.ConfirmHour(0);
Ok(Math.Abs(physics.FinalFilmKg["Z1"]-.2)<1e-12,"first hour liquid film conserved");
var b=physics.PrepareHour(1,1)["Z1"];
Ok(Math.Abs(b.HeatToZoneKwh+.102)<1e-12,"evaporation removes energy from room");
Ok(Math.Abs(b.LiquidFilmKgAfter-.05)<1e-12,"evaporation uses available water only");
physics.ConfirmHour(1);
Ok(Math.Abs(physics.FinalFilmKg["Z1"]-.05)<1e-12,"surface film after two hours");
Hold(()=>New(sources.Select((x,i)=>i==0?x with{SignedWaterToVaporKg=.5}:x).ToArray()).PrepareHour(0,1),"unavailable liquid cannot evaporate");
Hold(()=>New(sources.Select((x,i)=>i==0?x with{ExecutedPhysicalSource="FABRICATED"}:x).ToArray()),"unverified flux source");
Hold(()=>New(sources.Select((x,i)=>i==0?x with{VaporizationEnthalpyKwhKg=0}:x).ToArray()),"missing phase-change enthalpy");
Hold(()=>New(sources.Take(8759).ToArray()),"incomplete annual flux");
Hold(()=>New(sources.Select((x,i)=>i==0?x with{HeatToZoneConvectiveFraction=1.3}:x).ToArray()),"unphysical thermal partition");
Hold(()=>New(sources.Select((x,i)=>i==0?x with{YearHour=1}:x).ToArray()),"chronology must be exact");
var init=New(pre:24);var cyclic=init.PrepareHour(0,1)["Z1"];
Ok(cyclic.YearHour==8736,"ISO initialization uses preceding climate-year tail");
// Confirm that the actual ISO 52016 solver consumes both components as heat,
// rather than merely retaining a diagnostic latent-heat receipt.
var zIso=new Iso52016ZoneInput("Z1",50,500000,5,.4,.1,1,1,10000,10000);
var eIso=new Iso52016ElementInput("W1",Iso52016ElementKind.TransparentExterior,
    10,null,1.2,0,Iso52016MassDistributionClass.D,0,.4,3,5,20,5,.5,"S");
var baseBoundary=new Iso52016HourlyBoundaryInput(new[]{3600d},new[]{10d},new[]{10d},
    new[]{20d},new[]{100d},new[]{20d},new[]{26d},
    new Dictionary<string,IReadOnlyList<double>>{{"S",new[]{0d}}},new[]{1});
var isoInput=new Iso52016HourlySolverInput(zIso,new[]{eIso},baseBoundary,0,1,21,Iso52016Standard.Source("6.5"));
double Load(double conv,double rad)=>Iso52016HourlySolver.Calculate(isoInput with{
    Boundary=baseBoundary with{AdditionalSystemConvectiveHeatWatts=new[]{conv},
     AdditionalSystemRadiantHeatWatts=new[]{rad}}}).SignedLoadWatts[0];
var noLatent=Load(0,0);var condensationLoad=Load(a.ConvectiveWatts,a.RadiantWatts);
var evaporationLoad=Load(b.ConvectiveWatts,b.RadiantWatts);
Ok(condensationLoad<noLatent,"verified surface condensation reduces zone heating need INSIDE ISO solver");
Ok(evaporationLoad>noLatent,"verified surface evaporation increases zone heating need INSIDE ISO solver");
Console.WriteLine($"STAGE J6 ZONE PHASE-CHANGE CONSERVATION: {passed}/{passed} PASS");
