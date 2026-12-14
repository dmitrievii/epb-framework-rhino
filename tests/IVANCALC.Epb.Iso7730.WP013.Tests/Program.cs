using System;
using System.Linq;
using System.Collections.Generic;
using Ivancalc.Epb.Iso7730;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Eaw.BuildingIntegration;
using B = IVANCALC.Eaw.BuildingIntegration.EawIso7730ComfortBridge;

var count = 0;
void Assert(bool value, string label) { if (!value) throw new InvalidOperationException($"FAIL: {label}"); ++count; Console.WriteLine("PASS: " + label); }
void Throws<T>(Action action, string label) where T : Exception
{
    try { action(); } catch (T) { Assert(true, label); return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}: {label}");
}

var temperatures = new []{ 22d, 23d, 24d };
var mrt = new []{ 19d, 21d, 22d };
var thermal = new EpbThermalBalanceHourlyResult(new double[3],new []{21d,22d,23d},temperatures,mrt,new double[3],1,2)
{ RelativeHumidityPercent = new []{50d,50d,50d} };
var ts = Enumerable.Range(0,3).Select(i=>new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero).AddHours(i)).ToArray();
var op = Enumerable.Range(0,3).Select(_ => new B.OperationalHour(true,1.2,0.7,0.12,0,"ZoneManager:OFFICE")).ToArray();
var evaluated = B.EvaluateZone("Z", "ISO52016", "TRACE", thermal, ts, op);
Assert(evaluated.Hours.Count==3, "time length preserved");
Assert(evaluated.Hours[0].Status==B.ComfortStatus.InitializationExcluded,"initialization excluded");
var result = evaluated.Hours[1].Comfort!;
Assert(evaluated.Hours[1].Status==B.ComfortStatus.CalculatedWholeBodyOnly,"PMV/PPD hourly calculated");
Assert(result.Mrt.Method==MrtMethod.SolverProvidedAreaWeightedLinear,"existing solver MRT used");
Assert(result.Mrt.MeanRadiantTemperatureC==21.0,"MRT retained exactly, no fourth-power recomputation");
Assert(Math.Abs(result.WholeBody.Pmv-Iso7730Calculator.Calculate(new PmvInput(23,21,0.12,50,null,1.2,.7,0)).Pmv)<1e-13,"ISO 7730 numerical identity");
Assert(result.Mrt.GapId=="GAP-7730-MRT-001","occupied-point MRT gap open");
Assert(result.CalculationMethodId.Contains("ZoneManager:OFFICE"),"operation provenance retained");
Assert(evaluated.Hours[2].Comfort!.Mrt.MeanRadiantTemperatureC==22,"hourly MRT alignment preserved");

var missingRh = thermal with { RelativeHumidityPercent = null };
Assert(B.EvaluateZone("Z","ISO52016","TRACE",missingRh,ts,op).Hours[1].Status==B.ComfortStatus.MissingHumidity,"missing humidity fail closed");
var opExplicitRh=op.Select(x=>x with { RelativeHumidityPercent=50, HumiditySourceId="MeasuredRH"}).ToArray();
Assert(B.EvaluateZone("Z","ISO52016","TRACE",missingRh,ts,opExplicitRh).Hours[1].Comfort!=null,"sourced external humidity permitted");
Throws<InvalidOperationException>(()=>B.EvaluateZone("Z","ISO52016","TRACE",thermal,ts,opExplicitRh),"double humidity ownership blocked");
var opMissing=op.Select(x=>x with{ ClothingInsulationClo=null }).ToArray();
Assert(B.EvaluateZone("Z","ISO52016","TRACE",thermal,ts,opMissing).Hours[1].Status==B.ComfortStatus.MissingOperationalInputs,"missing clo not replaced by a default");
var opUnocc=op.Select(x=>x with{ Occupied=false }).ToArray();
Assert(B.EvaluateZone("Z","ISO52016","TRACE",thermal,ts,opUnocc).Hours[1].Status==B.ComfortStatus.Unoccupied,"unoccupied hours excluded");
Assert(B.EvaluateZone("Z","ISO13790","TRACE",thermal,ts,op).Hours[1].Status==B.ComfortStatus.LegacyMrtNotQualified,"13790 equivalent node not silently accepted");
var legacy=B.EvaluateZone("Z","ISO13790","TRACE",thermal,ts,op,allowLegacy13790Proxy:true).Hours[1].Comfort!;
Assert(legacy.Mrt.Method==MrtMethod.Iso13790EquivalentSurfaceNodeProxy,"13790 research-proxy mode explicit");
Assert(legacy.Mrt.GapId=="GAP-7730-MRT-13790-002","13790 proxy gap remains open");
Throws<InvalidOperationException>(()=>B.EvaluateZone("Z","ISO52016","TRACE",thermal,ts.Take(2).ToArray(),op),"timestamp mismatch blocked");
var bad=ts.ToArray();bad[2]=bad[1];
Throws<InvalidOperationException>(()=>B.EvaluateZone("Z","ISO52016","TRACE",thermal,bad,op),"duplicate UTC hour blocked");
var outOfDomain=thermal with { AirTemperatureCelsius = new []{22d,60d,24d} };
Assert(B.EvaluateZone("Z","ISO52016","TRACE",outOfDomain,ts,op).Hours[1].Status==B.ComfortStatus.OutsideIso7730Applicability,"ISO 7730 out-of-domain does not fabricate PMV");
Throws<NotSupportedException>(()=>B.EvaluateZone("Z","UNKNOWN","TRACE",thermal,ts,op),"unknown thermal solver rejected");
Console.WriteLine($"WP-01.3 headless tests: {count} passed.");
