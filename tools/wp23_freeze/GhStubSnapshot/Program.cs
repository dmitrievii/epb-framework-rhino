using System;
using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
if(args.Length!=2){Console.Error.WriteLine("GhStubSnapshot <stub Grasshopper assembly DLL> <out.json>");return 2;}
string dll=Path.GetFullPath(args[0]);string outPath=Path.GetFullPath(args[1]);string dir=Path.GetDirectoryName(dll)!;
AssemblyLoadContext.Default.Resolving+=(ctx,name)=>{
 string path=Path.Combine(dir,name.Name+".dll");return File.Exists(path)?ctx.LoadFromAssemblyPath(path):null;
};
var items=new List<object>();var failures=new List<object>();
Type[] types;
try{types=Assembly.LoadFrom(dll).GetTypes();}
catch(ReflectionTypeLoadException ex){types=ex.Types.Where(t=>t!=null).Cast<Type>().ToArray();foreach(var e in ex.LoaderExceptions)failures.Add(new{type="LOAD",reason=e?.Message});}
static bool InHierarchy(Type t,string typename){for(Type? p=t;p!=null;p=p.BaseType)if(p.FullName==typename)return true;return false;}
static object[] Ports(object inst,string direction){
 var server=inst.GetType().GetProperty("Params",BindingFlags.Public|BindingFlags.Instance)?.GetValue(inst);
 if(server==null)return Array.Empty<object>();
 var enumerable=server.GetType().GetProperty(direction)?.GetValue(server) as IEnumerable;
 if(enumerable==null)return Array.Empty<object>();
 var ports=new List<object>();int idx=0;
 foreach(var param in enumerable){
  if(param is null)continue;
  object? Get(string k)=>param.GetType().GetProperty(k)?.GetValue(param);
  ports.Add(new{index=idx++,kind=param.GetType().Name,display_name=Get("Name")?.ToString(),nickname=Get("NickName")?.ToString(),description=Get("Description")?.ToString(),access=Get("Access")?.ToString(),optional=Get("Optional") is bool b&&b,default_value=Get("DefaultValue")?.ToString()});
 }
 return ports.ToArray();
}
foreach(var t in types.OrderBy(x=>x.FullName,StringComparer.Ordinal)){
 if(t.IsAbstract)continue;
 if(!InHierarchy(t,"Grasshopper.Kernel.GH_Component")&&!InHierarchy(t,"Grasshopper.Kernel.GH_PersistentParam`1"))continue;
 try{
  var inst=Activator.CreateInstance(t);if(inst==null)throw new Exception("No public default constructor");
  var p=t.GetProperty("ComponentGuid");var id=(p?.GetValue(inst) as Guid?)?.ToString("D").ToUpperInvariant()??"";
  var obj=new{type=t.FullName,kind=InHierarchy(t,"Grasshopper.Kernel.GH_Component")?"component":"persistent_parameter",guid=id,name=t.GetProperty("Name")?.GetValue(inst)?.ToString(),nickname=t.GetProperty("NickName")?.GetValue(inst)?.ToString(),description=t.GetProperty("Description")?.GetValue(inst)?.ToString(),category=t.GetProperty("Category")?.GetValue(inst)?.ToString(),sub_category=t.GetProperty("SubCategory")?.GetValue(inst)?.ToString(),inputs=InHierarchy(t,"Grasshopper.Kernel.GH_Component")?Ports(inst,"Input"):Array.Empty<object>(),outputs=InHierarchy(t,"Grasshopper.Kernel.GH_Component")?Ports(inst,"Output"):Array.Empty<object>()};
  items.Add(obj);
 }catch(Exception ex){failures.Add(new{type=t.FullName,reason=(ex.InnerException??ex).Message});}
}
Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
File.WriteAllText(outPath,JsonSerializer.Serialize(new{schema="WP23-R0-GH_STUB_SNAPSHOT_V1",assembly=Path.GetFileName(dll),items,failures,caveat="Headless Grasshopper API stubs are NOT native Rhino; verify final saved .gh backwards compatibility separately."},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"types={types.Length} items={items.Count} failures={failures.Count}");
foreach(var f in failures.Take(12))Console.WriteLine("FAIL "+JsonSerializer.Serialize(f));
return 0;
