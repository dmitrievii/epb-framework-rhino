using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using H=IVANCALC.Eaw.Orchestration.H5056MonthlyHeatingGroups;
using R=IVANCALC.Eaw.Orchestration.H505xMonthlyGeneratorRequests;
using U=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedHeatingUpstream;
using G=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedHeatingGeneration;
using T=IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalService;
using S=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedSlidingHeatingUpstream;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;

const string src="M01-H-OPERATOR-FIXTURE: synthetic typed thermal and air boundary; not ordinary Calculate";
var state=new R.Scope(H5050ScenarioKind.RealReferenceClimate,"M01-H-typed-fixture-RK");
var zones=new[]{"Z1","Z2","Z3","Z4"};
var months=new[]{31,28,31,30,31,30,31,31,30,31,30,31};
var days=new[]{31,28,31,20,5,0,0,0,5,20,30,31};
var outdoor=new double[]{-2,0,4,8,13,18,20,19,14,9,4,0};
var zero=MonthlyValues<EnergyKWh>.Zero;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);checks++;}
void Reject(Action a,string name){try{a();}catch(InvalidOperationException){Check(true,name);return;}throw new Exception("Expected rejection: "+name);}
bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
string Ahu(string z)=>z is "Z1" or "Z2"?"AHU A/1":"AHU B%2";
string Heat(string z,bool independent)=>independent&&Ahu(z)=="AHU B%2"?"H2":"H1";
EawTechnicalSystemModel Graph(bool independent,bool common=false)
{
    EawEnergyPort Port(string id,string owner,EawEnergyPortDirection direction,T service,EawTransferMedium medium)=>
        new(id,owner,direction,EawEnergyDomain.Thermal,EawEnergyPortRole.UsefulService,service,medium,SourceId:src);
    var gen=new List<EawGeneratorUnit>();var circuits=new List<EawDistributionCircuit>();
    var emits=new List<EawEmissionSystem>();var assignments=new List<EawZoneEmissionAssignment>();
    var plants=new List<EawPlant>();var con=new List<EawSystemConnection>();
    foreach(var id in independent?new[]{"H1","H2"}:new[]{"H1"})
    {
        var services=T.SpaceHeating|T.AirHeating;
        gen.Add(new(id,"TEST.GAS_STANDARD_BOILER",services,[Port(id+":out",id,EawEnergyPortDirection.Output,services,EawTransferMedium.Water)],
            [new(services,id+":out",20)],src));
    }
    void Branch(string id,string owner,string generator,T service,string[] zs)
    {
        bool air=service==T.AirHeating;var medium=air?EawTransferMedium.Air:EawTransferMedium.Water;
        circuits.Add(new(id,air?"AHU.WATER_TO_AIR_COIL":"TEST.ROOM",service,EawTransferMedium.Water,
            [Port(id+":in",id,EawEnergyPortDirection.Input,service,EawTransferMedium.Water),Port(id+":out",id,EawEnergyPortDirection.Output,service,medium)],
            null,null,EawThermalQualityClass.Unspecified,null,owner,src));
        con.Add(new("LINK:"+id,generator+":out",id+":in",service,src));
        foreach(var z in zs)
        {
            var e=id+":"+z;
            emits.Add(new(e,"TEST.EMISSION",service,air?EawEmissionSupplyMode.AirSystem:EawEmissionSupplyMode.Circuit,
                [Port(e+":in",e,EawEnergyPortDirection.Input,service,medium)],src));
            assignments.Add(new(new ZoneId(z),e,service,EawEmissionAllocationMode.FullService,null,null,src));
            con.Add(new("LINK:"+e,id+":out",e+":in",service,src));
        }
    }
    if(common)Branch("ROOM-COMMON","ROOM-COMMON","H1",T.SpaceHeating,zones);
    else foreach(var z in zones)Branch("ROOM-"+z,z,Heat(z,independent),T.SpaceHeating,[z]);
    foreach(var a in new[]{"AHU A/1","AHU B%2"})
    {
        var zs=zones.Where(z=>Ahu(z)==a).ToArray();
        Branch(a+":HEAT",a,Heat(zs[0],independent),T.AirHeating,zs);
    }
    foreach(var g in gen)plants.Add(new(g.Id+":plant","TEST.PLANT",g.Services,[g.Id],[],
        circuits.Where(c=>con.Any(l=>l.FromPortId==g.Id+":out"&&l.ToPortId==c.Id+":in")).Select(c=>c.Id).ToArray(),null,src));
    return new("1",emits,assignments,circuits,gen,[],plants,con,[],src);
}
H.Input[] Inputs(bool independent,double secondScale=1,double nominal=20,double length=5)
{
    var emission=new H5056HeatingEmissionInput(H5056RoomControlType.ThermostaticValves,H5056EmitterType.RadiatorOrIndividualHeater,
        H5056HeatingCostAccountingType.Individual,true,src);
    var distribution=new H5056HeatingDistributionInput(60,40,H5056HeatingCircuitControlMode.Constant,emission.EmitterType,
        H5056PipeLocation.NotApplicable,H5056PipeInsulationRatio.ThreeThirds,true,
        H5056PipeLocation.NotApplicable,H5056PipeInsulationRatio.ThreeThirds,true,H5056PipeInsulationRatio.ThreeThirds,true,1,false,true,src);
    return zones.GroupBy(z=>Heat(z,independent)).Select(gr=>{
        var id=gr.Key;
        var boiler=new H5056GeneratorClassification(H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,"GAS_STANDARD_BOILER",null,nominal)
        {IndependentProductionGenerator=true,Section18BoilerFamily=H5056Section18BoilerFamily.Standard,ConstructionYear=2010,
            BoilerInstallation=new(H5056BoilerPlacement.Unconditioned,false,H5056AuxiliaryBurnerFanType.GasOrOil,H5056AuxiliaryComponentAge.From2004,src)};
        var circuits=gr.Select(z=>new U.CircuitDeclaration(new(id+":plant",id,new ZoneId(z),H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,true,false,
            "ZONE_MANAGER:OPERATOR_FIXTURE"),"ROOM-"+z,"PUMP-"+z,emission,distribution,length,.02,true,"ROOM-RECEIPT-"+z)).ToArray();
        var thermal=gr.Select(z=>{
            var scale=Ahu(z)=="AHU B%2"?secondScale:1;
            var period=Enumerable.Range(0,12).Select(m=>new H5056HeatingPeriodMonthResult(m+1,months[m],outdoor[m],null,null,null,
                500*scale,50,0,60,null,.1,.1,null,null,null,null,null,"synthetic",days[m]>0,false,false,days[m],(double)days[m]/months[m])
                {NumericalParameterHeating=2}).ToArray();
            // The executable heating days/fractions are explicit fixture inputs; temperature/boundary authority remains open.
            return new U.ZoneInput(new(new ZoneId(z),ClimateBasis.Reference,period,false,false,true,true,"fixture",src),50,50,20,8);
        }).ToArray();
        var air=gr.Select(z=>{
            var a=Ahu(z);var v=new VentilationId(a);var flow=a=="AHU A/1"?400:300;
            var def=new H5057RltDefinition(v,H5057SystemKind.ConstantVolumeProcess,H5057ConditioningKind.HeatingHumidificationCooling,src,
                MaximumVolumeFlowCubicMetresPerHour:flow,HeatRecoveryKind:H5057HeatRecoveryKind.Heat,HeatRecoveryFraction:.5)
            {SharedFanOwner=new("RLT:AHU:"+Uri.EscapeDataString(a),flow,zones.Where(q=>Ahu(q)==a).ToArray()),AirHeating=new(H5057AirHeatingTopology.CentralOutdoorAirIndirect,
                EmissionEfficiency:.9,TransferEfficiency:.95,SourceInputsClosed:true,SourceNote:src)};
            var q=V(m=>days[m]*(a=="AHU A/1"?2:1.5)*(a=="AHU B%2"?secondScale:1));
            var correction=V(m=>days[m]*.1);
            var result=new H5057ZoneResult(new ZoneId(z),v,def.SystemKind,def.Conditioning,
                MonthlyValues<AirChangeRatePerHour>.Zero,MonthlyValues<AirChangeRatePerHour>.Zero,zero,zero,q,zero,zero,correction,false,src);
            return new H.AirBranch(state,"AIR-RECEIPT-"+z,result,def);
        }).ToArray();
        return new H.Input(state,new(Ahu(gr.First()),id,boiler,circuits,true,src),thermal,air);
    }).ToArray();
}
H.Receipt Run(bool independent,H.Input[] inputs)=>H.Calculate(state,Graph(independent),inputs);
var input=Inputs(false);
var m01=Run(false,input);
Check(m01.Groups.Count==1&&m01.Groups[0].AhuOwnerIds.SequenceEqual(new[]{"AHU A/1","AHU B%2"}),"M01 one physical boiler two AHUs");
Check(m01.Groups[0].CanonicalAhuOwnerKeys.SequenceEqual(new[]{"RLT:AHU:AHU%20A%2F1","RLT:AHU:AHU%20B%252"})&&m01.Groups[0].Generation.AhuOwnerId=="RLT:AHU:AHU%20A%2F1","exact raw/escaped canonical owner mapping");
Reject(()=>Run(false,[input[0] with{Air=input[0].Air.Select(a=>a with{Definition=a.Definition with{SharedFanOwner=a.Definition.SharedFanOwner! with{OwnerKey=Ahu(a.Result.ZoneId.Value)}}}).ToArray()}]),"raw owner alias rejected");
Check(!m01.SourceInputsClosed&&!m01.StatutoryAdmission&&!m01.Inlets.SourceInputsClosed,"nonposting scope");
double maxResidual=0;
void Verify(H.Receipt result)
{
    foreach(var group in result.Groups)
    {
        var g=group.Generation;
        Check(g.ZoneHeat.AnnualSum>0&&g.AhuHeat.AnnualSum>0&&g.GasFuel.AnnualSum>0&&g.LocalAuxiliary.AnnualSum>0&&g.BurnerAuxiliary.AnnualSum>0,"positive room/air/fuel/auxiliary "+group.GeneratorId);
        for(int m=0;m<12;m++)
        {
            var zs=group.Upstream.Zones.Select(z=>z.Months[m]).ToArray();
            foreach(var z in zs)
            {
                var expected=Math.Max(0,z.Transfer+z.EmissionLoss+z.DistributionLoss+z.AirLoss-z.Utilization*(z.BaseGains+z.RecoverableHeating+z.RecoverableAir));
                Check(Near(z.PreparedCombined,expected)&&Near(z.PreparedCombined,z.ZoneResidual+z.AhuPrepared),"independent Eq74 and Eq188 partition month "+(m+1));
                Check(Near(z.RecoverableHeating,z.EmissionLoss+z.DistributionLoss),"conditioned loss recovery month "+(m+1));
                maxResidual=Math.Max(maxResidual,Math.Abs(z.PreparedCombined-expected));
            }
            foreach(var a in g.AirInlets)
            {
                var h=a.AirHeating;
                Check(Near(h.IndirectSupply[m],h.UsefulAirHeating[m]+h.EmissionLoss[m]+h.DistributionLoss[m]+h.TransferLoss[m])&&
                    Near(h.RecoverableLoss[m],h.EmissionLoss[m]+h.DistributionLoss[m]),"independent indirect heating partition month "+(m+1));
            }
            var residual=g.GasFuel[m]-g.RequiredHeat[m]-g.GenerationLoss[m];
            maxResidual=Math.Max(maxResidual,Math.Abs(residual));
            Check(Near(g.RequiredHeat[m],zs.Sum(z=>z.PreparedCombined))&&Near(residual,0)&&
                Near(g.LocalAuxiliary[m],zs.Sum(z=>z.PumpAuxiliary))&&Near(group.HeatingPumpRecovery[m],.5*g.LocalAuxiliary[m])&&
                g.MinimumShortfall[m]<=1e-8&&g.RequiredHeat[m]<=g.NominalKw*months[m]*24+1e-8,"one boiler balance and capacity month "+(m+1));
        }
    }
}
Verify(m01);
// Existing single-source calculation directly: identical operators, no new formula.
var oldSource=U.Bind(input[0].Installation,input[0].Thermal);
var oldAir=input[0].Air.Select(a=>new G.AirInlet(a.Result.ZoneId.Value,H5056AirHeatingCalculator.ResolveSharedNonPosting(a.Result,a.Definition))).ToArray();
var oldUp=U.Calculate(oldSource,input[0].Thermal,oldAir);
var old=G.Calculate(U.Materialize(oldSource,oldUp),oldAir);
Check(old.GasFuel.ToArray().SequenceEqual(m01.Groups[0].Generation.GasFuel.ToArray()),"legacy boiler kernel exact numerical parity");
var independent=Run(true,Inputs(true));Verify(independent);
Check(independent.Groups.Count==2&&independent.Groups.All(g=>g.AhuOwnerIds.Count==1),"M02 disjoint physical generator groups");
var perturbed=Run(true,Inputs(true,1.3));
Check(independent.Groups[0].Generation.GasFuel.ToArray().SequenceEqual(perturbed.Groups[0].Generation.GasFuel.ToArray())&&
    perturbed.Groups[1].Generation.RequiredHeat.AnnualSum>independent.Groups[1].Generation.RequiredHeat.AnnualSum,"independent group sensitivity without cross-group purchases");
