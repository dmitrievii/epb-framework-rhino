"""Read-only comparison of user-exported ArchiPHYSIK calculation results with EPB's immutable 2025 oracle.
No vendor binary execution; no reference data is admitted to production.
Usage: python compare_2025.py ARCHIVE ORACLE_DIRECTORY OUTPUT_DIRECTORY ACTUAL_XML
"""
import zipfile,xml.etree.ElementTree as ET,json,csv,sys,collections,hashlib
from pathlib import Path
zpath,oracle,out,actual_path=map(Path,sys.argv[1:]); out.mkdir(parents=True,exist_ok=True)
z=zipfile.ZipFile(zpath); base=next(n[:-len('Validierung/reference_2025.xml')] for n in z.namelist() if n.endswith('/Validierung/reference_2025.xml'))
def xml(path): return ET.fromstring(z.read(base+path))
def load(name): return json.loads((oracle/name/'oracle.json').read_text())
def write(name,rows):
    with (out/name).open('w',newline='',encoding='utf-8') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
ref=ET.parse(actual_path).getroot(); cols={c.get('id'):c for c in ref.findall('collection')}; rows=[]
def cell(std,case,collection,context,quantity,expected,observed):
    try: obs=float(observed)
    except (ValueError,TypeError): obs=None
    rows.append(dict(standard=std,oracle_case=case,collection=collection,context=context,quantity=quantity,oracle=expected,actual=observed,status='MISSING' if obs is None else 'MATCH' if obs==expected else 'DIFFERENT'))
# Explicit family/equipment ordering in the XML; PV variants 3/4 and CHP are absent as distinct H5056 collections.
map56={}
for prefix,ts in [('EFH_10var1_aus',range(5,9)),('EFH_10var2_aus',range(9,12)),('MFH_basic_aus',range(21,27)),('MFH_san1_aus',range(27,33)),('MFH_san2_aus',range(33,39)),('MFH_san3_aus',range(39,42)),('Buro_var1_aus',[43]),('Buro_var2_aus',[44])]:
    map56.update({t:prefix+str(i) for i,t in enumerate(ts,1)})
map56.update({46:'EFH_WPm',48:'EFH_WPb',50:'EFH_STh',54:'EFH_PV',55:'EFH_PVSp'})
for t in load('H5056_2_2025')['resultTables']:
    n=t['tableNumber']; id='ON_H_5056_2_2025_'+map56[n] if n in map56 else ''; c=cols.get(id)
    for v in t['vectors']:
        ctx='Fall '+str(v['fall']); x=c.find(f"context[@name='{ctx}']") if c is not None else None
        obs=[a.text for a in x.findall('monthly/m')] if x is not None else [None]*12; assert len(obs)==12
        for i,(a,b) in enumerate(zip(v['monthlyHEBKWh'],obs),1): cell('H5056',n,id,ctx,'month '+str(i),a,b)
        cell('H5056',n,id,ctx,'annual specific HEB',v['annualSpecificHEBKWhM2a'],x.find('annual').get('val') if x is not None else None)
