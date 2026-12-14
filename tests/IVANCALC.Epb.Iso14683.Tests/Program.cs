using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso14683;

int pass=0;
void Ok(bool x,string n){if(!x)throw new Exception("FAIL: "+n);pass++;}
void Near(double a,double b,double t,string n){if(Math.Abs(a-b)>t)throw new Exception($"FAIL {n}: {a} != {b}");pass++;}
void Throws<T>(Action a,string n) where T:Exception { try { a(); } catch(T){pass++;return;} throw new Exception("FAIL no throw: "+n); }

Ok(Iso14683Standard.Descriptor.Modules.Any(x=>x.ToString().Contains("M2")),"M2 module");
Ok(Iso14683NormativeCoverage.Items.Count==8,"coverage inventory");
Ok(Iso14683NormativeCoverage.Items.Count(x=>x.Id.StartsWith("EQ-"))==3,"3 equations covered");
Ok(Iso14683Tables.AnnexC.Count==76,"76 Annex C details");
Ok(Iso14683Tables.TableC1.Count==22,"22 C1 inventory rows");

var groupCounts=Iso14683Tables.AnnexC.GroupBy(x=>x.DetailGroup).ToDictionary(x=>x.Key,x=>x.Count());
Ok(groupCounts["roofs"]==12,"R count"); Ok(groupCounts["balconies"]==4,"B count"); Ok(groupCounts["corners"]==8,"C count");
Ok(groupCounts["intermediate_floors"]==8,"IF count"); Ok(groupCounts["internal_walls"]==6,"IW count");
Ok(groupCounts["slab_on_ground_floors"]==8,"GF slab count"); Ok(groupCounts["suspended_ground_floors"]==8,"GF suspended count");
Ok(groupCounts["pillars"]==4,"P count"); Ok(groupCounts["windows_and_door_openings"]==18,"W count");

// Representative Table C.2 values and signed values.
Near(Iso14683Tables.Psi("R1",EpbDimensionSystem.External),.55,0,"R1 e");
Near(Iso14683Tables.Psi("R9",EpbDimensionSystem.External),-.05,0,"R9 signed e");
Near(Iso14683Tables.Psi("C3",EpbDimensionSystem.External),-.20,0,"C3 signed e");
Near(Iso14683Tables.Psi("C5",EpbDimensionSystem.OverallInternal),-.15,0,"C5 signed oi");
Near(Iso14683Tables.Psi("GF7",EpbDimensionSystem.External),-.05,0,"GF7 signed e");
Near(Iso14683Tables.Psi("GF15",EpbDimensionSystem.External),-.10,0,"GF15 signed e");
Near(Iso14683Tables.Psi("P1",EpbDimensionSystem.Internal),1.30,0,"P1");
Near(Iso14683Tables.Psi("W18",EpbDimensionSystem.External),.20,0,"W18");
Throws<KeyNotFoundException>(()=>Iso14683Tables.Detail("NOPE"),"unknown detail fail closed");

// Every detail is available in all three dimension systems and finite.
foreach(var row in Iso14683Tables.AnnexC){
    Ok(double.IsFinite(row.Psi(EpbDimensionSystem.External)),row.DetailId+" e finite");
    Ok(double.IsFinite(row.Psi(EpbDimensionSystem.OverallInternal)),row.DetailId+" oi finite");
    Ok(double.IsFinite(row.Psi(EpbDimensionSystem.Internal)),row.DetailId+" i finite");
}

// Equations 1-3.
Near(Iso14683Equations.Eq1TransmissionHeatFlowWatts(100,20,0),2000,1e-12,"Eq1");
Near(Iso14683Equations.Eq2TransmissionHeatTransferCoefficient(10,20,30,40),100,1e-12,"Eq2");
Near(Iso14683Equations.Eq3DirectHeatTransferCoefficient(new[]{(10d,.2d)},new[]{(5d,.1d)},new[]{.3}),2.8,1e-12,"Eq3");

// Annex-B explicitly has no default catalogue/manual method.
Ok(Iso14683ChoiceSet.InformativeAnnexB.AllowedThermalBridgeCatalogues.Count==0,"Annex B no default catalogue");
Ok(Iso14683ChoiceSet.InformativeAnnexB.AllowedManualMethods.Count==0,"Annex B no default manual method");

// Family mapping: geometry narrows family, exact sketch is not guessed.
var roofCandidates=Iso14683Mapping.Candidates(EpbThermalBridgeTopology.RoofWall);
Ok(roofCandidates.Status==EpbThermalBridgeResolutionStatus.NeedsReview && roofCandidates.CandidateDetailIds.Count==12,"roof candidates review");
var gfCandidates=Iso14683Mapping.Candidates(EpbThermalBridgeTopology.GroundFloorExternalWall);
Ok(gfCandidates.CandidateDetailIds.Count==16,"ground candidate family includes slab+suspended");
var resolved=Iso14683Mapping.Candidates(EpbThermalBridgeTopology.GroundFloorExternalWall,"GF6");
Ok(resolved.Status==EpbThermalBridgeResolutionStatus.Resolved && resolved.CandidateDetailIds.Single()=="GF6","explicit GF6 resolves");
Throws<ArgumentException>(()=>Iso14683Mapping.Candidates(EpbThermalBridgeTopology.RoofWall,"GF6"),"wrong-family detail rejected");

