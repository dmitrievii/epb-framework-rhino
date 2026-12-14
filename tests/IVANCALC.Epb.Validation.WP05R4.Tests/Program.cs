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
Console.WriteLine($"WP05_R4_GATE checks={checks} failures={fail}");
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
    private readonly int _invalidAt;
    private readonly string _invalidKind;
    private int _next;
    private IReadOnlyDictionary<string,double>? _accepted;
    public int PreviewCount{get;private set;}
    public int CommitCount{get;private set;}
    public bool PriorAirCausal{get;private set;}=true;
    public TestTransactionSource(double heat=100,double vent=40,int invalidAt=-1,string invalidKind="")
    { _heat=heat;_vent=vent;_invalidAt=invalidAt;_invalidKind=invalidKind;}
    public Iso52016MultizoneHourPreview Preview(int hour,IReadOnlyDictionary<string,double> previousAirCelsius)
    {
        PreviewCount++;
        if(hour!=_next)throw new InvalidOperationException("R4 TEST: non-causal source preview");
        if(_accepted is not null)
            foreach(var (id,value) in _accepted)
                PriorAirCausal &= Math.Abs(previousAirCelsius[id]-value)<1e-9;
        var one=new Iso52016MultizoneZoneSource(_vent,10,_heat,_heat>0?25:0,"MODEL:R4:ACTUAL_FLOW");
        var two=new Iso52016MultizoneZoneSource(0,20,0,0,"MODEL:R4:ACTUAL_FLOW");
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
