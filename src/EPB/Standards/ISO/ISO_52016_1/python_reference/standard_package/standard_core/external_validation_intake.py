"""External detailed-solver and spreadsheet validation-intake utilities for ISO 52016-1."""

from __future__ import annotations

import ast
import hashlib
import json
from pathlib import Path
from typing import Any, Mapping, Sequence

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.67_external_detailed_solver_and_excel_validation_intake"

EXPECTED_EXTERNAL_CODE_ENTRYPOINTS = [
    "load_input_data",
    "run_simulation",
    "main",
]
EXPECTED_EXTERNAL_CODE_GLOBAL_INPUTS = [
    "type_calculation",
    "Theta_e_air",
    "building_data_json",
]
SUPPORTED_EXTERNAL_CODE_ROUTES = [
    "hourly detailed",
    "hourly simplified",
    "monthly",
]


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "external_validation_intake_v067.json"


def _doc(summary: str, audit_id: str, mathematical_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 and 7.3, linked to Clauses 6.5.4, 6.5.5, 6.5.6, and 6.5.15
        Annex: None
        Equation/Table: External validation-intake procedure, not a thermal equation
        Audit ID: {audit_id}
        Normative status: validation support procedure / source intake adapter

    Mathematical form:
        {mathematical_form}

    Parameters:
        code_text:
            Type: str
            Unit: source-code text
            Meaning: External detailed solver source submitted for validation intake.
            Valid range: Python source text that can be parsed by ast.parse.
            Source: user-supplied external code.
        file_records:
            Type: list[dict[str, object]]
            Unit: filesystem metadata
            Meaning: Workbook, archive, PDF, or code-source records to classify for validation intake.
            Valid range: Records with at least file_name; optional sha256, size_bytes, macro_enabled, workbook_role.
            Source: user-supplied files or generated source manifest.
        output_json_text:
            Type: str
            Unit: JSON text
            Meaning: External solver output JSON after a smoke or validation run.
            Valid range: JSON list of buildings with zone simulation_results payloads.
            Source: external code adapter.
        summary:
            Type: dict[str, object]
            Unit: mixed validation metadata
            Meaning: Summary returned by summarize_external_validation_intake_v0_67.
            Valid range: Mapping returned by this module.
            Source: this module.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory for generated validation-intake report files.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Stem for generated JSON and Markdown reports.
            Valid range: Non-empty filename-compatible string.
            Source: caller.

    Returns:
        Type: {returns}
        Unit: dimensionless metadata, W, kWh, °C, file counts, status strings, or report paths
        Meaning: Validation-intake source manifest, code inventory, readiness status, normalized smoke-output metrics, or report paths.

    Assumptions:
        - External code and spreadsheets are validation references, not normative text.
        - The external code can contain mistakes; intake records findings without treating the submitted code as automatically correct.
        - Excel files may contain macros, hidden assumptions, stale calculated values, or workbook-version differences.
        - Clause 7.2 final verification remains separate from this source-intake step.

    Sign convention:
        - External-code positive combined load is treated as heating and negative combined load as cooling when normalizing smoke outputs.
        - Spreadsheet sign conventions are not silently converted during intake.

    Unit convention:
        - Hourly loads are W.
        - Aggregated heating/cooling smoke totals are kWh from W·h / 1000.
        - Temperatures are °C.
        - Source sizes are bytes.

    Applicability:
        - Applies to v0.67 external detailed-solver and spreadsheet validation intake before final Clause 7.2 validation.
        - Applies to source registration, static code checks, smoke-result normalization, and macro-aware workbook manifesting.

    Limitations:
        - {limitations}
        - This module does not execute Excel VBA macros; it records macro-enabled status and expected macro-run workflow for a later Excel-capable environment.
        - This module does not certify conformance with EN ISO 52016-1 or national legal requirements.

    Raises:
        ValueError: If required records, code text, or output structures are invalid.
        OSError: If report files cannot be written.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - v0_67_external_validation_intake_static_and_manifest_checks

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _as_sequence(value: Any, name: str) -> Sequence[Any]:
    if not isinstance(value, Sequence) or isinstance(value, (str, bytes, bytearray)):
        raise ValueError(f"{name} must be a sequence")
    return value


def load_external_validation_intake_metadata_v0_67() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_external_validation_intake_metadata_v0_67.__doc__ = _doc(
    "Load the v0.67 external detailed-solver and Excel-validation intake metadata.",
    "ISO52016_PROC_7_2_7_3_EXTERNAL_VALIDATION_INTAKE_METADATA",
    "metadata = JSON(data/external_validation_intake_v067.json).",
    "dict[str, object] metadata",
    "tests/test_external_validation_intake.py::test_metadata_loads_and_records_code_first_order",
    "The metadata records source intake status only; it is not a Clause 7.2 pass/fail result.",
    "load_external_validation_intake_metadata_v0_67()['validation_order'][0]",
    "'external_code_first'",
)


def sha256_text_7_3(code_text: str) -> str:
    if not isinstance(code_text, str) or not code_text:
        raise ValueError("code_text must be a non-empty string")
    return hashlib.sha256(code_text.encode("utf-8")).hexdigest()


sha256_text_7_3.__doc__ = _doc(
    "Calculate a SHA-256 fingerprint for submitted external solver source text.",
    "ISO52016_PROC_7_3_EXTERNAL_CODE_SHA256",
    "sha256 = SHA256(UTF8(code_text)).",
    "str hexadecimal digest",
    "tests/test_external_validation_intake.py::test_code_static_inventory_detects_entrypoints_and_globals",
    "The fingerprint identifies a source snapshot but says nothing about mathematical correctness.",
    "len(sha256_text_7_3('print(1)')) == 64",
    "True",
)


def build_external_code_static_inventory_7_3(code_text: str) -> dict[str, Any]:
    if not isinstance(code_text, str) or not code_text.strip():
        raise ValueError("code_text must be a non-empty string")
    inventory: dict[str, Any] = {
        "source_sha256": sha256_text_7_3(code_text),
        "line_count": code_text.count("\n") + 1,
        "syntax_valid": False,
        "syntax_error": None,
        "imports": [],
        "top_level_assignments": [],
        "functions": [],
        "entrypoints_present": [],
        "supported_route_literals_found": [],
        "required_runtime_globals_found_as_loads": [],
        "runtime_globals_not_defined_at_module_level": [],
    }
    try:
        tree = ast.parse(code_text)
    except SyntaxError as exc:
        inventory["syntax_error"] = f"{exc.__class__.__name__}: {exc}"
        return inventory

    inventory["syntax_valid"] = True
    module_level_names: set[str] = set()
    load_names: set[str] = set()
    route_literals: set[str] = set()
    imports: list[str] = []
    top_assignments: list[str] = []
    functions: list[dict[str, Any]] = []

    for node in tree.body:
        if isinstance(node, ast.Import):
            for alias in node.names:
                imports.append(alias.asname or alias.name)
                module_level_names.add(alias.asname or alias.name.split(".")[0])
        elif isinstance(node, ast.ImportFrom):
            module = node.module or ""
            for alias in node.names:
                imports.append(f"{module}.{alias.name}" if module else alias.name)
                module_level_names.add(alias.asname or alias.name)
        elif isinstance(node, ast.Assign):
            for target in node.targets:
                if isinstance(target, ast.Name):
                    top_assignments.append(target.id)
                    module_level_names.add(target.id)
        elif isinstance(node, ast.AnnAssign) and isinstance(node.target, ast.Name):
            top_assignments.append(node.target.id)
            module_level_names.add(node.target.id)
        elif isinstance(node, ast.FunctionDef):
            module_level_names.add(node.name)
            functions.append({
                "name": node.name,
                "line": node.lineno,
                "arg_count": len(node.args.args),
                "returns_annotation": ast.unparse(node.returns) if node.returns is not None else None,
            })

    for node in ast.walk(tree):
        if isinstance(node, ast.Name) and isinstance(node.ctx, ast.Load):
            load_names.add(node.id)
        elif isinstance(node, ast.Constant) and isinstance(node.value, str):
            if node.value in SUPPORTED_EXTERNAL_CODE_ROUTES:
                route_literals.add(node.value)

    function_names = [item["name"] for item in functions]
    inventory["imports"] = imports
    inventory["top_level_assignments"] = top_assignments
    inventory["functions"] = functions
    inventory["entrypoints_present"] = [name for name in EXPECTED_EXTERNAL_CODE_ENTRYPOINTS if name in function_names]
    inventory["supported_route_literals_found"] = sorted(route_literals)
    inventory["required_runtime_globals_found_as_loads"] = [name for name in EXPECTED_EXTERNAL_CODE_GLOBAL_INPUTS if name in load_names]
    inventory["runtime_globals_not_defined_at_module_level"] = [
        name for name in EXPECTED_EXTERNAL_CODE_GLOBAL_INPUTS if name in load_names and name not in module_level_names
    ]
    return inventory


build_external_code_static_inventory_7_3.__doc__ = _doc(
    "Build a static inventory of the submitted external detailed solver code without executing it.",
    "ISO52016_PROC_7_3_EXTERNAL_CODE_STATIC_INVENTORY",
    "inventory = AST(code_text) with syntax flag, function list, route literals, and required-runtime-global diagnostics.",
    "dict[str, object] static inventory",
    "tests/test_external_validation_intake.py::test_code_static_inventory_detects_entrypoints_and_globals",
    "Static analysis cannot detect all runtime errors and does not validate equations.",
    "build_external_code_static_inventory_7_3('type_calculation = \\\"hourly detailed\\\"')['syntax_valid']",
    "True",
)


def assess_external_code_execution_readiness_7_3(code_inventory: Mapping[str, Any], smoke_result: Mapping[str, Any] | None = None) -> dict[str, Any]:
    inventory = _as_mapping(code_inventory, "code_inventory")
    blockers: list[str] = []
    warnings: list[str] = []
    if not inventory.get("syntax_valid", False):
        blockers.append("external_code_has_syntax_error")
    entrypoints = set(inventory.get("entrypoints_present", []))
    missing_entrypoints = [name for name in EXPECTED_EXTERNAL_CODE_ENTRYPOINTS if name not in entrypoints]
    if missing_entrypoints:
        blockers.append(f"missing_expected_entrypoints:{','.join(missing_entrypoints)}")
    missing_globals = list(inventory.get("runtime_globals_not_defined_at_module_level", []))
    if missing_globals:
        warnings.append("requires_runtime_injection_for_globals:" + ",".join(missing_globals))
    if smoke_result is not None:
        smoke = _as_mapping(smoke_result, "smoke_result")
        if smoke.get("status") != "smoke_passed":
            blockers.append("external_code_smoke_run_not_passed")
    else:
        warnings.append("no_external_code_smoke_result_supplied")
    return {
        "status": "ready_for_controlled_adapter_run" if not blockers else "blocked",
        "blockers": blockers,
        "warnings": warnings,
        "entrypoints_present": sorted(entrypoints),
        "requires_runtime_injection": bool(missing_globals),
        "missing_runtime_globals": missing_globals,
    }


assess_external_code_execution_readiness_7_3.__doc__ = _doc(
    "Assess whether the external code is ready for a controlled validation adapter run.",
    "ISO52016_PROC_7_3_EXTERNAL_CODE_READINESS",
    "readiness = f(syntax_valid, required_entrypoints, optional_smoke_result, runtime-global diagnostics).",
    "dict[str, object] readiness status",
    "tests/test_external_validation_intake.py::test_readiness_blocks_missing_entrypoint_and_accepts_smoke_pass",
    "A ready status means adapter execution can proceed; it is not a validation pass.",
    "assess_external_code_execution_readiness_7_3({'syntax_valid': True, 'entrypoints_present': ['load_input_data','run_simulation','main']})['status']",
    "'ready_for_controlled_adapter_run'",
)


def normalize_external_code_output_json_7_3(output_json_text: str) -> dict[str, Any]:
    if not isinstance(output_json_text, str) or not output_json_text.strip():
        raise ValueError("output_json_text must be a non-empty JSON string")
    data = json.loads(output_json_text)
    if not isinstance(data, list):
        raise ValueError("external output JSON must be a list of buildings")
    zones: list[dict[str, Any]] = []
    total_heating_kwh = 0.0
    total_cooling_kwh = 0.0
    temp_min: float | None = None
    temp_max: float | None = None
    for building in data:
        building_obj = _as_mapping(building, "building")
        zone_map = _as_mapping(building_obj.get("zones", {}), "building.zones")
        for zone_id, zone in zone_map.items():
            zone_obj = _as_mapping(zone, f"zone {zone_id}")
            results = _as_mapping(zone_obj.get("simulation_results", {}), f"zone {zone_id}.simulation_results")
            if "error" in results:
                zones.append({"building_id": building_obj.get("building_id"), "zone_id": zone_id, "status": "error", "error": results["error"]})
                continue
            heating = _as_sequence(results.get("heating_load_w"), "heating_load_w")
            cooling = _as_sequence(results.get("cooling_load_w"), "cooling_load_w")
            temps = _as_sequence(results.get("indoor_air_temperature_c"), "indoor_air_temperature_c")
            if not (len(heating) == len(cooling) == len(temps)):
                raise ValueError(f"zone {zone_id} hourly result arrays must have matching lengths")
            h_kwh = sum(float(value) for value in heating) / 1000.0
            c_kwh = sum(float(value) for value in cooling) / 1000.0
            t_min = min(float(value) for value in temps)
            t_max = max(float(value) for value in temps)
            total_heating_kwh += h_kwh
            total_cooling_kwh += c_kwh
            temp_min = t_min if temp_min is None else min(temp_min, t_min)
            temp_max = t_max if temp_max is None else max(temp_max, t_max)
            zones.append({
                "building_id": building_obj.get("building_id"),
                "zone_id": zone_id,
                "status": "normalized",
                "hours": len(heating),
                "heating_kwh": h_kwh,
                "cooling_kwh": c_kwh,
                "indoor_air_temperature_min_c": t_min,
                "indoor_air_temperature_max_c": t_max,
            })
    return {
        "status": "smoke_passed" if zones and all(zone["status"] == "normalized" for zone in zones) else "smoke_failed_or_partial",
        "zones": zones,
        "zone_count": len(zones),
        "total_heating_kwh": total_heating_kwh,
        "total_cooling_kwh": total_cooling_kwh,
        "indoor_air_temperature_min_c": temp_min,
        "indoor_air_temperature_max_c": temp_max,
    }


normalize_external_code_output_json_7_3.__doc__ = _doc(
    "Normalize external solver output JSON into validation-comparison metrics.",
    "ISO52016_PROC_7_3_EXTERNAL_CODE_OUTPUT_NORMALIZATION",
    "heating_kWh = Σmax(load,0)·1h/1000; cooling_kWh = Σabs(min(load,0))·1h/1000; temperatures are min/max over hourly series.",
    "dict[str, object] normalized smoke or validation metrics",
    "tests/test_external_validation_intake.py::test_normalize_external_output_json",
    "Normalization assumes the submitted output already uses W and °C and does not prove source correctness.",
    "normalize_external_code_output_json_7_3('[{\\\"building_id\\\":\\\"B\\\",\\\"zones\\\":{\\\"Z\\\":{\\\"simulation_results\\\":{\\\"heating_load_w\\\":[1000],\\\"cooling_load_w\\\":[0],\\\"indoor_air_temperature_c\\\":[20]}}}}]')['total_heating_kwh']",
    "1.0",
)


def build_external_excel_source_manifest_7_3(file_records: Sequence[Mapping[str, Any]]) -> dict[str, Any]:
    records = _as_sequence(file_records, "file_records")
    classified: list[dict[str, Any]] = []
    counts = {
        "total": 0,
        "code_files": 0,
        "xlsx_input_files": 0,
        "xlsm_macro_workbooks": 0,
        "zip_archives": 0,
        "pdf_guides": 0,
        "macro_enabled_declared": 0,
    }
    for record in records:
        item = dict(_as_mapping(record, "file_record"))
        file_name = str(item.get("file_name", ""))
        if not file_name:
            raise ValueError("each file record must include file_name")
        lower = file_name.lower()
        role = "other"
        if lower.endswith(".txt") or lower.endswith(".py"):
            role = "external_code"
            counts["code_files"] += 1
        elif lower.endswith(".xlsm"):
            role = "macro_enabled_calculation_workbook"
            counts["xlsm_macro_workbooks"] += 1
        elif lower.endswith(".xlsx"):
            role = "input_or_output_workbook"
            counts["xlsx_input_files"] += 1
        elif lower.endswith(".zip"):
            role = "spreadsheet_file_set_archive"
            counts["zip_archives"] += 1
        elif lower.endswith(".pdf"):
            role = "application_guide_or_reference_document"
            counts["pdf_guides"] += 1
        macro_enabled = bool(item.get("macro_enabled", lower.endswith(".xlsm")))
        if macro_enabled:
            counts["macro_enabled_declared"] += 1
        item["role"] = role
        item["macro_enabled"] = macro_enabled
        item["validation_priority"] = "after_external_code" if role != "external_code" else "first"
        classified.append(item)
        counts["total"] += 1
    return {"source_files": classified, "counts": counts}


build_external_excel_source_manifest_7_3.__doc__ = _doc(
    "Classify submitted external code, Excel input files, macro workbooks, workbook archives, and guides.",
    "ISO52016_PROC_7_3_EXCEL_SOURCE_MANIFEST",
    "manifest = classify(file_name extension, macro flag, role metadata).",
    "dict[str, object] source-file manifest",
    "tests/test_external_validation_intake.py::test_excel_source_manifest_classifies_macro_and_input_files",
    "File classification is metadata-only and does not execute workbook formulas or VBA macros.",
    "build_external_excel_source_manifest_7_3([{'file_name':'Demo.xlsm'}])['counts']['xlsm_macro_workbooks']",
    "1",
)


def build_validation_discrepancy_taxonomy_7_3() -> list[dict[str, str]]:
    return [
        {"class": "PACKAGE_BUG", "meaning": "The generated ISO 52016-1 package is inconsistent with the standard or validated reference mapping."},
        {"class": "EXTERNAL_CODE_BUG", "meaning": "The submitted detailed code is inconsistent with the standard, its declared input schema, or a controlled smoke/reference case."},
        {"class": "EXCEL_REFERENCE_ISSUE", "meaning": "The workbook contains stale values, formula/macro issues, hidden assumptions, unit problems, or known errata."},
        {"class": "INPUT_MAPPING_ERROR", "meaning": "The compared tools were not run with the same geometry, climate, solar, schedule, control, or boundary inputs."},
        {"class": "STANDARD_INTERPRETATION_DIFFERENCE", "meaning": "The discrepancy follows from an explicit method choice, Annex A/B choice, regional default, or interpretation difference."},
        {"class": "TOLERANCE_ONLY", "meaning": "The difference is inside the accepted numerical tolerance policy once units and conventions are aligned."},
        {"class": "UNRESOLVED_NEEDS_REVIEW", "meaning": "The evidence is insufficient to assign responsibility."},
    ]


build_validation_discrepancy_taxonomy_7_3.__doc__ = _doc(
    "Return the discrepancy classes used for code-first and Excel-second validation.",
    "ISO52016_PROC_7_3_DISCREPANCY_TAXONOMY",
    "classes = controlled categorical labels for comparing package, external code, and spreadsheet results.",
    "list[dict[str, str]] discrepancy classes",
    "tests/test_external_validation_intake.py::test_discrepancy_taxonomy_contains_mapping_error",
    "The taxonomy classifies discrepancies but does not itself resolve them.",
    "any(row['class'] == 'INPUT_MAPPING_ERROR' for row in build_validation_discrepancy_taxonomy_7_3())",
    "True",
)


def build_external_validation_plan_7_3() -> list[dict[str, Any]]:
    return [
        {"phase": "A", "name": "source_register", "order": 1, "status": "implemented_in_v0_67", "outputs": ["source manifest", "hashes", "roles", "macro flags"]},
        {"phase": "B", "name": "external_code_static_intake", "order": 2, "status": "implemented_in_v0_67", "outputs": ["syntax status", "function inventory", "runtime-global diagnostics"]},
        {"phase": "C", "name": "external_code_smoke_adapter", "order": 3, "status": "partly_implemented_in_v0_67", "outputs": ["synthetic smoke-result normalization", "readiness blockers"]},
        {"phase": "D", "name": "neutral_case_schema_mapping", "order": 4, "status": "planned_next", "outputs": ["case 600/640/900/940 mapping", "weather/solar route mapping"]},
        {"phase": "E", "name": "excel_macro_workbook_validation", "order": 5, "status": "planned_after_code", "outputs": ["macro run log", "Output_details extraction", "formula/value diff"]},
        {"phase": "F", "name": "three_way_comparison", "order": 6, "status": "planned_after_excel_intake", "outputs": ["package vs external code vs Excel comparison", "discrepancy class"]},
    ]


build_external_validation_plan_7_3.__doc__ = _doc(
    "Build the code-first, Excel-second validation plan for v0.67 onward.",
    "ISO52016_PROC_7_3_EXTERNAL_VALIDATION_PLAN",
    "plan = ordered phases: source register → code static/smoke checks → neutral schema → Excel macro validation → three-way comparison.",
    "list[dict[str, object]] validation phases",
    "tests/test_external_validation_intake.py::test_validation_plan_is_code_first_then_excel",
    "The plan does not run all phases in v0.67; it gates later phases explicitly.",
    "build_external_validation_plan_7_3()[1]['name']",
    "'external_code_static_intake'",
)


def summarize_external_validation_intake_v0_67(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = load_external_validation_intake_metadata_v0_67()
    data = dict(input_data or {})
    code_text = data.get("code_text")
    code_inventory = metadata.get("external_code_static_inventory")
    if isinstance(code_text, str) and code_text.strip():
        code_inventory = build_external_code_static_inventory_7_3(code_text)
    smoke_result = data.get("external_code_smoke_result") or metadata.get("external_code_smoke_result")
    readiness = assess_external_code_execution_readiness_7_3(_as_mapping(code_inventory, "code_inventory"), smoke_result if isinstance(smoke_result, Mapping) else None)
    source_records = data.get("source_files") or metadata.get("source_files", [])
    manifest = build_external_excel_source_manifest_7_3(source_records)
    return {
        "package_version": PACKAGE_VERSION,
        "standard": STANDARD_NAME,
        "standard_version": STANDARD_VERSION,
        "validation_order": metadata.get("validation_order", ["external_code_first", "excel_files_second"]),
        "status": "external_validation_intake_created_no_final_clause72_pass_claimed",
        "external_code_static_inventory": code_inventory,
        "external_code_readiness": readiness,
        "external_code_smoke_result": smoke_result,
        "source_manifest": manifest,
        "discrepancy_taxonomy": build_validation_discrepancy_taxonomy_7_3(),
        "validation_plan": build_external_validation_plan_7_3(),
        "known_limitations": metadata.get("known_limitations", []),
        "next_step": "v0.68_external_code_to_neutral_case_schema_mapping_and_case600_adapter",
    }


summarize_external_validation_intake_v0_67.__doc__ = _doc(
    "Summarize v0.67 external detailed-solver and Excel validation intake.",
    "ISO52016_PROC_7_3_EXTERNAL_VALIDATION_INTAKE_SUMMARY",
    "summary = f(metadata, optional code_text inventory, optional smoke_result, source manifest, discrepancy taxonomy, ordered plan).",
    "dict[str, object] external validation-intake summary",
    "tests/test_external_validation_intake.py::test_summary_uses_metadata_manifest_and_does_not_claim_validation",
    "The summary is an intake gate only; it does not compare final BESTEST results.",
    "summarize_external_validation_intake_v0_67()['validation_order'][0]",
    "'external_code_first'",
)


def write_external_validation_intake_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    if not isinstance(file_stem, str) or not file_stem:
        raise ValueError("file_stem must be a non-empty string")
    summary_map = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(summary_map, indent=2, ensure_ascii=False), encoding="utf-8")
    code_inventory = _as_mapping(summary_map.get("external_code_static_inventory", {}), "external_code_static_inventory")
    readiness = _as_mapping(summary_map.get("external_code_readiness", {}), "external_code_readiness")
    manifest = _as_mapping(summary_map.get("source_manifest", {}), "source_manifest")
    counts = _as_mapping(manifest.get("counts", {}), "source_manifest.counts")
    md_lines = [
        "# v0.67 external detailed-solver and Excel validation intake",
        "",
        f"Package version: `{summary_map.get('package_version')}`",
        "",
        "## Status",
        "",
        f"- Intake status: `{summary_map.get('status')}`",
        f"- Validation order: `{', '.join(summary_map.get('validation_order', []))}`",
        f"- Final Clause 7.2 validation claimed: `False`",
        "",
        "## External code intake",
        "",
        f"- Syntax valid: `{code_inventory.get('syntax_valid')}`",
        f"- Source SHA-256: `{code_inventory.get('source_sha256')}`",
        f"- Functions found: `{len(code_inventory.get('functions', []))}`",
        f"- Entrypoints present: `{', '.join(code_inventory.get('entrypoints_present', []))}`",
        f"- Runtime globals requiring injection: `{', '.join(code_inventory.get('runtime_globals_not_defined_at_module_level', []))}`",
        f"- Readiness status: `{readiness.get('status')}`",
        f"- Readiness blockers: `{', '.join(readiness.get('blockers', []))}`",
        f"- Readiness warnings: `{', '.join(readiness.get('warnings', []))}`",
        "",
        "## Submitted workbook/source manifest",
        "",
        f"- Total files: `{counts.get('total')}`",
        f"- Code files: `{counts.get('code_files')}`",
        f"- XLSX input/output workbooks: `{counts.get('xlsx_input_files')}`",
        f"- XLSM macro-enabled workbooks: `{counts.get('xlsm_macro_workbooks')}`",
        f"- ZIP archives: `{counts.get('zip_archives')}`",
        f"- PDF guides: `{counts.get('pdf_guides')}`",
        "",
        "## Next step",
        "",
        f"`{summary_map.get('next_step')}`",
    ]
    md_path.write_text("\n".join(md_lines) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}


write_external_validation_intake_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the v0.67 external validation-intake summary.",
    "ISO52016_PROC_7_3_WRITE_EXTERNAL_VALIDATION_INTAKE_REPORT",
    "files = write(JSON(summary), Markdown(summary headline metrics)).",
    "dict[str, str] report file paths",
    "tests/test_external_validation_intake.py::test_write_report_files",
    "Report writing preserves summary metadata but does not execute external code or Excel macros.",
    "write_external_validation_intake_report_files({'package_version':'v','status':'s','validation_order':[],'external_code_static_inventory':{},'external_code_readiness':{},'source_manifest':{'counts':{}}}, tmp_path, 'r')['json'].endswith('.json')",
    "True",
)
