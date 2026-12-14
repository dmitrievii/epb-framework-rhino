"""State-vector and node-indexing helpers for ISO 52016-1 Clause 6.5.6.1."""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Mapping, Sequence

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.46_hourly_solver_state_vector_and_node_indexing_clause_6_5_6_1"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6561_hourly_solver_state_vector_and_node_indexing.json"


@dataclass(frozen=True)
class HourlyElementNodeSpec:
    """
    Summary:
        Input data structure for one building-element node-count declaration used in the Clause 6.5.6.1 state vector.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.1
        Table/Equation: Equation (37) node-temperature vector X
        Audit ID: ISO52016_PROC_6_5_6_1_ELEMENT_NODE_SPEC

    Fields:
        element_id:
            Type: str
            Unit: identifier
            Meaning: Stable building-element identifier used by the hourly solver layout.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        node_count:
            Type: int
            Unit: node count
            Meaning: Number of thermal nodes assigned to the element by the Clause 6.5.7 node-property route.
            Required: yes
            Default: none
            Valid range: Integer greater than or equal to 2.
        element_type:
            Type: str
            Unit: category
            Meaning: Optional element category used for reporting, for example opaque, window, door, or ground_contact.
            Required: no
            Default: opaque
            Valid range: Non-empty string.
        zone_id:
            Type: str
            Unit: identifier
            Meaning: Thermal-zone identifier to which the element belongs.
            Required: no
            Default: ztc_1
            Valid range: Non-empty string.

    Validation:
        - node_count must be an integer greater than or equal to 2.
        - element_id and zone_id must be non-empty strings.

    Used by:
        - standard_core.hourly_state_vector.build_state_vector_layout_37
        - standard_core.hourly_state_vector.build_node_index_entries_37
    """

    element_id: str
    node_count: int
    element_type: str = "opaque"
    zone_id: str = "ztc_1"


