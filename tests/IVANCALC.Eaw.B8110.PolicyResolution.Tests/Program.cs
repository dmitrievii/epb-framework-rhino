using IVANCALC.Eaw.Validation;
var tests=new List<(string,Action)>{
("unique passing value resolves",()=>{
 var c=new[]{S("a",0,"x","A"),S("b",2,"x","B")}; var r=PolicyResolutionEngine.Resolve(c,new Dictionary<string,string>{{"x","ANOM-X"}}); Eq("RESOLVED",r.Resolutions.Single().Status); Eq("A",r.Resolutions.Single().ResolvedValue);}),
("multiple passing values underdetermined",()=>{var c=new[]{S("a",0,"x","A"),S("b",0,"x","B")};var r=PolicyResolutionEngine.Resolve(c,new Dictionary<string,string>{{"x","ANOM-X"}});Eq("UNDERDETERMINED",r.Resolutions.Single().Status);}),
("no passing candidate unresolved",()=>{var c=new[]{S("a",1,"x","A")};var r=PolicyResolutionEngine.Resolve(c,new Dictionary<string,string>{{"x","ANOM-X"}});Eq("UNRESOLVED",r.Resolutions.Single().Status);}),
("not exercised is explicit",()=>{var c=new[]{S("a",0,"x","A")};var r=PolicyResolutionEngine.Resolve(c,new Dictionary<string,string>{{"x","ANOM-X"}},new HashSet<string>());Eq("NOT_EXERCISED",r.Resolutions.Single().Status);}),
("rounding interval lower edge",()=>{if(!DisplayedRoundingComparator.Matches(10.00,9.995))throw new Exception();}),
("rounding interval rejects outside",()=>{if(DisplayedRoundingComparator.Matches(10.00,10.006))throw new Exception();})};
var fail=0;foreach(var (n,a) in tests){try{a();Console.WriteLine("PASS "+n);}catch(Exception e){fail++;Console.Error.WriteLine("FAIL "+n+": "+e.Message);}}Console.WriteLine($"Policy-resolution tests: {tests.Count-fail}/{tests.Count} PASS");return fail==0?0:1;
static CandidateValidationScore S(string id,int f,string k,string v)=>new(id,id,new ValidationPolicySet(new Dictionary<string,string>{{k,v}}),1,f,0,f==0?"PASS":"FAIL");
static void Eq(string? e,string? a){if(e!=a)throw new Exception($"expected {e}, actual {a}");}
