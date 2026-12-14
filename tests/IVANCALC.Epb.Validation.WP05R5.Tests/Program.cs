using IVANCALC.Epb.Iso52016;
using IVANCALC.Eaw.BuildingIntegration;
using U=IVANCALC.Epb.Iso52016.Iso52016UnifiedMultizoneMatrix;
using N=IVANCALC.Epb.Iso52016.Iso52016SharedInterzoneNetwork;
var checks=0;var fail=0;
void Check(bool ok,string label,object? actual=null){checks++;if(!ok)fail++;Console.WriteLine($"{(ok?"PASS":"FAIL")} {label}: {actual}");}
void Reject(Action a,string label){try{a();Check(false,label,"unexpected success");}catch(Exception e) when(e is ArgumentException or InvalidOperationException or NotSupportedException){Check(true,label,e.Message);}}
var source=Iso52016Standard.Source("6.5/Annex D");
var hours=int.TryParse(Environment.GetEnvironmentVariable("WP05R3_TEST_HOURS"),out var requested)?requested:48;
IReadOnlyList<double> Series(Func<int,double> f)=>Enumerable.Range(0,hours).Select(f).ToArray();
Iso52016ElementInput Element(string name,Iso52016ElementKind kind,double area,double? rc,double? u,double cap,double alpha,double tau,string orient)
    =>new(name,kind,area,rc,u,cap,Iso52016MassDistributionClass.D,alpha,tau,4,4,16,4,0.5,orient);
Iso52016HourlySolverInput Input(string id,string mirroredId,bool withWindow=true,double capacity=300000)
{
    var ext=Element("EXT-"+id,Iso52016ElementKind.OpaqueExterior,20,1.5,null,100000,.55,0,"SOUTH");
    var win=Element("WIN-"+id,Iso52016ElementKind.TransparentExterior,5,null,1.5,0,0,.45,"SOUTH");
    var gr=Element("GR-"+id,Iso52016ElementKind.StrictGround,10,1,null,120000,0,0,"GROUND") with {
        VirtualGroundLayerThermalResistanceSquareMetreKelvinPerWatt=1,
        GroundLayerThermalResistanceSquareMetreKelvinPerWatt=.4,
        GroundArealHeatCapacityJoulesPerSquareMetreKelvin=80000,
        VirtualGroundTemperaturesCelsiusByMonth=Enumerable.Repeat(12d,12).ToArray()
    };
    var iz=Element("IZ:"+mirroredId,Iso52016ElementKind.OpaqueInterzone,15,1,null,capacity,0,0,"IZ");
    var elem=withWindow?new[]{ext,win,gr,iz}:new[]{ext,gr,iz};
    var boundary=new Iso52016HourlyBoundaryInput(Series(_=>3600),Series(h=>h<24?5:15),Series(_=>20),
        Series(_=>30),Series(h=>h<24?80:180),Series(_=>20),Series(_=>26),
        new Dictionary<string,IReadOnlyList<double>>{{"SOUTH",Series(h=>h%24>=8&&h%24<=17?250:0)}},
        Series(_=>1).Select(i=>(int)i).ToArray(),
        new Dictionary<string,IReadOnlyList<double>>{{iz.ElementId,Series(_=>20)}})
    {AdditionalSystemConvectiveHeatWatts=Series(_=>50),AdditionalSystemRadiantHeatWatts=Series(_=>20)};
    return new(new Iso52016ZoneInput(id,100,100000,6,.4,.1,.4,.4,800,600,0),elem,boundary,0,hours,20,source);
}
var z1=Input("Z1","A");var z2=Input("Z2","B");
var wall=new N.Wall("P12","Z1","Z2",15,1,300000);
var r=U.Calculate(new[]{z1,z2},new[]{wall});
Check(r.Hours.Count==hours,"Full envelope 48 hours",r.Hours.Count);
Check(Math.Abs(r.PhysicalWallHeatCapacityJoulesPerKelvin-4500000)<1e-6,"Wall capacity appears once",r.PhysicalWallHeatCapacityJoulesPerKelvin);
Check(r.MaxAbsoluteHourlyResidualJoules<1e-3,"Global first-law with windows, ground, solar, ventilation, HVAC",r.MaxAbsoluteHourlyResidualJoules);
Check(r.Hours.All(x=>x.SharedWallNodeTemperatures["P12"].Count==5),"One shared nodal wall state");
Check(r.Hours.All(x=>x.InsideSurfaceTemperatureCelsius.ContainsKey("P12/A")&&x.InsideSurfaceTemperatureCelsius.ContainsKey("P12/B")),"Both room-facing surfaces exist");
Check(r.Hours.Any(x=>x.SolarGainsWatts["Z1"]>0),"Window solar transmission routed into zone");
Check(r.Hours.All(x=>Math.Abs(x.DeliveredHvacWatts["Z1"])<=800+1e-8),"Rated heater/cooler capacity limits honored");
Check(r.Hours.All(x=>x.AirTemperatureCelsius.Values.All(double.IsFinite)),"Finite coupled zone temperatures");
var noWin=U.Calculate(new[]{Input("Z1","A",false),Input("Z2","B",false)},new[]{wall});
Check(Math.Abs(r.Hours[12].AirTemperatureCelsius["Z1"]-noWin.Hours[12].AirTemperatureCelsius["Z1"])>1e-3,"Transparent window changes room temperature",r.Hours[12].AirTemperatureCelsius["Z1"]);
var z2Middle=z2 with {Elements=z2.Elements.Concat(new[]{z2.Elements.Single(e=>e.Kind==Iso52016ElementKind.OpaqueInterzone) with {ElementId="IZ:B2"}}).ToArray(),
    Boundary=z2.Boundary with { AdjacentSurfaceTemperatureCelsiusByElementId=new Dictionary<string,IReadOnlyList<double>> {
        ["IZ:B"]=Series(_=>20),["IZ:B2"]=Series(_=>20) }} };