@dataclass(frozen=True)
class StateVectorIndexEntry:
    """
    Summary:
        Indexed state-vector entry for one element node or the internal air-temperature unknown in Clause 6.5.6.1.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.1
        Table/Equation: Equation (37) node-temperature vector X
        Audit ID: ISO52016_PROC_6_5_6_1_STATE_VECTOR_INDEX_ENTRY

    Fields:
        index:
            Type: int
            Unit: zero-based vector index
            Meaning: Position of the unknown in the implementation state vector.
            Required: yes
            Default: none
            Valid range: Integer greater than or equal to 0.
        variable_kind:
            Type: str
            Unit: category
            Meaning: Entry type; either element_node or internal_air_temperature.
            Required: yes
            Default: none
            Valid range: element_node, internal_air_temperature.
        zone_id:
            Type: str
            Unit: identifier
            Meaning: Thermal-zone identifier.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        element_id:
            Type: str | None
            Unit: identifier
            Meaning: Building-element identifier for element-node entries, or none for the internal air-temperature entry.
            Required: no
            Default: none
            Valid range: Non-empty string or none.
        node_number:
            Type: int | None
            Unit: one-based node number
            Meaning: Element node number pli, counted from outside to inside, or none for internal air temperature.
            Required: no
            Default: none
            Valid range: Integer from 1 to node_count or none.
        standard_symbol:
            Type: str
            Unit: symbolic reference
            Meaning: Compact symbolic representation of the ISO 52016-1 unknown represented by the entry.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        unit:
            Type: str
            Unit: unit label
            Meaning: Unit of the state variable.
            Required: yes
            Default: °C
            Valid range: °C.
        ordering_note:
            Type: str
            Unit: text
            Meaning: Explanation of the state-vector ordering rule used for this entry.
            Required: yes
            Default: none
            Valid range: Non-empty text.

    Validation:
        - Element-node entries have both element_id and node_number.
        - Internal-air-temperature entries have neither element_id nor node_number.

    Used by:
        - standard_core.hourly_state_vector.build_node_index_entries_37
        - standard_core.hourly_state_vector.get_state_vector_entry_index_37
    """

    index: int
    variable_kind: str
    zone_id: str
    element_id: str | None
    node_number: int | None
    standard_symbol: str
    unit: str
    ordering_note: str


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.1
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: implementation scaffold for normative hourly matrix equation

    Mathematical form:
        {mathematical_form}

    Parameters:
        element_node_specs:
            Type: list[dict[str, object]] | list[HourlyElementNodeSpec]
            Unit: element-node metadata
            Meaning: Explicit element identifiers and node counts for one thermal-zone state vector.
            Valid range: At least one element with node_count >= 2.
            Source: caller or example JSON; node counts are normally derived from Clause 6.5.7.
        zone_id:
            Type: str
            Unit: identifier
            Meaning: Thermal-zone identifier represented by the state vector.
            Valid range: Non-empty string.
            Source: caller or example JSON.
        include_internal_air_temperature:
            Type: bool
            Unit: dimensionless flag
            Meaning: Whether to append the internal air-temperature unknown as the final state-vector entry.
            Valid range: True for Equation (37) layouts.
            Source: caller.
        entry_selector:
            Type: dict[str, object]
            Unit: lookup metadata
            Meaning: Selector for an element-node entry or the internal-air-temperature entry.
            Valid range: Either variable_kind=internal_air_temperature or element_id plus node_number.
            Source: caller.
        input_data:
            Type: dict[str, object]
            Unit: dimensionless metadata
            Meaning: Runner-facing input block containing zone_id, element_node_specs, and report options.
            Valid range: Object with explicit element-node declarations.
            Source: caller or example JSON.

    Returns:
        Type: {returns}
        Unit: dimensionless metadata with temperatures in °C where applicable
        Meaning: Deterministic state-vector layout, index entries, lookup result, validation status, or report paths.

    Assumptions:
        - This module defines indexing only; it does not assemble matrix A, vector B, or solve Equation (37).
        - Node numbering follows the standard note that construction-element nodes are counted from outside to inside.
        - For elements with different node counts, missing higher node levels are skipped while keeping node-major ordering.

    Sign convention:
        - No heat-flow sign convention is evaluated by this indexing module.
        - The resulting indices are intended for later use by matrix rows that preserve the existing package heat-flow conventions.

    Unit convention:
        - State-vector temperature entries are in °C.
        - Indices and node counts are dimensionless integers.

    Applicability:
        - Applies to one thermal zone at one hourly time interval for the future Clause 6.5.6 square matrix setup.
        - Suitable before implementing the full matrix coefficient assembler.

    Limitations:
        - Does not calculate internal air temperature, surface temperature, operative temperature, heating load, or cooling load.
        - Does not validate whether node_count was correctly derived from material layers; that remains a Clause 6.5.7 responsibility.
        - Does not make Clause 7.2 verification cases runnable.

    Raises:
        ValueError: If input metadata are structurally invalid or if a requested entry is missing.
        OSError: If report file writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - not_applicable_indexing_scaffold_only

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def _normalize_element_node_specs(element_node_specs: Sequence[Mapping[str, Any] | HourlyElementNodeSpec], default_zone_id: str) -> list[HourlyElementNodeSpec]:
    if isinstance(element_node_specs, (str, bytes)) or not isinstance(element_node_specs, Sequence):
        raise ValueError("element_node_specs must be a sequence of element specifications")
    normalized: list[HourlyElementNodeSpec] = []
    seen: set[str] = set()
    for row in element_node_specs:
        if isinstance(row, HourlyElementNodeSpec):
            spec = row
        elif isinstance(row, Mapping):
            spec = HourlyElementNodeSpec(
                element_id=str(row.get("element_id", "")).strip(),
                node_count=int(row.get("node_count", 0)),
                element_type=str(row.get("element_type", "opaque")).strip() or "opaque",
                zone_id=str(row.get("zone_id", default_zone_id)).strip() or default_zone_id,
            )
        else:
            raise ValueError("each element node specification must be a mapping or HourlyElementNodeSpec")
        if not spec.element_id:
            raise ValueError("element_id must be a non-empty string")
        if spec.element_id in seen:
            raise ValueError(f"duplicate element_id in state-vector layout: {spec.element_id}")
        if not isinstance(spec.node_count, int) or spec.node_count < 2:
            raise ValueError(f"node_count for {spec.element_id} must be an integer >= 2")
        if not spec.zone_id:
            raise ValueError("zone_id must be a non-empty string")
        seen.add(spec.element_id)
        normalized.append(spec)
    if not normalized:
        raise ValueError("at least one element node specification is required")
    return normalized


