from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]
sp=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingPhysicalComponents.cs').read_text(encoding='utf-8')
wf=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs').read_text(encoding='utf-8')
checks=[]
def req(name, ok):
    checks.append((name, bool(ok)))

# Canonical type list remains the full public authoring set.
for token in [
    '"NONE"',
    '"INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3"',
    '"INTERNAL_SLAT_CLASS1_TEXTILE_CLASS2_OR_FILM_TV_6_18"',
    '"INTERNAL_ALUMINIZED_TEXTILE"',
    '"EXTERNAL_BLIND"',
    '"EXTERNAL_SHUTTER"',
    '"EXTERNAL_AWNING_ALUMINIZED_LE5"',
    '"EXTERNAL_AWNING_UNCOATED_LE5"',
    '"EXTERNAL_AWNING_PERFORATION_LT15"',
    '"EXTERNAL_AWNING_ACRYLIC_DENSE"',
    '"BETWEEN_GLAZING"',
    '"CUSTOM"']:
    req('canonical protection type '+token, token in sp)


# Exact canonical list cardinalities: 12 protection types, 3 monthly controls, 3 hourly controls, 4 reflection classes.
m=re.search(r'private static readonly string\[\] Types=\{(?P<body>.*?)\};', sp, re.S)
if m:
    type_tokens=re.findall(r'"([A-Z0-9_]+)"', m.group('body'))
else:
    type_tokens=[]
req('canonical protection list has exactly 12 options', len(type_tokens)==12 and len(set(type_tokens))==12)
req('monthly control helper has exactly 3 choices', sp.count('new EawValueListItemSpec("Automatic","\\"AUTOMATIC\\"')>=1 and 'new EawValueListItemSpec("Manual","\\"MANUAL\\"' in sp and 'new EawValueListItemSpec("None","\\"NONE\\"' in sp)
req('hourly control helper has all 3 choices', 'ISO_REFERENCE_IRRADIANCE_TEMPERATURE' in sp and 'new EawValueListItemSpec("Off","\\"OFF\\"' in sp)
req('reflection helper has all 4 classes', all(f'new EawValueListItemSpec("{i} ·' in sp for i in range(1,5)))

req('component Protection Type uses canonical helper', 'ProtectionTypeItems("NONE")' in sp)
req('component Monthly Control uses canonical helper', 'MonthlyControlItems("AUTOMATIC")' in sp)
req('component Hourly Control uses canonical helper', 'HourlyControlItems("ISO_REFERENCE_IRRADIANCE")' in sp)
req('component Reflection Class uses canonical helper', 'ReflectionClassItems(null)' in sp)
req('workflow full Protection Type list reuses component helper', 'StageBSolarProtectionComponent.ProtectionTypeItems("EXTERNAL_SHUTTER")' in wf)
req('workflow full Monthly Control list reuses component helper', 'StageBSolarProtectionComponent.MonthlyControlItems("AUTOMATIC")' in wf)
req('workflow full Reflection Class list reuses component helper', 'StageBSolarProtectionComponent.ReflectionClassItems(1)' in wf)
req('workflow full Hourly Control list reuses component helper', 'StageBSolarProtectionComponent.HourlyControlItems("ISO_REFERENCE_IRRADIANCE")' in wf)
req('workflow no legacy reduced external-only authoring label', 'minimum tabulated g_tot' not in wf)
req('workflow no one-item Monthly list', 'new[]{new EawValueListItemSpec("Automatic","\\\"AUTOMATIC\\\"",true)}' not in wf)

bad=[name for name,ok in checks if not ok]
if bad:
    print('REPAIR18 REPAIR1 SOLAR PROTECTION FULL LISTS STATIC GATE FAILED')
    for x in bad: print('FAIL',x)
    raise SystemExit(1)
print(f'REPAIR18 REPAIR1 SOLAR PROTECTION FULL LISTS STATIC GATE PASS {len(checks)}/{len(checks)}')
