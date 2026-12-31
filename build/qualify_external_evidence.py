#!/usr/bin/env python3
"""Summarize admitted external export records and compare source identities."""
import argparse
import json
from collections import Counter
from pathlib import Path


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("database", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    db = json.loads(args.database.read_bytes())
    xml = next((r for r in db["records"] if r["qualification"] == "EXTRACTED_NATIVE_VALIDATION_EXPORT"), None)
    if xml is None:
        raise ValueError("Missing ArchiPHYSIK native validation export")
    contexts = xml["records"]
    records = [item for context in contexts for item in context["numericalRecords"]]
    collections = Counter(context["collection"] for context in contexts)
    quantities = Counter(record["quantity"] for record in records)
    mappings = []
    for collection in sorted(collections):
        archetype = {
            "EFH_WPm": "monovalent heat pump",
            "EFH_WPb": "bivalent heat pump",
            "EFH_STh": "solar thermal",
            "EFH_PV": "photovoltaic",
            "EFH_PVSp": "photovoltaic with storage",
        }.get(collection.split("_2025_")[-1], None)
        mappings.append({"externalCollection": collection,
                         "physicalArchetype": archetype or "validation collection",
                         "epbConfiguration": None,
                         "status": "PARTIAL" if archetype else "UNRESOLVED",
                         "reason": "Collection identity does not establish EPB configuration, topology and climate-state equivalence."})
    report = {
        "schema": "epb.external-software-qualification.v1",
        "sources": {
            "ArchiPHYSIK": {
                "status": "EXTRACTED_NATIVE_VALIDATION_EXPORT",
                "contexts": len(contexts),
                "numericalRecords": len(records),
                "collections": dict(collections),
                "quantities": dict(quantities),
                "normativeEditions": xml["normativeEdition"],
                "recordsWithSourceLocator": sum(bool(r.get("sourceLocator")) for r in records),
            },
            "GEQ": {
                "status": "INSUFFICIENT_SOURCE_INPUT",
                "projectContainers": db["summary"]["geqContainers"],
                "numericalRecordsWithUnits": 0,
            },
        },
        "epbComparison": {
            "equivalentPhysicalConfigurations": 0,
            "qualifiedComparisons": 0,
            "reason": "ArchiPHYSIK export records lack a shared topology/configuration mapping to EPB states. They are admitted as external numerical evidence with provenance, not as cross-software equivalence.",
        },
        "projectMappings": mappings,
    }
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    print(json.dumps(report["sources"], indent=2, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
