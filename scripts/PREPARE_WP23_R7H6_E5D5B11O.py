import json,pathlib,sys
parent,receipts,out=map(pathlib.Path,sys.argv[1:]);out.mkdir(parents=True,exist_ok=True)
meta={}
for domain in ('mixed','site'):
 for t in json.load(open(parent/('freq-0' if domain=='mixed' else 'freq-1')/'service-balance-trace.json')):
  cl='RK' if t['id'].endswith('REAL_REFERENCE') else 'SK'
  if cl=='SK' and domain=='mixed':continue
  meta[f'T48-{cl}-{domain}']=t['data']['zone']
for rating in (8,12):meta[f'MAX-REFERENCE-{rating}kW']=json.load(open(parent/f'ref-{rating}'/'maximum-reference-trace.json'))[0]['data']['parent']['b11D']['heating']['zones'][0]
with open(out/'B11O_INPUTS.jsonl','w') as f:
 for line in open(receipts):
  x=json.loads(line);z=meta[next(k for k in meta if x['id'].startswith(k))];i=x['month']-1;d=z['heatingDistribution']['months'][i];a=z['auxiliaryEnergy']['months'][i];s=z['finalBalance']['serviceBalanceMonths'][i]
  x.update(limit=d['heatingLimitTemperatureCelsius'],design=d['normalOutdoorTemperatureCelsius'],load=d['heatingCircuitLoad'],designFlow=40,indoor=20,pumpH=a['heatingPumpPowerKilowatts'],oldCirc=a['heatingHydronicDistributionAuxiliaryKilowattHours'],oldStoreH=a['heatingStorageAuxiliaryKilowattHours'],oldStoreW=a['dhwStorageAuxiliaryKilowattHours'],requiredH=s['requiredHeating'],requiredW=s['requiredDhw'],usefulW=s['usefulDhw'],oldAuxH=a['heatingTotalAuxiliaryKilowattHours'],heatingFraction=s['heatingFraction'],chargingRating=a['dhwChargingPowerKilowatts'],pumpW=.0556736)
  f.write(json.dumps(x,separators=(',',':'))+'\n')
