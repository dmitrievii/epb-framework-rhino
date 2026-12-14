#!/usr/bin/env python3
from __future__ import annotations
import csv, json, math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VAL = ROOT / 'validation' / 'B8110_6_2_2025'
EXEC = VAL / 'execution'
OUT = ROOT / 'validation' / 'grasshopper-v0.5.0-beta.1'
GUIDE = ROOT / 'VALIDATION_GRASSHOPPER_INPUTS_v0.5.0-beta.1.md'
MONTHS = ['Jan','Feb','Mar','Apr','May','Jun','Jul','Aug','Sep','Oct','Nov','Dec']
MONTH_KEYS = ['january','february','march','april','may','june','july','august','september','october','november','december']


def load(path: Path):
    return json.loads(path.read_text(encoding='utf-8'))

def fmt(v):
    if v is None: return ''
    if isinstance(v, bool): return 'True' if v else 'False'
    if isinstance(v, float):
        if not math.isfinite(v): return str(v)
        return f'{v:.12g}'
    if isinstance(v, (list, tuple)):
        return '; '.join(fmt(x) for x in v)
    return str(v)

def scenario_key(s):
    if s['type'] == 'heating': return f"Fall {s['caseNumber']} — {s['scenarioId']}"
    if s['type'] == 'cooling': return 'Cooling — Reference'
    return f"External cooling — {s['climateBasis']}"

def boundary_code(e):
    h = round(float(e.get('temperatureCorrectionFactorHeating', 1)), 8)
    c = round(float(e.get('temperatureCorrectionFactorCooling', 1)), 8)
    b = e.get('boundaryType','')
    name = e.get('name','').lower()
    tilt = float(e.get('tiltDegrees',90))
    if b == 'outdoorAir': return 'OutdoorAir'
    if b == 'unconditionedSpace':
        if 'attic' in name: return 'ClosedAtticCeiling' if tilt < 45 else 'ClosedAtticWall'
        if 'underground garage' in name: return 'ClosedUndergroundGarageCeiling' if tilt < 45 else 'ClosedUndergroundGarageWall'
        if 'garage' in name: return 'ClosedGarageCeiling' if tilt < 45 else 'ClosedGarageWall'
        if 'uninsulated basement' in name: return 'UninsulatedBasementCeiling' if tilt < 45 else 'UninsulatedBasementWall'
        if 'insulated basement' in name: return 'InsulatedBasementCeiling' if tilt < 45 else 'InsulatedBasementWall'
        # fallback by exact factors used by Tables 5-6; validation corpus stays unambiguous.
        if (h,c)==(.9,0): return 'ClosedAtticCeiling' if tilt < 45 else 'ClosedAtticWall'
        if (h,c)==(.9,.9): return 'ClosedGarageCeiling' if tilt < 45 else 'ClosedGarageWall'
        if (h,c)==(.7,.7): return 'UninsulatedBasementCeiling' if tilt < 45 else 'UninsulatedBasementWall'
    if b == 'ground':
        return 'GroundFloorShallow' if tilt < 45 else 'GroundWallShallow'
    raise ValueError(f"Cannot map boundary for {e.get('id')}: {b}, f=({h},{c}), name={name}")

def construction_type(e):
    return 'RoofFloor' if float(e.get('tiltDegrees',90)) < 45 else 'Wall'

def family(case_id):
    if '_EFH_' in case_id: return 'EFH'
    if '_MFH_' in case_id: return 'MFH'
    return 'NWG'

def expected_for(fixture, s):
    exp = fixture['expected']
    if s['type']=='heating':
        x = next(x for x in exp['heatingCases'] if x['caseNumber']==s['caseNumber'])
        return ('Heating Demand [kWh/m²a]', x['annualSpecificHeatingDemandKWhPerM2A'], x['monthlyHeatingDemandKWh'])
    if s['type']=='cooling':
        x=exp['coolingDemand']; return ('Cooling Demand [kWh/m²a]',x['annualSpecificCoolingDemandKWhPerM2A'],x['monthlyCoolingDemandKWh'])
    x=next(x for x in exp['externalCoolingDemand'] if x['climateBasis']==s['climateBasis'])
    return ('External Cooling [kWh/m³a]',x['annualSpecificExternalCoolingDemandKWhPerM3A'],x['monthlyExternalCoolingDemandKWh'])