def load_hourly_state_vector_metadata() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in hourly state-vector metadata")
    return data


load_hourly_state_vector_metadata.__doc__ = _doc(
    "Load the Clause 6.5.6.1 state-vector and node-indexing metadata.",
    "Equation (37) state-vector metadata",
    "ISO52016_PROC_6_5_6_1_STATE_VECTOR_METADATA",
    "Read-only JSON metadata lookup; no thermal balance equation is evaluated.",
    "dict[str, object]",
    "tests/test_hourly_state_vector.py::test_load_hourly_state_vector_metadata",
    "load_hourly_state_vector_metadata()['clause']",
    "'6.5.6.1'",
)


def build_node_index_entries_37(
    element_node_specs: Sequence[Mapping[str, Any] | HourlyElementNodeSpec],
    zone_id: str = "ztc_1",
    include_internal_air_temperature: bool = True,
) -> list[StateVectorIndexEntry]:
    specs = _normalize_element_node_specs(element_node_specs, default_zone_id=zone_id)
    if not zone_id:
        raise ValueError("zone_id must be a non-empty string")
    max_node_count = max(spec.node_count for spec in specs)
    entries: list[StateVectorIndexEntry] = []
    index = 0
    ordering_note = "node-major order: node number pli increases outside-to-inside; element order is caller order; internal air temperature is appended last"
    for node_number in range(1, max_node_count + 1):
        for spec in specs:
            if node_number <= spec.node_count:
                entries.append(StateVectorIndexEntry(
                    index=index,
                    variable_kind="element_node",
                    zone_id=zone_id,
                    element_id=spec.element_id,
                    node_number=node_number,
                    standard_symbol=f"theta_pl{node_number}_{spec.element_id}_{zone_id}_t",
                    unit="°C",
                    ordering_note=ordering_note,
                ))
                index += 1
    if include_internal_air_temperature:
        entries.append(StateVectorIndexEntry(
            index=index,
            variable_kind="internal_air_temperature",
            zone_id=zone_id,
            element_id=None,
            node_number=None,
            standard_symbol=f"theta_int_a_{zone_id}_t",
            unit="°C",
            ordering_note="Equation (37) appends the internal air-temperature unknown after all element-node temperatures",
        ))
    return entries


build_node_index_entries_37.__doc__ = _doc(
    "Build deterministic zero-based implementation indices for the Equation (37) node-temperature vector X.",
    "Equation (37) node-temperature vector X",
    "ISO52016_PROC_6_5_6_1_NODE_INDEX_ENTRIES",
    "X = [θ(node 1, element 1..n), θ(node 2, element 1..n), ..., θint,a] with unavailable higher nodes skipped for shorter elements.",
    "list[StateVectorIndexEntry]",
    "tests/test_hourly_state_vector.py::test_build_node_index_entries_uses_node_major_order_and_air_last",
    "build_node_index_entries_37([{'element_id': 'wall', 'node_count': 3}], 'ztc_1')[-1].variable_kind",
    "'internal_air_temperature'",
)


def build_state_vector_layout_37(
    element_node_specs: Sequence[Mapping[str, Any] | HourlyElementNodeSpec],
    zone_id: str = "ztc_1",
    include_internal_air_temperature: bool = True,
) -> dict[str, Any]:
    entries = build_node_index_entries_37(
        element_node_specs=element_node_specs,
        zone_id=zone_id,
        include_internal_air_temperature=include_internal_air_temperature,
    )
    if not include_internal_air_temperature:
        raise ValueError("Equation (37) state-vector layout requires include_internal_air_temperature=True")
    specs = _normalize_element_node_specs(element_node_specs, default_zone_id=zone_id)
    max_node_count = max(spec.node_count for spec in specs)
    return {
        "audit_id": "ISO52016_PROC_6_5_6_1_STATE_VECTOR_LAYOUT",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.6.1",
        "equation": "37",
        "zone_id": zone_id,
        "ordering_rule": "node-major element-node entries followed by the internal air-temperature entry",
        "node_numbering_rule": "construction-element nodes are numbered from outside to inside",
        "max_node_count": max_node_count,
        "element_count": len(specs),
        "element_node_unknown_count": sum(spec.node_count for spec in specs),
        "state_vector_length": len(entries),
        "matrix_required_shape": [len(entries), len(entries)],
        "internal_air_temperature_index": entries[-1].index,
        "entries": [entry.__dict__ for entry in entries],
        "release_gate": "indexing_only_no_matrix_a_or_vector_b_assembly_no_hourly_solution",
    }