var three=U.Calculate(new[]{z1,z2Middle,Input("Z3","C")},
    new[]{wall,new N.Wall("P23","Z2","Z3",15,1,300000)},maximumMatrixNodes:300,
    faceOwnership:new[]{new U.PhysicalFaceOwnership("P12","IZ:A","IZ:B"),new U.PhysicalFaceOwnership("P23","IZ:B2","IZ:C")});
Check(three.Hours.Count==hours,"Three zones / two walls and envelope");
Check(Math.Abs(three.PhysicalWallHeatCapacityJoulesPerKelvin-9000000)<1e-6,"Two physical wall masses only once");
Check(three.MaxAbsoluteHourlyResidualJoules<2e-3,"Three-zone global first-law with full envelope",three.MaxAbsoluteHourlyResidualJoules);
Check(three.Hours[^1].AirTemperatureCelsius.ContainsKey("Z3"),"Third zone solved monolithically");
var warm=U.Calculate(new[]{z1 with{Boundary=z1.Boundary with{InternalHeatGainsWatts=Series(_=>1000)}},z2},new[]{wall});
Check(Math.Abs(warm.Hours[14].AirTemperatureCelsius["Z2"]-r.Hours[14].AirTemperatureCelsius["Z2"])>1e-5,
    "Heat transfers through physical shared wall",warm.Hours[14].AirTemperatureCelsius["Z2"]);
Reject(()=>U.Calculate(new[]{z1,z2},new[]{wall,wall}),"Duplicate PairId rejected");
Reject(()=>U.Calculate(new[]{z1,z2},new[]{wall with{ZoneB="BAD"}}),"Unknown zone rejected");
Reject(()=>U.Calculate(new[]{z1,z2 with{Elements=z2.Elements.Where(e=>e.Kind!=Iso52016ElementKind.OpaqueInterzone).ToArray()}},new[]{wall}),"Missing mirrored face rejected");
Reject(()=>U.Calculate(new[]{z1,z2},new[]{wall},maximumMatrixNodes:10),"Too large matrix rejected");
Reject(()=>U.Calculate(new[]{z1 with{InteractiveInternalGainsController=new DummyController()},z2},new[]{wall}),"Dynamic lighting controller requires transactional interface");
Reject(()=>U.Calculate(new[]{z1 with{Boundary=z1.Boundary with{DurationSeconds=Series(_=>900)}},z2},new[]{wall}),"Unsynchronized time bases rejected");
Reject(()=>U.Calculate(new[]{z1 with{Boundary=z1.Boundary with {
    IncidentSolarIrradianceByOrientationWattsPerSquareMetre=new Dictionary<string,IReadOnlyList<double>>{{"SOUTH",Series(_=>-1)}}
}},z2},new[]{wall}),"Negative irradiation rejected");
Reject(()=>U.Calculate(new[]{z1 with {DynamicTransparentStatesByElementId=new Dictionary<string,IReadOnlyList<Iso52016HourlyTransparentState>> {
    ["WIN-Z1"]=Enumerable.Repeat(new Iso52016HourlyTransparentState("CHANGED_U",1.2,.2,.3,source),hours).ToArray()
}},z2},new[]{wall}),"Unqualified dynamic transparent U rejected");