manifest = load(EXEC / 'execution-manifest.json')
lighting_records = {r['id']: r for r in load(VAL/'transfers'/'h5059-lighting.json')['records']}
dhw_records = {r['buildingFamily']: r for r in load(VAL/'transfers'/'h5056-qtw-beh.json')['records']}
fixtures = {p.stem: load(p) for p in VAL.glob('B8110_6_2_*.json') if p.stem not in ('candidate-results.template',)}

OUT.mkdir(parents=True, exist_ok=True)
rows=[]; scen_rows=[]; exp_rows=[]

def add(case_id, skey, fall, component, instance, input_name, value, note=''):
    rows.append(dict(caseId=case_id, scenario=skey, fall=fall, component=component, instance=instance, input=input_name, value=fmt(value), notes=note))

for case in manifest['cases']:
    cid=case['caseId']; fixture=fixtures[cid]
    for s in case['scenarios']:
        skey=scenario_key(s); fall=s.get('caseNumber','')
        p=load(EXEC/s['projectFile'])
        z=p['useZones'][0]
        scen_rows.append(dict(caseId=cid,scenario=skey,type=s['type'],fall=fall,climateBasis=s['climateBasis'],projectFile=s['projectFile'],requiredExternalTransfers='; '.join(s.get('requiredExternalTransfers',[]))))
        metric,val,monthly=expected_for(fixture,s)
        exp_rows.append(dict(caseId=cid,scenario=skey,fall=fall,metric=metric,annualSpecific=fmt(val),monthlyJanToDec='; '.join(fmt(x) for x in monthly)))

        # Location
        for n,v,note in [
            ('Place Name','Schladming','Name is secondary because KGNR is populated.'),('KGNR',67612,'KGNR has priority over name.'),
            ('Elevation',750,'Validation location elevation [m].'),('Climate Basis',s['climateBasis'],'Reference for RK; Site for SK.')]: add(cid,skey,fall,'EAW Location','Location',n,v,note)
        # Zone
        dwell=p['building'].get('numberOfDwellingUnits',0)
        mass={'light':'Light','medium':'Medium','heavy':'Heavy'}.get(z['constructionMassClass'],z['constructionMassClass'])
        for n,v,note in [
            ('Zone Name',z['name'],''),('Usage Profile',z['usageProfileId'],''),('Gross Floor Area',z['conditionedGrossFloorAreaSquareMetres'],'m²'),
            ('Conditioned Volume',z['conditionedGrossVolumeCubicMetres'],'m³'),('Thermal Mass',mass,''),('Heating Active',z['isHeated'],''),('Cooling Active',z['isCooled'],''),
            ('Dwelling Units',dwell,'0/ignored for non-residential.'),('Conditioned Net Floor Area',z.get('conditionedNetFloorAreaSquareMetres',0),'0 selects BGF-factor branch in these validation projects.')]: add(cid,skey,fall,'EAW Zone',z['id'],n,v,note)
        # Opaque
        for o in p.get('opaqueElements',[]):
            inst=o['id']
            data=[('Zone',z['id'],'Connect EAW Zone object.'),('Surface Name',o['name'],''),('Construction Type',construction_type(o),''),('Boundary / Connection',boundary_code(o),''),
                  ('Area',o['areaSquareMetres'],'m²'),('U-Value',o['thermalTransmittanceWattsPerSquareMetreKelvin'],'W/(m²K)'),('Azimuth',o.get('azimuthDegrees',180),'°'),('Tilt',o.get('tiltDegrees',90),'°'),
                  ('Opaque Solar Source','Disabled','Required to reproduce official fixture materialization: opaque solar inputs are not supplied by the B 8110-6-2 oracle contract.'),('Surface Colour','Grey','Ignored when Disabled.'),('Declared ZON',1,'Ignored when Disabled.'),('Declared fop',0,'Ignored when Disabled.')]
            for x in data:add(cid,skey,fall,'EAW Opaque',inst,*x)
        # Windows
        for w in p.get('transparentElements',[]):
            sh=w.get('shading',{}); has_gtot='totalSolarEnergyTransmittanceActivated' in sh
            data=[('Zone',z['id'],'Connect EAW Zone object.'),('Window Name',w['name'],''),('Boundary / Connection',boundary_code(w),''),('Typology','CUSTOM','Use declared path to reproduce the fixture exactly.'),('Window Type','CUSTOM',''),
                  ('Gross Opening Area',w['grossAreaSquareMetres'],'m²'),('Effective Glazing Fraction',w['effectiveGlazingFraction'],''),('Azimuth',w.get('azimuthDegrees',180),'°'),('Tilt',w.get('tiltDegrees',90),'°'),
                  ('Permanent Shading Source','Declared','Fixture provides Fs directly.'),('Horizon Angle',0,'Ignored for Declared.'),('Overhang Angle',0,'Ignored for Declared.'),('Side-Fin Angle',0,'Ignored for Declared.'),
                  ('Declared Fs,H',sh.get('fixedShadingFactorHeating',1),''),('Declared Fs,C',sh.get('fixedShadingFactorCooling',1),''),
                  ('Movable Shading Control', {'none':'None','normativePrecautionaryManual':'NormativePrecautionaryManual','normativeAutomatic':'NormativeAutomatic','normativeReactiveManual':'NormativeReactiveManual','fixed':'Fixed'}.get(sh.get('controlMode','none'),sh.get('controlMode','None')),''),
                  ('Shading Type','CustomDeclared' if has_gtot else 'None',''),('Shading Subcategory','None',''),('Shading Colour','VeryLight','Ignored for None/CustomDeclared.'),
                  ('Declared U-Value',w['thermalTransmittanceWattsPerSquareMetreKelvin'],'W/(m²K)'),('Declared g-Value',w['solarEnergyTransmittance'],''),('Declared gTot',sh.get('totalSolarEnergyTransmittanceActivated',0.1),'Used only for CustomDeclared.')]
            for x in data:add(cid,skey,fall,'EAW Window',w['id'],*x)
        # Thermal bridge: official fixture has no explicit instances; Complete uses simplified C=.75.
        add(cid,skey,fall,'EAW Thermal Bridge','—','Component instances','None','Do not connect explicit thermal bridges for these official materialized validation scenarios.')
        # Ventilation
        vent=p['ventilationDefinitions'][0]; air=p['airTightnessDefinitions'][0]; mode=vent['mode'].capitalize()
        residential=z['usageProfileId'].startswith('WG_')
        if mode=='Natural': hr='None'
        else: hr='DeclaredResidential' if residential else 'DeclaredNonResidential'
        eta=vent.get('heatRecoveryTemperatureEfficiency',vent.get('heatRecoveryEffectiveness',0))
        etax=vent.get('heatRecoveryMoistureEfficiency',0)
        ewt_h=vent.get('groundHeatExchangerEfficiencyHeating',0); ewt_c=vent.get('groundHeatExchangerEfficiencyCooling',0)
        ewt='None' if abs(ewt_h)<1e-12 and abs(ewt_c)<1e-12 else ('QualifiedAirOrBrine' if abs(ewt_h-.15)<1e-9 else 'UnknownAirOrBrine')
        vd=[('Zones',z['id'],'Connect zone object.'),('Ventilation Type',mode,''),('Air Tightness n50',air['airChangeRateAt50PascalPerHour'],'1/h; value 2.0 is an explicit validation assumption and lies outside the auto-slider range.'),
            ('Hygienic Air Change Source','Manual','Use exact fixture value.'),('Manual Hygienic Air Change',vent['hygienicAirChangeRatePerHour'],'1/h'),('Mechanical Air Flow',vent.get('mechanicalAirFlowCubicMetresPerHour',0),'m³/h'),
            ('Heat Recovery Type',hr,''),('Declared Heat-Recovery Ratio',eta,''),('Declared Moisture Ratio',etax,''),('Mechanical Volume Fraction',vent.get('mechanicalVentilatedVolumeFraction',0),'Ignored unless Mixed; Mechanical resolves to 1 and Natural to 0.'),
            ('Night Ventilation Available',vent.get('nightVentilationAvailable',False),''),('Summer Heat-Recovery Bypass',vent.get('summerBypassAvailable',False),''),('Heat-Recovery Duct Factor',vent.get('heatRecoveryDuctCorrectionFactor',1),''),('Ground Heat Exchanger',ewt,''),
            ('RLT Heating ACH',[],'Empty in all current official B 8110-6-2 materialized scenarios because NWG cases are natural ventilation.'),('RLT Cooling ACH',[],'Empty in all current official B 8110-6-2 materialized scenarios.')]
        for x in vd:add(cid,skey,fall,'EAW Ventilation','VENT-1',*x)
        # Lighting transfer for NWG
        if 'H5059_lighting' in s.get('requiredExternalTransfers',[]):
            lid='H5059_LIGHTING_NWG_V2' if cid.endswith('NWG_V2') else 'H5059_LIGHTING_NWG_V1'
            lr=lighting_records[lid]
            for x in [('Zone',z['id'],'Connect EAW Zone.'),('Lighting Energy',lr['annualSpecificLightingEnergyKWhPerM2A'],'BelEB [kWh/(m²a)]'),('Luminaire Type','Standard','μL=1.0'),('Exhaust Air Path','CeilingVoid','Ignored for Standard.'),('Specific Airflow',0.2,'Ignored for Standard.')]: add(cid,skey,fall,'EAW Lighting',lid,*x)
        else:
            add(cid,skey,fall,'EAW Lighting','—','Component instances','None','No lighting transfer required for this scenario.')
        # DHW transfer for Falls 3/4 only
        if 'H5056_QTW_beh' in s.get('requiredExternalTransfers',[]):
            dr=dhw_records[family(cid)]
            for x in [('Zone',z['id'],'Connect EAW Zone.'),('Monthly Q_DHW,recoverable',dr['monthlyRecoverableDhwLossesKWh'],'Jan..Dec [kWh]'),('Source',dr['id'],dr['source'])]: add(cid,skey,fall,'EAW DHW Recoverable',dr['id'],*x)
        else:
            add(cid,skey,fall,'EAW DHW Recoverable','—','Component instances','None','No recoverable DHW transfer in Falls 1–2 / cooling-only scenarios.')
        # Project
        for x in [('Zones',z['id'],'Connect Zone.'),('Opaque Surfaces','ALL opaque instances above','Connect list.'),('Windows','ALL window instances above','Connect list.'),('Thermal Bridges','None','Leave empty for official validation materialization.'),('Ventilation','VENT-1','Connect ventilation.'),
                  ('Lighting','H5059 transfer above' if 'H5059_lighting' in s.get('requiredExternalTransfers',[]) else 'None',''),('DHW Recoverable','H5056 transfer above' if 'H5056_QTW_beh' in s.get('requiredExternalTransfers',[]) else 'None',''),('Location','Location','Connect EAW Location.'),('Project Name',p['metadata']['projectName'],'')]: add(cid,skey,fall,'EAW Project','Project',*x)
        # Complete
        for x in [('Project','Project','Connect EAW Project.'),('Thermal Bridge Method','TemporaryPercentageDefault','UI label: Simplified (B 8110-6-1 Eq. 12–13, C=0.75).'),('Run Calculation',True,'')]: add(cid,skey,fall,'EAW Complete Calculation','Calculation',*x)

