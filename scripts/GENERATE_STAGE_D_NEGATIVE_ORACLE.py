import json,importlib,sys
from pathlib import Path
repo=Path(__file__).resolve().parents[1]
ref=repo/'reference_packages/EN16798_7_v1.0_validated_selected_scope.zip'
sys.path.insert(0,str(ref)+'/standard_package')
d=repo/'reports/en16798_7_stage_d'
rows=json.loads((d/'PYTHON_FULL_EQUATION_ORACLE.json').read_text())
lookup={}
for x in rows:lookup.setdefault(x['equation'],x)
# each mutation indexed in Python function's argument order
cases=[('1',0,0),('2',2,0),('5',2,0),('7',7,0),('8',3,20.64),('9',2,0),('20',0,2),('25',1,0),('26',2,0),('35',0,2),('40',0,-1),('44',1,[.2]),('45',0,0),('47',6,-.5),('49',0,0),('51',0,[1,2,3]),('53',1,0),('54',1,-2),('55',2,0),('58',2,0),('59',3,0),('62',2,0),('65',1,0),('66',1,0),('68',1,0),('69',1,0),('A.1',2,0),('B.5',1,-1)]
out=[];fail=[]
for eq,index,new in cases:
 a=dict(lookup[eq]); a['inputs']=list(a['inputs']);a['inputs'][index]=new
 mod,fun=a['python_function'].rsplit('.',1)
 try:
  getattr(importlib.import_module(mod),fun)(*a['inputs'])
  fail.append((eq,'not rejected by Python'))
 except (ValueError,ZeroDivisionError,OverflowError) as e:
  a['expected_error_type']=type(e).__name__;a.pop('python_expected',None);out.append(a)
 except Exception as e:fail.append((eq,type(e).__name__,str(e)))
(d/'PYTHON_NEGATIVE_DOMAIN_ORACLE.json').write_text(json.dumps(out,indent=2))
print('negative',len(out),'errors',fail)