var longer=Run(false,Inputs(false,length:10));
Check(longer.Groups[0].Upstream.Zones.Sum(z=>z.Months.Sum(m=>m.RecoverableHeating))>
    m01.Groups[0].Upstream.Zones.Sum(z=>z.Months.Sum(m=>m.RecoverableHeating)),"conditioned pipe loss recovery sensitivity");
Reject(()=>Run(false,[input[0] with{Air=input[0].Air.Skip(1).ToArray()}]),"missing air receipt");
Reject(()=>Run(false,[input[0] with{Air=input[0].Air.Append(input[0].Air[0]).ToArray()}]),"duplicate air receipt");
Reject(()=>Run(false,[input[0] with{Air=input[0].Air.Select((a,i)=>i==1?a with{SourceReceiptId=input[0].Air[0].SourceReceiptId}:a).ToArray()}]),"duplicate source receipt row");
Reject(()=>Run(false,[input[0] with{State=state with{ModelFingerprint="OTHER"}}]),"cross-state group");
Reject(()=>Run(false,[input[0] with{Air=input[0].Air.Select((a,i)=>i==1?a with{State=state with{ModelFingerprint="OTHER"}}:a).ToArray()}]),"cross-state air row");
Reject(()=>Run(false,[input[0] with{Installation=input[0].Installation with{AhuOwnerId="UNKNOWN"}}]),"unresolved AHU");
Reject(()=>Run(false,[input[0] with{Installation=input[0].Installation with{GeneratorId="UNKNOWN"}}]),"unresolved generator");
Reject(()=>Run(false,Inputs(false,nominal:.001)),"insufficient nameplate capacity");
Reject(()=>Run(true,Inputs(false)),"incomplete physical generator roster");
// R1-shaped common conditioned sliding operator fixture. Separate DHW
// prebalance is explicitly typed synthetic evidence, not an installed DHW purchase.
var h=input[0];var dhw=V(m=>K.Eq8MonthlyUsefulDhw(9,50,months[m]));
var recovery=V(m=>2.0);
var branches=h.Installation.Circuits.Select(c=>new S.Branch(c.Owner,"ROOM-COMMON",c.Emission,c.BranchLengthMetres,
    .25,.25,.25,100,new MonthlyValues<ThermalConductanceWattsPerKelvin>(Enumerable.Repeat(50.0,12)),
    new H5056ZonePreBalanceResult(c.Owner.ZoneId,new UsageProfileId("OFFICE"),H5056HeatingDhwPreset.NwgDistrictHeating60_35,
        50,50,dhw,recovery,new H5056RecoverableDhwBreakdown(50,1,1,0,0,2,20,8,"fixture","fixture",0,0,0),src),
    c.SourceId)).ToArray();