// Explicit daylight and solar heat reduction from a source-owned scheduled g-state.
var clear=z1 with{ DynamicTransparentStatesByElementId=new Dictionary<string,IReadOnlyList<Iso52016HourlyTransparentState>> {
    ["WIN-Z1"]=Enumerable.Repeat(new Iso52016HourlyTransparentState("OPEN",1.5,.45,.7,source),hours).ToArray()
}};
var shaded=z1 with{ DynamicTransparentStatesByElementId=new Dictionary<string,IReadOnlyList<Iso52016HourlyTransparentState>> {
    ["WIN-Z1"]=Enumerable.Repeat(new Iso52016HourlyTransparentState("CLOSED_SAME_U",1.5,.10,.2,source),hours).ToArray()
}};
var clearResult=U.Calculate(new[]{clear,z2},new[]{wall});
var shadedResult=U.Calculate(new[]{shaded,z2},new[]{wall});
Check(clearResult.Hours[12].SolarGainsWatts["Z1"]>shadedResult.Hours[12].SolarGainsWatts["Z1"],
    "Qualified scheduled transparent g-state reduces solar entering zone");
Check(shadedResult.MaxAbsoluteHourlyResidualJoules<1e-3,
    "Scheduled transparent state retains global first-law",shadedResult.MaxAbsoluteHourlyResidualJoules);
// R2 physically layered interzone wall in the same full exterior-envelope matrix.
var layered=Iso52016LayeredWallDiscretization.FromLayers(new[]{
    new Iso52016PhysicalWallLayer("CONCRETE",.2,1.7,2300,900,4),
    new Iso52016PhysicalWallLayer("WOOL",.05,.04,45,840,2)});
var layeredWall=wall with{
    ComponentThermalResistanceSquareMetreKelvinPerWatt=layered.ComponentResistanceSquareMetreKelvinPerWatt,
    ArealHeatCapacityJoulesPerSquareMetreKelvin=layered.ArealHeatCapacityJoulesPerSquareMetreKelvin,
    LayeredDiscretization=layered};
var layeredInputs=new[]{z1 with {Elements=z1.Elements.Select(e=>e.Kind==Iso52016ElementKind.OpaqueInterzone?
        e with{ComponentThermalResistanceSquareMetreKelvinPerWatt=layered.ComponentResistanceSquareMetreKelvinPerWatt,
            ArealHeatCapacityJoulesPerSquareMetreKelvin=layered.ArealHeatCapacityJoulesPerSquareMetreKelvin}:e).ToArray()},
    z2 with {Elements=z2.Elements.Select(e=>e.Kind==Iso52016ElementKind.OpaqueInterzone?
        e with{ComponentThermalResistanceSquareMetreKelvinPerWatt=layered.ComponentResistanceSquareMetreKelvinPerWatt,
            ArealHeatCapacityJoulesPerSquareMetreKelvin=layered.ArealHeatCapacityJoulesPerSquareMetreKelvin}:e).ToArray()}};
var layeredResult=U.Calculate(layeredInputs,new[]{layeredWall});
Check(Math.Abs(layeredResult.PhysicalWallHeatCapacityJoulesPerKelvin-15*415890)<1e-5,
    "One physical concrete/wool layer heat capacity in full envelope matrix");
Check(layeredResult.Hours[0].SharedWallNodeTemperatures["P12"].Count==8,
    "Layered 6 thermal cells and both surfaces retained in unified state");
Check(layeredResult.MaxAbsoluteHourlyResidualJoules<1e-3,
    "Physical layered wall + full envelope first-law",layeredResult.MaxAbsoluteHourlyResidualJoules);

