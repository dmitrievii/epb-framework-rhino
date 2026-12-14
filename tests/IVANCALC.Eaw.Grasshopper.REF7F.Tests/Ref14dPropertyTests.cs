using System.Reflection;
using System.Globalization;
using Grasshopper.Kernel;
using GH_IO.Serialization;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Analysis.Contracts;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

internal static class Ref14dPropertyTests
{
    public static void Run(BuildingModelSnapshot building)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        int n=0;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);Console.WriteLine("PASS "+name);n++;}
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        object? Edit(ZoneManagerComponent m,string method,params object?[] args)=>typeof(ZoneManagerComponent).GetMethod(method,flags)!.Invoke(m,args);
        EawZoneAssignmentPlan Plan(ZoneManagerComponent m){var da=new GH_TestDataAccess().WithInput(0,building);m.TestSolve(da);var p=(EawZoneAssignmentPlan)da.Data[0]!;if(p.IsPlaceholder)foreach(var e in ((EawDiagnosticsGoo)da.Data[9]!).Value.Entries)Console.WriteLine(e.Code+": "+e.Message);return p;}
        PropertyValue F(ZoneManagerComponent m,string key)=>(PropertyValue)Edit(m,"FunctionalProperty",key)!;
        PropertyValue P(ZoneManagerComponent m,string key)=>(PropertyValue)Edit(m,"SystemProperty",key)!;
        EawResolvedHourlyHeatingCircuit? Curve(ZoneManagerComponent m)=> (EawResolvedHourlyHeatingCircuit?)Edit(m,"HeatingCurve",new object?[]{null});
        bool Override(ZoneManagerComponent m,string key,double value)=>(bool)Edit(m,"TrySetFunctionalProfileOverride",new object?[]{key,value,null})!;
        var m=new ZoneManagerComponent();_=Plan(m);Edit(m,"SetMode","Functional");Edit(m,"ActivateSet","Default");Edit(m,"SetProfile","OFFICE");var initial=Plan(m);
        var h=F(m,"HeatingSetpoint");Check(h.Status=="AUTO"&&h.Auto==h.Effective&&h.Override=="—","Functional source default and effective value distinct from absent override");
        Check(Override(m,"HeatingSetpoint",22),"Functional explicit setpoint accepted");
        var changed=Plan(m);var h2=F(m,"HeatingSetpoint");Check(h2.Auto==h.Auto&&h2.Override=="22 °C"&&h2.Effective=="22 °C"&&h2.Status=="OVERRIDE","Functional automatic source unchanged by override");
        Check(changed.IndoorConditionsByZoneId["Z1"].HeatingSetpointCelsius==22&&changed.ValueFingerprint!=initial.ValueFingerprint,"Functional effective value reaches ordinary assignment fingerprint");
        Check(!Override(m,"HeatingSetpoint",double.NaN)&&!Override(m,"HeatingSetpoint",double.PositiveInfinity)&&F(m,"HeatingSetpoint")==h2,"Nonfinite override rejected without mutation");
        Edit(m,"ResetFunctionalProfileOverride","HeatingSetpoint");Check(F(m,"HeatingSetpoint")==h&&Plan(m).ValueFingerprint==initial.ValueFingerprint,"Functional reset restores source and fingerprint exactly");
        Check(Override(m,"DhwDemand",0)&&F(m,"DhwDemand").Override=="0 Wh/(m²·d)"&&F(m,"DhwDemand").Status=="OVERRIDE","Explicit zero is not Auto");
        Edit(m,"ResetFunctionalProfileOverride","DhwDemand");Check(F(m,"DhwDemand").Status=="AUTO","Zero reset restores Auto");
        Check(PropertyValue.Numeric("X","W",null,null,null,"test").Status=="UNRESOLVED","Missing default not fabricated as zero");
        Edit(m,"SetMode","Systems");Edit(m,"ActivateSet","Default");Edit(m,"SetSystemService","Heating","GAS_CONDENSING_BOILER");Edit(m,"SetSystemService","Cooling","AIR_COOLED_ROOM_COMPRESSION");Edit(m,"SetSystemService","Ventilation","NATURAL");var p0=Plan(m);
        var keys=new[]{"HeatingFlowDesign","HeatingReturnDesign","HeatingDistributionLength","HeatingRiserLength","HeatingBranchLength"};
        var original=keys.ToDictionary(k=>k,k=>P(m,k));
        foreach(var x in original)Console.WriteLine("PROPERTY original "+x.Key+" "+x.Value);
        Check(original.Values.All(x=>x.Status=="AUTO"&&x.Auto==x.Effective&&x.Effective!="Unavailable"),"All five H5056 pipe defaults resolved from actual owner");
        Check(Curve(m) is null,"No heating characteristic invented without source temperatures");
        var overrides=new[]{80d,40d,12d,9d,18d};
        for(int i=0;i<keys.Length;i++)Edit(m,"SetHeatingCircuitNumeric",keys[i],overrides[i]);
        Check(P(m,keys[0]).Status=="UNRESOLVED"&&P(m,keys[0]).Effective=="Unavailable","Heating snapshot invalidated immediately on edit");
        var p1=Plan(m);var observed=keys.ToDictionary(k=>k,k=>P(m,k));
        foreach(var x in observed)Console.WriteLine("PROPERTY edited "+x.Key+" "+x.Value);
        Check(observed.Values.All(x=>x.Status=="OVERRIDE")&&keys.Select((k,i)=>observed[k].Effective==PropertyValue.Number(overrides[i],observed[k].Unit)&&observed[k].Auto==original[k].Auto).All(x=>x),"H5056 five auto values independent of corresponding override");
        var def=p1.Systems!.Heating.Single().Data!.CoreDefinitions.Single();
        var d=H5056ResolvedHeatingEquipment.Distribution(def);
        Check(d.DesignFlowTemperatureCelsius==80&&d.DesignReturnTemperatureCelsius==40&&def.HeatingDistributionAuthoring?.DistributionLengthMetres==12&&def.HeatingDistributionAuthoring.RiserLengthMetres==9&&def.HeatingDistributionAuthoring.BranchLengthMetres==18,"Projected H5056 effective values equal typed input");
        Check(p1.ValueFingerprint!=p0.ValueFingerprint,"Physical input edit invalidates assignment fingerprint");
        for(int i=0;i<keys.Length;i++){
            Edit(m,"SetHeatingCircuitNumeric",keys[i],null);_=Plan(m);
            Check(P(m,keys[i]).Effective==observed[keys[i]].Auto&&P(m,keys[i]).Status=="AUTO","Individual reset matches projected default: "+keys[i]);
        }
        Check(Plan(m).ValueFingerprint==p0.ValueFingerprint,"All physical resets restore exact baseline fingerprint");
        Edit(m,"SetHeatingCircuitNumeric","HeatingFlowDesign",65d);Edit(m,"SetHeatingCircuitNumeric","HeatingReturnDesign",35d);
        Edit(m,"SetHeatingCircuitNumeric","HeatingCurveIndoor",20d);Edit(m,"SetHeatingCircuitNumeric","HeatingCurveOutdoorDesign",-12d);Edit(m,"SetHeatingCircuitNumeric","HeatingCurveLimit",16d);_=Plan(m);
        var curve=Curve(m);Check(curve is not null&&curve.DesignSupplyTemperatureCelsius==65&&curve.DesignReturnTemperatureCelsius==35,"Curve sourced from actual frozen ordinary heating circuit");
        var points=PropertyProjection.HeatingCurve(curve!);
        Check(points.Length==101&&points.All(x=>x==HourlyHeatingCircuitRuntime.Evaluate(curve!,x.OutdoorTemperatureCelsius,0,1)),"All 101 curve points bit-identical to existing hourly operator");
        Check(points[0].HeatingLoadFraction==1&&points[^1].HeatingLoadFraction==0&&points[0].EmitterSupplyTemperatureCelsius==65&&points[^1].EmitterSupplyTemperatureCelsius==20,"Heating curve design and limit endpoints");
        Check(points.All(x=>x.GeneratorRequiredSupplyTemperatureCelsius>=x.EmitterSupplyTemperatureCelsius&&x.IdealZoneHeatingDemandKilowattHours==0&&x.GeneratorHeatingRequestKilowattHours==0),"Preview does not fabricate demand or generator input");
        foreach(var i in new[]{0,25,50,75,100}){var q=points[i];Console.WriteLine(FormattableString.Invariant($"CURVE {q.OutdoorTemperatureCelsius:R} {q.EmitterSupplyTemperatureCelsius:R} {q.EmitterReturnTemperatureCelsius:R} {q.GeneratorRequiredSupplyTemperatureCelsius:R} {q.GeneratorRequiredReturnTemperatureCelsius:R}"));}
        var mid=points[50];Edit(m,"SetHeatingCircuitNumeric","HeatingFlowDesign",70d);Check(Curve(m) is null,"Heating curve invalidated before recompute");_=Plan(m);Check(PropertyProjection.HeatingCurve(Curve(m)!)[50].EmitterSupplyTemperatureCelsius>mid.EmitterSupplyTemperatureCelsius,"Heating curve reacts to actual circuit override");
        Edit(m,"SetHeatingCircuitNumeric","HeatingCurveLimit",null);Check(Curve(m) is null,"Partial curve declaration never shown as valid");
        // Clear all curve inputs before the ordinary capacity checks.
        Edit(m,"SetHeatingCircuitNumeric","HeatingCurveOutdoorDesign",null);Edit(m,"SetHeatingCircuitNumeric","HeatingCurveIndoor",null);
        Edit(m,"SetEmitterPower","Heating",4000d,"W");Edit(m,"SetEmitterPower","Cooling",5000d,"W");_=Plan(m);
        var hk="REF14C:HourlyHeatingCapacity:Z1";var ck="REF14C:HourlyCoolingCapacity:Z1";
        Check(P(m,hk).Auto=="4000 W"&&P(m,ck).Auto=="5000 W","Inherited capacity defaults use original resolver");
        Edit(m,"SetZoneCapacityOverride","Z1","Heating","Rated",0d);Edit(m,"SetZoneCapacityOverride","Z1","Cooling","Unlimited",null);_=Plan(m);
        var hv=P(m,hk);var cv=P(m,ck);
        Check(hv.Auto=="4000 W"&&hv.Override=="0 W"&&hv.Effective=="0 W"&&hv.Status=="OVERRIDE","Zero capacity separate from Auto");
        Check(cv.Auto=="5000 W"&&cv.Override.StartsWith("No rating")&&cv.Effective==cv.Override&&cv.Status=="OVERRIDE","Explicit no rating is distinct from inherited rating and physical nameplate");
        var chunk=new GH_Chunk();Edit(m,"WriteZoneCapacityOverrides",chunk);var m2=new ZoneManagerComponent();_=Plan(m2);Edit(m2,"SetMode","Functional");Edit(m2,"ActivateSet","Default");Edit(m2,"SetProfile","OFFICE");Edit(m2,"SetMode","Systems");Edit(m2,"ActivateSet","Default");Edit(m2,"SetSystemService","Heating","GAS_CONDENSING_BOILER");Edit(m2,"SetSystemService","Cooling","AIR_COOLED_ROOM_COMPRESSION");Edit(m2,"SetSystemService","Ventilation","NATURAL");Edit(m2,"SetEmitterPower","Heating",4000d,"W");Edit(m2,"SetEmitterPower","Cooling",5000d,"W");Edit(m2,"ReadZoneCapacityOverrides",chunk);_=Plan(m2);
        Console.WriteLine("RESTORED "+P(m2,hk)+"; "+P(m2,ck));Check(P(m2,hk)==hv&&P(m2,ck)==cv,"Existing GH_Chunk override persistence preserves property states");
        Edit(m,"SetZoneCapacityOverride","Z1","Heating","Inherit",null);Edit(m,"SetZoneCapacityOverride","Z1","Cooling","Inherit",null);_=Plan(m);
        Check(P(m,hk).Effective==hv.Auto&&P(m,ck).Effective==cv.Auto&&P(m,hk).Override=="—","Capacity reset restores inherited values");
        Edit(m,"SetSystemService","Heating","NOT_INSTALLED");_=Plan(m);Check(P(m,hk).Status=="INACTIVE"&&P(m,hk).Effective=="0 W","Not installed distinct from installed zero rating");
        // Two-zone shared mechanical owner with unequal volumes.
        building.Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G2",VolumeM3=900,ZoneIds=new[]{"Z1","Z2"}}};
        building.Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{"Z1","Z2"}}};
        building.Zones=new[]{new ZoneRecord{ZoneId="Z1",BuildingId="B",StoreyId="S",GeometryRevision="Z1G",LevelIndex=0,ComponentIndex=0,ExternalKey="One",VolumeM3=300,FloorAreaM2=100},new ZoneRecord{ZoneId="Z2",BuildingId="B",StoreyId="S",GeometryRevision="Z2G",LevelIndex=0,ComponentIndex=1,ExternalKey="Two",VolumeM3=600,FloorAreaM2=200}};
        var air=new ZoneManagerComponent();_=Plan(air);Edit(air,"SetMode","Functional");Edit(air,"ActivateSet","Default");Edit(air,"SetProfile","OFFICE");Edit(air,"SetMode","Systems");Edit(air,"ActivateSet","Default");Edit(air,"SetSystemService","Heating","GAS_CONDENSING_BOILER");Edit(air,"SetSystemService","Cooling","NOT_INSTALLED");Edit(air,"SetSystemService","Ventilation","MECHANICAL_AIR_RENEWAL");Edit(air,"SetVentilationAirflow","CUSTOM",600d,1d);var ap=Plan(air);
        var ak="REF14C:HourlyTerminalFlow:Z1";var bk="REF14C:HourlyTerminalFlow:Z2";
        Check(P(air,ak).Auto=="200 m³/h"&&P(air,bk).Auto=="400 m³/h","Airflow automatic defaults use actual unequal zone volumes");
        Edit(air,"SetZoneTerminalFlow","Z1",300d);Check(P(air,ak).Status=="UNRESOLVED","Airflow view rejects stale allocation");var editedAir=Plan(air);
        Check(P(air,ak).Auto=="200 m³/h"&&P(air,ak).Override=="300 m³/h"&&P(air,bk).Auto=="400 m³/h"&&P(air,bk).Effective=="300 m³/h","Conserved group override displayed independently from Auto");
        Check(editedAir.AirTerminalAllocations!.Single().FlowM3h.Values.Sum()==600,"Common AHU flow conserved");
        Edit(air,"SetZoneTerminalFlow","Z1",null);Check(Plan(air).ValueFingerprint==ap.ValueFingerprint&&P(air,ak).Status=="AUTO"&&P(air,bk).Effective=="400 m³/h","Group reset restores original property values and fingerprint");
        // Heterogeneous geometry produces an explicit range rather than a fictitious mean.
        Check(P(air,"HeatingBranchLength").Auto.StartsWith("Varies by zone"),"Different geometric defaults reported as range, not mean");
        Console.WriteLine($"REF14D PROPERTIES {n}/{n} PASS");
    }
}