// Result provenance / conductance and signed psi preservation.
var bridge=Iso14683Calculator.CalculateAnnexC(new("B-C3","C3",EpbThermalBridgeTopology.ExternalCorner,10,EpbDimensionSystem.External));
Near(bridge.LinearThermalTransmittanceWattsPerMetreKelvin,-.20,0,"signed result psi");
Near(bridge.ConductanceWattsPerKelvin,-2.0,1e-12,"signed conductance");
Ok(bridge.Source.Table=="Table C.2" && bridge.Method==EpbThermalBridgeMethodKind.AnnexCDefault,"Annex C provenance");
Throws<ArgumentException>(()=>Iso14683Calculator.CalculateAnnexC(new("x","GF6",EpbThermalBridgeTopology.RoofWall,3,EpbDimensionSystem.External)),"calculator topology mismatch");
Throws<ArgumentOutOfRangeException>(()=>Iso14683Calculator.CalculateAnnexC(new("x","R2",EpbThermalBridgeTopology.RoofWall,0,EpbDimensionSystem.External)),"length positive");

// ISO 13370 bridge completion and double-counting guard.
var gf=Iso14683Calculator.CalculateAnnexC(new("ground","GF6",EpbThermalBridgeTopology.GroundFloorExternalWall,30,EpbDimensionSystem.OverallInternal));
var groundBridge=Iso14683Calculator.ToIso13370GroundThermalBridge(gf);
Near(groundBridge.LinearThermalTransmittanceWattsPerMetreKelvin!.Value,.60,0,"GF6 -> Psi wf");
Ok(groundBridge.SourceKind==EpbGroundThermalBridgeSourceKind.Iso14683,"GF source kind");
Throws<ArgumentException>(()=>Iso14683Calculator.ToIso13370GroundThermalBridge(bridge),"non-ground cannot supply ISO13370");
var plane=new[]{(100d,.3d)};
var directExcludingGround=Iso14683Calculator.DirectHeatTransferCoefficient(plane,new[]{gf},excludeGroundHandledBridges:true);
var directIncludingGround=Iso14683Calculator.DirectHeatTransferCoefficient(plane,new[]{gf},excludeGroundHandledBridges:false);
Near(directExcludingGround,30,1e-12,"ground bridge excluded from Hd");
Near(directIncludingGround,48,1e-12,"ground bridge explicit inclusion discriminator");

// ISO/TR 52019-2 Annex L.2/L.3/L.4 validation cases.
double Area((double A,double U)[] x)=>x.Sum(v=>v.A*v.U);
double Lin(EpbDimensionSystem dim,(string id,double l)[] x)=>x.Sum(v=>Iso14683Tables.Psi(v.id,dim)*v.l);
var L2areas=new[]{(64.4,.4),(50d,.3),(50d,.35),(9d,3.5),(1.6,3d)};
var L2bridges=new[]{("R2",30d),("C2",10d),("GF6",30d),("IW2",5d),("IW6",5d),("W8",23.6)};
Near(Area(L2areas),94.56,1e-12,"Annex L2 area"); Near(Lin(EpbDimensionSystem.OverallInternal,L2bridges),69.85,1e-12,"Annex L2 linear"); Near(Area(L2areas)+Lin(EpbDimensionSystem.OverallInternal,L2bridges),164.41,1e-12,"Annex L2 Hd");
var L3areas=new[]{(86.6,.4),(59.36,.3),(59.36,.35),(9d,3.5),(1.6,3d)};
var L3bridges=new[]{("R2",32.4),("C2",12d),("GF6",32.4),("IW2",6d),("IW6",5.6),("W8",23.6)};
Near(Area(L3areas),109.524,1e-12,"Annex L3 raw area"); Near(Math.Round(Area(L3areas),2),109.52,1e-12,"Annex L3 published area"); Near(Lin(EpbDimensionSystem.External,L3bridges),58.88,1e-12,"Annex L3 linear"); Near(Math.Round(Area(L3areas)+Lin(EpbDimensionSystem.External,L3bridges),2),168.40,1e-12,"Annex L3 published Hd");
var L4bridges=new[]{("R2",30d),("C2",10d),("GF6",30d),("IW5",5d),("IW6",5d),("W11",23.6)};
Near(Lin(EpbDimensionSystem.OverallInternal,L4bridges),41.50,1e-12,"Annex L4 linear"); Near(Area(L2areas)+Lin(EpbDimensionSystem.OverallInternal,L4bridges),136.06,1e-12,"Annex L4 Hd");

Console.WriteLine($"ISO 14683 M2-5 TESTS PASS: {pass} checks");