// R4: one preview for ALL zones, one accepted commit after first-law closure.
var sourceTx=new TestTransactionSource();
var txResult=U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:sourceTx);
Check(txResult.Hours.Count==hours,"R4 transactional core covers complete time axis",txResult.Hours.Count);
Check(sourceTx.PreviewCount==hours,"R4 source preview exactly once per hour",sourceTx.PreviewCount);
Check(sourceTx.CommitCount==hours,"R4 source accepted commit exactly once per hour",sourceTx.CommitCount);
Check(sourceTx.PriorAirCausal,"R4 no partial current-hour state leaked to another zone");
Check(txResult.MaxAbsoluteHourlyResidualJoules<1e-3,"R4 first-law includes actual physical source terms",txResult.MaxAbsoluteHourlyResidualJoules);
Check(Math.Abs(txResult.Hours[3].AirTemperatureCelsius["Z1"]-r.Hours[3].AirTemperatureCelsius["Z1"])>1e-3,
    "R4 physical ventilation and sensible injection change temperature");
// The source-exact ventilation H replaces, NOT sums with, scheduled H.
var withoutVent=Input("Z1","A") with{Boundary=z1.Boundary with{
    VentilationHeatTransferCoefficientWattsPerKelvin=Series(_=>0)}};
var withoutVentZ2=Input("Z2","B") with{Boundary=z2.Boundary with{VentilationHeatTransferCoefficientWattsPerKelvin=Series(_=>0)}};
var noVentReference=U.Calculate(new[]{withoutVent,withoutVentZ2},new[]{wall});
var replace=new TestTransactionSource(0,0);
var withoutReceiptVent=U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:replace);
Check(Math.Abs(noVentReference.Hours[4].AirTemperatureCelsius["Z1"]-
    withoutReceiptVent.Hours[4].AirTemperatureCelsius["Z1"])<1e-7,
    "R4 physical zero ventilation replaces prior scheduled ventilation without double count");
var incomplete=new TestTransactionSource(0,0,invalidAt:0,invalidKind:"missing");
Reject(()=>U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:incomplete),
    "R4 incomplete physical zone coverage fails closed");
Check(incomplete.CommitCount==0,"R4 invalid hour does not commit");
var poison=new TestTransactionSource(0,0,invalidAt:2,invalidKind:"nan");
Reject(()=>U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:poison),
    "R4 nonfinite physical receipt fails closed");
Check(poison.CommitCount==2,"R4 failed third hour not committed",poison.CommitCount);
var wrongHour=new TestTransactionSource(0,0,invalidAt:0,invalidKind:"wronghour");
Reject(()=>U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:wrongHour),
    "R4 source cannot change accepted clock index");
Check(wrongHour.CommitCount==0,"R4 wrong-hour rejected before commit");
var unknown=new TestTransactionSource(0,0,invalidAt:0,invalidKind:"unknown");
Reject(()=>U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:unknown),
    "R4 unknown zone source fails closed");
// WP-05 R5: a whole-hour nonlinear source must replay without modifying
// committed AHU/control state and may accept each hour only once.
var iterative=new TestIterativeSource();
var nonlinear=U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:iterative);
Check(nonlinear.CoupledIterationsByHour.Count==hours,"R5 every coupled hour has iteration evidence");
Check(nonlinear.CoupledIterationsByHour.All(x=>x>1&&x<=40),"R5 iterations are genuinely repeated, not one preview",string.Join(",",nonlinear.CoupledIterationsByHour.Take(5)));
Check(iterative.CommitCount==hours,"R5 one commit for each globally accepted hour",iterative.CommitCount);
Check(iterative.CandidateCount>hours,"R5 repeated trial previews of all zones",iterative.CandidateCount);
Check(iterative.CausalPreviousState,"R5 trial reads only previous accepted hour state");
Check(nonlinear.MaxAbsoluteHourlyResidualJoules<1e-3,"R5 first law maintained with nonlinear source",nonlinear.MaxAbsoluteHourlyResidualJoules);
Check(Math.Abs(nonlinear.Hours[12].AirTemperatureCelsius["Z1"]-txResult.Hours[12].AirTemperatureCelsius["Z1"])>1e-4,
    "R5 temperature-dependent source changes coupled thermal result");
var diverging=new TestIterativeSource("unstable");
Reject(()=>U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:diverging),
    "R5 nonconvergent source is rejected without accepting first hour");
Check(diverging.CommitCount==0,"R5 failed nonlinear hour not committed",diverging.CommitCount);
var changingOwner=new TestIterativeSource("owner");
Reject(()=>U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:changingOwner),
    "R5 source ownership cannot change during Picard iteration");
Check(changingOwner.CommitCount==0,"R5 changed source identity never committed");
var incompleteTrial=new TestIterativeSource("incomplete");
Reject(()=>U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:incompleteTrial),
    "R5 incomplete trial-zone coverage fails closed");
