using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Core.Primitives;
int n=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;}
void Reject(Action a,string label){try{a();}catch(InvalidOperationException){n++;return;}throw new Exception(label);}
var preset=H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999;
var row=H5056DhwLossCatalog.Resolve(preset) with {ProjectDeclaredAndValidated=true,SourceTranscribed=false,StorageVolumeLitres=1000};
var tank=new H5056StorageTopologyDescriptor(H5056StorageServiceRole.DomesticHotWater,"indirect",1000,row.StorageLocation.ToString(),"synthetic") {PhysicalStorageId="tank"};
var d=new H5056HeatingDhwDefinition(new ZoneId("Z1"),preset,"synthetic") {
    DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"gen","synthetic"),StorageTopology=new[]{tank}};
var g=H5056HeatingGenerationCatalog.Resolve(preset);
var r=new H5056ActualDhwServiceRating("gen","tank",100,"synthetic independently supplied rating");
Check(r.Validate(d)==r,"valid rating");
foreach(var p in new[]{double.NaN,double.NegativeInfinity,double.PositiveInfinity,-1d,0d}) Reject(()=> (r with {Kilowatts=p}).Validate(d),"invalid power");
Reject(()=> (r with {SourceId=""}).Validate(d),"missing source");
Reject(()=> (r with {GeneratorPhysicalId="other"}).Validate(d),"wrong gen");
Reject(()=> (r with {StoragePhysicalId="other"}).Validate(d),"wrong cylinder");
Reject(()=> r.Validate(d with {DhwTopology=null}),"missing topology");
Reject(()=> r.Validate(d with {StorageTopology=Array.Empty<H5056StorageTopologyDescriptor>()}),"missing storage");
Reject(()=> r.Validate(d with {StorageTopology=new[]{tank,tank}}),"duplicate cylinder");
Reject(()=> r.Validate(d with {StorageTopology=new[]{tank with {VolumeLitres=999}}}),"mismatched volume");
Reject(()=> r.Validate(d with {StorageTopology=new[]{tank with {LocationId="unknown"}}}),"mismatched location");
Reject(()=> r.Validate(d with {StorageTopology=new[]{tank with {ServiceRole=H5056StorageServiceRole.SpaceHeating}}}),"wrong service");
Reject(()=> r.Validate(d with {DhwTopology=d.DhwTopology! with {GeneratorConnection=H5056DhwGeneratorConnection.IndependentDirectElectric}}),"wrong connection");
Reject(()=> r.Validate(d with {DhwTopology=d.DhwTopology! with {LossInput=row with {ProjectDeclaredAndValidated=false}}}),"undeclared topology");
Reject(()=> r.Validate(d with {DhwTopology=d.DhwTopology! with {LossInput=row with {SystemUnitCount=2}}}),"wrong multiplicity");
Reject(()=> r.Validate(d with {UseOibReferenceBoilerCoefficients=true}),"reference inheritance");
Reject(()=> r.Validate(d with {Overrides=new H5056SystemOverrides(NominalDhwPowerKilowatts:110)}),"competing power");
Check(r.Validate(d with {Overrides=new H5056SystemOverrides(NominalDhwPowerKilowatts:100)})==r,"consistent power");
foreach(var p in new[]{1d,25d,100d,220d}) Check((r with {Kilowatts=p}).ResolveForBoiler(g,220)==p,"resolve declared service power");
Reject(()=> (r with {Kilowatts=221}).ResolveForBoiler(g,220),"excess rating");
Reject(()=> r.ResolveForBoiler(g with {HasDhwStorage=false},220),"storage free");
Reject(()=> r.ResolveForBoiler(g with {SystemUnitCount=2},220),"multiple boilers");
Reject(()=> r.ResolveForBoiler(g with {Route=H5056HeatingGenerationRoute.CombinedDistrictSecondary},220),"wrong technology");
foreach(var h in new[]{0d,1d,100d}) foreach(var w in new[]{0d,1d,100d}) foreach(var loss in new[]{0d,1d,100d}) {
    if(h==0 && w==0 && loss>0) {try{H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(loss,h,w);}catch(H5056UnallocatedCombinedGenerationLossException ex){Check(ex.UnallocatedLossKilowattHours==loss,"unallocated loss retained");continue;}throw new Exception("unallocated loss silently posted");}
    var a=H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(loss,h,w);
    Check(Math.Abs(a.HeatingAllocatedLossKilowattHours+a.DhwAllocatedLossKilowattHours-loss)<1e-10,"combined generation ledger");
}
Console.WriteLine($"PASS REF6T {n} checks");
