#!/usr/bin/env python3
"""Decode bundled temperature-hour evidence and audit actual bivalent dispatch receipts.
No external reference quantity is used as a statutory solver input. Source archive supplied by user.
Usage: audit_frequency.py installation.zip new_replay_dir previous_replay_dir output_dir
"""
import base64,calendar,csv,hashlib,json,math,struct,sys,zipfile
from collections import Counter,defaultdict
from pathlib import Path
import xml.etree.ElementTree as ET
archive,replay,previous,out=map(Path,sys.argv[1:]);out.mkdir(parents=True,exist_ok=True)
checks=Counter();maxerr=0.
def check(name,v):
 assert v,name;checks[name]+=1
def near(name,a,b,tol=1e-8):
 global maxerr
 e=abs(a-b);assert math.isfinite(e) and e<=tol,(name,a,b,e);checks[name]+=1;maxerr=max(maxerr,e)
def save(name,rows):
 with (out/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def sha(b):return hashlib.sha256(b).hexdigest()
with zipfile.ZipFile(archive) as z:
 def resource(n):return z.read(next(x for x in z.namelist() if x.endswith('/'+n+'.xml')))
 raw=resource('TempStunden');mt=resource('MATemperatur');root=ET.fromstring(raw);records=ET.fromstring(mt)
ids={int(e.findtext('ProjSequNr')) for e in root};check('three_templates',ids=={-13,-3,-30})
means={int(e.findtext('ProjSequNr')):e for e in records if e.findtext('ProjSequNr') and int(e.findtext('ProjSequNr')) in ids}
keys='Jan Feb Mrz Apr Mai Jun Jul Aug Sep Okt Nov Dez'.split();freq={};decoded=[];template=[]
for e in root:
 id=int(e.findtext('ProjSequNr'));m=int(e.findtext('Monat'));b=base64.b64decode(e.findtext('blbTempHours').split(',',1)[1],validate=True)
 check('record_header',len(b)==683 and b[:6]==b'RVLB\x0eB' and b[6:13]==bytes(7))
 a=[]
 for off in range(13,len(b),10):
  exp,sig=struct.unpack('>HQ',b[off:off+10]);check('extended_precision_encoding',exp<0x7fff and (sig==0 and exp==0 or sig>=2**63));a.append(0. if sig==0 else math.ldexp(sig/2**63,exp-16383))
 check('slot_zero_reserved',len(a)==67 and a[0]==0);check('unique_template_month',(id,m) not in freq);freq[id,m]=a
 hours=calendar.monthrange(2025,m)[1]*24;near('monthly_calendar',sum(a),hours)
 me=float(means[id].findtext(keys[m-1]));weighted=sum((i-31)*v for i,v in enumerate(a))/hours
 for i,v in enumerate(a):decoded.append(dict(template_id=id,month=m,slot=i,temperature_class_C=i-31 if i else '',hours=v,posting=False))
 template.append(dict(template_id=id,month=m,region=means[id].findtext('Region') or '',reference_location=means[id].findtext('Referenzort') or '',is_reference_climate_flag=means[id].findtext('IsReferenceClimate'),declared_mean_C=me,weighted_class_mean_C=weighted,mean_difference_K=weighted-me,calendar_hours=hours,blob_sha256=sha(b),posting=False))
check('complete_template_months',len(freq)==36)
for id in ids:near('annual_calendar',sum(sum(freq[id,m]) for m in range(1,13)),8760)
for m in range(1,13):
 for i,v in enumerate(freq[-30,m]):near('two_class_shift',v,freq[-13,m][i-2] if i>=2 else 0)
 for i,v in enumerate(freq[-3,m]):near('fractional_sevenths',7*v,round(7*v))
 for id in [-13,-30]:
  for v in freq[id,m]:near('integer_hours',v,round(v))
save('decoded_template_slots.csv',decoded);save('decoded_template_months.csv',template)
# Actual solver receipts, checked independently against the raw generated daily/hourly traces and interval cells.
plans=['bi-hp-rk','bi-hp-site','bi-boiler-rk'];months='january february march april may june july august september october november december'.split();trace=[];sensitivity=[];annual=[]
rnd=lambda t:math.floor(t+.5) if t>=0 else math.ceil(t-.5)
for plan in plans:
 for x in json.loads((replay/'runs'/plan/'service-balance-trace.json').read_text()):
  case=x['id'];d=x['data'];z=d['zone'];ledger=z['ledger'];cells=defaultdict(list)
  for c in z['bivalentJointCells']:cells[c['month']].append(c)
  annual_rows=[]
  for t,cal,m,dist in zip(z['bivalentDispatchTrace'],d['b11lFrequency']['months'],z['finalBalance']['serviceBalanceMonths'],z['heatingDistribution']['months']):
   n=t['month'];check('month_alignment',n==cal['monthNumber']==m['month']);check('nonposting',not t['statutoryAdmission']);cc=cells[n]
   hd={int(k):v for k,v in t['heatingDaysByClass'].items()};hr={int(k):v for k,v in t['calendarHoursByClass'].items()};h=Counter(rnd(v) for v in cal['daily']);w=Counter(rnd(v) for v in cal['hourly']);scale=m['heatingDays']/len(cal['daily'])
   check('daily_class_keys',set(h)==set(hd));check('hourly_class_keys',set(w)==set(hr))
   for k,v in h.items():near('daily_class_margin',v*scale,hd[k])
   for k,v in w.items():near('hourly_class_margin',v,hr[k])
   near('heating_days',sum(hd.values()),t['heatingDays']);near('calendar_hours',sum(hr.values()),t['calendarHours']);near('cell_calendar',sum(c['calendarHours'] for c in cc),t['calendarHours']);near('building_mean',t['buildingMonthlyMeanCelsius'],d['outdoor'][n-1]);
   H=sum(max(0,20-k)*v for k,v in hd.items());Hhp=sum(max(0,20-k)*v for k,v in hd.items() if k>=-2);Hex=22*hd.get(-2,0)
   near('HGT_total',t['totalDegreeDays'],H);near('HGT_HP',t['heatPumpDegreeDays'],Hhp);near('HGT_boiler',t['boilerDegreeDays'],H-Hhp);near('HGT_exact',t['exactBivalenceDegreeDays'],Hex)
   q=t['requiredHeatingKwh'];qw=t['requiredDhwKwh'];near('required_H',q,m['requiredHeating']);near('required_DHW',qw,m['requiredDhw']);near('H_delivery',q,t['heatPumpHeatingKwh']+t['boilerHeatingKwh']);near('DHW_delivery',qw,t['heatPumpDhwKwh']);near('HGT_dispatch',t['heatPumpHeatingKwh'],q*Hhp/H if H else 0)
   for col,rec in [('heatingHeat','heatPumpHeatingKwh'),('dhwHeat','heatPumpDhwKwh'),('heatingRuntime','heatPumpHeatingRuntimeHours'),('dhwRuntime','heatPumpDhwRuntimeHours'),('heatingElectricity','heatPumpHeatingElectricityKwh'),('dhwElectricity','heatPumpDhwElectricityKwh')]:near('cell_to_month_'+col,sum(c[col] for c in cc),t[rec])
   near('environment_H',t['heatPumpHeatingKwh'],t['heatPumpHeatingElectricityKwh']+t['heatPumpHeatingEnvironmentalKwh']);near('environment_DHW',qw,t['heatPumpDhwElectricityKwh']+t['heatPumpDhwEnvironmentalKwh'])
   for rec,led in [('heatPumpHeatingElectricityKwh','generationFinalEnergyElectricityHeating'),('heatPumpDhwElectricityKwh','generationFinalEnergyElectricityDhw'),('legacyBoilerHeatingFuelKwh','generationFinalEnergySolidBiogenicHeating'),('legacyBoilerDhwFuelKwh','generationFinalEnergySolidBiogenicDhw')]:near('ledger_'+led,t[rec],ledger[led][months[n-1]])
   check('runtime_bound',all(c['heatingRuntime']+c['dhwRuntime']<=c['calendarHours']+1e-8 for c in cc))
   trace.append(dict(plan=plan,case_id=case,**{k:v for k,v in t.items() if k not in ('heatingDaysByClass','calendarHoursByClass')}))
   # Direct histogram diagnostic: all actual cells use fixed 0.838 part-load, 1.1 modulation.
   # Keep DHW heat, temperature and these factors fixed. No combined scheduling or heating dispatch admission.
   for c in cc:near('frozen_part_load',c['partLoad'],.838);near('frozen_modulation',c['modulationFactor'],1.1)
   sink=z['dhwLosses']['storageMeanTemperatureCelsius'];factor=.30*.838*1.1;hours=t['calendarHours']
   def drive(hist):return qw*sum(v*(sink-k)/(factor*(273.15+sink)) for k,v in hist.items())/hours
   near('frozen_drive_reproduced',drive(hr),t['heatPumpDhwElectricityKwh'])
   if 'F1' in case:
    refhist={i-31:v for i,v in enumerate(freq[-30,n]) if i and v};refmean=float(means[-30].findtext(keys[n-1]));near('RK_template_building_mean',refmean,t['buildingMonthlyMeanCelsius']);tv=.5*sum(abs(hr.get(k,0)-refhist.get(k,0)) for k in hr.keys()|refhist.keys());
    row=dict(plan=plan,case_id=case,month=n,EPB_frequency_mean_C=t['frequencyMonthlyMeanCelsius'],template_declared_mean_C=refmean,EPB_weighted_class_mean_C=sum(k*v for k,v in hr.items())/hours,template_weighted_class_mean_C=sum(k*v for k,v in refhist.items())/hours,histogram_total_variation_hours=tv,existing_DHW_electric_kWh=drive(hr),template_DHW_electric_kWh=drive(refhist),template_plus_half_K_DHW_electric_kWh=drive({k+.5:v for k,v in refhist.items()}),posting=False);sensitivity.append(row);annual_rows.append(row)
  if annual_rows:
   s=lambda key:sum(v[key] for v in annual_rows)
   annual.append(dict(plan=plan,case_id=case,existing_DHW_electric_kWh=s('existing_DHW_electric_kWh'),template_DHW_electric_kWh=s('template_DHW_electric_kWh'),template_plus_half_K_DHW_electric_kWh=s('template_plus_half_K_DHW_electric_kWh'),histogram_total_variation_hours=s('histogram_total_variation_hours'),posting=False))
save('actual_bivalent_monthly_dispatch.csv',trace);save('template_dhw_sensitivity_monthly.csv',sensitivity);save('template_dhw_sensitivity_annual.csv',annual)
# Baseline comparison: allow only new diagnostic fields and report generation timestamps.
def norm(x):
 if isinstance(x,dict):return {k:norm(v) for k,v in x.items() if k not in ('generatedUtc','bivalentDispatchTrace')}
 if isinstance(x,list):return [norm(v) for v in x]
 return x
comparison=[]
for p in sorted(previous.rglob('*')):
 if not p.is_file() or p.suffix not in ('.csv','.json','.exit'):continue
 q=replay/p.relative_to(previous);check('baseline_file_present',q.is_file());a=p.read_bytes();b=q.read_bytes();equal=a==b or (p.suffix=='.json' and norm(json.loads(a))==norm(json.loads(b)))
 if p.name=='canonical-service-trace.csv' and not equal:
  old=list(csv.DictReader(p.open()));new=list(csv.DictReader(q.open()));check('trace_length',len(old)==len(new))
  changed=0
  for u,v in zip(old,new):
   if u['source_sha256']!=v['source_sha256']:
    plan=u['plan'];check('changed_trace_is_bivalent',plan in plans)
    check('old_trace_hash_valid',u['source_sha256']==sha((previous/'runs'/plan/'service-balance-trace.json').read_bytes()))
    check('new_trace_hash_valid',v['source_sha256']==sha((replay/'runs'/plan/'service-balance-trace.json').read_bytes()))
    changed+=1
   check('trace_payload_equal',{k:w for k,w in u.items() if k!='source_sha256'}=={k:w for k,w in v.items() if k!='source_sha256'})
  equal=True;check('updated_trace_hashes_present',changed>0)
 check('baseline_comparison',equal);comparison.append(dict(file=str(p.relative_to(previous)),byte_identical=a==b,equal_after_timestamp_and_trace_removal=equal,previous_sha256=sha(a),fresh_sha256=sha(b)))
save('baseline-comparison.csv',comparison)
summary=dict(templates=len(ids),decoded_monthly_arrays=len(freq),decoded_slots=len(decoded),bivalent_vectors=len(trace)//12,bivalent_monthly_receipts=len(trace),checks=sum(checks.values()),check_counts=dict(checks),max_absolute_error=maxerr,baseline_files=len(comparison),byte_identical=sum(x['byte_identical'] for x in comparison),reference_xml_sha256=sha(raw),mean_xml_sha256=sha(mt),admissions=0,limitations='Bundled templates, not T48 project runtime arrays. Slot index offset is recovered from static producer; +/- half-degree and alternative template calculations are non-posting sensitivity only. No site frequency policy promoted.')
(out/'frequency-audit-summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