Check(incompleteTrial.CommitCount==0,"R5 incomplete trial never committed");
// Source-backed capacity must clip actual delivered thermal power (not an
// ideal source supplied by the solver); no receipt is production-eligible.
var limitedSource=new TestTransactionSource(0,0,availablePower:125);
var limited=U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:limitedSource);
Check(limited.Hours.All(x=>x.DeliveredHvacWatts.Values.All(v=>Math.Abs(v)<=125+1e-8)),
    "R5 source-exact equipment power bounds delivered HVAC W");
Check(limited.MaxAbsoluteHourlyResidualJoules<1e-3,
    "R5 energy conservation with plant cap and unmet thermostat demand");
Check(limitedSource.CommitCount==hours,"R5 actual-capacity source one accepted commit per hour");
var noPlant=new TestTransactionSource(0,0,availablePower:0);
var unavailable=U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:noPlant);
Check(unavailable.Hours.All(x=>x.DeliveredHvacWatts.Values.All(v=>v==0)),
    "R5 unavailable plant never produces fictitious heating or cooling");
Check(unavailable.Hours.Any(x=>x.UnmetHeatingSetpointKelvin.Values.Any(v=>v>1e-5) ||
    x.UnmetCoolingSetpointKelvin.Values.Any(v=>v>1e-5)),
    "R5 unmet operative temperature is explicitly recorded under zero available power");
var invalidPlant=new TestTransactionSource(0,0,availablePower:-1);
Reject(()=>U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:invalidPlant),
    "R5 invalid plant capacity refused before first hour commit");
Check(invalidPlant.CommitCount==0,"R5 invalid plant capacity not committed");
var badSettings=new TestIterativeSource("badsettings");
Reject(()=>U.Calculate(new[]{z1,z2},new[]{wall},physicalHourlySource:badSettings),
    "R5 invalid iteration policy rejected before any preview");
Check(badSettings.CommitCount==0,"R5 invalid policy never committed");
Console.WriteLine($"WP05_R5_GATE checks={checks} failures={fail}");
return fail==0?0:1;
class DummyController : IIso52016HourlyInternalGainsController
{
    public void BeginSimulation(Iso52016HourlySolverInput input){}
    public double ResolveInternalHeatGainsWatts(Iso52016HourlyInternalGainsObservation observation)=>0;
    public void CommitStep(Iso52016HourlyInternalGainsObservation finalObservation,double signedLoadWatts){}
}