# H5050 explicit result-set family/combination order, not value matching.
rowmap={'PEB_total':'PEB','PEB_nonrenewable':'PEB_n.ern.','PEB_renewable':'PEB_ern.','CO2eq':'CO2'}
colmap={'HEB_TW_HE':'TW_HE','HEB_RH_HE':'RH_HE','HHSB':'HH_BSB','BSB':'HH_BSB'}
certmap={'HWBRef,RK':('HWBRef','RK'),'HWBRef,SK':('HWBRef','SK'),'HWBRef,RK,zul':('HWBRef','zulRK'),'HWBRK':('HWB','RK'),'HWBSK':('HWB','SK'),'HEBSK':('HEB','SK'),'PEBSK':('PEB','SK'),'PEBRK':('PEB','RK'),'WWWB':('WWWB','SK'),'PEBn.ern.,SK':('PEN n.ern','SK'),'PEBern.,SK':('PEN ern','SK'),'CO2eq,SK':('CO2eq','SK'),'HHSB':('HHSB, BSB','SK'),'BSB':('HHSB, BSB','SK'),'EEBRK':('EEB','RK'),'EEBRK,zul':('EEB','zulRK'),'EEBSK':('EEB','SK'),'PVEExport,SK':('PVEEXPORT','SK'),'KB*RK':('KB*','RK'),'KB*RK,zul':('KB*','zulRK'),'KBSK':('KB','SK'),'KEBSK':('KEB','SK'),'BefEBSK':('BefEB','SK'),'BelEB':('BelEB','SK')}
for key in ['eAWZ,WW','eAWZ,RH','eAWZ,H','eAWZ,K']:certmap[key]=(key,'SK')
for r in load('H5050_2_2025')['resultSets']:
    i=r['resultSet']; family,num=('EFH',i) if i<=7 else ('MFH',i-7) if i<=28 else ('Buro',i-28) if i<=36 else ('EFH',i-29)
    stem='ON_H_5050_2_2025_'+family; id=stem+f'_komb{num:02d}'; c=cols.get(id)
    for k,clim in [('reference','RK'),('site','SK')]:
        for row,d in r['tables'][k]['rows'].items():
            ctx=rowmap[row]+'_'+clim; x=c.find(f"context[@name='{ctx}']") if c is not None else None; obs={a.get('name'):a.get('val') for a in x} if x is not None else {}
            for q,v in d.items():
                cell('H5050 indicators',i,id,ctx,q,v,obs.get(colmap.get(q,q)))
    id=stem+f'_EAW_komb{num:02d}'; c=cols.get(id)
    for m in r['tables']['certificate']['metrics']:
        q,v=m['quantity'],m['value'];
        if v is None:continue
        ctx,k=certmap.get(q,('', '')); x=c.find(f"context[@name='{ctx}']/ea-result-2018[@name='{k}']") if c is not None else None;cell('H5050 certificate',i,id,ctx,q,v,x.get('val') if x is not None else None)
# H5058 uses two Q_LF,c entries per collection, one per surface; preserve occurrence.
map58base=['Q_h,n','Q_c,n','Q_LF,h','Q_LF,c','Q_H,RLT','Q_C,RLT','Q_St,RLT'];map58final=['Q_c,Kom','Q_c_Rück','Q_kon,pump','Q_mech,pump','Q_U,Vent','Q_LF,c','Q_KEB']; root=ref
for t in load('H5058_2_2025')['resultTables']:
    id=f"ON_H_5058_2_2025_v{t['variant']}_{'RK' if t['climate']=='reference' else 'SK'}";c=root.find(f"collection[@id='{id}']"); contexts=c.findall('context')[0:7] if t['surface']=='base' else c.findall('context')[7:14]; names=map58base if t['surface']=='base' else (['Q_c,Abs']+map58final[1:] if t['variant']==4 else map58final)
    assert [x.get('name') for x in contexts]==names,(id,names,[x.get('name') for x in contexts]);
    for q,x in zip(t['columns'],contexts):
        for i,((m,vals),obs) in enumerate(zip(t['monthly'].items(),x.findall('monthly/m')),1):cell('H5058',t['tableNumber'],id,x.get('name'),q+' '+m,vals[q],obs.text)
        cell('H5058',t['tableNumber'],id,x.get('name'),q+' sum',t['sum'][q],x.find('annual').get('val'))
write('oracle-comparison.csv',rows);write('differences.csv',[x for x in rows if x['status']!='MATCH'])
# Vendor monthly factors: extract only the relevant profile, not the database.
factors=[]
for x in xml('ArchiPHYSIK Start/primEnFakt_CO2.xml'):
    if x.findtext('Tagging')=='AUT_EA_2025' and x.findtext('EnergTrägerTag')=='STROM_mon':
        factors.append(dict(month=int(x.findtext('Monat')),total=float(x.findtext('primEnFakt')),nonrenewable=float(x.findtext('primEnFakt_ne')),renewable=float(x.findtext('primEnFakt_ern')),co2_g_per_kwh=float(x.findtext('CO2_Equ'))))
factors.sort(key=lambda f:f['month']);assert [f['month'] for f in factors]==list(range(1,13));assert all(abs(f['total']-f['nonrenewable']-f['renewable'])<1e-10 for f in factors);write('monthly-electricity-factors.csv',factors)
counts={s:dict(collections.Counter(x['status'] for x in rows if x['standard']==s)) for s in sorted(set(x['standard'] for x in rows))}; summary={'archive_sha256':hashlib.file_digest(zpath.open('rb'),'sha256').hexdigest(),'comparison_counts':counts,'monthly_factors':'12 unique, nonnegative, total = nonrenewable + renewable','qualification':'user-exported executed results; no EPB admission'};(out/'summary.json').write_text(json.dumps(summary,indent=2));print(json.dumps(summary,indent=2))
