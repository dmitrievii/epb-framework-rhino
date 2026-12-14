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
    raise RuntimeError('Expected exactly one loaded BuildingCreatorEngine. Open Grasshopper and load the HF1 GHA first; restart Rhino if multiple versions are loaded.')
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

cases = [
    ('T01_FULL_CONTACT', [box(0,0,0,4,5,3),box(0,0,3,4,5,6)], 0.4, 20,20,0,1),
    ('T02_GAP_030', [box(0,0,0,4,5,3),box(0,0,3.3,4,5,6.3)], 0.4,20,20,0,1),
    ('T03_PARTIAL_INTERIOR', [box(0,0,0,4,5,3),box(1,1,3,3,3,6)],0.4,4,20,0,1),
    ('T04_PARTIAL_EDGE', [box(0,0,0,4,5,3),box(3,2,3,5,6,6)],0.4,3,25,0,1),
    ('T05_ONE_TO_MANY', [box(0,0,0,9,4,3)]+[box(i*3,0,3,(i+1)*3,4,6) for i in range(3)],0.4,36,36,24,3),
    ('T06_ROTATED_PARTIAL', [box(0,0,0,4,5,3,0.37),box(1,1,3,3,3,6,0.37)],0.4,4,20,0,1),
    ('T07_WALL_REGRESSION', [box(0,0,0,4,5,3),box(4,0,0,8,5,3)],0.4,0,40,15,0),
    ('T08_GAP_TOO_LARGE', [box(0,0,0,4,5,3),box(0,0,3.8,4,5,6.8)],0.4,0,40,0,0),
    ('T09_EDGE_ONLY', [box(0,0,0,4,5,3),box(4,0,3,8,5,6)],0.4,0,40,0,0),
    ('T10_REVERSED_INPUT_ORDER', [box(1,1,3,3,3,6),box(0,0,0,4,5,3)],0.4,4,20,0,1),
]

results=[]
for name, zones, gap, expected_ceiling, expected_roof, expected_wall_pair_area, min_horizontal_pairs in cases:
    row={'case':name,'expected_ceiling_m2':expected_ceiling,'expected_roof_m2':expected_roof}
    try:
        req=System.Activator.CreateInstance(request_type)
        req.ModelToMetres=1.0
        req.ToleranceModel=0.001
        req.GroundElevationModel=0.0
        req.Settings.MaximumAdjacencyGapM=gap
        req.Settings.ZoneMode=System.Enum.Parse(req.Settings.GetType().GetProperty('ZoneMode').PropertyType,'ExplicitZones')
        req.Settings.WindowMode=System.Enum.Parse(req.Settings.GetType().GetProperty('WindowMode').PropertyType,'None')
        netzones=List[Brep]()
        for z in zones: netzones.Add(z)
        req.Zones=netzones
        result=System.Activator.CreateInstance(engine_type).Execute(req)
        model=result.Model
        boundaries=list(model.Boundaries)
        ceiling=[b for b in boundaries if str(b.Role)=='Ceiling' and str(b.Condition)=='AdjacentZone']
        floor=[b for b in boundaries if str(b.Role)=='Floor' and str(b.Condition)=='AdjacentZone']
        roof=[b for b in boundaries if str(b.Role)=='Roof' and str(b.Condition)=='Outdoors']
        walls=[b for b in boundaries if str(b.Role)=='Wall' and str(b.Condition)=='AdjacentZone']
        ca=sum(b.GrossAreaM2 for b in ceiling); fa=sum(b.GrossAreaM2 for b in floor)
        ra=sum(b.GrossAreaM2 for b in roof); wa=sum(b.GrossAreaM2 for b in walls)/2
        errors=[str(x) for x in model.Validation if str(x.Severity)=='Error']
        row.update({'ceiling_m2':ca,'floor_m2':fa,'roof_m2':ra,'wall_pair_area_m2':wa,'valid':bool(model.IsValid),'errors':errors,'report':result.Report})
        row['component_version']=str(model.ComponentVersion)
        checks=['r7f4-hf1-horizontal' in str(model.ComponentVersion),model.IsValid,close(ca,expected_ceiling),close(fa,expected_ceiling),close(ra,expected_roof),close(wa,expected_wall_pair_area)]
        ids=set(str(b.PairId) for b in ceiling)
        checks.append(len(ids)>=min_horizontal_pairs)
        for c in ceiling:
            paired=[f for f in floor if f.PairId==c.PairId]
            checks.append(bool(c.PairId) and len(paired)==1)
            if len(paired)==1:
                f=paired[0]
                checks.extend([c.ZoneId==f.AdjacentZoneId, f.ZoneId==c.AdjacentZoneId,close(c.GrossAreaM2,f.GrossAreaM2),result.BoundaryOutwardNormals[c.BoundaryId].Z>0.99,result.BoundaryOutwardNormals[f.BoundaryId].Z<-0.99])
        # Global boundary area conservation across all zone-owned sides.
        expected_total=sum(Rhino.Geometry.AreaMassProperties.Compute(z).Area for z in zones)
        actual_total=sum(b.GrossAreaM2 for b in boundaries)
        row.update({'expected_total_surface_m2':expected_total,'total_surface_m2':actual_total})
        checks.append(close(expected_total,actual_total,1e-4))
        row['status']='PASS' if all(checks) else 'FAIL'
    except Exception as exc:
        row.update({'status':'ERROR','exception':str(exc)})
    results.append(row)
    print('{}: {}   ceiling={}; roof={}'.format(name,row['status'],row.get('ceiling_m2'),row.get('roof_m2')))

output=os.path.join(System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory),'WP23_R7F4_HF1_RHINO_RESULTS.json')
with open(output,'w',encoding='utf-8') as f:
    json.dump({'assembly':str(asm.FullName),'assembly_location':str(asm.Location),'rhino_version':str(Rhino.RhinoApp.Version),'cases':results},f,indent=2,ensure_ascii=False)
print('Native result: {}/{} PASS. Evidence: {}'.format(sum(r['status']=='PASS' for r in results),len(results),output))
