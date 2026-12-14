#!/usr/bin/env python3
"""Reconcile the ISO 13790:2008 primary PDF against the frozen Phase 7.15 audit inventories.

The licensed PDF is an external input and is deliberately not copied into the source release.
Usage:
  python scripts/phase7_15_iso13790_primary_pdf_reconcile.py /path/to/ISO13790.pdf [output.json]
"""
from __future__ import annotations
from pathlib import Path
import csv, hashlib, json, re, subprocess, sys, tempfile

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "src/EPB/Standards/ISO/ISO_13790/python_reference/standard_package/data"
EXPECTED_SHA256 = "7d5e89990dd6e8d42673053eb9280d4ea131e26dd05c91e1f5570997f972feb8"
EXPECTED_PAGES = 172


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def read_rows(name: str) -> list[dict[str, str]]:
    with (DATA / name).open(encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def extract_pages(pdf: Path) -> list[str]:
    with tempfile.TemporaryDirectory(prefix="iso13790-reconcile-") as td:
        txt = Path(td) / "source.txt"
        subprocess.run(["pdftotext", "-layout", str(pdf), str(txt)], check=True)
        raw = txt.read_text(encoding="utf-8", errors="replace")
    pages = raw.split("\f")
    if pages and not pages[-1].strip():
        pages.pop()
    return pages


def has_equation(page: str, ref: str) -> bool:
    # Formula labels in the source are printed as (1), (C.1), etc. Whitespace inside labels is not meaningful.
    token = re.escape(ref).replace(r"\ ", r"\s*")
    return re.search(token, page) is not None


def has_table(page: str, ref: str) -> bool:
    # Handles Table 1 as well as Table A.1 / J.5 without letting Table 1 match Table 10.
    token = re.escape(ref)
    return re.search(r"\bTable\s+" + token + r"(?![0-9.])", page, flags=re.IGNORECASE) is not None


def check_inventory(rows: list[dict[str, str]], ref_col: str, kind: str, pages: list[str]) -> dict:
    missing = []
    page_mismatches = []
    matched = 0
    for row in rows:
        ref = row[ref_col].strip()
        expected_page = int(row["PDF page"])
        checker = has_equation if kind == "equation" else has_table
        expected_ok = 1 <= expected_page <= len(pages) and checker(pages[expected_page - 1], ref)
        any_pages = [i + 1 for i, text in enumerate(pages) if checker(text, ref)]
        if not any_pages:
            missing.append(ref)
        elif not expected_ok:
            page_mismatches.append({"ref": ref, "expectedPage": expected_page, "foundPages": any_pages[:20]})
        else:
            matched += 1
    return {
        "inventoryRows": len(rows),
        "matchedOnExpectedPage": matched,
        "missing": missing,
        "pageMismatches": page_mismatches,
    }


def main() -> int:
    if len(sys.argv) not in (2, 3):
        print(__doc__.strip(), file=sys.stderr)
        return 2
    pdf = Path(sys.argv[1]).resolve()
    out = Path(sys.argv[2]).resolve() if len(sys.argv) == 3 else ROOT / "artifacts/phase7_15/iso13790_primary_pdf_census.json"
    if not pdf.is_file():
        raise SystemExit(f"PDF not found: {pdf}")
    digest = sha256(pdf)
    pages = extract_pages(pdf)
    eq = check_inventory(read_rows("Equation_Inventory.csv"), "Equation ref", "equation", pages)
    tab = check_inventory(read_rows("Table_Inventory.csv"), "Table ref", "table", pages)
    result = {
        "schema": "ivancalc-iso13790-primary-source-reconciliation-1.0",
        "standard": "ISO 13790:2008(E)",
        "edition": "Second edition 2008-03-01",
        "pdfSha256": digest,
        "expectedPdfSha256": EXPECTED_SHA256,
        "pdfPages": len(pages),
        "expectedPdfPages": EXPECTED_PAGES,
        "equations": eq,
        "tables": tab,
        "sourceIssues": [
            {
                "id": "ISO13790-SRC-001",
                "refs": ["(71)", "(72)"],
                "classification": "PRINTED_RHS_MALFORMED__PROSE_DEFINES_LINEAR_INTERPOLATION",
                "productionDisposition": "Use the normative prose instruction immediately preceding Eq. (71)/(72): linearly interpolate occupied and unoccupied results according to the unoccupied time fraction; no official corrigendum claim.",
            }
        ],
    }
    result["pass"] = (
        digest == EXPECTED_SHA256
        and len(pages) == EXPECTED_PAGES
        and not eq["missing"] and not eq["pageMismatches"] and eq["matchedOnExpectedPage"] == 153
        and not tab["missing"] and not tab["pageMismatches"] and tab["matchedOnExpectedPage"] == 35
    )
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(result, ensure_ascii=False, indent=2))
    return 0 if result["pass"] else 1

if __name__ == "__main__":
    raise SystemExit(main())
