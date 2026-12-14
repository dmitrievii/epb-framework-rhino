using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using E = IVANCALC.Eaw.Core.TechnicalSystems.EffectiveEpbThermalEquations;

int passed=0, failed=0;
void Test(string name, Action a) {
    try {a();passed++;} catch(Exception ex) {failed++;Console.WriteLine($"FAIL {name}: {ex.Message}");}
}
void Near(double actual,double expected) {
    if(!double.IsFinite(actual)||Math.Abs(actual-expected)>1e-10*Math.Max(1,Math.Abs(expected)))
        throw new Exception($"expected {expected:R}, got {actual:R}");
}
void Reject<T>(Action a) where T:Exception {
    try {a();}catch(T) {return;}
    throw new Exception($"Expected {typeof(T).Name}");
}
Test("exact three migrated operations",()=> {if(E.Migrated.Count!=3)throw new Exception("migration map");});
foreach(var op in E.Migrated)
    Test($"single owner, explicit national and general provenance {op.Id}",()=> {
        if(!op.FormulaMigrated||op.FullNormativeEquivalenceEstablished||string.IsNullOrEmpty(op.GeneralPhysicalFoundation)||
           string.IsNullOrEmpty(op.NationalApplication)||string.IsNullOrEmpty(op.PhysicalOwner))throw new Exception("provenance");
        if(E.Resolve(op.Id)!=op)throw new Exception("resolver");
    });
Test("unknown effective operation fail closed",()=>Reject<InvalidOperationException>(()=>E.Resolve((E.Operation)999)));
for(var i=0;i<48;i++) {
    var c=(i%8)*35.15;var u=(i%7)*12.1;var days=(i%13)*2.5;var h=(i%5)*4.5;
    var expected=(c+u)*days*h/1000.0;
    Test($"H5056 Eq66 migrated scalar {i}",()=>Near(H5056NormativeEquationKernel.Eq66MonthlyHeatingDistributionLoss(c,u,days,h),expected));
    Test($"core pipe same result {i}",()=>Near(E.HeatingPipeEnergyKwh(c,u,days,h),expected));
    var q=12.7*i;var emit=(i%3)*1.25;var dist=(i%7)*2.5;var store=(i%4)*.55;
    var total=q+emit+dist+store;
    Test($"H5058 Eq13 RLT migrated {i}",()=>Near(H5058EquationKernel.Eq13RltGeneratorUsefulCooling(q,emit,dist,store),total));
    Test($"H5058 Eq16 static migrated {i}",()=>Near(H5058EquationKernel.Eq16StaticGeneratorUsefulCooling(q,emit,dist,store),total));
    Test($"core generator identical {i}",()=>Near(E.CoolingGeneratorRequirementKwh(q,emit,dist,store),total));
    var eta=1.0-0.015*(i%20);
    Test($"H5058 Eq15 RLT national eta {i}",()=>Near(H5058EquationKernel.Eq15RltDistributionLoss(q,eta),(1-eta)*q));
    Test($"H5058 Eq18 static national eta {i}",()=>Near(H5058EquationKernel.Eq18StaticDistributionLoss(q,eta),(1-eta)*q));
    Test($"core efficiency identical {i}",()=>Near(E.CoolingDistributionLossKwh(q,eta),(1-eta)*q));
}
Test("hourly equivalence 8760 h => annual distribution",()=>Near(
    Enumerable.Range(0,8760).Sum(_=>E.HeatingPipeEnergyKwh(250,10,1,1)),2277.6));
Test("monthly eq66 source uses non-invented days/hours",()=>Near(
    H5056NormativeEquationKernel.Eq66MonthlyHeatingDistributionLoss(120,80,30,12),72));
Test("cooling unity efficiency no phantom losses",()=>Near(H5058EquationKernel.Eq18StaticDistributionLoss(800,1),0));
Test("no cooling load no phantom generator",()=>Near(H5058EquationKernel.Eq13RltGeneratorUsefulCooling(0,0,0,0),0));
Test("H5056 national negative reject",()=>Reject<ArgumentOutOfRangeException>(()=>H5056NormativeEquationKernel.Eq66MonthlyHeatingDistributionLoss(-1,0,1,1)));
Test("H5058 national bad eta reject",()=>Reject<ArgumentOutOfRangeException>(()=>H5058EquationKernel.Eq15RltDistributionLoss(10,1.1)));
Test("physical overflow reject",()=>Reject<InvalidOperationException>(()=>E.CoolingGeneratorRequirementKwh(double.MaxValue,double.MaxValue,0,0)));
Test("core NaN reject",()=>Reject<ArgumentOutOfRangeException>(()=>E.HeatingPipeEnergyKwh(double.NaN,0,1,1)));
Test("core infinities reject",()=>Reject<ArgumentOutOfRangeException>(()=>E.CoolingDistributionLossKwh(double.PositiveInfinity,0.8)));
Console.WriteLine($"Stage 7.2R2 effective equation migration {passed}/{passed+failed} PASS");
return failed==0?0:1;
