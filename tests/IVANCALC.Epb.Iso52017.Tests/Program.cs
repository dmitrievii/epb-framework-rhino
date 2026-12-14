using IVANCALC.Epb.Iso52017;
var p=0;void R(bool x,string n){if(!x)throw new Exception("FAIL "+n);p++;}void N(double a,double b,double t,string n){if(Math.Abs(a-b)>t)throw new Exception($"FAIL {n}: {a} {b}");p++;}
R(Iso52017Standard.Descriptor.Id=="EN_ISO_52017_1","id");
R(Iso52017NormativeCoverage.FormulaRows==34,"34 formulae");R(Iso52017NormativeCoverage.UnresolvedRows==0,"zero unresolved");
var methods=typeof(Iso52017GenericKernel).GetMethods(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static).Select(x=>x.Name).ToArray();
for(var i=1;i<=34;i++)R(methods.Any(x=>x.StartsWith("Eq"+i,StringComparison.Ordinal)),"Eq"+i+" surface");
N(Iso52017GenericKernel.Eq1OperativeTemperature(.5,20,24),22,1e-12,"Eq1");
N(Iso52017GenericKernel.Eq13SurfaceConvectiveFlux(3,25,20),15,1e-12,"Eq13");
N(Iso52017GenericKernel.Eq17ThermalBridgeHeatFlow(10,20,0),200,1e-12,"Eq17");
N(Iso52017GenericKernel.Eq32VentilationSensible(1000,1.2,.1,10,20),-1200,1e-9,"Eq32");
var x=Iso52017GenericKernel.Eq10SolveGlobalSystem(new double[,]{{2,0},{0,4}},new[]{4d,8d});N(x[0],2,1e-12,"Eq10 x0");N(x[1],2,1e-12,"Eq10 x1");
Console.WriteLine($"ISO 52017-1 PHASE 7.14 TESTS PASS: {p} checks");