sealed class TestTransactionSource : IIso52016MultizoneHourSource
{
    private readonly double _heat,_vent;
    private readonly double? _availablePower;
    private readonly int _invalidAt;
    private readonly string _invalidKind;
    private int _next;
    private IReadOnlyDictionary<string,double>? _accepted;
    public int PreviewCount{get;private set;}
    public int CommitCount{get;private set;}
    public bool PriorAirCausal{get;private set;}=true;
    public TestTransactionSource(double heat=100,double vent=40,int invalidAt=-1,string invalidKind="",double? availablePower=null)
    { _heat=heat;_vent=vent;_invalidAt=invalidAt;_invalidKind=invalidKind;_availablePower=availablePower;}
    public Iso52016MultizoneHourPreview Preview(int hour,IReadOnlyDictionary<string,double> previousAirCelsius)
    {
        PreviewCount++;
        if(hour!=_next)throw new InvalidOperationException("R4 TEST: non-causal source preview");
        if(_accepted is not null)
            foreach(var (id,value) in _accepted)
                PriorAirCausal &= Math.Abs(previousAirCelsius[id]-value)<1e-9;
        var one=new Iso52016MultizoneZoneSource(_vent,10,_heat,_heat>0?25:0,"MODEL:R4:ACTUAL_FLOW");
        var two=new Iso52016MultizoneZoneSource(0,20,0,0,"MODEL:R4:ACTUAL_FLOW");
        if(_availablePower is { } cap)
        {
            one=one with {ActualAvailableHeatingWatts=cap,ActualAvailableCoolingWatts=cap,PlantCapacitySourceId="MODEL:R5:PLANT_CAPACITY"};
            two=two with {ActualAvailableHeatingWatts=cap,ActualAvailableCoolingWatts=cap,PlantCapacitySourceId="MODEL:R5:PLANT_CAPACITY"};
        }
        var zones=new Dictionary<string,Iso52016MultizoneZoneSource>{{"Z1",one},{"Z2",two}};
        if(hour==_invalidAt)
        {
            if(_invalidKind=="nan")zones["Z1"]=one with{VentilationHWattsPerKelvin=double.NaN};
            if(_invalidKind=="missing")zones.Remove("Z2");
            if(_invalidKind=="unknown")zones["Z9"]=two;
        }
        return new(hour+(_invalidAt==hour&&_invalidKind=="wronghour"?1:0),zones);
    }
    public void CommitAcceptedHour(int hour,IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    {
        if(hour!=_next || Math.Abs(accepted.HourEnergyBalanceResidualJoules)>1e-3)
            throw new InvalidOperationException("R4 TEST: invalid/duplicate accepted commit");
        _next++;CommitCount++;_accepted=accepted.AirTemperatureCelsius;
    }
}

sealed class TestIterativeSource : IIso52016IterativeMultizoneHourSource
{
    readonly string _behavior;
    int _next;
    IReadOnlyDictionary<string,double>? _accepted;
    public int CommitCount {get;private set;}
    public int CandidateCount {get;private set;}
    public bool CausalPreviousState {get;private set;}=true;
    public Iso52016CoupledHourSettings CoupledSettings => _behavior switch
    {
        "unstable"=>new(MaximumIterations:4,TemperatureToleranceKelvin:1e-12,SensibleSourceToleranceWatts:1e-12,
            VentilationToleranceWattsPerKelvin:1e-12,Relaxation:1),
        "badsettings"=>new(MaximumIterations:0),
        _=>new(MaximumIterations:40,TemperatureToleranceKelvin:1e-4,SensibleSourceToleranceWatts:0.05,
            VentilationToleranceWattsPerKelvin:1e-5,Relaxation:0.7)
    };
    public TestIterativeSource(string behavior="") { _behavior=behavior; }
    static Iso52016MultizoneHourPreview Make(int hour,double conv,double radiant=0,
        string owner="MODEL:R5:ITERATIVE") => new(hour,new Dictionary<string,Iso52016MultizoneZoneSource>(StringComparer.Ordinal)
        {
            ["Z1"]=new(0,20,conv,radiant,owner),
            ["Z2"]=new(0,20,0,0,"MODEL:R5:ITERATIVE:Z2")
        });
    public Iso52016MultizoneHourPreview Preview(int hour,IReadOnlyDictionary<string,double> previousAirCelsius)
    {
        if(hour!=_next)throw new InvalidOperationException("R5 TEST noncausal clock");
        if(_accepted is not null)
            CausalPreviousState &= _accepted.All(x=>Math.Abs(previousAirCelsius[x.Key]-x.Value)<1e-9);
        return Make(hour,100);
    }
    public Iso52016MultizoneHourPreview PreviewCandidate(int hour,
        IReadOnlyDictionary<string,double> previousAcceptedAirCelsius,
        IReadOnlyDictionary<string,double> provisionalAirCelsius,
        IReadOnlyDictionary<string,double> provisionalMeanRadiantCelsius,int iteration)
    {
        if(hour!=_next || provisionalAirCelsius.Count!=2 || provisionalMeanRadiantCelsius.Count!=2)
            throw new InvalidOperationException("R5 TEST missing global source states");
        CandidateCount++;
        if(_accepted is not null)
            CausalPreviousState &= _accepted.All(x=>Math.Abs(previousAcceptedAirCelsius[x.Key]-x.Value)<1e-9);
        if(_behavior=="unstable")return Make(hour,iteration%2==0?1000:-1000);
        if(_behavior=="owner")return Make(hour,100,owner:"MODEL:R5:SWAPPED");
        if(_behavior=="incomplete")return new(hour,new Dictionary<string,Iso52016MultizoneZoneSource>
            {{"Z1",new(0,20,100,0,"MODEL:R5:ITERATIVE")}});
        // mild temperature/MRT dependency to exercise cross-zone Picard convergence
        var heat=100-2*(provisionalAirCelsius["Z1"]-20)-1*(provisionalMeanRadiantCelsius["Z2"]-20);
        return Make(hour,heat);
    }
    public void CommitAcceptedHour(int hour,IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    {
        if(hour!=_next || Math.Abs(accepted.HourEnergyBalanceResidualJoules)>1e-3)
            throw new InvalidOperationException("R5 TEST failed commit");
        CommitCount++;_next++;_accepted=accepted.AirTemperatureCelsius;
    }
}
