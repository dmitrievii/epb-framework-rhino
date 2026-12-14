using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Iso52016;

var passes=0;
void Assert(bool ok,string reason)
{
    if(!ok) throw new InvalidOperationException("FAIL: "+reason);
    passes++;
}
void Near(double got,double expected,double eps,string reason)
    =>Assert(double.IsFinite(got)&&Math.Abs(got-expected)<eps,reason+": "+got+" vs "+expected);
void Reject(Action test,string reason)
{
    try{test();}catch(InvalidOperationException){passes++;return;}
    throw new InvalidOperationException("FAIL: expected HOLD "+reason);
}

var physiology=new EpbSiaHumanPhysiology(1.2,1d,.5d,21d,26d,0,
    "MODEL:SIA2024_USER_CODE:OFFICE:STANDARD:MET_CLO");
Near(EawIso7730HumanSourceModel.InterpolateClothing(21,physiology),1,.00001,"heating clothing");
Near(EawIso7730HumanSourceModel.InterpolateClothing(26,physiology),.5,.00001,"cooling clothing");
Near(EawIso7730HumanSourceModel.InterpolateClothing(23,physiology),.8,.00001,"middle clothing");
Near(EawIso7730HumanSourceModel.InterpolateClothing(5,physiology),1,.00001,"cold clamping");
Near(EawIso7730HumanSourceModel.InterpolateClothing(40,physiology),.5,.00001,"hot clamping");
Near(EawIso7730HumanSourceModel.SiaAirVelocity(26),.179,1e-10,"source SIA 26 C velocity");
Near(EawIso7730HumanSourceModel.SiaAirVelocity(21),.124,1e-10,"source SIA 21 C velocity");

const double atmospheric=101325, ratio=.008;
var h=EawIso7730HumanSourceModel.Calculate(23,23,ratio,atmospheric,3,physiology,1.85);
Assert(h.LatentHeatW>0 && h.WaterVaporKgH>0,"physiological vapor positive");
Assert(h.MetabolicHeatAfterWorkW>h.ConvectiveGainW+h.RadiantGainW,"latent and storage are not discarded");
Near(h.ConvectiveGainW+h.RadiantGainW+h.LatentHeatW+h.BodyStorageResidualW,
    h.MetabolicHeatAfterWorkW,1e-7,"person energy balance kept explicitly");
Near(h.LatentHeatW*3600/2.43e6,h.WaterVaporKgH,1e-12,"water mass conversion");
var zero=EawIso7730HumanSourceModel.Calculate(23,23,ratio,atmospheric,0,physiology,1.85);
Assert(zero.WaterVaporKgH==0&&zero.ConvectiveGainW==0&&zero.Pmv is null,"unoccupied zero source and no PMV");
Reject(()=>EawIso7730HumanSourceModel.RelativeHumidityFromHumidityRatio(.08,20,atmospheric),"no silent condensate on supersaturation");
var config=new EawIso7730CouplingSettings(new Dictionary<string,IReadOnlyList<double>>{
    ["Z1"]=new[]{.03d}},new Dictionary<string,string>{{"Z1","MODEL:PLANTS_TEST"}});
config.Validate(new[]{"Z1"},1);
Reject(()=>config.Validate(new[]{"Z1","Z2"},1),"no missing nonhuman moisture zone");

// Actual native ISO 52016 1h core; the coupling is solved repeatedly against
// the SAME starting-node state, never chained fictitious 1h states.
var b=new Iso52016HourlyBoundaryInput(new[]{3600d},new[]{17d},new[]{17d},
    new[]{30d},new[]{300d},new[]{20d},new[]{27d},
    new Dictionary<string,IReadOnlyList<double>> { ["S"]=new[]{0d} },new[]{1});
var z=new Iso52016ZoneInput("Z1",60,600000,5,.4,.1,1,1,100000,100000);
var wall=new Iso52016ElementInput("W",Iso52016ElementKind.OpaqueExterior,
    80,2,null,100000,Iso52016MassDistributionClass.D,.6,0,2.5,5.13,20,4.14,.5,"S");
var one=new Iso52016HourlySolverInput(z,new[]{wall},b,0,1,23,
    Iso52016Standard.Source("6.5"));
const double previousX=.008;
var (calculated,receipt,actualInput)=EawIso7730CoupledHour.Solve(0,"Z1",one,
    200,3,physiology,.03d,previousX,atmospheric,
    generation=>previousX+generation*.000003d,config);
Assert(receipt.Iterations>=2 && receipt.Iterations<=config.MaximumIterations,"coupled fixed point converged");
Near(receipt.AirTemperatureC,calculated.AirTemperatureCelsius[0],1e-12,"same thermal state");
Near(receipt.SolverMrtC,calculated.MeanRadiantTemperatureCelsius[0],1e-12,"MRT sourced only from ISO 52016");
Near(actualInput.Boundary.InternalHeatGainsWatts[0],100,1e-9,"old 200 W people are removed once");
Near(actualInput.Boundary.AdditionalSystemConvectiveHeatWatts![0],receipt.Human.ConvectiveGainW,.1,"dynamic convective term posted once");
Near(actualInput.Boundary.AdditionalSystemRadiantHeatWatts![0],receipt.Human.RadiantGainW,.1,"dynamic radiant term posted once");
Near(receipt.EndHumidityRatio,previousX+(.03+receipt.Human.WaterVaporKgH)*.000003d,1e-8,"moisture and people fixed point");
// No permanent input mutation after multiple calls.
Near(one.Boundary.InternalHeatGainsWatts[0],300d,1e-12,"baseline source untouched");
Console.WriteLine($"WP013-R2 native coupling assertions PASS={passes}; iteration={receipt.Iterations}; " +
    $"Tair={receipt.AirTemperatureC:F4} MRT={receipt.SolverMrtC:F4} RH={receipt.RelativeHumidityPercent:F3}% " +
    $"clo={receipt.Human.MeanClothingClo:F3} water={receipt.Human.WaterVaporKgH:F4} kg/h");
