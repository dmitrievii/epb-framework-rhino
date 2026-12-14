from pathlib import Path

root = Path(__file__).resolve().parents[1]
engine = (root / 'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs').read_text(encoding='utf-8')
zone = (root / 'src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs').read_text(encoding='utf-8')

checks=[]
def req(label, cond):
    checks.append((label,bool(cond)))

req('planar analytical fallback owns the physical host orientation',
    'AllocatePlanarFallbackOrientationOwnership(' in engine)
req('host orientation capacity is based on GrossWallAreaByOrientationM2',
    'facade.GrossWallAreaByOrientationM2' in engine)
req('existing hosted windows are deducted from orientation capacity',
    'x.HostBoundaryId == facade.Id && x.Kind == SurfaceElementKind.Window' in engine and
    'opening.AreaByOrientationM2' in engine)
req('pending preview-supported patches are deducted before residual ownership',
    'foreach (AnalyticalWindowPatch patch in pendingPatches' in engine and
    'patch.AreaBySectorModel2' in engine)
req('one-band analytical residual no longer derives orientation from band-centre azimuth',
    'double centreAzimuth = target.Key * 360.0 / Math.Max(1, bandCount);' not in engine)
req('fallback metadata uses actual facade wall tilt and azimuth',
    'TiltDegrees = facade.WallTiltDegrees' in engine and
    'AzimuthDegrees = facade.WallAzimuthDegrees' in engine)
req('orientation capacity shortfall fails explicitly rather than fabricating ownership',
    'BC_WINDOW_ANALYTICAL_ORIENTATION_CAPACITY_SHORTFALL' in engine)
req('report exposes total zone floor area',
    'Total zone floor area:' in engine and 'totalZoneFloorAreaM2' in engine)
req('report exposes total zoned volume',
    'Total zoned volume:' in engine and 'totalZoneVolumeM3' in engine)
req('report exposes clear envelope area summary',
    'ENVELOPE AREA SUMMARY [m²]' in engine and
    'External walls: gross' in engine and
    'Roofs: gross' in engine and
    'External floors / soffits: gross' in engine and
    'Ground / foundation: gross' in engine)
req('report distinguishes usable floor area from downward-facing soffit area',
    "'zone floor area' is usable storey area" in engine)
req('report exposes storey-by-storey floor area',
    'FLOOR AREA BY STOREY [m²]' in engine and
    'zones.GroupBy(x => x.LevelIndex)' in engine)
req('paired interface area is reported once rather than only as two boundary sides',
    'Paired interface area (counted once):' in engine)
req('validation summary aggregates severity and diagnostic code counts',
    'VALIDATION SUMMARY' in engine and
    'Errors:' in engine and
    '.GroupBy(x => x.Code, StringComparer.Ordinal)' in engine)
req('boundary labels name outdoors floor role as external floor/soffit',
    'External floor / soffit / Outdoors' in zone)
req('boundary labels name ground floor role as ground/foundation',
    'Ground / foundation' in zone)

failed=[label for label,ok in checks if not ok]
for label,ok in checks:
    print(('PASS' if ok else 'FAIL') + ': ' + label)
print(f'\nHOTFIX19 zone-report/orientation gate: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed:
    raise SystemExit(1)
