#!/usr/bin/env python3
"""Independent archived-oracle feasibility audit; never feeds production or C# fixture inputs."""
from pathlib import Path
from decimal import Decimal as D
import argparse, csv, json, math, hashlib
p=argparse.ArgumentParser();p.add_argument('out',type=Path);a=p.parse_args();a.out.mkdir(parents=True,exist_ok=True)
root=Path(__file__).resolve().parents[1]; base=root/'validation/AT2025_IMMUTABLE_ORACLE'
def load(p): return json.loads(p.read_text(),parse_float=D)
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
class I:
 def __init__(self,l,h): self.l,self.h=D(l),D(h)
 @classmethod
 def display(cls,v): return cls(max(D(0),D(v)-D('.005')),D(v)+D('.005'))
 def __add__(self,o): return I(self.l+o.l,self.h+o.h)
 def __sub__(self,o): return I(self.l-o.h,self.h-o.l)
 def __mul__(self,k): return I(self.l*D(k),self.h*D(k))
 def __truediv__(self,k): return I(self.l/D(k),self.h/D(k))
 def overlaps(self,o):return max(self.l,o.l)<=min(self.h,o.h)
 def obj(self):return [float(self.l),float(self.h)]
paths=[base/'H5056_2_2025/oracle.json',base/'H5050_2_2025/oracle.json',base/'H5056_2_2025/source-tables.json',root/'validation/H5050_2_2026/corrigendum.json']
h6,h0,raw,corr=map(load,paths)
t=next(x for x in h6['resultTables'] if x['tableNumber']==59); h=next(x for x in h0['resultSets'] if x['resultSet']==44)['tables']; A=D(t['grossFloorAreaM2'])
config=' '.join(next(x for x in raw['tables'] if x['tableNumber']==58)['rawText'].split())
checks=[]
def check(n,b):checks.append({'check':n,'pass':bool(b)});assert b,n
for token in ['24,00 kW','1,20 kW','bivalent','modulierend','kein Warmwasserspeicher','kein Speicher','Wasserstoff','192,00 m2']:
 check('archived T58 token '+token,token in config)
check('2026 correction scoped to T126 only in archive',corr['table']==126)
cert={x['quantity']:x['value'] for x in h['certificate']['metrics']}; rows=[]; monthly=[]
for v,cl,tag in zip(t['vectors'],['reference','site'],['RK','SK']):
 q=v['monthlyHEBKWh']; published=I.display(v['annualSpecificHEBKWhM2a']); total=I(sum(q)-D('.06'),sum(q)+D('.06'))/A
 check(tag+' T59 annual sum rounding',total.overlaps(published))
 r=h[cl]['rows'];pe=r['PEB_total']; cv={k:I.display(pe[k]) for k in pe}
 # Conditional interpretation of the unusual RS44 column headers: HEB is hydrogen; KWK is summed plant PEB.
 gas=(cv['HEB_TW']+cv['HEB_RH'])/D('1.10'); aux=(cv['HEB_TW_HE']+cv['HEB_RH_HE'])/D('1.43'); hydrogen=cv['HEB']; household=cv['HHSB']/D('1.43')
 heb=gas+aux+hydrogen; gross=heb+household; net=I.display(cert['EEB'+tag]); selfuse=gross-net
 summed=cv['HEB_TW']+cv['HEB_TW_HE']+cv['HEB_RH']+cv['HEB_RH_HE']+cv['HEB']; check(tag+' PEB KWK component sum intervals',summed.overlaps(cv['KWK']))
 check(tag+' PEB EEB aggregate interval',(cv['KWK']+cv['HHSB']).overlaps(cv['EEB']))
 check(tag+' H5056/H5050 conditional HEB intervals overlap',heb.overlaps(total))
 item={'climate':tag,'T59_monthly_sum_kWh':float(sum(q)),'T59_HEB_specific_interval':total.obj(),'H5050_conditional_HEB_specific_interval':heb.obj(),'H5050_gas_kWh_interval':(gas*A).obj(),'H5050_aux_kWh_interval':(aux*A).obj(),'H5050_hydrogen_kWh_interval':(hydrogen*A).obj(),'H5050_household_kWh_interval':(household*A).obj(),'gross_EEB_specific_interval':gross.obj(),'certificate_EEB_specific_interval':net.obj(),'gross_minus_certificate_EEB_kWh_interval':(selfuse*A).obj(),'gross_EEB_compatible_with_certificate':gross.overlaps(net)}
 if tag=='SK':
  c=I.display(cert['HEBSK']);item['certificate_HEB_specific_interval']=c.obj();item['minimum_T59_vs_certificate_HEB_gap_kWh'] =float((total.l-c.h)*A);check('SK T59 and T132 HEB disjoint',not total.overlaps(c))
  exp=I.display(cert['KWKExport,SK'])*A; hf=hydrogen*A; eta=(D(80)+D('1.5')*D(str(math.log10(1.2))))/100; ee=eta*D('.364'); ratio=D('1.18')
  full_max_lhv=hf.h*ee;full_max_hhv=full_max_lhv/ratio; max_g_lhv=hf.h*D('.364');max_g_hhv=max_g_lhv/ratio
  item['export_kWh_interval']=exp.obj();item['conditional_full_load_max_generation_if_H2_LHV_kWh']=float(full_max_lhv);item['conditional_full_load_max_generation_if_H2_HHV_kWh']=float(full_max_hhv);item['conditional_max_generation_eta_overall_le_1_fixed_G_LHV_kWh']=float(max_g_lhv);item['conditional_max_generation_eta_overall_le_1_fixed_G_HHV_kWh']=float(max_g_hhv);item['minimum_electric_efficiency_if_H2_LHV']=float(exp.l/hf.h);item['minimum_electric_efficiency_if_H2_HHV']=float(exp.l/hf.h*ratio);item['minimum_export_minus_full_load_generation_LHV_kWh']=float(exp.l-full_max_lhv)
  check('SK export exceeds even conditional fixed-G LHV bound',exp.l>max_g_lhv)
 rows.append(item)
 monthly.extend(dict(climate=tag,month=i+1,published_HEB_kWh=float(x),status='BLOCKED_NO_COMPUTED_VALUE') for i,x in enumerate(q))
with (a.out/'B12Q.reference-months.csv').open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=monthly[0]);w.writeheader();w.writerows(monthly)
result={'status':'HOLD','source':'archived Part-2 oracle and indexed Table68 implementation; original PDF not present','input_sha256':{str(x.relative_to(root)):sha(x) for x in paths},'conditional_interpretation':'HEB column = hydrogen fuel input; KWK = aggregate plant PEB; fixed G=0.364 and eta_g<=1 on LHV are conditional physical bounds, not a reconstruction of unknown modulation; export cannot exceed gross generation; no production parameters fitted. H5050 EEB gross/net boundary and HHV/LHV unresolved.','checks':checks,'rows':rows}
(a.out/'B12Q.reference-audit.json').write_text(json.dumps(result,indent=2)+'\n');print(json.dumps(result,indent=2))
