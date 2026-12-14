using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace Repair8PipeTests;
public static class Checks
{
 public static int Run()
 {
  var n=0;
  void Ok(bool check,string what){n++;if(!check)throw new Exception("R8 "+what);Console.WriteLine("PASS R8 "+what);}
  void Near(double a,double b,string what){Ok(Math.Abs(a-b)<1e-8*Math.Max(1,Math.Abs(b)),what);}
  void Fail(Action a,string id){try{a();throw new Exception("No error "+id);}catch(InvalidOperationException e){Ok(e.Message.Contains(id),id);}}
  var model=new BuildingModelSnapshot{ModelId="R8",Zones=new[]{new ZoneRecord{ZoneId="Z",FloorAreaM2=125}}};
  var zone=new ZoneId("Z");
  var def=new H5056HeatingDhwDefinition(zone,H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,"FIXTURE");
  var generator=new EawHeatGeneratorData(H5056GeneratorKind.DistrictHeating,H5056EnergyCarrier.DistrictHeat,25,false,"FW",null,null,"GRID",null,null,null,null,null,new H5056SystemOverrides(),true,"TEST")
   {DeclaredHeatConversionEfficiency=1.0};
  var data=new EawHeatingSystemData(new[]{zone},
   new EawHeatEmissionData(new[]{zone},"Radiator","Control",70,55,Array.Empty<H5056SurfaceHeatingEnvelopeAssociation>(),true,"TEST"),
   null,null,generator,null,new[]{def},def.Preset,true,"TEST");
  var none=new EawPhysicalServiceCustomization("Heating",null,null,null,"TEST");
  Ok(HourlyHeatingCircuitResolver.Resolve(none,data,model) is null,"no late curve if editor did not supply temperatures");
  Fail(()=>HourlyHeatingCircuitResolver.Resolve(none with {HourlyIndoorDesignTemperatureCelsius=20},data,model),"REPAIR8-CIRCUIT-001");
  var config=none with{HourlyIndoorDesignTemperatureCelsius=20,HourlyOutdoorDesignTemperatureCelsius=-12,HourlyHeatingLimitTemperatureCelsius=16};
  var unresolved=HourlyHeatingCircuitResolver.Resolve(config,data,model)!;
  Ok(unresolved.NonRecoverableDistributionUaWattsPerKelvin is null,"unconditioned route without ambient remains unresolved");
  var configured=HourlyHeatingCircuitResolver.Resolve(config with {HourlyExternalPipeAmbientCelsius=10},data,model)!;
  var bf=B8110ReferenceGeometryConventions.ReferenceFloorAreaFromGrossFloorArea(125);
  var row=H5056HeatingDistributionCatalog.Resolve(def.Preset);
  var length=H5056HeatingDistributionCatalog.DefaultLengthMetres(bf,row.SystemUnitCount,row.EmitterType,H5056PipeSection.Distribution,row.SharedTwoPipeDistribution);
  var diameter=H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(125,H5056PipeSection.Distribution);
  var expected=length*H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(row.DistributionInsulation,diameter)*
   H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Distribution,row.DistributionInsulation,row.DistributionFittingsInsulated);
  Near(configured.NonRecoverableDistributionUaWattsPerKelvin!.Value,expected,"external pipe UA uses existing H5056 Tables 25–28 without parallel coefficients");
  Near(configured.DesignSupplyTemperatureCelsius,70,"design flow inherited from same normative circuit");
  Near(configured.DesignReturnTemperatureCelsius,55,"design return inherited from same normative circuit");
  Near(configured.EmitterExponent,1.3,"radiator exponent from H5056 Table 3");
  var step=HourlyHeatingCircuitRuntime.Evaluate(configured,-12,5,1);
  Near(step.NonRecoverableDistributionLossKilowattHours,expected*((70+55)/2d-10)/1000,"computed UA is operational in hourly energy balance");
  var explicitLength=12d;
  var amended=data with {CoreDefinitions=new[]{def with{HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:explicitLength)}}};
  var derived=HourlyHeatingCircuitResolver.Resolve(config with {HourlyExternalPipeAmbientCelsius=10},amended,model)!;
  Near(derived.NonRecoverableDistributionUaWattsPerKelvin!.Value,expected*explicitLength/length,"user pipe length replaces normative default in same H5056 definition");
  var hpDef=new H5056HeatingDhwDefinition(zone,H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,"HP");
  var indoorModel=data with{CoreDefinitions=new[]{hpDef},ResolvedPreset=hpDef.Preset,Emission=data.Emission! with{DesignSupplyTemperatureCelsius=40,DesignReturnTemperatureCelsius=30}};
  var zero=HourlyHeatingCircuitResolver.Resolve(config,indoorModel,model)!;
  Near(zero.NonRecoverableDistributionUaWattsPerKelvin!.Value,0,"all conditioned pipework does not count as external heat loss");
  var twoZoneModel=new BuildingModelSnapshot{ModelId="R8-2",Zones=new[]{new ZoneRecord{ZoneId="Z",FloorAreaM2=125},new ZoneRecord{ZoneId="Z2",FloorAreaM2=250}}};
  var zone2=new ZoneId("Z2");
  var secondDef=new H5056HeatingDhwDefinition(zone2,def.Preset,"FIXTURE2");
  var multi=data with{ZoneIds=new[]{zone,zone2},CoreDefinitions=new[]{def,secondDef}};
  var multiCurve=HourlyHeatingCircuitResolver.Resolve(config with {HourlyExternalPipeAmbientCelsius=10},multi,twoZoneModel)!;
  var bf2=B8110ReferenceGeometryConventions.ReferenceFloorAreaFromGrossFloorArea(250);
  var len2=H5056HeatingDistributionCatalog.DefaultLengthMetres(bf2,row.SystemUnitCount,row.EmitterType,H5056PipeSection.Distribution,row.SharedTwoPipeDistribution);
  var d2=H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(250,H5056PipeSection.Distribution);
  var loss2=len2*H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(row.DistributionInsulation,d2)*
     H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Distribution,row.DistributionInsulation,row.DistributionFittingsInsulated);
  Near(multiCurve.NonRecoverableDistributionUaWattsPerKelvin!.Value,expected+loss2,"two-zone UA sums H5056 PER-ZONE pipe geometry, not aggregate nominal circuit");
  Fail(()=>HourlyHeatingCircuitResolver.Resolve(config,multi with{CoreDefinitions=new[]{def,secondDef with{HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DesignFlowTemperatureCelsius:40,DesignReturnTemperatureCelsius:30)}}},twoZoneModel),"REPAIR8-CIRCUIT-005");
  Ok((config with{HeatingDesignSupplyCelsius=40,HeatingDesignReturnCelsius=30,HeatingDistributionLocation=H5056PipeLocation.Unconditioned}).HasOverrides,"single typed customization carries design and location changes");
  Ok(!string.Equals(config.Fingerprint,(config with {HeatingDesignSupplyCelsius=40}).Fingerprint,StringComparison.Ordinal),"heating design state participates in frozen fingerprint");
  Fail(()=>HourlyHeatingCircuitResolver.Resolve(config with {HourlyHeatingLimitTemperatureCelsius=-20},data,model),"REPAIR7-CURVE-002");
  return n;
 }
}
