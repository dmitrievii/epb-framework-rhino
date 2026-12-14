using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using IVANCALC.Eaw.Core.Serialization;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
var root=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(ctx,name)=> {var path=Path.Combine(root,name.Name+".dll");return File.Exists(path)?ctx.LoadFromAssemblyPath(path):null;};
var pascal=new JsonSerializerOptions{TypeInfoResolver=new DefaultJsonTypeInfoResolver()};
var camel=new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase,TypeInfoResolver=LegacyWireNames.CamelCaseResolver()};
var rows=new List<object>();var excluded=new List<string>();var passed=0;
void Need(bool condition,string context){if(!condition)throw new InvalidOperationException(context);passed++;}
foreach(var file in Directory.GetFiles(root,"*.dll").Where(x=>Path.GetFileName(x).StartsWith("IVANCALC.Eaw.",StringComparison.OrdinalIgnoreCase)))
{
 var asm=AssemblyLoadContext.Default.LoadFromAssemblyPath(file);
 foreach(var type in asm.GetTypes())foreach(var property in type.GetProperties(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))
 {
  var old=property.GetCustomAttribute<LegacyWireNameAttribute>();if(old is null)continue;
  var p=pascal.GetTypeInfo(type).Properties.SingleOrDefault(x=>x.AttributeProvider is PropertyInfo pi&&pi.Name==property.Name);
  var c=camel.GetTypeInfo(type).Properties.SingleOrDefault(x=>x.AttributeProvider is PropertyInfo pi&&pi.Name==property.Name);
  if(p is null && c is null && property.GetMethod?.IsPublic!=true && property.SetMethod?.IsPublic!=true){excluded.Add(type.FullName+"."+property.Name);continue;}
  Need(p?.Name==old.Name,type.FullName+"."+property.Name+" PascalCase mismatch");
  Need(c?.Name==JsonNamingPolicy.CamelCase.ConvertName(old.Name),type.FullName+"."+property.Name+" camelCase mismatch");
  rows.Add(new{type=type.FullName,member=property.Name,pascal=p!.Name,camel=c!.Name});
 }
}
foreach(var options in new[]{pascal,camel})
{
 var key=options.PropertyNamingPolicy==null?"Ref14c5RequiresHourlyTerminals":"ref14c5RequiresHourlyTerminals";
 var model=JsonSerializer.Deserialize<EawModel>("{\""+key+"\":true}",options)!;
 Need(model.RequiresHourlyTerminals,"Legacy model key read");
 var json=JsonSerializer.SerializeToElement(model,options);Need(json.TryGetProperty(key,out var v)&&v.GetBoolean(),"Legacy model key write");
 var rk=options.PropertyNamingPolicy==null?"EffectiveStageAExposure":"effectiveStageAExposure";
 var component=JsonSerializer.Deserialize<EawFrozenComponentIdentity>("{\""+rk+"\":\"primary\"}",options)!;
 Need(component.BaselineEffectiveExposure=="primary","Legacy record constructor key read");
 Need(JsonSerializer.SerializeToElement(component,options).TryGetProperty(rk,out var e)&&e.GetString()=="primary","Legacy record key write");
}
foreach(var (policy,key) in new[]{(LegacyWireNames.EnumIdentityPolicy,"Ref5wCompressorAndBoilerDiagnostic"),(LegacyWireNames.EnumCamelCasePolicy,"ref5wCompressorAndBoilerDiagnostic")})
{
 var options=new JsonSerializerOptions{Converters={new JsonStringEnumConverter(policy)}};
 var value=JsonSerializer.Deserialize<H5056HydronicRuntimeBasis>("\""+key+"\"",options);Need(value==H5056HydronicRuntimeBasis.CompressorAndBoilerRuntimeDiagnostic,"Legacy enum read");
 Need(JsonSerializer.Serialize(value,options)=="\""+key+"\"","Legacy enum write");
}
// Fingerprint migration witnesses: legacy canonical JSON bytes remain unchanged.
void FingerprintCheck(object payload, string oldLabel)
{
 var oldKey=JsonNamingPolicy.CamelCase.ConvertName(oldLabel);
 var expected="{\"base\":7,\""+oldKey+"\":{\"x\":1.25,\"name\":\"v\"},\"tail\":true}";
 var hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(expected))).ToLowerInvariant();
 Need(EawFingerprint.Of(payload)==hash,"Legacy fingerprint JSON: "+oldLabel);
 Need(EawFingerprint.OfStreaming(payload)==hash,"Legacy streaming fingerprint JSON: "+oldLabel);
}
FingerprintCheck(new { Base=7, FingerprintNationalAhuPosting=new { X=1.25, Name="v" }, Tail=true }, "NationalStageJ3");
FingerprintCheck(new { Base=7, FingerprintAirNetworkHourSourcesByAhuId=new { X=1.25, Name="v" }, Tail=true }, "NativeEn16798Part51StageJ2HourSourcesByAhuId");
FingerprintCheck(new { Base=7, FingerprintAirNetworkInitialHumidityByZoneId=new { X=1.25, Name="v" }, Tail=true }, "NativeEn16798Part51StageJ2InitialHumidityKgKgByZoneId");
FingerprintCheck(new { Base=7, FingerprintAirNetworkDemandsByAhuId=new { X=1.25, Name="v" }, Tail=true }, "NativeEn16798Part51StageJDemandsByAhuId");
FingerprintCheck(new { Base=7, FingerprintPhysicalProfileSources=new { X=1.25, Name="v" }, Tail=true }, "R7H6ProfileSources");
FingerprintCheck(new { Base=7, FingerprintStaticEnvironmentalEquipment=new { X=1.25, Name="v" }, Tail=true }, "R7H6StaticEnvironment");
FingerprintCheck(new { Base=7, FingerprintStaticHydronicEquipment=new { X=1.25, Name="v" }, Tail=true }, "R7H6StaticHydronic");
FingerprintCheck(new { Base=7, FingerprintRequiresHourlyTerminals=new { X=1.25, Name="v" }, Tail=true }, "Ref14c5RequiresHourlyTerminals");
FingerprintCheck(new { Base=7, FingerprintPassiveAhuCoupling=new { X=1.25, Name="v" }, Tail=true }, "Ref15b4Hf2PassiveAhuCoupling");
FingerprintCheck(new { Base=7, FingerprintDeviceH5050Bindings=new { X=1.25, Name="v" }, Tail=true }, "Stage5CDeviceH5050Bindings");
FingerprintCheck(new { Base=7, FingerprintNativeDeviceBindings=new { X=1.25, Name="v" }, Tail=true }, "Stage5DNativeDeviceBindings");
FingerprintCheck(new { Base=7, FingerprintResolvedPhysicalDeviceNodes=new { X=1.25, Name="v" }, Tail=true }, "Stage5EDeviceNodes");
FingerprintCheck(new { Base=7, FingerprintPhysicalHeatBasisPolicy=new { X=1.25, Name="v" }, Tail=true }, "Stage5EHeatBasisPolicy");
FingerprintCheck(new { Base=7, FingerprintAuthoredPhysicalDeviceNodes=new { X=1.25, Name="v" }, Tail=true }, "Stage5ERealDevices");
FingerprintCheck(new { Base=7, FingerprintNativeBoilerCandidates=new { X=1.25, Name="v" }, Tail=true }, "Stage6A4Candidates");
FingerprintCheck(new { Base=7, FingerprintNativeHeatPumpCandidates=new { X=1.25, Name="v" }, Tail=true }, "Stage6B4Candidates");
FingerprintCheck(new { Base=7, FingerprintFrozenPumps=new { X=1.25, Name="v" }, Tail=true }, "Stage72R6FrozenPumps");
FingerprintCheck(new { Base=7, FingerprintCircuitControls=new { X=1.25, Name="v" }, Tail=true }, "Stage72R8CircuitControls");
FingerprintCheck(new { Base=7, FingerprintPumpControls=new { X=1.25, Name="v" }, Tail=true }, "Stage72R8PumpControls");
FingerprintCheck(new { Base=7, FingerprintPumpRoutings=new { X=1.25, Name="v" }, Tail=true }, "Stage72R9PumpRoutings");
FingerprintCheck(new { Base=7, FingerprintRenewableDisabledStatus=new { X=1.25, Name="v" }, Tail=true }, "StageD");
FingerprintCheck(new { Base=7, FingerprintNativeAhus=new { X=1.25, Name="v" }, Tail=true }, "StageHNativeAhus");
FingerprintCheck(new { Base=7, FingerprintNativeCo2Zones=new { X=1.25, Name="v" }, Tail=true }, "StageINativeCo2Zones");
FingerprintCheck(new { Base=7, FingerprintNativeAirNetworks=new { X=1.25, Name="v" }, Tail=true }, "StageJNativeNetworks");
FingerprintCheck(new { Base=7, FingerprintFrozenLuminaires=new { X=1.25, Name="v" }, Tail=true }, "WP21R2DFrozenLuminaires");
Console.WriteLine(JsonSerializer.Serialize(new{status="PASS",checks=passed,properties=rows.Count,excludedNonPublic=excluded,rows},new JsonSerializerOptions{WriteIndented=true}));
