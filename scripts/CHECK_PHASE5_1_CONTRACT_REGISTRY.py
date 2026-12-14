#!/usr/bin/env python3
from __future__ import annotations
import csv, json, sys
from pathlib import Path

root = Path(__file__).resolve().parents[1]
spec = root / "specification" / "phase4"
comp = json.loads((spec / "grasshopper_component_contract_v1.json").read_text(encoding="utf-8"))
enums = json.loads((spec / "grasshopper_enum_contract_v1.json").read_text(encoding="utf-8"))
goo = json.loads((spec / "grasshopper_typed_goo_contract_v1.json").read_text(encoding="utf-8"))
with (spec / "grasshopper_component_registry_v1.csv").open(encoding="utf-8", newline="") as f:
    registry = list(csv.DictReader(f))
with (spec / "grasshopper_parameter_registry_v1.csv").open(encoding="utf-8", newline="") as f:
    params = list(csv.DictReader(f))

errors: list[str] = []
components = comp["components"]
by_id = {x["contractId"]: x for x in components}
if len(by_id) != len(components): errors.append("duplicate component contractId")
if len(components) != 51: errors.append(f"components {len(components)} != 51")
if len(registry) != 51: errors.append(f"registry rows {len(registry)} != 51")
if len(goo["gooTypes"]) != 43: errors.append(f"goo {len(goo['gooTypes'])} != 43")
if len(enums["enums"]) != 54: errors.append(f"enums {len(enums['enums'])} != 54")

for row in registry:
    cid = row["contract_id"]
    c = by_id.get(cid)
    if c is None:
        errors.append(f"registry unknown component {cid}"); continue
    expected = {
        "guid": c["componentGuid"], "name": c["name"], "nickname": c["nickname"],
        "panel": c["panelId"], "subcategory": c["subcategory"], "exposure": c["exposure"],
        "advanced": str(c["advanced"]).lower(), "input_count": str(len(c["inputs"])),
        "output_count": str(len(c["outputs"])), "implementation_target": c["implementationTarget"],
    }
    for k,v in expected.items():
        if row[k] != v: errors.append(f"{cid}: registry {k}={row[k]!r} != {v!r}")

param_map: dict[tuple[str,str,int], dict[str,str]] = {}
for row in params:
    key=(row["component_contract_id"], row["direction"], int(row["slot"]))
    if key in param_map: errors.append(f"duplicate parameter row {key}")
    param_map[key]=row

expected_param_count=0
for c in components:
    for direction, key in (("Input","inputs"),("Output","outputs")):
        for slot,p in enumerate(c[key]):
            expected_param_count += 1
            row=param_map.get((c["contractId"], direction, slot))
            if row is None:
                errors.append(f"missing parameter {(c['contractId'],direction,slot)}"); continue
            # Stable fields whose textual representation is shared by JSON and CSV.
            checks={
                "name": p["name"], "nickname": p["nickname"], "data_type": p["dataType"],
                "goo_type_id": p.get("gooTypeId") or "|".join(p.get("acceptedGooTypeIds", [])), "enum_id": p.get("enumId") or "",
                "access": p["access"], "required": str(p["required"]).lower(),
                "unit": p.get("unit") or "", "expert_only": str(p.get("expertOnly",False)).lower(),
            }
            for k,v in checks.items():
                if row[k] != v: errors.append(f"{c['contractId']} {direction} {slot}: {k}={row[k]!r} != {v!r}")
if len(params) != expected_param_count:
    errors.append(f"parameter registry rows {len(params)} != expected {expected_param_count}")
if len(param_map) != len(params): errors.append("parameter registry has duplicate keys")

# Phase 5.1 critical slot layouts.
def names(cid: str): return [x["name"] for x in by_id[cid]["inputs"]]
if names("eaw.renewable.photovoltaic") != ["PV Surfaces","Installation Type","Solargebot Peak Power","Compensation Peak Power","Optimization Peak Power"]:
    errors.append("PV Eq197 slot layout mismatch")
rlt_names = names("eaw.system.advanced.rlt-unit")
if rlt_names[8:14] != ["Humidity Requirement","Humidifier Kind","Evaporative Type","Evaporative Control","Humidity Setpoint","Steam Technology"]:
    errors.append("RLT humidifier slot layout mismatch")
if rlt_names[14:] != ["Heat Recovery Efficiency","Moisture Recovery Efficiency","Air Heating Topology","Air Distribution Loss","External Duct Surface","Air Heating Emission Efficiency","Air Heating Transfer Efficiency","Direct Second Stage Share","Frost Preheater Control","Frost Air Leakage Efficiency","Frost Design Outdoor Temperature","Frost Runtime"]:
    errors.append("RLT Phase 5.6 air/frost slot layout mismatch")
if names("eaw.system.advanced.heat-emission")[-1] != "Heated Envelope Surfaces":
    errors.append("Heat-emission Annex-A surface association missing")

if errors:
    print("PHASE 5.1 CONTRACT REGISTRY CHECK FAIL")
    for x in errors: print("FAIL |", x)
    sys.exit(1)
print(f"PHASE 5.1 CONTRACT REGISTRY CHECK PASS | components={len(components)} goo={len(goo['gooTypes'])} enums={len(enums['enums'])} parameters={len(params)}")
