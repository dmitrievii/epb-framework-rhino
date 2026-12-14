from pathlib import Path

root = Path(__file__).resolve().parents[1]
checks = []

def need(path, *tokens):
    text = (root / path).read_text(encoding='utf-8')
    for token in tokens:
        assert token in text, f"missing {token!r} in {path}"
    checks.append(path)

need('src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs',
     'RebindConstructionToCurrentModel',
     'construction = RebindConstructionToCurrentModel(construction, buildingModel);',
     'current Building Model')
need('src/IVANCALC.Eaw.BuildingIntegration/Building/ResolvedEpbModel.cs',
     'HasGroundBoundaries',
     'GROUND_ANALYTICAL_REGION_MISSING',
     'GroundAuditMaterializer.Calculate')
need('src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/ISO13790/Iso13790LegacyRuntime.cs',
     'ResolveGroundReduction',
     'Eq4MonthlyGroundAdjustmentFactor',
     'legacy13790","h_ground_wk',
     'legacy13790","ground_btr')
need('tests/IVANCALC.Eaw.BuildingIntegration.Phase722.HourlyPipeline.Tests/Program.cs',
     'EPB Model rebinds stale Construction Assignment to current Building Model snapshot',
     'ISO52016 completes with automatic Ground Audit after current-model rebind',
     'ISO13790 completes with automatic Ground Audit after current-model rebind')
need('specification/phase7_22/multimethod_validation_trace_alpha40_monolithic_component_snapshot.json',
     '"assemblyTypeCount": 2781',
     '"concreteComponentCount": 132')
print(f'ALPHA40 HOURLY GROUND HOTFIX4 STATIC GATE PASS: {len(checks)} files')
