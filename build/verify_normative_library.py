#!/usr/bin/env python3
"""Verify the external, read-only normative PDF library against manifest.csv."""

from __future__ import annotations

import argparse
import csv
import hashlib
import json
import os
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
ENGINEERING = ROOT / "docs" / "engineering"


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def main() -> int:
    normative = json.loads((ENGINEERING / "normative-source-registry.json").read_text(encoding="utf-8"))
    worked = json.loads((ENGINEERING / "worked-example-registry.json").read_text(encoding="utf-8"))
    library = normative["library"]
    environment = library["rootEnvironmentVariable"]
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=os.environ.get(environment) or
                        Path.home() / library["defaultHomeRelativePath"])
    parser.add_argument("--json", action="store_true", help=argparse.SUPPRESS)
    args = parser.parse_args()
    root = args.root.expanduser().resolve()
    manifest_path = root / library["manifest"]
    failures: list[str] = []
    listed: set[str] = set()
    verified = 0
    actual: set[str] = set()

    try:
        if root.is_relative_to(ROOT):
            raise ValueError(f"licensed library must be outside the repository: {root}")
        actual = {
            path.relative_to(root).as_posix()
            for path in root.rglob("*")
            if path.suffix.casefold() == ".pdf" and path.is_file()
        }
        with manifest_path.open(newline="", encoding="utf-8-sig") as stream:
            reader = csv.DictReader(stream, strict=True)
            if reader.fieldnames != ["relative_path", "size_bytes", "sha256"]:
                raise ValueError("unexpected manifest columns")
            for row in reader:
                relative = row["relative_path"] or ""
                path = (root / relative).resolve()
                if (not relative or not path.is_relative_to(root) or
                    (root / relative).relative_to(root).as_posix() != relative or
                    Path(relative).suffix.casefold() != ".pdf"):
                    failures.append(f"invalid library-relative PDF path: {relative}")
                    continue
                if relative in listed:
                    failures.append(f"duplicate manifest entry: {relative}")
                    continue
                listed.add(relative)
                expected_size = int(row["size_bytes"])
                expected_hash = row["sha256"].lower()
                if not path.is_file():
                    failures.append(f"missing: {relative}")
                elif path.stat().st_size != expected_size:
                    failures.append(f"size mismatch: {relative}")
                elif sha256(path) != expected_hash:
                    failures.append(f"sha256 mismatch: {relative}")
                else:
                    verified += 1
            if not listed:
                failures.append("manifest contains no PDFs")
    except (OSError, ValueError, TypeError, AttributeError, csv.Error) as error:
        failures.append(f"{manifest_path}: {error}")

    registered = set(normative.get("informativeReferences", {}).values())
    for family in ("austrian", "international"):
        registered.update(normative["authoritativeContracts"][family].values())
    for example in worked["examples"]:
        for pdf in example["pdfs"]:
            if pdf not in registered:
                failures.append(f"{example['id']}: PDF not in normative registry: {pdf}")
        for field in ("inputs", "intermediates", "expectedOutputs", "evidence"):
            for relative in example[field]:
                path = (ROOT / relative).resolve()
                if not path.is_relative_to(ROOT) or not path.exists():
                    failures.append(f"{example['id']}: missing repository {field}: {relative}")
    failures.extend(f"unlisted PDF: {relative}" for relative in sorted(actual - listed))
    failures.extend(f"registered PDF missing from manifest: {relative}" for relative in sorted(registered - listed))

    result = {
        "library_root": str(root),
        "manifest": str(manifest_path),
        "manifest_entries": len(listed),
        "verified": verified,
        "pdf_count": len(actual),
        "registered_pdfs": len(registered),
        "registered_worked_example_entries": len(worked["examples"]),
        "failures": failures,
        "read_only_policy": "external; PDFs are never copied into or committed from this repository",
    }
    print(json.dumps(result, indent=2, ensure_ascii=False))
    return 0 if not failures else 1


if __name__ == "__main__":
    raise SystemExit(main())
