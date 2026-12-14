import csv,json,ast,sys,random,math,inspect,importlib,pathlib,zipfile
repo=pathlib.Path(__file__).resolve().parents[1]
ref=repo/'reference_packages/EN16798_7_v1.0_validated_selected_scope.zip'
sys.path.insert(0,str(ref)+'/standard_package')
mapfile=repo/'reports/en16798_7_stage_b/EQUATION_CROSSWALK.csv'
items=list(csv.DictReader(mapfile.open()))
modules={}
for f in sorted(n for n in zipfile.ZipFile(ref).namelist() if n.startswith('standard_package/standard_core/') and n.endswith('.py')):
 try:t=ast.parse(zipfile.ZipFile(ref).read(f).decode('utf-8-sig'))
 except:continue
 for n in t.body:
  if isinstance(n,ast.FunctionDef): modules[n.name]='standard_core.'+pathlib.Path(f).stem

def sample(param,eq,i):
 p=param.lower(); x=(i-4)*.09
 if 'temperature_zero_c_offset' in p:return 273.15
 if 'temperature_k' in p:
  if 'outdoor' in p:return 284+x
  if 'supply' in p:return 302+x
  if 'reference' in p:return 293.15
  return 293+x
 if 'temperature_c' in p:
  if 'outdoor' in p:return 8+x
  if 'zone' in p:return 21+x
  if 'supply' in p:return 35+x
  return 22+x
 if 'outdoor_air_density_kg_m3' in p:return 1.11+.007*i
 if 'zone_air_density_kg_m3' in p:return 1.25+.008*i
 if 'reference_air_density' in p or 'density_kg_m3' in p or 'density_kg_m3_value' in p or 'rho'==p:return 1.2+.008*i
 if 'air_specific_heat' in p:return .000278
 if 'gravity' in p:return 9.81
 if 'window_path_heights' in p:return [1+.1*i,2+.1*i,3+.1*i]
 if 'window_free_heights' in p:return [.5,.8,.9]
 if 'window_opening_areas' in p:return [.3+.02*i,.4,.6]
 if 'orientation_areas' in p:return [1+.03*i,.5,.4,.2]
 if 'segment_airflows' in p or 'path_airflows' in p or 'leakage_airflows' in p:return [-13-i,6+i,-2,7+i/2]
 if 'ventilation_opening_path_coefficients' in p:return [8+i,20,4]
 if 'zone_leakage_coefficient' in p:return 80+i
 if 'facade_area' in p:return 150+i
 if 'roof_area' in p:return 70+i
 if 'opening_ratio' in p:return .5+.01*i
 if 'height_m' in p:return 4+.15*i
 if 'cross_section_area' in p:return .2+.02*i
 if 'area_cm2' in p:return 250+10*i
 if 'area_m2' in p:
  if 'equivalent' in p:return .4+.01*i
  return 1.5+.04*i
 if 'i'==p:return 1+(i%2)
 if 'j'==p:return 1+(i%4)
 if 'window_division_count' in p:return 4
 if 'segment_index' in p:return 1+i%4
 if 'tilt_deg' in p:return 80
 if 'orientation_min_deg' in p:return 0
 if 'orientation_max_deg' in p:return 90
 if 'window_azimuth_deg' in p:return 30+i
 if 'control_factor' in p:return .8
 if 'system_factor' in p:return 1.1
 if 'effectiveness' in p:return .9
 if 'outdoor_air_fraction' in p:return .65
 if 'dimensionless' in p:
  if 'flow_exponent' in p or 'leakage_exponent' in p or 'window_flow_exponent' in p:return .65
  if 'combustion_operating_signal' in p or 'ventilation_operating_signal' in p:return i%2
  if 'cowl_height_correction' in p:return .5
  if 'wind_pressure_coefficient_difference' in p:return .4
  if 'coefficient' in p:return .6+.01*i
  return .7
 if 'pressure_difference_pa' in p:
  if 'reference' in p:return 50
  return (1 if i%2 else -1)*(5+i)
 if 'pressure_pa' in p:return 2+i*.2
 if 'flow_coefficient' in p or 'coefficient_m3_h_pan' in p:return 30+i
 if 'wind_speed' in p:
  if 'maximum' in p:return 12
  return (.6+.1*i) if i%3==0 else (4+.4*i)
 if 'wind_coefficient_s_per_m' in p:return .04
 if 'stack_coefficient_per_mk' in p:return .04
 if 'opening_area' in p:return 1+i*.05
 if 'total_window_opening_area' in p:return 2.4+i*.02
 if 'required_supply_airflow' in p:return 125+3*i
 if 'design_outdoor_airflow' in p or 'required_outdoor_airflow' in p:return 120+3*i
 if 'airflow_m3_h' in p:
  if 'outflow' in p or 'extract' in p:return -60-2*i
  return 100+3*i
 if 'mass_flow_kg_h' in p:
  if 'outflow' in p or 'extract' in p:return -50-i
  return 40+i
 if 'flow_m3_h' in p:return 40+i
 if 'heating' in p and ('energy' in p or 'loss' in p or 'total' in p or 'required' in p):return 0 if i%4==3 else .1+.01*i
 if 'cooling' in p and ('energy' in p or 'loss' in p or 'total' in p or 'required' in p):return (.04+.002*i) if i%4==3 else 0
 if 'energy_kwh' in p:return .1+.01*i
 if 'hours' in p or 'interval_h' in p:return 1
 if 'firing_power' in p:return 12+i
 if 'fuel_flow_factor_l_s_kw' in p:return 1.1
 if 'appliance_factor' in p:return .8
 if 'factor' in p:return .8
 if 'reference_area' in p:return 145+i
 if 'airtightness_value' in p:return 3
 if 'maximum_opening' in p:return 1.1
 if 'current_orientation_area' in p:return 0.4
 if 'duct_airflow' in p:return -15+i*3
 if 'combustion_airflow' in p:return 40+i
 if 'control_temperature_difference' in p:return 1.5
 if 'current_' in p:return 0.5
 if 'candidate_one' in p:return .7
 if 'candidate_two' in p:return .9
 if 'signed' in p:return [-10,-5,5,10,0,20,-20,8,2,-3][i]
 if 'total' in p:return 100+i
 if 'pressure' in p:return 3+i
 raise ValueError('unknown '+eq+' param '+param)
