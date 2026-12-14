from pathlib import Path

root = Path(__file__).resolve().parents[1]
geom = (root / 'src/IVANCALC.Eaw.BuildingCreator.Rhino/GeometryAlgorithms.cs').read_text()
zone = (root / 'src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs').read_text()

checks = []
def req(name, cond):
    checks.append((name, bool(cond)))

req('planar exact target no 0.999 reserve', 'double target = Math.Min(targetAreaModel2, hostArea);' in geom)
req('legacy curved exact target no 0.999 reserve', geom.count('double target = Math.Min(targetAreaModel2, hostArea);') >= 2)
req('full planar glazing path exists', 'an exact 100 % planar facade request is a full glazing condition' in geom)
req('full planar path uses exact trimmed host', 'Brep fullPatch = host.DuplicateBrep();' in geom)
req('full planar path preserves authoritative area', 'AreaModel2 = hostArea' in geom)
req('full planar path requires no manual blocker', 'targetAreaModel2 >= hostArea - fullCoverageTolerance && occupiedLocal.Count == 0' in geom)
req('old 0.999 window capacity reserve removed', 'Math.Min(targetAreaModel2, hostArea * 0.999)' not in geom)
req('orientation auto sliders sync to exact 0..1', 'SyncAutomaticSliderRange("OrientationValues", 0.0m, 1.0m, 3, false);' in zone)
req('gfr slider sync to exact 0..1', 'SyncAutomaticSliderRange("GlazingRatio", 0.0m, 1.0m, 3, false);' in zone)
req('slider sync touches only IVANCALC auto controllers', 'source is not GH_NumberSlider slider || !IsAutomaticController(slider)' in zone)
req('legacy saved slider value is clamped', 'slider.SetSliderValue(Math.Max(min, Math.Min(max, current)));' in zone)
req('new orientation sliders allow exact 1', 'NewSlider(names[i] + " WWR / share", 0.0m, 1.0m, value, 3, false, "OrientationValues")' in zone)

failed = [name for name, ok in checks if not ok]
for name, ok in checks:
    print(('PASS' if ok else 'FAIL') + ': ' + name)
print(f'\nHOTFIX17 planar full glazing / slider contract: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed:
    raise SystemExit(1)