build_state_vector_layout_37.__doc__ = _doc(
    "Build the full Equation (37) state-vector layout and expected square-matrix dimensions.",
    "Equation (37) square matrix state vector",
    "ISO52016_PROC_6_5_6_1_STATE_VECTOR_LAYOUT",
    "number_of_unknowns = sum(element node counts) + 1 internal air-temperature unknown; required matrix shape is n × n.",
    "dict[str, object]",
    "tests/test_hourly_state_vector.py::test_build_state_vector_layout_reports_square_matrix_shape",
    "build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 3}])['matrix_required_shape']",
    "[4, 4]",
)


def get_state_vector_entry_index_37(layout: Mapping[str, Any], entry_selector: Mapping[str, Any]) -> int:
    entries = layout.get("entries")
    if not isinstance(entries, list):
        raise ValueError("layout must contain an entries list")
    variable_kind = str(entry_selector.get("variable_kind", "element_node"))
    if variable_kind == "internal_air_temperature":
        for entry in entries:
            if isinstance(entry, Mapping) and entry.get("variable_kind") == "internal_air_temperature":
                return int(entry["index"])
        raise ValueError("internal air-temperature entry is missing from layout")
    element_id = str(entry_selector.get("element_id", "")).strip()
    node_number = entry_selector.get("node_number")
    if not element_id or node_number is None:
        raise ValueError("element-node lookup requires element_id and node_number")
    node_number_int = int(node_number)
    for entry in entries:
        if (
            isinstance(entry, Mapping)
            and entry.get("variable_kind") == "element_node"
            and entry.get("element_id") == element_id
            and int(entry.get("node_number")) == node_number_int
        ):
            return int(entry["index"])
    raise ValueError(f"state-vector entry not found for element_id={element_id!r}, node_number={node_number_int}")


get_state_vector_entry_index_37.__doc__ = _doc(
    "Return the zero-based index for a selected Equation (37) state-vector entry.",
    "Equation (37) state-vector index lookup",
    "ISO52016_PROC_6_5_6_1_STATE_VECTOR_INDEX_LOOKUP",
    "index = lookup(layout.entries, variable_kind plus element_id/node_number where applicable).",
    "int",
    "tests/test_hourly_state_vector.py::test_get_state_vector_entry_index_returns_expected_indices",
    "layout = build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 2}]); get_state_vector_entry_index_37(layout, {'variable_kind': 'internal_air_temperature'})",
    "2",
)


def validate_state_vector_layout_37(layout: Mapping[str, Any]) -> dict[str, Any]:
    entries = layout.get("entries")
    if not isinstance(entries, list) or not entries:
        raise ValueError("layout entries must be a non-empty list")
    indices = [int(entry["index"]) for entry in entries if isinstance(entry, Mapping) and "index" in entry]
    expected_indices = list(range(len(entries)))
    duplicate_indices = sorted({index for index in indices if indices.count(index) > 1})
    has_internal_air_last = isinstance(entries[-1], Mapping) and entries[-1].get("variable_kind") == "internal_air_temperature"
    matrix_shape = layout.get("matrix_required_shape")
    expected_shape = [len(entries), len(entries)]
    return {
        "audit_id": "ISO52016_PROC_6_5_6_1_STATE_VECTOR_LAYOUT_VALIDATION",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "6.5.6.1",
        "state_vector_length": len(entries),
        "indices_are_contiguous_zero_based": indices == expected_indices,
        "duplicate_indices": duplicate_indices,
        "internal_air_temperature_is_last": has_internal_air_last,
        "matrix_shape_matches_state_vector_length": matrix_shape == expected_shape,
        "expected_matrix_shape": expected_shape,
        "provided_matrix_shape": matrix_shape,
        "valid": indices == expected_indices and not duplicate_indices and has_internal_air_last and matrix_shape == expected_shape,
    }


