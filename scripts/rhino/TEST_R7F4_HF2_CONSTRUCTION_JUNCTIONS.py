# Run in Rhino 8 ScriptEditor (Python 3), after loading the new GHA in Grasshopper.
# Calls the real installed BuildingCreatorEngine: not a second geometry implementation.
import Rhino
import System
import json
import os
from System.Collections.Generic import List
from Rhino.Geometry import Brep, BoundingBox, Point3d, Vector3d, Transform

engine_name = 'IVANCALC.BuildingCreator.Rhino.BuildingCreatorEngine'
assemblies = [a for a in System.AppDomain.CurrentDomain.GetAssemblies() if a.GetType(engine_name, False) is not None]
if len(assemblies) != 1:
    raise RuntimeError('Expected exactly one loaded BuildingCreatorEngine. Open Grasshopper and load the HF2 GHA first; restart Rhino if multiple versions are loaded.')
asm = assemblies[0]
engine_type = asm.GetType(engine_name, True)
request_type = asm.GetType('IVANCALC.BuildingCreator.Rhino.RhinoBuildingCreatorRequest', True)

def box(x0,y0,z0,x1,y1,z1,angle=0):
    b = BoundingBox(Point3d(x0,y0,z0), Point3d(x1,y1,z1)).ToBrep()
    if angle:
        b.Transform(Transform.Rotation(angle, Vector3d.ZAxis, Point3d.Origin))
    return b

def close(a,b,tol=1e-5):
    return abs(a-b) <= tol

# Expected = paired horizontal area (one side), external roof area,
# inferred construction strip ceiling area, inferred construction strip floor area.
a=0.37
cases=[
 ('J01_T_JUNCTION', [box(0,0,0,6.2,4,3),box(0,0,3.3,3,4,6.3),box(3.2,0,3.3,6.2,4,6.3)],24,24,.8,0),
 ('J02_INVERSE', [box(0,0,0,3,4,3),box(3.2,0,0,6.2,4,3),box(0,0,3.3,6.2,4,6.3)],24,24.8,0,.8),
 ('J03_TERRACE_RETAINED', [box(0,0,0,6.2,6,3),box(0,0,3,3,4,6),box(3.2,0,3,6.2,4,6)],24,36.4,.8,0),
 ('J04_WIDE_OUTDOOR_SLOT', [box(0,0,0,6.8,4,3),box(0,0,3,3,4,6),box(3.8,0,3,6.8,4,6)],24,27.2,0,0),
 ('J05_ROTATED', [box(0,0,0,6.2,4,3,a),box(0,0,3,3,4,6,a),box(3.2,0,3,6.2,4,6,a)],24,24,.8,0),
 ('J06_THREE_UPPER', [box(0,0,0,9.4,4,3)]+[box(i*3.2,0,3.2,i*3.2+3,4,6.2) for i in range(3)],36,36,1.6,0),
 ('J07_SINGLE_CONTACT', [box(0,0,0,4,5,3),box(1,1,3,3,3,6)],4,20,0,0),
 ('J08_TOUCHING_WITH_NO_STRIP', [box(0,0,0,6,4,3),box(0,0,3,3,4,6),box(3,0,3,6,4,6)],24,24,0,0),
 ('J09_REVERSED_INPUT', [box(3.2,0,3.3,6.2,4,6.3),box(0,0,3.3,3,4,6.3),box(0,0,0,6.2,4,3)],24,24,.8,0),
]
results=[]
for name,zones,expected_pair,expected_roof,expected_jc,expected_jf in cases:
    row={'case':name,'expected':[expected_pair,expected_roof,expected_jc,expected_jf]}
    try:
        req=System.Activator.CreateInstance(request_type)
        req.ModelToMetres=1.0; req.ToleranceModel=.001; req.GroundElevationModel=0
        req.Settings.MaximumAdjacencyGapM=.4
        req.Settings.ZoneMode=System.Enum.Parse(req.Settings.GetType().GetProperty('ZoneMode').PropertyType,'ExplicitZones')
        req.Settings.WindowMode=System.Enum.Parse(req.Settings.GetType().GetProperty('WindowMode').PropertyType,'None')
        netzones=List[Brep]()
        for zone in zones: netzones.Add(zone)
        req.Zones=netzones
        r=System.Activator.CreateInstance(engine_type).Execute(req); m=r.Model
        bs=list(m.Boundaries)
        def select(role,condition): return [b for b in bs if str(b.Role)==role and str(b.Condition)==condition]
        def area(xs): return sum(b.GrossAreaM2 for b in xs)
        cs=select('Ceiling','AdjacentZone'); fs=select('Floor','AdjacentZone')
        jc=select('Ceiling','InteriorUnmodelledSpace'); jf=select('Floor','InteriorUnmodelledSpace')
        roof=area(select('Roof','Outdoors'))
        actual=[area(cs),roof,area(jc),area(jf)]
        totals=[sum(Rhino.Geometry.AreaMassProperties.Compute(z).Area for z in zones),area(bs)]
        checks=[m.IsValid,'r7f4-hf2-junction' in str(m.ComponentVersion),all(close(x,y,1e-4) for x,y in zip(actual,row['expected'])),close(area(fs),expected_pair,1e-4),close(*totals, tol=1e-4)]
        checks.extend(not b.PairId and not b.AdjacentZoneId and str(b.ThermalTreatment)=='Adiabatic' for b in jc+jf)
        for c in cs:
            partners=[f for f in fs if f.PairId==c.PairId]
            checks.append(bool(c.PairId) and len(partners)==1 and close(c.GrossAreaM2,partners[0].GrossAreaM2,1e-4) and c.ZoneId==partners[0].AdjacentZoneId and c.AdjacentZoneId==partners[0].ZoneId)
        report=str(r.Report)
        if expected_jc+expected_jf>0: checks.append('BC_EXPLICIT_JUNCTION_ADIABATIC_APPROXIMATION' in report)
        else: checks.append('BC_EXPLICIT_JUNCTION_ADIABATIC_APPROXIMATION' not in report)
        row.update({'actual':actual,'area_conservation':totals,'valid':bool(m.IsValid),'report':report,'status':'PASS' if all(checks) else 'FAIL'})
    except Exception as exc: row.update({'status':'ERROR','exception':str(exc)})
    results.append(row)
    print('{}: {} actual={}'.format(name,row['status'],row.get('actual')))
output=os.path.join(System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory),'WP23_R7F4_HF2_RHINO_RESULTS.json')
with open(output,'w',encoding='utf-8') as f:
    json.dump({'assembly':str(asm.FullName),'assembly_location':str(asm.Location),'rhino_version':str(Rhino.RhinoApp.Version),'cases':results},f,indent=2,ensure_ascii=False)
print('Native result: {}/{} PASS. Evidence: {}'.format(sum(r['status']=='PASS' for r in results),len(results),output))
