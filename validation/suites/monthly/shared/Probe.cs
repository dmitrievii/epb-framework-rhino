using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using C=IVANCALC.Eaw.Grasshopper.Runtime.CanonicalEquipment;
public static class Probe
{
    public static void Check(EawZoneAssignmentPlan plan,string id,string output)
    {
        void Require(bool ok,string detail){if(!ok)throw new InvalidOperationException("REF15B1 "+id+": "+detail);}
        var c=C.Resolve(plan);var second=C.Resolve(plan);
        Require(ReferenceEquals(c.Source,plan),"new persisted owner introduced");
        Require(C.DeclarationFingerprint(c)==C.DeclarationFingerprint(second),"declaration fingerprint unstable");
        Require(C.Registry.Select(x=>x.Key).Distinct().Count()==C.Registry.Count,"duplicate registry keys");
        foreach(var p in C.Registry){var key=p.Key.Split('.');var types=typeof(C).Assembly.GetTypes().Where(t=>t.Name==key[^2]).ToArray();Require(types.Any(t=>t.GetProperty(key[^1]) is not null),"unresolved registry property "+p.Key);}
        bool unknown=false;try{_=C.Lookup("UNKNOWN.PHYSICAL.FIELD");}catch(KeyNotFoundException){unknown=true;}Require(unknown,"unknown property admitted");
        Require(new C.Terminal("z","Heating",true,null,"test").State==C.RatingState.Unlimited,"blank capacity");
        Require(new C.Terminal("z","Heating",true,0,"test").State==C.RatingState.NotInstalled,"zero capacity");
        Require(new C.Terminal("z","Heating",false,2500,"test").EffectiveWatts==0,"disabled capacity");
        Require(new C.Terminal("z","Heating",true,2500,"test").EffectiveWatts==2500,"rated capacity");
        Require(new C.Terminal("z","Heating",null,null,"test").State==C.RatingState.Unresolved,"unknown installation");
        Require(new C.Terminal("z","Heating",true,-1,"test").State==C.RatingState.Unresolved,"invalid rating");
        Require(c.Assets.Where(a=>a.Owner==C.Owner.Building).All(a=>!string.IsNullOrWhiteSpace(a.OwnerId)),"unresolved Building owner");
        Require(c.Terminals.All(t=>t.DormantForMonthly==(c.MonthlyRoute!=PhysicalGraphExecution.Route.None)),"ordinary terminal authority not distinguished");
        Require(c.Endpoints.Select(e=>e.Key).Distinct().Count()==c.Endpoints.Count,"duplicate service endpoint");
        var seed=MonthlyEquipmentAuthoring.Seed(plan);
        if(seed.Length>0){var normalized=C.NormalizeLegacy(seed);Require(normalized==seed&&C.NormalizeLegacy(normalized)==normalized,"legacy canonical roundtrip differs");Require(c.HourlyPhysicalAdapterPending,"monthly contract falsely admitted to hourly");}
        var folder=Path.Combine(output,"canonical");Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,id+".json"),JsonSerializer.Serialize(new{Case=id,Route=c.MonthlyRoute.ToString(),Fingerprint=C.DeclarationFingerprint(c),AssetCount=c.Assets.Count,c.Assets,c.Connections,c.Terminals,c.Endpoints,c.Findings,c.HourlyPhysicalAdapterPending,Migration=seed.Length>0?"Legacy canonical roundtrip PASS":"Ordinary typed source retained",RegistryCount=C.Registry.Count},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("REF15B1 CONTRACT PASS "+id+" findings="+c.Findings.Count);
    }
}