var physical=new S.Network("ROOM-COMMON","PUMP-COMMON",src,h.Installation.Circuits[0].Distribution with{
    CircuitControlMode=H5056HeatingCircuitControlMode.Sliding,DistributionLocation=H5056PipeLocation.Conditioned,RiserLocation=H5056PipeLocation.Conditioned},
    12,8,-12,.08,true,branches);
var thermal=h.Thermal.Select(z=>z with{Period=z.Period with{Months=z.Period.Months.Select((m,i)=>m with{RecoverableDhwLossesKilowattHours=recovery[i]}).ToArray()}}).ToArray();
var slidingInput=h with{Installation=h.Installation with{Circuits=Array.Empty<U.CircuitDeclaration>()},Thermal=thermal,SlidingNetwork=physical};
H.Receipt Sliding(H.Input i)=>H.Calculate(state,Graph(false,true),[i]);
var sliding=Sliding(slidingInput);var sr=sliding.Groups.Single().SlidingNetwork!;
Check(sr.Common.Any(m=>m.MainLoss>0&&m.RiserLoss>0)&&sr.Common.Select(m=>m.MeanCircuitCelsius).Distinct().Count()>1,"conditioned common main/riser and sliding curve");
Check(!sliding.SourceInputsClosed&&sliding.Groups[0].Generation.GasFuel.AnnualSum>0,"physical operator remains nonposting");
for(int m=0;m<12;m++)
{
    var common=sr.Common[m];var zs=sr.Upstream.Zones.Select(z=>z.Months[m]).ToArray();
    foreach(var z in zs)
    {
        var expected=Math.Max(0,z.Transfer+z.EmissionLoss+z.DistributionLoss+z.AirLoss-z.Utilization*(z.BaseGains+z.RecoverableHeating+z.RecoverableAir+recovery[m]));
        Check(Near(z.PreparedCombined,expected)&&Near(z.PreparedCombined,z.ZoneResidual+z.AhuPrepared)&&
            Near(z.RecoverableHeating,z.EmissionLoss+z.DistributionLoss),"sliding Eq74/Eq188 and DHW feedback month "+(m+1));
    }
    var branchLoss=zs.Sum(z=>K.Eq66MonthlyHeatingDistributionLoss(K.Eq67ConditionedHeatingPipeEquivalentPower(
        K.Eq69HeatingTemperatureDifferenceConditioned(common.MeanCircuitCelsius,20),0,0,0,0,0,0,5,z.BranchLinearWmK,z.BranchCorrection),0,common.HeatingDays,8));
    Check(Near(zs.Sum(z=>z.DistributionLoss),branchLoss+common.MainLoss+common.RiserLoss)&&
        Near(zs.Sum(z=>z.PumpAuxiliary),common.PumpAuxiliary)&&Near(common.PumpAuxiliary,.08*common.PumpHours)&&
        Near(common.PumpRecovery,sliding.Groups[0].HeatingPumpRecovery[m]),"single common physical network and pump month "+(m+1));
}
Reject(()=>Sliding(slidingInput with{SlidingNetwork=physical with{Branches=branches.Select((b,i)=>i==0?b with{MainFraction=.5}:b).ToArray()}}),"nonconservative common main shares");
Reject(()=>Sliding(slidingInput with{Thermal=h.Thermal}),"missing DHW prebalance feedback");
Reject(()=>Sliding(slidingInput with{SlidingNetwork=physical with{Branches=branches.Select((b,i)=>i==0?b with{TransmissionWattsPerKelvin=150}:b).ToArray()}}),"unequal sliding temperatures need authority");
Reject(()=>H.Calculate(state,Graph(false),[slidingInput]),"unresolved common circuit path");
var plantPhysical=physical with{CircuitId="H1:plant",OwnerKind=S.NetworkOwnerKind.Plant,Branches=branches.Select(b=>b with{CircuitId="ROOM-"+b.Owner.ZoneId.Value}).ToArray()};
var plantInput=slidingInput with{SlidingNetwork=plantPhysical};
var plant=H.Calculate(state,Graph(false),[plantInput]);
Check(plant.Groups.Single().Generation.GasFuel.ToArray().SequenceEqual(sliding.Groups.Single().Generation.GasFuel.ToArray()),"ordinary distinct branch circuits under one physical plant preserve numerical balance");
Reject(()=>H.Calculate(state,Graph(false),[plantInput with{SlidingNetwork=plantPhysical with{CircuitId="UNKNOWN"}}]),"unresolved physical common plant");
Reject(()=>H.Calculate(state,Graph(false),[plantInput with{Installation=plantInput.Installation with{Generator=plantInput.Installation.Generator with{NominalPowerKilowatts=19}}}]),"physical boiler rating differs from canonical graph");
Reject(()=>G.CalculateWithClosedAir(sr.Generation,sliding.Groups.Single().Generation.AirInlets),"source-open fixture cannot enter native closed air generator boundary");
var options=new JsonSerializerOptions{WriteIndented=true,Converters={new JsonStringEnumConverter()}};
Directory.CreateDirectory(args[1]);
File.WriteAllText(Path.Combine(args[1],"heating.json"),JsonSerializer.Serialize(new{Scope=src,Status="OPERATOR_LEVEL_NONPOSTING",Inputs=input,M01=m01,M02=independent,SlidingOperator=sliding,SlidingInput=slidingInput,PlantOwnedNetwork=plant,RecoverySensitivity=longer,MaxBalanceResidualKWh=maxResidual,Checks=checks},options));
Console.WriteLine($"HEATING OPERATOR PASS {checks}/{checks}; M01 annual room={m01.Groups[0].Generation.ZoneHeat.AnnualSum:R}, air={m01.Groups[0].Generation.AhuHeat.AnnualSum:R}, gas={m01.Groups[0].Generation.GasFuel.AnnualSum:R}, max residual={maxResidual:R}");