# Explicit signed use and counterexample, plus values for special parameters
custom={
 '31': lambda p,i: 5+i,
 '32': lambda p,i: 5+i,
 '33': lambda p,i: -5-i,
 '34': lambda p,i: -5-i,
 '53':lambda p,i: (i%2*2-1)*(4+i) if 'pressure_difference' in p else sample(p,'53',i),
 '65':lambda p,i: 20+i if 'volume_airflow' in p else sample(p,'65',i),
 '66':lambda p,i: -20-i if 'volume_airflow' in p else sample(p,'66',i),
 '38':lambda p,i: 15+i,
 '69':lambda p,i: -40-i if 'mass_flow' in p else sample(p,'69',i),
 '42':lambda p,i: sample(p,'42',i),
 '43':lambda p,i: sample(p,'43',i),
 '45':lambda p,i: sample(p,'45',i),
 '46':lambda p,i: sample(p,'46',i),
 '47':lambda p,i: sample(p,'47',i),
 '48':lambda p,i: sample(p,'48',i),
}
for eq in ('37',):custom[eq]=lambda p,i: 0
rows=[];errors=[]
for row in items:
 eq=row['equation_number']
 if eq.startswith('unnumbered'):continue
 fn=row['python_reference_function']; mod=modules.get(fn)
 if not mod:
  errors.append((eq,'missing Python function '+fn));continue
 try:fun=getattr(importlib.import_module(mod),fn);params=inspect.signature(fun).parameters
 except Exception as ex:errors.append((eq,repr(ex)));continue
 for i in range(20):
  try:
   args=[custom.get(eq,lambda p,i:sample(p,eq,i))(p,i) for p in params]
   # correct signed conventions, Python expects 0 or +/- sign on special scalar params
   if eq=='49':args=[1+i%2,1+i%4]
   result=fun(*args)
   if isinstance(result, (tuple,list)):result=list(result)
   if isinstance(result,(int,float)) and not math.isfinite(result):raise ValueError('nonfinite oracle result')
   rows.append(dict(equation=eq,inputs=args,python_expected=result,python_function=mod+'.'+fn,csharp_operator=row['csharp_operator']))
  except Exception as ex:errors.append((eq,i,repr(ex),params,args))
out=repo/'reports/en16798_7_stage_d';out.mkdir(parents=True,exist_ok=True)
(out/'PYTHON_FULL_EQUATION_ORACLE.json').write_text(json.dumps(rows,indent=2))
(out/'ORACLE_GENERATION_ERRORS.json').write_text(json.dumps([str(x) for x in errors],indent=2))
print('generated',len(rows),'unique',len({x['equation'] for x in rows}),'errors',len(errors));print(*[str(x)[:250] for x in errors[:45]],sep='\n')