# Write CSVs
fieldnames=['caseId','scenario','fall','component','instance','input','value','notes']
with (OUT/'component-inputs.csv').open('w',encoding='utf-8-sig',newline='') as f:
    w=csv.DictWriter(f,fieldnames=fieldnames);w.writeheader();w.writerows(rows)
with (OUT/'scenario-index.csv').open('w',encoding='utf-8-sig',newline='') as f:
    w=csv.DictWriter(f,fieldnames=scen_rows[0].keys());w.writeheader();w.writerows(scen_rows)
with (OUT/'expected-results.csv').open('w',encoding='utf-8-sig',newline='') as f:
    w=csv.DictWriter(f,fieldnames=exp_rows[0].keys());w.writeheader();w.writerows(exp_rows)

# Markdown guide: exact base input specification plus scenario-specific table.
lines=[]
lines += ['# Grasshopper validation inputs — IVANCALC EAW v0.5.0-beta.1', '',
          '**Normative target:** OIB-Richtlinie 6:2025 / ÖNORM B 8110-5:2025-10 / ÖNORM B 8110-6-1:2025-10, validated against ÖNORM B 8110-6-2:2025-10.', '',
          'This guide is generated mechanically from the immutable B 8110-6-2 oracle fixtures and their materialized execution projects. It covers **8 published building variants × 4 heating Falls = 32 heating checks**, plus the two NWG cooling and four external-cooling checks.', '',
          '## Global validation rules', '',
          '- `EAW Location`: Schladming, **KGNR 67612**, elevation **750 m**. Falls 1–3 use `Reference`; Fall 4 uses `Site`.',
          '- `EAW Complete Calculation`: `Thermal Bridge Method = Simplified (Eq. 12–13, C=0.75)` and `Run Calculation = True`.',
          '- Do **not** connect `EAW Thermal Bridge` instances for these materialized official cases; the simplified bridge allowance is applied in Complete Calculation.',
          '- For every validation opaque element use `Opaque Solar Source = Disabled`. The B 8110-6-2 fixture input contract does not supply opaque-solar colour/ZON/fop, and the independent validation executor therefore omits opaque solar inputs.',
          '- For every validation window use `Typology = CUSTOM` and `Permanent Shading Source = Declared`. U/g come from the validation variant; permanent shading is materialized from B 8110-6-1:2025-10 §9.3.1.2.2 because B 8110-6-2 supplies no detailed permanent-shading geometry: Fs,H=0.65 for EFH (1 dwelling), 0.50 for MFH (10 dwellings), 0.40 for NWG (>1000 m² BGF), and Fs,C=1.00.',
          '- `n50 = 2.0 1/h` is the registered validation execution assumption used by the fixture materializer. Because the automatic n50 slider is intentionally limited to 0.6–1.5, connect an external Number/Slider set to **2.0** for validation.',
          '- NWG lighting is supplied through `EAW Lighting`; Falls 3–4 additionally use `EAW DHW Recoverable`.', '',
          'The exhaustive, non-abbreviated value list is in `validation/grasshopper-v0.5.0-beta.1/component-inputs.csv`.', '']

