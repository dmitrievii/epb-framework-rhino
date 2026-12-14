using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.TechnicalSystems;
using IVANCALC.Epb.Core.Building;

int passed=0;
void Yes(bool b,string name){if(!b)throw new Exception("FAIL "+name);passed++;}
void Fail(Action a,string name){try{a();throw new Exception("MISSED REJECTION "+name);}catch(InvalidOperationException e){if(e.Message.StartsWith("MISSED REJECTION"))throw;passed++;}}
var p=new En15316Part48ProductRating(10,6,80,null,10,11,"MANUFACTURER:STOVE","TEST:FUEL");
var a=new En15316Part48HeaterAuthoring("SYS","STOVE","ROOM","FUEL",
    En15316Part48HeaterFamily.LocalStove,En15316Part48PowerControl.OnOff,
    En15316Part48EvidenceBasis.ManufacturerDeclared,En15316Part48FuelHeatingValueBasis.Net,
    En15316Part48AirMoverOwner.NotApplicable,null,"ZONE_MANAGER:TEST","NATIONAL:AT2025",p,
    Array.Empty<En15316Part48StaticParameter>(),Array.Empty<En15316Part48DedicatedRoomTransfer>(),
    Array.Empty<En15316Part48AuxiliaryDevice>(),
    new En15316Part48WaterConnection("CIRCUIT","WATER_OWNER",2,false,"MANUFACTURER:WATER"));
var f=En15316Part48FrozenValidator.Freeze(a);
var n=8760;
var h=Enumerable.Range(0,n).Select(i=>new En48HourlyGeneratorStep(i,new DateTime(2025,1,1).AddHours(i).Month,
    "STOVE","ROOM",1,1,1,0,i==0?1:0,2,0,0,false,"ISO52016:ROOM:2025:"+i,"CONTROL:"+i)).ToArray();
var mm=new double[12];mm[0]=1;
var gen=new En48NativeHourlyGenerationLedger("SITE",2025,"SYS","ROOM",h,
    new double[12],new double[12],mm,new double[12],new double[12],new double[12],
    En15316Part48NativeHourlyCoupling.EvidenceBoundary);
var tank=new PhysicalStorageRuntime.Definition(1000,1,0.00116,0,20,15,85,10,10,"ZONE_MANAGER:TANK");
En48HydronicStorageBridge.AuthoredBinding Binding(double source=70,double demand=0.6)
    =>new("STOVE","CIRCUIT","TANK","SYS","ROOM","SITE",2025,tank,40,
        Enumerable.Repeat(source,n).ToArray(),Enumerable.Range(0,n).Select(i=>i==0?demand:0d).ToArray(),
        Enumerable.Repeat(35d,n).ToArray(),"ZONE_MANAGER:TEST");
var receipt=En48HydronicStorageBridge.Accept(gen,f,Binding());
Yes(receipt.Hours.Count==n,"8760 storage steps");
Yes(Math.Abs(receipt.GeneratorOutputKwh-1)<1e-9,"one source charge");
Yes(Math.Abs(receipt.AcceptedChargeKwh-1)<1e-9,"charge accepted");
Yes(Math.Abs(receipt.DeliveredKwh-0.6)<1e-8,"circuit delivered");
Yes(Math.Abs(receipt.StoredEnergyChangeKwh-0.4)<1e-7,"tank energy inventory");
Yes(Math.Abs(receipt.GeneratorOutputKwh-receipt.DeliveredKwh-receipt.LossKwh-receipt.StoredEnergyChangeKwh)<1e-7,"global tank closure");
Yes(receipt.Boundary.Contains("NON_ADDITIVE",StringComparison.Ordinal),"not double posted");
Fail(()=>En48HydronicStorageBridge.Accept(gen,f,Binding() with{HeaterId="OTHER"}),"wrong stove");
Fail(()=>En48HydronicStorageBridge.Accept(gen,f,Binding() with{HydronicCircuitId="OTHER"}),"wrong circuit");
Fail(()=>En48HydronicStorageBridge.Accept(gen,f,Binding() with{PhysicalTankId=""}),"tank must be identified");
Fail(()=>En48HydronicStorageBridge.Accept(gen,f,Binding() with{FrozenSourceReference="CALCULATE:"}),"no zone manager");
Fail(()=>En48HydronicStorageBridge.Accept(gen,f,Binding() with{ClimateScenarioId="REFERENCE"}),"climate mismatch");
Fail(()=>En48HydronicStorageBridge.Accept(gen,f,Binding() with{CalendarYear=2024}),"leap mismatch");
Fail(()=>En48HydronicStorageBridge.Accept(gen,f,Binding(source:30)),"reject no heat quality");
Fail(()=>En48HydronicStorageBridge.Accept(gen,f,Binding() with{Tank=tank with{MaximumChargePowerKilowatts=0.5}}),"reject produced but unaccepted generator heat");
Fail(()=>En48HydronicStorageBridge.Accept(gen,f,Binding() with{ActualGeneratorSupplyTemperatureCelsius=new double[3]}),"reject incomplete schedule");
Fail(()=>En48HydronicStorageBridge.Accept(gen with{Hours=h.Concat(h.Take(1)).ToArray()},f,Binding()),"reject duplicate hour");
Fail(()=>En48HydronicStorageBridge.Accept(gen with{Hours=h.Select((x,i)=>i==0?x with{AvailableWaterHeatKwh=3}:x).ToArray()},f,Binding()),"reject excessive water output");
Fail(()=>En48HydronicStorageBridge.Accept(gen,f,Binding() with{InitialTankTemperatureCelsius=99}),"reject impossible initial state");
var hourly=new EpbThermalBalanceHourlyResult(
    Enumerable.Range(0,n+2).Select(i=>i>=2&&i<26?5000d:0d).ToArray(),new double[n+2],
    new double[n+2],new double[n+2],new double[n+2],2,n);
var zone=new EpbThermalBalanceZoneResult("ROOM",
    new[]{new EpbThermalBalanceMonthResult(1,120,0,null,null,null,null,null,null,null,null,null,null)},120,0,Hourly:hourly);
var thermal=new EpbThermalBalanceResult("ISO",EpbThermalBalanceMethod.Hourly,"Hourly",
    "EN ISO 52016-1",new[]{zone},120,0,Array.Empty<string>(),
    Array.Empty<IVANCALC.Epb.Core.Provenance.EpbSourceReference>());
var measured=h.Select((x,i)=>x with{ActualDirectRoomHeatKwh=i<24?5:0}).ToArray();
var room=new En48NativeHourlyGenerationLedger("SITE",2025,"SYS","ROOM",measured,
    new double[12],new double[12],new double[12],new double[12],new double[12],new double[12],"SOURCE");
ThermalFeedbackRuntime.ValidateDeliveredHeat(thermal,new[]{room});Yes(true,"physical zone-generator equality");
Fail(()=>ThermalFeedbackRuntime.ValidateDeliveredHeat(thermal,new[]{room with{Hours=measured.Select((x,i)=>i==0?x with{ActualDirectRoomHeatKwh=4}:x).ToArray()}}),"generator less than room heat");
Fail(()=>ThermalFeedbackRuntime.ValidateDeliveredHeat(thermal,Array.Empty<En48NativeHourlyGenerationLedger>()),"missing source");
Fail(()=>ThermalFeedbackRuntime.ValidateDeliveredHeat(thermal,new[]{room,room}),"duplicate source");
Console.WriteLine($"Stage6F4 physical tests {passed}/{passed} PASS");
