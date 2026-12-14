using IVANCALC.Eaw.Grasshopper.Components;
int p=0;void R(bool x,string n){if(!x)throw new Exception("FAIL "+n);p++;}
var d=new DetailedAdaptiveEnvelopeStateComponent();R(d.Name=="Detailed State Override","component name");R(d.Category=="EAW"&&d.SubCategory=="04 Adaptive","category");R(d.Params.Input.Count==16&&d.Params.Output.Count==2,"detailed state contract");
var settings=new AdaptiveControlSettingsComponent();R(settings.Params.Input[4].Description.Contains("external M2-8",StringComparison.Ordinal),"settings detailed wording");
var control=new AdaptiveEnvelopeControlComponent();R(control.Params.Input[1].Access==Grasshopper.Kernel.GH_ParamAccess.list,"control accepts detailed binding list");
var balance=new EpbThermalBalanceComponent();R(balance.Params.Input[4].Description.Contains("detailed",StringComparison.OrdinalIgnoreCase),"thermal balance detailed plan contract");
if(p!=6)throw new Exception($"FAIL expected 6 checks got {p}");Console.WriteLine($"GRASSHOPPER PHASE 7.18 DETAILED ADAPTIVE TESTS PASS: {p} checks");
