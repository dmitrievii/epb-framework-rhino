from pathlib import Path
import re, hashlib, json,sys
if len(sys.argv)!=4:raise SystemExit('Usage: verify_method_bodies.py <Batch_B> <Batch_C> <output.json>')
base=Path(sys.argv[1])/'src/IVANCALC.Eaw.Grasshopper/Runtime'
new=Path(sys.argv[2])/'src/IVANCALC.Eaw.Grasshopper/Runtime'
map_=[('En15316SharedHydraulicsRuntime.cs','Hydronics/FixedSpeedParallelHydronicNetworkSolver.cs',['Solve']),('En15316AnnexC4EmitterRuntime.cs','Emission/En15316AnnexC4EmitterModel.cs',['Finite','Positive','LogMeanWaterToRoomDeltaK','EmitterPower','OnState','EvaluateOnCapacity','Execute']),('HourlyGenerationRuntime.cs','Generation/HourlyHeatGenerationDispatcher.cs',['ExecuteSeries','Step','PrimaryPermission','EvaluatePoint'])]
def extract(s,name):
 pat=r'(?m)^    (?:public|private) static [^\n]*\b'+re.escape(name)+r'\s*\('
 m=re.search(pat,s)
 if not m: raise RuntimeError(name+' not found')
 b=s.index('{',m.end()); d=0;end=None
 for k in range(b,len(s)):
  if s[k]=='{': d+=1
  elif s[k]=='}':
   d-=1
   if d==0:end=k+1;break
 if end is None:raise RuntimeError('unbalanced method: '+name)
 return s[m.start():end]
proof=[]
for old,newname,names in map_:
 a=(base/old).read_text();b=(new/newname).read_text()
 for method in names:
  raw_old=extract(a,method);raw_new=extract(b,method)
  # Exact token/whitespace: names and method bodies are not modified.
  same=raw_old==raw_new
  proof.append({'legacy_class':old.replace('.cs',''),'canonical_file':newname,'method':method,'source_exact':same,'sha256':hashlib.sha256(raw_new.encode()).hexdigest()})
  if not same: print('MISMATCH',old,method)
final={'status':'PASS' if all(x['source_exact'] for x in proof) else 'FAIL','methods':len(proof),'records':proof,
       'scope':'Exact unchanged static method declarations/bodies, not additional physical qualification'}
Path(sys.argv[3]).write_text(json.dumps(final,indent=2)+'\n')
print('Source exact',final['status'],sum(x['source_exact'] for x in proof),'/',len(proof))
sys.exit(0 if final['status']=='PASS' else 1)
