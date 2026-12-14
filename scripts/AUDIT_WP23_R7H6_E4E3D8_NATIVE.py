from pathlib import Path
import json,zipfile,math,sys
p=Path(sys.argv[1]);prior={};N=0;wet=0;cond=evap=peak=mass=energy=saturation=comp=enthalpy=source=0.
with zipfile.ZipFile(p) as z:
 for v,t in zip(z.open('hourly/ventilation.jsonl'),z.open('hourly/thermal.jsonl'),strict=True):
  v=json.loads(v);t=json.loads(t);assert v['preparedStep']==t['hour'];
  for zid,row in v['surfacePhaseChangeByZone'].items():
   b=row.get('bulkAir');
   if b is None:continue
   a=b['before'];d=b['after'];q=b['signedWaterToVaporKg'];x=v['endHumidityRatio'][zid];tc=t['state']['airTemperatureCelsius'][zid]
   # Fixture pressure declared 101325 Pa; independently calculate saturation.
   es=611.21*math.exp((18.678-tc/234.5)*tc/(257.14+tc));xs=.62198*es/(101325-es)
   assert a==prior.get(zid,{'liquidKg':0,'enthalpyKwh':0});assert d['liquidKg']>=0
   mass=max(mass,abs(a['liquidKg']-q-d['liquidKg']));energy=max(energy,abs(a['enthalpyKwh']-d['enthalpyKwh']-q*b['vaporEnthalpyKwhKg']-b['heatToZoneKwh']));enthalpy=max(enthalpy,abs(d['liquidKg']*4.186*tc/3600-d['enthalpyKwh']));saturation=max(saturation,x-xs)
   if d['liquidKg']>1e-8:wet+=1;comp=max(comp,abs(x-xs))
   source=max(source,abs(q+sum(l['signedWaterToVaporKg'] for l in row.get('localSurfaces',[]))-row['signedWaterToVaporKg']));N+=1;cond+=max(0,-q);evap+=max(0,q);peak=max(peak,d['liquidKg']);prior[zid]=d
assert N==19008 and cond>0 and evap>0 and mass<1e-12 and energy<1e-12 and saturation<=1e-8 and comp<=1e-8 and enthalpy<1e-8 and source<1e-12
print(json.dumps(dict(Rows=N,WetZoneHours=wet,CondensedKg=cond,EvaporatedKg=evap,PeakLiquidKg=peak,FinalLiquidKg=sum(b['liquidKg'] for b in prior.values()),MassResidualKg=mass,EnthalpyResidualKwh=energy,MaxSaturationExcess=saturation,ComplementarityError=comp,MaxInventoryEnthalpyErrorKwh=enthalpy,CombinedSourceResidualKg=source),indent=2))
