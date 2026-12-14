using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

int count=0;
void Assert(bool condition,string description)
{
    count++;
    if(!condition)throw new InvalidOperationException($"Repair10 assertion {count} failed: {description}");
}
void Throws(Action action,string code)
{
    try { action(); }
    catch(InvalidOperationException e) when(e.Message.Contains(code,StringComparison.Ordinal))
    { Assert(true,"expected "+code);return; }
    Assert(false,"expected exception "+code);
}
var baseline=H5056DhwLossCatalog.Resolve(H5056HeatingDhwPreset.EfhDistrictHeating70_55);
EawDhwPhysicalCustomization Override(string mode="SHARED_HEATING",bool? circulation=true,
    double? distribution=28,double? rise=10,double? circ=12,
    H5056DhwStorageType? type=H5056DhwStorageType.IndirectPost1994,double? volume=250)
    => new(mode,circulation,null,null,H5056PipeLocation.Unconditioned,
        H5056PipeInsulationRatio.OneThird,distribution,rise,6,circ,5,null,
        type,volume,H5056PipeLocation.Unconditioned,true,"REPAIR10_REGRESSION");
var custom=Override();
Assert(custom.HasOverrides,"override is nonempty");
var actual=custom.Apply(baseline);
Assert(actual.HasCirculation,"circulation is bound");
Assert(actual.DistributionLengthMetres==28,"distribution length enters numerical row");
Assert(actual.RiserLengthMetres==10,"riser length enters numerical row");
Assert(actual.BranchLengthMetres==6,"branch length enters numerical row");
Assert(actual.CirculationDistributionLengthMetres==12,"circulation length enters numerical row");
Assert(actual.CirculationRiserLengthMetres==5,"circulation riser enters numerical row");
Assert(actual.StorageType==H5056DhwStorageType.IndirectPost1994,"storage type enters row");
Assert(actual.StorageVolumeLitres==250,"storage volume enters row");
Assert(actual.StorageConnectionsInsulated,"fittings insulation is bound");
Assert(actual.Source.Contains("REPAIR10_REGRESSION",StringComparison.Ordinal),"provenance");
Assert(!actual.SourceTranscribed,"project value not misrepresented as H5056-2 fixture");
Assert(actual.ProjectDeclaredAndValidated,"validated actual project data is source-closed separately");
Assert(baseline.DistributionLengthMetres!=28,"immutable source unaffected");
var other=custom with { DistributionLengthMetres=60,StorageVolumeLitres=500 };
Assert(other.Apply(baseline).DistributionLengthMetres==60,"length sensitivity at provider input");
Assert(other.Apply(baseline).StorageVolumeLitres==500,"storage sensitivity at provider input");
var inherited=new EawDhwPhysicalCustomization("INHERIT",null,null,null,null,null,null,null,null,
    null,null,null,null,null,null,null,"INHERIT_TEST");
Assert(!inherited.HasOverrides,"empty override does not materialize");
Assert(inherited.Apply(baseline).StorageType==baseline.StorageType,"template preserved");
Throws(()=>(custom with { HasCirculation=false }).Apply(baseline),"EAW-H5056-DHW-CIRC-001");
Throws(()=>(custom with { StorageType=H5056DhwStorageType.None }).Apply(baseline),"EAW-H5056-DHW-STORAGE-001");
Throws(()=>(custom with { BranchLengthMetres=-0.1 }).Apply(baseline),"EAW-H5056-DHW-DIM-001");
Throws(()=>(custom with { Mode="UNCLASSIFIED_HEAT_PUMP" }).Apply(baseline),"EAW-DHW-R10-MODE");
var climate=Enumerable.Repeat(5d,12).ToArray();
var days=Enumerable.Repeat(26d,12).ToArray();
var before=H5056DhwLossCalculator.Calculate(H5056HeatingDhwPreset.EfhDistrictHeating70_55,
    baseline,200,160,days,12,climate,20);
var after=H5056DhwLossCalculator.Calculate(H5056HeatingDhwPreset.EfhDistrictHeating70_55,
    actual,200,160,days,12,climate,20);
Assert(Math.Abs(after.DistributionLengthPerSystemMetres-28)<1e-9,"H5056 executes authored pipe length");
Assert(Math.Abs(after.StorageVolumePerSystemLitres-250)<1e-9,"H5056 executes authored tank volume");
Assert(Math.Abs(after.DistributionLosses.AnnualSum-before.DistributionLosses.AnnualSum)>0.01,
    "actual input changes annual distribution losses");
Assert(Math.Abs(after.StorageLosses.AnnualSum-before.StorageLosses.AnnualSum)>0.01,
    "actual input changes annual storage losses");
Assert(after.SourceClosed,"validated user inputs not falsely blocked by H5056-2 fixture flag");
var longPipes=H5056DhwLossCalculator.Calculate(H5056HeatingDhwPreset.EfhDistrictHeating70_55,
    other.Apply(baseline),200,160,days,12,climate,20);
Assert(longPipes.DistributionLosses.AnnualSum>after.DistributionLosses.AnnualSum,
    "longer pipe network increases distribution losses for the same thermal conditions");
var biggerTank=longPipes.StorageLosses.AnnualSum;
Assert(Math.Abs(biggerTank-after.StorageLosses.AnnualSum)>0.01,
    "tank-size sensitivity remains visible in normative calculation");
var defined=new H5056DhwPhysicalTopology(actual,H5056DhwGeneratorConnection.SharedHeatingGenerator,
    "SHARED_GENERATOR_ID","REPAIR10_VALIDATION").Validate();
Assert(defined.GeneratorPhysicalId=="SHARED_GENERATOR_ID","one physical generator ID");
Console.WriteLine($"Repair10 H5056 DHW typed authoring: {count}/{count} PASS");
