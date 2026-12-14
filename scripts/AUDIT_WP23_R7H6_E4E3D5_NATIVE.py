import json,zipfile,math,hashlib
from pathlib import Path
import os
E=Path(os.environ.get('EVIDENCE_DIR','/mnt/data/e4e3d5_evidence')); files=[E/n/'e4e3d4-phase.physical.zip' for n in ['native_ram','native_disk']]
with zipfile.ZipFile(files[0]) as a,zipfile.ZipFile(files[1]) as b:
 assert a.testzip() is None and b.testzip() is None and a.namelist()==b.namelist()
 pairs={n:hashlib.sha256(a.read(n)).hexdigest()==hashlib.sha256(b.read(n)).hexdigest() for n in a.namelist()}; print('dataset parity',sum(pairs.values()),len(pairs)); assert all(pairs.values())
 ice={}; film={'Z1/OP:SE-EXT-A':dict(liquidKg=.01,iceKg=0,enthalpyKwh=0)}; metrics=dict(deposition=0.,meltwater=0.,defrost=0.,reportingDefrost=0.,evaporation=0.,condensation=0.,maxIceMassError=0.,maxIceEnergyError=0.,maxAhuWater=0.,maxAhuEnergy=0.,maxFilm=0.,maxLaw=0.,maxPhase=0.,maxInventoryEnthalpy=0.,maxIceKg=0.,subzeroSurfaceHours=0,maxSurfaceTemperatureDifference=0.,maxSurfaceLatentHeatError=0.,maxDefrostLedgerError=0.,rows=0,initialization=0)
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
    sid=f['surfaceId'];delta=f['signedWaterToVaporKg'];mix=f['mixedPhase'];before=mix['before'];after=mix['after'];assert before==film[sid];temp=t['state']['insideSurfaceTemperatureCelsius'][sid];width=mix['freezingIntervalK'];frac=max(0,min(1,-temp/width));water=611.21*math.exp((18.678-temp/234.5)*temp/(257.14+temp));iceSat=611.21*math.exp((23.036-temp/333.7)*temp/(279.82+temp));sat=(1-frac)*water+frac*iceSat;ratio=v['endHumidityRatio'][id];pv=101325*ratio/(.62198+ratio);total=before['liquidKg']+before['iceKg']-delta;iceExpected=total*frac;liquidExpected=total-iceExpected;expectedH=(liquidExpected*4.186*temp+iceExpected*(2.10*temp-333.55))/3600
    m('maxFilm',total-after['liquidKg']-after['iceKg']);m('maxSurfaceLatentHeatError',f['heatToSurfaceWatts']-1000*(before['enthalpyKwh']-after['enthalpyKwh']-delta*mix['vaporEnthalpyKwhKg']));m('maxLaw',min(before['liquidKg']+before['iceKg'],2e-5*20*(sat-pv))-delta);m('maxPhase',iceExpected-after['iceKg']);m('maxInventoryEnthalpy',expectedH-after['enthalpyKwh']);m('maxIceKg',after['iceKg']);metrics['subzeroSurfaceHours']+=temp<0;film[sid]=after;metrics['evaporation']+=max(0,delta);metrics['condensation']+=max(0,-delta);m('maxSurfaceTemperatureDifference',f['surfaceTemperatureCelsius']-temp)

 assert metrics['rows']==9504 and metrics['initialization']==744 and metrics['deposition']>0 and metrics['defrost']>0 and metrics['evaporation']>0
 assert all(metrics[k]<1e-7 for k in ['maxIceMassError','maxIceEnergyError','maxAhuWater','maxAhuEnergy','maxFilm','maxSurfaceLatentHeatError','maxDefrostLedgerError','maxLaw','maxPhase','maxInventoryEnthalpy'])
 metrics['finalIceKg']=sum(v['kg'] for v in ice.values());metrics['finalFilmKg']=sum(x['liquidKg'] for x in film.values());metrics['finalSurfaceIceKg']=sum(x['iceKg'] for x in film.values())
 summary=json.loads(a.read('summary.json'));reported=sum(v['kwh'] for v in summary['devices'] if v['device'].endswith('/recovery-defrost'));assert abs(reported-metrics['reportingDefrost'])<1e-9
 metrics['reportedDefrostKwh']=reported;metrics['datasetParity']=pairs
 (E/'native_independent_audit.json').write_text(json.dumps(metrics,indent=2)+'\n');print(json.dumps(metrics,indent=2))