validate_state_vector_layout_37.__doc__ = _doc(
    "Validate that an Equation (37) state-vector layout is internally consistent for future matrix assembly.",
    "Equation (37) state-vector layout validation",
    "ISO52016_PROC_6_5_6_1_STATE_VECTOR_LAYOUT_VALIDATION",
    "valid = contiguous zero-based indices ∧ no duplicates ∧ internal air unknown last ∧ matrix shape equals n × n.",
    "dict[str, object]",
    "tests/test_hourly_state_vector.py::test_validate_state_vector_layout_detects_consistency",
    "validate_state_vector_layout_37(build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 2}]))['valid']",
    "True",
)


def summarize_hourly_solver_state_vector_and_node_indexing_6_5_6_1(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    data_in = dict(input_data or {})
    zone_id = str(data_in.get("zone_id", "ztc_1")).strip() or "ztc_1"
    element_node_specs = data_in.get("element_node_specs")
    if element_node_specs is None:
        raise ValueError("element_node_specs is required for the state-vector indexing summary")
    if not isinstance(element_node_specs, Sequence) or isinstance(element_node_specs, (str, bytes)):
        raise ValueError("element_node_specs must be a sequence")
    layout = build_state_vector_layout_37(element_node_specs=element_node_specs, zone_id=zone_id)
    validation = validate_state_vector_layout_37(layout)
    include_entries = bool(data_in.get("include_entries", True))
    summary = {
        "audit_id": "ISO52016_PROC_6_5_6_1_STATE_VECTOR_INDEXING_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.6.1",
        "equation": "37",
        "zone_id": zone_id,
        "source_basis": load_hourly_state_vector_metadata()["source_basis"],
        "state_vector_length": layout["state_vector_length"],
        "matrix_required_shape": layout["matrix_required_shape"],
        "internal_air_temperature_index": layout["internal_air_temperature_index"],
        "validation": validation,
        "release_gate": layout["release_gate"],
    }
    if include_entries:
        summary["entries"] = layout["entries"]
    return summary


summarize_hourly_solver_state_vector_and_node_indexing_6_5_6_1.__doc__ = _doc(
    "Summarize the Clause 6.5.6.1 state-vector and node-indexing layout for one thermal zone.",
    "Equation (37) state-vector indexing summary",
    "ISO52016_PROC_6_5_6_1_STATE_VECTOR_INDEXING_SUMMARY",
    "summary = layout + validation + release gate for future matrix A and vector B assembly.",
    "dict[str, object]",
    "tests/test_hourly_state_vector.py::test_summary_uses_example_block_and_keeps_solver_blocked",
    "summarize_hourly_solver_state_vector_and_node_indexing_6_5_6_1({'element_node_specs': [{'element_id': 'wall', 'node_count': 2}]})['state_vector_length']",
    "3",
)


def write_hourly_state_vector_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    output_path = Path(output_dir)
    output_path.mkdir(parents=True, exist_ok=True)
    data = dict(summary)
    json_path = output_path / f"{file_stem}.json"
    md_path = output_path / f"{file_stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    md_path.write_text(
        "# Clause 6.5.6.1 hourly state-vector and node-indexing report\n\n"
        f"Package version: `{data.get('package_version')}`\n\n"
        f"Zone: `{data.get('zone_id')}`\n\n"
        f"State-vector length: `{data.get('state_vector_length')}`\n\n"
        f"Required square matrix shape: `{data.get('matrix_required_shape')}`\n\n"
        f"Internal air-temperature index: `{data.get('internal_air_temperature_index')}`\n\n"
        f"Release gate: `{data.get('release_gate')}`\n",
        encoding="utf-8",
    )
    return {"json_report_path": str(json_path), "markdown_report_path": str(md_path)}


write_hourly_state_vector_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Clause 6.5.6.1 state-vector indexing summary.",
    "Equation (37) state-vector report output procedure",
    "ISO52016_PROC_6_5_6_1_WRITE_STATE_VECTOR_REPORT",
    "Serialize state-vector summary to JSON and write concise Markdown layout status.",
    "dict[str, str]",
    "tests/test_hourly_state_vector.py::test_write_hourly_state_vector_report_files",
    "write_hourly_state_vector_report_files({'package_version': 'v0.46', 'zone_id': 'ztc_1'}, '.', 'tmp')['json_report_path'].endswith('.json')",
    "True",
)
