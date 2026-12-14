import csv,hashlib,io,json,re,struct,subprocess,tempfile,zipfile,sys
from pathlib import Path
import xml.etree.ElementTree as ET
p=Path(sys.argv[1]);out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=True)
outer=zipfile.ZipFile(p); inner=outer.read(next(n for n in outer.namelist() if n.endswith('/Database/ArchiPHYSIK 26.4DZ')));z=zipfile.ZipFile(io.BytesIO(inner));pre='Project/DerivedData/CompiledCode/'
m=json.loads(z.read(pre+'map.json'))['map'];names={x['id']:Path(x['path']).stem for x in m if x['path'].startswith('Sources/Methods/')};ids={v:k for k,v in names.items()}
T={int(t.get('id')):(t.get('name'),{int(f.get('id')):f.get('name') for f in t.findall('field')}) for t in ET.fromstring(z.read('Project/Sources/catalog.4DCatalog')).findall('table')}
methods=['PROJ_CalcTempHours','PROJ_CreateTempStunden','PROJ_DoCalcTempHours','PROJ_InitTempStunden','PROJ_CreateMittlMon','PROJ_DoCreateMittlMon','PROJ_DoloadMittlMon','PROJ_CalcTempHTHGT','PROJ_Calc_HT_HGT','PROJ_Do_Calc_HT_HGT','HWB_GetTempValue','EAWAT_HVAC_RH_WB_WP','EAWAT_HVAC_TW_WB_WP']
calls=[];fields=[];inventory=[];constants=[]
def save(n,rows):
 with (out/n).open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
for name in methods:
 id=ids[name];b=z.read(pre+'MX64 '+str(id));i=b.find(b'\x48\x8d\x05'); assert i>=0;o=i+7+struct.unpack_from('<i',b,i+3)[0];assert i<o<len(b)
 inventory.append(dict(method=name,id=id,bytes=len(b),sha256=hashlib.sha256(b).hexdigest(),metadata_offset=hex(o)))
 lookup={};const={}
 for v in re.finditer(rb'\x03\x01(.{2})(.{2})\x00\x00|\x01\x03(.{8})\x00\x00',b[o:],re.S):
  a=o+v.start()
  if v[1]:
   fld,t=struct.unpack('<HH',v[1]+v[2]);
   if t in T and fld in T[t][1]:lookup[a]=T[t][0]+'.'+T[t][1][fld]
  else:
   val=struct.unpack('<d',v[3])[0]
   if val==0 or 1e-8<abs(val)<1e8:const[a+2]=val
 with tempfile.NamedTemporaryFile() as tmp:
  tmp.write(b);tmp.flush();s=subprocess.check_output(['objdump','-D','-b','binary','-m','i386:x86-64','-M','intel','--stop-address='+str(o),tmp.name],text=True)
 ins=[]
 for l in s.splitlines():
  v=re.match(r'^\s*([0-9a-f]+):\s+((?:[0-9a-f]{2}\s+)+)\s*(.*)',l)
  if v and v[3].strip():ins.append((int(v[1],16),v[3].strip()))
 for j,(off,op) in enumerate(ins):
  q=re.fullmatch(r'mov\s+rax,QWORD PTR \[rdi\+0x([0-9a-f]+)\]',op)
  if q and j>0 and j+1<len(ins) and ins[j+1][1]=='call   rax':
   slot=int(q[1],16); r=re.fullmatch(r'mov\s+rcx,0x([0-9a-f]+)',ins[j-1][1]);
   if slot>=0x2ec and (slot-0x2ec)%8==0 and r and int(r[1],16)==(slot-0x5c)//8:
    target=2147483647-(slot-0x2ec)//8
    if target in names:calls.append(dict(caller=name,dispatch_offset=hex(off),callee=names[target]))
  q=re.match(r'movabs\s+\w+,0x([0-9a-f]+)',op)
  if q:
   a=off+int(q[1],16)
   if a in lookup:fields.append(dict(method=name,instruction_offset=hex(off),field=lookup[a]))
   if a in const:constants.append(dict(method=name,instruction_offset=hex(off),constant=const[a]))
save('hp_binary_methods.csv',inventory);save('hp_binary_calls.csv',calls);save('hp_binary_fields.csv',fields);save('hp_binary_constants.csv',constants)
print(len(inventory),len(calls),len(fields),len(constants)); print('archive SHA256',hashlib.sha256(p.read_bytes()).hexdigest()); print('compiled container SHA256',hashlib.sha256(inner).hexdigest())
# Verify the array slot convention with short exact machine-code anchors.
anchors=[('PROJ_CreateTempStunden',0x185d,'83c01f','index = returned floor integer + 31'),('PROJ_CreateTempStunden',0x257e,'83e81f','label = slot - 31'),('PROJ_DoCalcTempHours',0x55c,'83e81f','label = slot - 31')]
rows=[]
for name,off,expected,meaning in anchors:
 b=z.read(pre+'MX64 '+str(ids[name]));actual=b[off:off+len(bytes.fromhex(expected))].hex();assert actual==expected
 rows.append(dict(method=name,offset=hex(off),verified_bytes=actual,interpretation=meaning,method_sha256=hashlib.sha256(b).hexdigest()))
assert any(x['caller']=='PROJ_CreateTempStunden' and x['dispatch_offset']=='0x180f' and x['callee']=='UTIL_Floor' for x in calls)
save('frequency_slot_anchors.csv',rows)
print('slot anchors 3/3; floor method call resolved')
