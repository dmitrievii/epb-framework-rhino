#!/usr/bin/env python3
"""Extract permitted, derived evidence from ArchiPHYSIK and GEQ sources.

Native databases and installation payloads stay outside Git. GEQ project
containers are inspected without executing vendor binaries. ArchiPHYSIK 4D
databases are inventoried and marked inaccessible when no native export is
available.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import zipfile
import xml.etree.ElementTree as ET
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
EVIDENCE = ROOT / "evidence"
OUT = ROOT / "validation" / "ExternalSoftware"
NUMBER = re.compile(rb"(?<![A-Za-z])[-+]?\d+(?:[,.]\d+)?(?:[eE][-+]?\d+)?(?![A-Za-z])")


def normative_edition(collection_id: str) -> str:
    match = re.match(r"^ON_(B|H)_(.+?)_(20\d{2})(?:_|$)", collection_id)
    if match:
        return f"OENORM {match.group(1)} {match.group(2).replace('_', '-')}:{match.group(3)}"
    return "SOURCE_DEFINED"


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def readable_tokens(data: bytes) -> list[str]:
    values = set()
    for raw in re.findall(rb"[ -~]{4,}", data):
        text = raw.decode("ascii", errors="ignore").strip()
        if text:
            values.add(text[:240])
    for raw in re.findall(rb"(?:[ -~]\x00){4,}", data):
        text = raw.decode("utf-16le", errors="ignore").strip("\x00 ")
        if text:
            values.add(text[:240])
    return sorted(values)[:500]


def geq_record(path: Path) -> dict:
    identity = path.relative_to(EVIDENCE).as_posix() if path.is_relative_to(EVIDENCE) else path.name
    projects = []
    with zipfile.ZipFile(path) as archive:
        for name in archive.namelist():
            payload = archive.read(name)
            text = readable_tokens(payload)
            projects.append({
                "member": name,
                "sizeBytes": len(payload),
                "sha256": hashlib.sha256(payload).hexdigest(),
                "readableLabels": text,
                "numericTokens": sorted({x.decode("ascii") for x in NUMBER.findall(payload)})[:500],
                "extraction": "GEQ container member decoded without vendor execution",
            })
    return {
        "source": "GEQ",
        "sourceIdentity": identity,
        "sourceFormat": "geqx ZIP with geqxu payload",
        "sourceSha256": sha256(path),
        "records": projects,
        "qualification": "EXTRACTED_LABELS_AND_NUMERIC_TOKENS",
        "normativeEdition": "UNRESOLVED_FROM_NATIVE_PAYLOAD",
    }


def archiphysik_record(path: Path) -> dict:
    identity = path.relative_to(EVIDENCE).as_posix() if path.is_relative_to(EVIDENCE) else path.name
    return {
        "source": "ArchiPHYSIK",
        "sourceIdentity": identity,
        "sourceFormat": path.suffix.lower().lstrip("."),
        "sourceSha256": sha256(path),
        "recordCount": None,
        "qualification": "INACCESSIBLE_NATIVE_DATABASE",
        "blocker": "4D .4DD/.4DZ database requires ArchiPHYSIK native export or a licensed 4D runtime. No permitted export was present.",
        "normativeEdition": "UNRESOLVED_FROM_NATIVE_DATABASE",
    }


def archiphysik_xml_record(path: Path) -> dict:
    root = ET.parse(path).getroot()
    records = []
    for collection in root.findall("collection"):
        collection_id = collection.get("id")
        for context in collection.findall("context"):
            name = context.get("name")
            project = context.get("projectName")
            monthly = [node.text for node in context.findall("./monthly/m") if node.text is not None]
            scalar = []
            results = context.findall("ea-result-2018")
            unit = next((result.get("val") for result in results if result.get("name") == "unit"), None)
            for result in results:
                quantity = result.get("name")
                value = result.get("val")
                if quantity != "unit" and value not in (None, ""):
                    try:
                        scalar.append({"quantity": quantity, "value": float(value.replace(",", ".")), "unit": unit})
                    except ValueError:
                        scalar.append({"quantity": quantity, "value": value, "unit": unit})
            if monthly or scalar:
                numerical = []
                for index, value in enumerate(monthly, 1):
                    numerical.append({"quantity": name, "value": float(value.replace(",", ".")),
                                      "unit": unit or "SOURCE_DEFINED", "period": f"month-{index}",
                                      "sourceLocator": f"{path.relative_to(EVIDENCE).as_posix()}#{collection_id}/{name}/monthly/{index}"})
                annual = context.find("annual")
                if annual is not None and annual.get("val") not in (None, ""):
                    numerical.append({"quantity": name, "value": float(annual.get("val").replace(",", ".")),
                                      "unit": unit or "SOURCE_DEFINED", "period": "annual",
                                      "sourceLocator": f"{path.relative_to(EVIDENCE).as_posix()}#{collection_id}/{name}/annual"})
                for item in scalar:
                    numerical.append({"quantity": item["quantity"], "value": item["value"],
                                      "unit": item["unit"] or "SOURCE_DEFINED",
                                      "period": "annual-area-specific" if item["unit"] and "/m2" in item["unit"] else "annual",
                                      "sourceLocator": f"{path.relative_to(EVIDENCE).as_posix()}#{collection_id}/{name}/scalar/{item['quantity']}"})
                records.append({
                    "collection": collection_id,
                    "context": name,
                    "project": project,
                    "monthly": monthly,
                    "monthlyUnit": unit,
                    "scalar": scalar,
                    "numericalRecords": numerical,
                    "sourceLocator": f"{path.relative_to(EVIDENCE).as_posix()}#{collection_id}/{name}",
                })
    return {
        "source": "ArchiPHYSIK",
        "sourceIdentity": path.relative_to(EVIDENCE).as_posix(),
        "sourceFormat": "native validation XML export",
        "sourceSha256": sha256(path),
        "records": records,
        "qualification": "EXTRACTED_NATIVE_VALIDATION_EXPORT",
        "normativeEdition": sorted({normative_edition(c["collection"]) for c in records}),
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, default=OUT / "evidence-database.json")
    args = parser.parse_args()
    records = []
    for path in sorted(EVIDENCE.rglob("*")):
        if not path.is_file():
            continue
        if path.suffix.lower() == ".geqx":
            records.append(geq_record(path))
        elif path.name == "EAWAT_Validierung.xml":
            records.append(archiphysik_xml_record(path))
        elif path.suffix.lower() in {".4dd", ".4dz"}:
            records.append(archiphysik_record(path))
    database = {
        "schema": "epb.external-software-evidence.v1",
        "generatedUtc": datetime.now(timezone.utc).isoformat(),
        "sourceRoot": str(EVIDENCE),
        "sourcePolicy": "Original proprietary databases and installation payloads are excluded from Git. Derived hashes, labels and numeric tokens are tracked.",
        "quantityDictionary": {
            "readableLabel": {"unit": None, "period": "source-defined"},
            "numericToken": {"unit": "UNRESOLVED", "period": "source-defined"},
            "HWB": {"meaning": "heating energy demand indicator", "unit": "source-defined by export"},
            "HWBRef": {"meaning": "reference heating energy demand indicator", "unit": "source-defined by export"},
            "HEB": {"meaning": "heating final energy indicator", "unit": "source-defined by export"},
            "EEB": {"meaning": "final energy indicator", "unit": "source-defined by export"},
            "PEB": {"meaning": "primary energy indicator", "unit": "source-defined by export"},
            "CO2eq": {"meaning": "carbon dioxide equivalent indicator", "unit": "source-defined by export"},
            "PEN": {"meaning": "non-renewable primary energy indicator", "unit": "source-defined by export"},
            "RK": {"meaning": "reference climate result", "unit": "source-defined by export"},
            "SK": {"meaning": "site climate result", "unit": "source-defined by export"},
            "zulRK": {"meaning": "allowable reference-climate result", "unit": "source-defined by export"},
            "Fall 1": {"meaning": "validation case 1", "unit": "source-defined by export"},
            "Fall 2": {"meaning": "validation case 2", "unit": "source-defined by export"},
            "Fall 3": {"meaning": "validation case 3", "unit": "source-defined by export"},
        },
        "records": records,
        "summary": {
            "geqContainers": sum(r["source"] == "GEQ" for r in records),
            "archiphysikNativeDatabases": sum(r["source"] == "ArchiPHYSIK" for r in records),
            "geqExtractedContainers": sum(r["source"] == "GEQ" and r["qualification"].startswith("EXTRACTED") for r in records),
            "archiphysikExportFiles": sum(r["qualification"] == "EXTRACTED_NATIVE_VALIDATION_EXPORT" for r in records),
            "archiphysikExportedNumericalRecords": sum(len(x.get("numericalRecords", [])) for r in records
                                                       for x in r.get("records", [])
                                                       if r["qualification"] == "EXTRACTED_NATIVE_VALIDATION_EXPORT"),
            "archiphysikAccessibleDatabases": 0,
        },
    }
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(database, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    print(json.dumps(database["summary"], indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
