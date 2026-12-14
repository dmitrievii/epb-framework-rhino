import json,zipfile,math,hashlib
from pathlib import Path
import sys
E=Path(sys.argv[1]); files=[E/n/'e4e3d4-phase.physical.zip' for n in ['native_ram','native_disk']]
with zipfile.ZipFile(files[0]) as a,zipfile.ZipFile(files[1]) as b:
 assert a.testzip() is None and b.testzip() is None and a.namelist()==b.namelist()
 pairs={n:hashlib.sha256(a.read(n)).hexdigest()==hashlib.sha256(b.read(n)).hexdigest() for n in a.namelist()}; print('dataset parity',sum(pairs.values()),len(pairs)); assert all(pairs.values())
 ice={}; film={'Z1/OP:SE-EXT-A':.01}; metrics=dict(deposition=0.,meltwater=0.,defrost=0.,reportingDefrost=0.,evaporation=0.,condensation=0.,maxIceMassError=0.,maxIceEnergyError=0.,maxAhuWater=0.,maxAhuEnergy=0.,maxFilm=0.,maxLaw=0.,maxSurfaceTemperatureDifference=0.,maxSurfaceLatentHeatError=0.,maxDefrostLedgerError=0.,rows=0,initialization=0)
 for i,(v,l,t) in enumerate(zip(a.open('hourly/ventilation.jsonl'),a.open('hourly/ledger.jsonl'),a.open('hourly/thermal.jsonl'),strict=True)):
  v,l,t=map(json.loads,(v,l,t));assert v['preparedStep']==l['hourIndex']==t['hour']==i and l['initialization']==t['initialization']==(i<744) and v['yearHour']==(i-744)%8760
  metrics['rows']+=1;metrics['initialization']+=l['initialization']
  for id,x in v['moistAirByAhu'].items():
   assert x==l['ahuMoistAirBalances'][id]; f=x['frost']; before=f['before'];after=f['after']; assert before==ice.get(id,dict(kg=0,enthalpyKwh=0,defrostPending=False));ice[id]=after
   def m(k,val):metrics[k]=max(metrics[k],abs(val))
   m('maxIceMassError',before['kg']+f['depositedKg']-f['meltwaterKg']-after['kg']);m('maxIceEnergyError',before['enthalpyKwh']+f['depositedEnthalpyKwh']+f['defrostElectricKwh']-after['enthalpyKwh']);drain=x.get('exhaustRecoveryDrain',{})
   m('maxAhuWater',x['outdoorDryKg']*x['outdoorX']+x['returnDryKg']*x['returnX']+x['addedWaterKg']-x['supplyDryKg']*x['supplyX']-x['exhaustDryKg']*x['exhaustX']-x['condensateKg']-drain.get('condensateKg',0)-f['meltwaterKg']-after['kg']+before['kg'])
   m('maxAhuEnergy',x['outdoorKwh']+x['returnKwh']+x['heatingKwh']-x['coolingKwh']+x['feedWaterKwh']+x['steamElectricKwh']+x['supplyFanHeatKwh']+x.get('humidifierPreheatElectricKwh',0)+f['defrostElectricKwh']-x['supplyKwh']-x['exhaustKwh']-x['condensateKwh']-drain.get('enthalpyKwh',0)-after['enthalpyKwh']+before['enthalpyKwh'])
   val=sum(p['signedKwh'] for p in l['postings'] if p['type']=='Carrier' and p['to']=='ahu-aux/'+id+'/recovery-defrost');m('maxDefrostLedgerError',val-f['defrostElectricKwh']);metrics['deposition']+=f['depositedKg'];metrics['meltwater']+=f['meltwaterKg'];metrics['defrost']+=val;metrics['reportingDefrost']+=val if i>=744 else 0
  for id,z in v['surfacePhaseChangeByZone'].items():
   for f in z.get('localSurfaces',[]):
    sid=f['surfaceId'];delta=f['signedWaterToVaporKg'];after=f['liquidFilmKgAfter'];m('maxFilm',film[sid]-delta-after);m('maxSurfaceLatentHeatError',f['heatToSurfaceWatts']+delta*680);temp=t['state']['insideSurfaceTemperatureCelsius'][sid];sat=611.21*math.exp((18.678-temp/234.5)*temp/(257.14+temp));ratio=v['endHumidityRatio'][id];pv=101325*ratio/(.62198+ratio);m('maxLaw',min(film[sid],2e-5*20*(sat-pv))-delta);film[sid]=after;metrics['evaporation']+=max(0,delta);metrics['condensation']+=max(0,-delta);m('maxSurfaceTemperatureDifference',f['surfaceTemperatureCelsius']-t['state']['insideSurfaceTemperatureCelsius'][sid]);
 assert metrics['rows']==9504 and metrics['initialization']==744 and metrics['deposition']>0 and metrics['defrost']>0 and metrics['evaporation']>0
 assert all(metrics[k]<1e-7 for k in ['maxIceMassError','maxIceEnergyError','maxAhuWater','maxAhuEnergy','maxFilm','maxSurfaceLatentHeatError','maxDefrostLedgerError','maxLaw'])
 metrics['finalIceKg']=sum(v['kg'] for v in ice.values());metrics['finalFilmKg']=sum(film.values())
 summary=json.loads(a.read('summary.json'));reported=sum(v['kwh'] for v in summary['devices'] if v['device'].endswith('/recovery-defrost'));assert abs(reported-metrics['reportingDefrost'])<1e-9
 metrics['reportedDefrostKwh']=reported;metrics['datasetParity']=pairs
 (E/'native_independent_audit.json').write_text(json.dumps(metrics,indent=2)+'\n');print(json.dumps(metrics,indent=2))
