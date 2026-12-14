"""Machine-readable main-body table registry for BS EN 15316-4-3:2017."""
from __future__ import annotations
import json
from pathlib import Path

def _load() -> dict:
    return json.loads((Path(__file__).resolve().parents[1]/"data"/"main_method_tables.json").read_text(encoding="utf-8"))

def get_main_method_table(table_number: int) -> dict:
    """Return a source-transcribed main-body table data contract.

    Summary:
        Return one machine-readable table from main-body Tables 6 to 29.

    Standard reference:
        BS EN 15316-4-3:2017, Tables 6-29.

    Parameters:
        table_number: Main-body table number. Source: caller. Unit: dimensionless integer.

    Returns:
        dict containing the table title, clause, kind and source-transcribed rows.

    Assumptions:
        The packaged JSON dataset has passed table integrity tests.

    Sign convention:
        This accessor does not alter signs or values.

    Unit convention:
        Units are stored explicitly on individual table rows as printed/normalized metadata.

    Applicability:
        Tables 6 through 29 only.

    Limitations:
        This function returns metadata/data; it does not execute the associated calculation method.

    Raises:
        KeyError: The requested table is outside the implemented main-body table set.

    Examples:
        >>> get_main_method_table(18)["rows"][0]["value"]
        4186

    Tests:
        tests/test_reference_data.py::test_main_table_lookup_and_constant.

    Implementation notes:
        Values are never filled from Annex B or a national annex.
    """
    key=str(int(table_number)); tables=_load()["tables"]
    if key not in tables: raise KeyError(f"Main table {table_number} is not implemented as data")
    return tables[key]