for case in manifest['cases']:
    cid=case['caseId']; fixture=fixtures[cid]
    lines += [f'## {cid}', '']
    # Use heating-1 as geometry base because geometry is invariant across Falls in corpus.
    p=load(EXEC/case['scenarios'][0]['projectFile']); z=p['useZones'][0]
    lines += ['### EAW Zone', '', '| Input | Value |', '|---|---:|',
              f"| Usage Profile | `{z['usageProfileId']}` |", f"| Gross Floor Area | {fmt(z['conditionedGrossFloorAreaSquareMetres'])} m² |",
              f"| Conditioned Volume | {fmt(z['conditionedGrossVolumeCubicMetres'])} m³ |", f"| Thermal Mass | `{z['constructionMassClass'].capitalize()}` |",
              f"| Heating Active | {fmt(z['isHeated'])} |", f"| Cooling Active | {fmt(z['isCooled'])} |",
              f"| Dwelling Units | {p['building'].get('numberOfDwellingUnits',0)} |", '| Conditioned Net Floor Area | 0 |', '']
    lines += ['### EAW Opaque — one component per row', '', '| ID | Construction | Boundary | Area m² | U W/m²K | Azimuth | Tilt | Opaque Solar |', '|---|---|---|---:|---:|---:|---:|---|']
    for o in p['opaqueElements']:
        lines.append(f"| {o['id']} | `{construction_type(o)}` | `{boundary_code(o)}` | {fmt(o['areaSquareMetres'])} | {fmt(o['thermalTransmittanceWattsPerSquareMetreKelvin'])} | {fmt(o.get('azimuthDegrees',180))} | {fmt(o.get('tiltDegrees',90))} | `Disabled` |")
    lines.append('')
    lines += ['### EAW Window — one component per row', '', f"For every row: `Boundary=OutdoorAir`, `Typology=CUSTOM`, `Window Type=CUSTOM`, `Fg=0.70`, `Permanent Shading Source=Declared`, `Fs,H={fmt(p['transparentElements'][0]['shading']['fixedShadingFactorHeating'])}`, `Fs,C=1.0`. The heating factor follows B 8110-6-1 §9.3.1.2.2.", '',
              '| ID | Area m² | U | g | Azimuth | Tilt | Movable control | Shading type | gTot |', '|---|---:|---:|---:|---:|---:|---|---|---:|']
    for w in p['transparentElements']:
        sh=w['shading']; has='totalSolarEnergyTransmittanceActivated' in sh
        ctrl={'none':'None','normativePrecautionaryManual':'NormativePrecautionaryManual'}.get(sh.get('controlMode'),sh.get('controlMode'))
        lines.append(f"| {w['id']} | {fmt(w['grossAreaSquareMetres'])} | {fmt(w['thermalTransmittanceWattsPerSquareMetreKelvin'])} | {fmt(w['solarEnergyTransmittance'])} | {fmt(w.get('azimuthDegrees',180))} | {fmt(w.get('tiltDegrees',90))} | `{ctrl}` | `{'CustomDeclared' if has else 'None'}` | {fmt(sh.get('totalSolarEnergyTransmittanceActivated','—'))} |")
    lines.append('')
    lines += ['### Fall-by-Fall inputs and oracle target', '', '| Fall / scenario | Climate | Ventilation | ACH 1/h | HR | η5 | ηx | fWRG | Mech flow m³/h | Lighting BelEB | DHW recoverable | Expected |', '|---|---|---|---:|---|---:|---:|---:|---:|---:|---|---:|']
    for s in case['scenarios']:
        if s['type']!='heating': continue
        pp=load(EXEC/s['projectFile']); v=pp['ventilationDefinitions'][0]
        req=s.get('requiredExternalTransfers',[])
        bel='—'
        if 'H5059_lighting' in req:
            lid='H5059_LIGHTING_NWG_V2' if cid.endswith('NWG_V2') else 'H5059_LIGHTING_NWG_V1'; bel=fmt(lighting_records[lid]['annualSpecificLightingEnergyKWhPerM2A'])
        dhw='None'
        if 'H5056_QTW_beh' in req: dhw=dhw_records[family(cid)]['id']
        ex=next(x for x in fixture['expected']['heatingCases'] if x['caseNumber']==s['caseNumber'])
        mode=v['mode'].capitalize(); hr='None' if mode=='Natural' else 'DeclaredResidential' if z['usageProfileId'].startswith('WG_') else 'DeclaredNonResidential'
        lines.append(f"| {s['caseNumber']} — `{s['scenarioId']}` | `{s['climateBasis']}` | `{mode}` | {fmt(v['hygienicAirChangeRatePerHour'])} | `{hr}` | {fmt(v.get('heatRecoveryTemperatureEfficiency',0))} | {fmt(v.get('heatRecoveryMoistureEfficiency',0))} | {fmt(v.get('heatRecoveryDuctCorrectionFactor',1))} | {fmt(v.get('mechanicalAirFlowCubicMetresPerHour',0))} | {bel} | `{dhw}` | **{fmt(ex['annualSpecificHeatingDemandKWhPerM2A'])} kWh/m²a** |")
    lines.append('')
    if cid.startswith('B8110_6_2_NWG'):
        lines += ['### NWG additional cooling checks', '', '| Scenario | Climate | Expected annual specific value |', '|---|---|---:|']
        cd=fixture['expected']['coolingDemand']; lines.append(f"| Cooling | Reference | **{fmt(cd['annualSpecificCoolingDemandKWhPerM2A'])} kWh/m²a** |")
        for ex in fixture['expected']['externalCoolingDemand']:
            lines.append(f"| External cooling | {ex['climateBasis']} | **{fmt(ex['annualSpecificExternalCoolingDemandKWhPerM3A'])} kWh/m³a** |")
        lines.append('')

lines += ['## Exact monthly oracle vectors', '', 'All monthly oracle vectors are in `expected-results.csv`; each row stores Jan–Dec in order. This avoids manual transcription errors while keeping the Grasshopper setup guide readable.', '',
          '## Machine-readable files', '',
          '- `component-inputs.csv` — every public component input for every scenario and repeated surface/window instance.',
          '- `scenario-index.csv` — all 38 official execution scenarios.',
          '- `expected-results.csv` — annual specific targets and all 12 monthly oracle values.', '']
GUIDE.write_text('\n'.join(lines),encoding='utf-8')
print(f'Wrote {GUIDE}')
print(f'Wrote {len(rows)} component input rows across {len(scen_rows)} scenarios')
