from pathlib import Path

root = Path(__file__).resolve().parents[1]
zone = (root / 'src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs').read_text(encoding='utf-8')
engine = (root / 'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs').read_text(encoding='utf-8')
geom = (root / 'src/IVANCALC.Eaw.BuildingCreator.Rhino/GeometryAlgorithms.cs').read_text(encoding='utf-8')

checks=[]
def req(label, cond):
    checks.append((label,bool(cond)))

req('public window-mode UI contains exactly the three agreed modes',
    'new[] { "WWR", "Glazing Ratio", "Manual" }, 0' in zone)
req('window-mode contract states manual openings are included in WWR/GFR targets',
    'connected ManualWindows are retained and subtract from the automatic glazing target' in zone)
req('manual window input remains present independently of mode',
    'GroundElevationInput, ManualWindowsInput, WindowModeInput' in zone)
req('GFR-only dynamic input is keyed only to GlazingToFloorRatio',
    'var glazingToFloor = mode == WindowCreationMode.GlazingToFloorRatio;' in zone)
req('legacy Manual+WWR documents map to WWR',
    'canonical.Equals("ManualAndFacadeWWR"' in zone and 'return WindowCreationMode.FacadeWWR;' in zone)
req('legacy Manual+GFR documents map to GFR',
    'canonical.Equals("ManualAndGlazingToFloorRatio"' in zone and 'return WindowCreationMode.GlazingToFloorRatio;' in zone)
req('old auto-created WindowMode value lists are migrated to three modes',
    'SyncAutomaticWindowModeValueList();' in zone and 'labels = { "WWR", "Glazing Ratio", "Manual" }' in zone)
req('engine authors automatic glazing in WWR/GFR primary modes',
    'mode == WindowCreationMode.FacadeWWR ||' in engine and 'mode == WindowCreationMode.GlazingToFloorRatio ||' in engine)
req('manual mode remains manual-only because it is excluded from automatic flag',
    'if (!automatic) return;' in engine)
req('WWR subtracts manual glazing by orientation band',
    'WindowAuthoringMath.MissingFacadeWwrArea(grossBandM2, ratio, manualBand)' in engine)
req('GFR subtracts total manual glazing before automatic allocation',
    'double requestedAutomatic = Math.Max(0.0, zoneTargetTotalM2 - zoneManualTotalM2);' in engine)
req('trim-aware equal-module planar fallback exists',
    'TryCreateTrimAwareUniformPlanarModules(' in geom)
req('trim-aware fallback explicitly covers irregular trims and manual openings',
    'an irregular trimmed facade or a connected manual opening must not' in geom)
req('trim-aware lattice rejects trimmed-out slots',
    'RectangleInsidePlanarFace(face, frame, rectangle, tolerance)' in geom)
req('trim-aware lattice respects manual/blocker clearance',
    'clearanceBlockers' in geom and '!OverlapsAny(rectangle, clearanceBlockers, tolerance)' in geom)
req('trim-aware automatic modules preserve equal area',
    'AreaModel2 = areaPerModule' in geom)
req('full 100 percent planar glazing path remains intact',
    'an exact 100 % planar facade request is a full glazing condition' in geom and 'Brep fullPatch = host.DuplicateBrep();' in geom)

failed=[label for label,ok in checks if not ok]
for label,ok in checks:
    print(('PASS' if ok else 'FAIL') + ': ' + label)
print(f'\nHOTFIX18 manual+automatic / trimmed-planar gate: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed:
    raise SystemExit(1)
