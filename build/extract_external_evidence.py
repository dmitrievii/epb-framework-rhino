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
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
EVIDENCE = ROOT / "evidence"
OUT = ROOT / "validation" / "ExternalSoftware"
NUMBER = re.compile(rb"(?<![A-Za-z])[-+]?\d+(?:[,.]\d+)?(?:[eE][-+]?\d+)?(?![A-Za-z])")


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
        },
        "records": records,
        "summary": {
            "geqContainers": sum(r["source"] == "GEQ" for r in records),
            "archiphysikNativeDatabases": sum(r["source"] == "ArchiPHYSIK" for r in records),
            "geqExtractedContainers": sum(r["qualification"].startswith("EXTRACTED") for r in records),
            "archiphysikAccessibleDatabases": 0,
        },
    }
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(database, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    print(json.dumps(database["summary"], indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
