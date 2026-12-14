using IVANCALC.Eaw.Grasshopper.Components;

int pass=0; void Ok(bool c,string n){if(!c)throw new Exception("FAIL "+n);pass++;}
var states=new AdaptiveEnvelopeStatesComponent();
Ok(states.Name=="Adaptive State Override","states component name"); // 1
Ok(states.Category=="EAW"&&states.SubCategory=="04 Adaptive","states category"); // 2
Ok(states.Params.Input.Count==8&&states.Params.Output.Count==2,"states contract"); // 3
var settings=new AdaptiveControlSettingsComponent();
Ok(settings.Name=="Adaptive Settings Override","settings component name"); // 4
Ok(settings.Category=="EAW"&&settings.SubCategory=="04 Adaptive","settings category"); // 5
Ok(settings.Params.Input.Count==10&&settings.Params.Output.Count==2,"settings contract"); // 6
var control=new AdaptiveEnvelopeControlComponent();
Ok(control.Name=="Explicit Adaptive Control","control component name"); // 7
Ok(control.Category=="EAW"&&control.SubCategory=="04 Adaptive","control category"); // 8
Ok(control.Params.Input.Count==9&&control.Params.Output.Count==2,"control contract"); // 9
var balance=new EpbThermalBalanceComponent();
Ok(balance.Params.Input.Count==6&&balance.Params.Input[4].Name=="Adaptive Control"&&balance.Params.Input[5].Name=="Run","EPB Thermal Balance adaptive input contract"); // 10
if(pass!=10)throw new Exception($"FAIL expected 10 checks, got {pass}");
Console.WriteLine($"GRASSHOPPER PHASE 7.16 ADAPTIVE INTEGRATION TESTS PASS: {pass} checks");
