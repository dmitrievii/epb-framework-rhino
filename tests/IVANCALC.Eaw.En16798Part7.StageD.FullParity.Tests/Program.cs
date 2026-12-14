using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using B = IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using K = IVANCALC.Eaw.BuildingIntegration.En16798Part7NativeAirflowKernel;
using A = IVANCALC.Eaw.BuildingIntegration.En16798Part7AuxiliaryOperators;

var path = Path.Combine(AppContext.BaseDirectory,"PYTHON_FULL_EQUATION_ORACLE.json");
using var source = JsonDocument.Parse(File.ReadAllText(path));
int checks=0;var ids=new Dictionary<string,int>();var errors=new List<string>();
foreach(var row in source.RootElement.EnumerateArray())
{
    string eq=row.GetProperty("equation").GetString()!;
    var inputs=row.GetProperty("inputs").EnumerateArray().ToArray();
    try
    {
        object answer=Evaluate(eq,row.GetProperty("csharp_operator").GetString()!,inputs);
        var reference=row.GetProperty("python_expected");
        var actual=FromObject(answer);var expected=FromJson(reference);
        if(actual.Length!=expected.Length)
            throw new InvalidOperationException($"output dimensionality {actual.Length} vs {expected.Length}");
        for(int i=0;i<actual.Length;i++)
        {
            double tol=1e-10*Math.Max(1,Math.Abs(expected[i]));
            if(!double.IsFinite(actual[i])||Math.Abs(actual[i]-expected[i])>tol)
                throw new InvalidOperationException($"output[{i}]: C# {actual[i]:G17}; Python {expected[i]:G17}; tolerance {tol:G7}");
        }
        checks++;ids[eq]=ids.GetValueOrDefault(eq)+1;
    }
    catch(Exception ex)
    {
        errors.Add($"Eq {eq} sample {ids.GetValueOrDefault(eq)}: {ex.GetBaseException().Message}");
    }
}
foreach(string error in errors.Take(80)) Console.WriteLine("FAIL "+error);
int invalidVerified=0;
var invalidPath=Path.Combine(AppContext.BaseDirectory,"PYTHON_NEGATIVE_DOMAIN_ORACLE.json");
using(var invalidSource=JsonDocument.Parse(File.ReadAllText(invalidPath)))
foreach(var row in invalidSource.RootElement.EnumerateArray())
{
    string eq=row.GetProperty("equation").GetString()!;
    try
    {
        _=Evaluate(eq,row.GetProperty("csharp_operator").GetString()!,row.GetProperty("inputs").EnumerateArray().ToArray());
        errors.Add($"Eq {eq}: C# accepted invalid Python-rejected input");
    }
    catch(TargetInvocationException){invalidVerified++;}
    catch(ArgumentException){invalidVerified++;}
    catch(InvalidOperationException){invalidVerified++;}
}
Console.WriteLine($"EN 16798-7 negative-domain validation: {invalidVerified}/28 rejected by C# and Python.");
Console.WriteLine($"EN 16798-7 Stage D numerical parity: {checks}/{source.RootElement.GetArrayLength()} PASS, {ids.Count}/76 equation identifiers; failures {errors.Count}.");
if(errors.Count>0||ids.Count!=76||ids.Any(e=>e.Value!=20)||invalidVerified!=28) Environment.Exit(1);

static double[] FromJson(JsonElement x)=>x.ValueKind==JsonValueKind.Array ? x.EnumerateArray().Select(e=>e.GetDouble()).ToArray():new[]{x.GetDouble()};
static double[] FromObject(object x)=> x is ITuple t?Enumerable.Range(0,t.Length).Select(i=>Convert.ToDouble(t[i])).ToArray():new[]{Convert.ToDouble(x)};
static object Evaluate(string eq,string op, JsonElement[] inps)
{
    if(eq=="67")return K.MassBalanceResidualKgH(inps.Select(x=>x.GetDouble()));
    object[] raw = inps.Select(x=>x.ValueKind==JsonValueKind.Array ? (object)x.EnumerateArray().Select(e=>e.GetDouble()).ToArray():(object)x.GetDouble()).ToArray();
    if(eq=="45"||eq=="46"||eq=="47"||eq=="48")
        raw=raw.Take(2).Concat(new[]{raw[1]}).Concat(raw.Skip(2)).ToArray();
    if(eq=="65")raw=new[]{raw[0],raw[1],raw[1]};
    if(eq=="66")raw=new[]{raw[0],raw[1],raw[1]};
    var bits=op.Split('.');
    if(bits.Length!=2) throw new InvalidOperationException("Invalid crosswalk operator "+op);
    Type owner=bits[0] switch {"En16798Part7Method1Expanded"=>typeof(B),"En16798Part7NativeAirflowKernel"=>typeof(K),"En16798Part7AuxiliaryOperators"=>typeof(A),_=>throw new InvalidOperationException("Unknown operator "+op)};
    var methods=owner.GetMethods(BindingFlags.Public|BindingFlags.Static).Where(x=>x.Name==bits[1]).ToArray();
    if(methods.Length!=1)throw new InvalidOperationException("Missing or ambiguous method "+op);
    MethodInfo method=methods[0];var ps=method.GetParameters();
    if(raw.Length>ps.Length)throw new InvalidOperationException($"Too many args {raw.Length}>{ps.Length} {op}");
    var args=new object?[ps.Length];
    for(int i=0;i<ps.Length;i++)
    {
        if(i>=raw.Length){if(!ps[i].IsOptional)throw new InvalidOperationException("Missing "+ps[i].Name);args[i]=ps[i].DefaultValue;continue;}
        object v=raw[i];
        var target=ps[i].ParameterType;
        if(target==typeof(int))args[i]=Convert.ToInt32(v);
        else if(target==typeof(double))args[i]=Convert.ToDouble(v);
        else if(v is double[] arr &&(target==typeof(IEnumerable<double>)||target==typeof(IReadOnlyList<double>)))args[i]=arr;
        else throw new InvalidOperationException($"Unsupported parameter {ps[i].Name}:{target.Name} on {op}");
    }
    object value=method.Invoke(null,args)??throw new InvalidOperationException("null result");
    if((eq=="45"||eq=="47")&&value is ITuple tupleIn)return Convert.ToDouble(tupleIn[0]);
    if((eq=="46"||eq=="48")&&value is ITuple tupleOut)return Convert.ToDouble(tupleOut[1]);
    return value;
}
