from __future__ import annotations

import ast
import csv
import json
from pathlib import Path

from standard_core.cross_clause_audit import run_cross_clause_traceability_audit
from standard_core.companion_tr_validation import run_companion_tr_validation

_ALLOWED={"implemented","implemented_as_data","implemented_as_validation_reference","no_code_informative","no_code_explanatory","external_reference_required","not_yet_implemented"}
_REQ_FUNC=["Summary:","Standard reference:","Parameters:","Returns:","Assumptions:","Sign convention:","Unit convention:","Applicability:","Limitations:","Raises:","Examples:","Tests:","Implementation notes:"]
_REQ_DATA=["Summary:","Standard reference:","Fields:","Validation:","Used by:"]


def _read_csv(path: Path) -> list[dict[str,str]]:
    with path.open(encoding="utf-8",newline="") as handle: return list(csv.DictReader(handle))


def _public_docstring_audit(core_dir: Path) -> dict:
    failures=[]; functions=classes=passed=0
    for path in sorted(core_dir.glob("*.py")):
        tree=ast.parse(path.read_text(encoding="utf-8"),filename=str(path))
        for node in tree.body:
            if isinstance(node,(ast.FunctionDef,ast.AsyncFunctionDef)) and not node.name.startswith("_"):
                functions+=1; doc=ast.get_docstring(node) or ""; missing=[x for x in _REQ_FUNC if x not in doc]
                if missing: failures.append({"file":path.name,"name":node.name,"missing":missing})
                else: passed+=1
            elif isinstance(node,ast.ClassDef) and not node.name.startswith("_"):
                classes+=1; doc=ast.get_docstring(node) or ""; is_dataclass=any(isinstance(d,ast.Name) and d.id=="dataclass" for d in node.decorator_list); required=_REQ_DATA if is_dataclass else _REQ_FUNC; missing=[x for x in required if x not in doc]
                if missing: failures.append({"file":path.name,"name":node.name,"missing":missing})
                else: passed+=1
    return {"public_functions_checked":functions,"public_classes_checked":classes,"docstrings_passed":passed,"docstrings_failed":len(failures),"failures":failures}


def _count_test_functions(test_dir: Path) -> int:
    count=0
    for path in test_dir.glob("test_*.py"):
        tree=ast.parse(path.read_text(encoding="utf-8")); count+=sum(isinstance(node,(ast.FunctionDef,ast.AsyncFunctionDef)) and node.name.startswith("test_") for node in tree.body)
    return count


def _function_exists(root: Path,row: dict[str,str]) -> bool:
    if not row.get("planned_function"): return False
    path=root/row["planned_module"]
    if not path.exists(): return False
    names={n.name for n in ast.parse(path.read_text(encoding="utf-8")).body if isinstance(n,(ast.FunctionDef,ast.AsyncFunctionDef))}
    return row["planned_function"] in names


def _mapped_artifact_function_exists(root: Path,row: dict[str,str]) -> bool:
    artifact=row.get("planned_artifact","")
    if "::" not in artifact: return False
    relative,name=artifact.split("::",1); path=root/relative
    if not path.exists(): return False
    names={n.name for n in ast.parse(path.read_text(encoding="utf-8")).body if isinstance(n,(ast.FunctionDef,ast.AsyncFunctionDef))}
    return name in names


def run_final_audit(root_dir: str | Path = ".") -> dict:
    """Run the v0.8 package-wide audit including companion-TR validation-reference replay.

    Summary:
        Run the v0.8 package-wide audit, including equation/table/procedure closure, Method 1-6 cross-clause traceability, both source-PDF identities, companion-TR replay, explicit cross-document conflicts/external dependencies, docstrings, and validation status.

    Standard reference:
        BS EN 15316-4-3:2017, including Clauses 6-8, Annex A.3.3, and package-wide selected equations/tables/procedures.

    Parameters:
        root_dir: Package root directory. Source: caller. Unit: path/no physical unit.

    Returns:
        dict containing equation/table/procedure counts, source identity/gaps, external dependencies, cross-clause results, public-docstring results, validation status, limitations, and audit gates.

    Assumptions:
        Inventory CSV files use the package-defined headers and fixed implementation-status vocabulary; the source manifest identifies both the exact BS EN source PDF and the supplied companion CEN/TR PDF; neither PDF is redistributed.

    Sign convention:
        Not applicable; this audit wrapper does not calculate a physical energy balance.

    Unit convention:
        Not applicable to the audit wrapper; unit conventions are enforced/tested at implemented calculation and compliance-comparison surfaces.

    Applicability:
        Applies to v0.8_companion_TR_validation_and_external_reference_resolution for BS EN 15316-4-3:2017.

    Limitations:
        Passing gates establishes package-internal traceability and validation-reference replay, not a normative validation pass, certification, or legal compliance. The companion TR is informative, Clause 12 reports no validation results, and its source conflicts remain explicit.

    Raises:
        FileNotFoundError: Required inventory/report/source-manifest files are absent. ValueError: An unrecognised implementation status or invalid cross-clause register is present.

    Examples:
        >>> run_final_audit('.')['package_version']
        'v0.8_companion_TR_validation_and_external_reference_resolution'

    Tests:
        tests/test_validation_examples.py, tests/test_compliance_and_cross_clause_audit_v07.py, and tests/test_docstrings.py.

    Implementation notes:
        The companion TR itself is now resolved and replayed. Its listed .xlsm files, published Table B.2 omission, external storage/solar modules, national choices, and qualitative/no-tolerance criteria remain explicit dependencies or limitations; cross-document TR/final-standard conflicts are not silently corrected.
    """
    root=Path(root_dir).resolve()
    equations=_read_csv(root/'audit_inventory/equation_inventory.csv')
    tables=_read_csv(root/'audit_inventory/table_inventory.csv')
    mp=_read_csv(root/'audit_inventory/implementation_map.csv')
    bad=[r for r in equations+tables if r['implementation_status'] not in _ALLOWED]+[r for r in mp if r['status'] not in _ALLOWED]
    if bad:
        raise ValueError(f"Unrecognised status in {len(bad)} row(s)")
    implemented_equations=[r for r in equations if r['implementation_status']=='implemented']
    implemented_tables=[r for r in tables if r['implementation_status'] in {'implemented','implemented_as_data','implemented_as_validation_reference'}]
    unresolved_equations=[r['audit_id'] for r in equations if r['implementation_status']=='not_yet_implemented']
    unresolved_tables=[r['audit_id'] for r in tables if r['implementation_status']=='not_yet_implemented']
    procedures=[r for r in mp if r['item_type']=='procedure']
    implemented_procedures=[r for r in procedures if r['status']=='implemented']
    validation_reference_procedures=[r for r in procedures if r['status']=='implemented_as_validation_reference']
    unresolved_procedures=[r['audit_id'] for r in procedures if r['status']=='not_yet_implemented']
    external_procedures=[r['audit_id'] for r in procedures if r['status']=='external_reference_required']
    source_gaps=[r['audit_id'] for r in mp if r['item_type']=='source_extraction_gap' and r['status'] in {'not_yet_implemented','external_reference_required'}]
    external_dependencies=[r['audit_id'] for r in mp if r['item_type']=='external_dependency' and r['status']=='external_reference_required']
    docstrings=_public_docstring_audit(root/'standard_core')
    validation=run_companion_tr_validation(root)
    source_manifest=json.loads((root/'audit_inventory/source_manifest.json').read_text(encoding='utf-8'))
    cross_clause=run_cross_clause_traceability_audit(root)
    no_code_eqtab=[r for r in equations+tables if r['implementation_status'] in {'no_code_informative','no_code_explanatory'}]
    no_code_map=[r for r in mp if r['status'] in {'no_code_informative','no_code_explanatory'}]
    external_eqtab=[r for r in equations+tables if r['implementation_status']=='external_reference_required']
    external_map=[r for r in mp if r['status']=='external_reference_required']
    compliance_row=next((r for r in mp if r['audit_id']=='EN15316-4-3-PROC-COMPLIANCE'),None)
    gates={
      'all_equation_rows_classified':all(r['implementation_status'] in _ALLOWED for r in equations),
      'all_table_rows_classified':all(r['implementation_status'] in _ALLOWED for r in tables),
      'all_implementation_map_rows_classified':all(r['status'] in _ALLOWED for r in mp),
      'all_implemented_equations_have_real_functions':all(_function_exists(root,r) for r in implemented_equations),
      'all_implemented_procedures_have_real_functions':all(_mapped_artifact_function_exists(root,r) for r in implemented_procedures),
      'all_validation_reference_procedures_have_real_functions':all(_mapped_artifact_function_exists(root,r) for r in validation_reference_procedures),
      'no_not_yet_implemented_equations_tables_or_procedures':not unresolved_equations and not unresolved_tables and not unresolved_procedures,
      'all_public_functions_have_structured_docstrings':docstrings['docstrings_failed']==0,
      'all_implemented_equations_have_normal_boundary_unit_sign_tests':all(r['test_status']=='tested_normal_boundary_unit_sign' for r in implemented_equations),
      'all_implemented_tables_have_existence_lookup_consistency_tests':all(r['test_status']=='tested_existence_lookup_consistency' for r in implemented_tables),
      'all_validation_examples_have_pass_fail_status':all('pass_fail' in case for case in validation.get('cases',[])),
      'all_no_code_equation_table_rows_have_justification':all(bool(r.get('comments','').strip()) for r in no_code_eqtab),
      'all_no_code_map_rows_have_justification':all(bool(r.get('comments','').strip()) for r in no_code_map),
      'all_external_reference_equation_table_rows_have_explanation':all(bool(r.get('comments','').strip()) for r in external_eqtab),
      'all_external_reference_map_rows_have_explanation':all(bool(r.get('comments','').strip()) for r in external_map),
      'clause8_compliance_procedure_implemented':compliance_row is not None and compliance_row.get('status')=='implemented',
      'method1_to_method6_cross_clause_traceability_pass':cross_clause['package_local_pass'] is True,
      'source_pdf_identity_recorded':source_manifest.get('source_sha256')=='fcc2ddc6a391ae97b21d90a6d8fe80ef3a3739c8c74ee61b7c1ace8931b1ca40' and source_manifest.get('source_size_bytes')==2441241 and source_manifest.get('pdf_pages')==108 and source_manifest.get('embedded_in_package') is False,
      'companion_tr_pdf_identity_recorded':source_manifest.get('companion_technical_report',{}).get('sha256')=='9df759c6217660e3cc7db9c009f5c621c201d4136cf8b10c65844bc73bdc4c52' and source_manifest.get('companion_technical_report',{}).get('source_size_bytes')==1619518 and source_manifest.get('companion_technical_report',{}).get('pdf_pages')==48 and source_manifest.get('companion_technical_report',{}).get('embedded_in_package') is False,
      'companion_tr_validation_reference_replayed':validation.get('status')=='COMPANION_TR_REFERENCE_REPLAYED_SOURCE_CONFLICTS_NO_NORMATIVE_TOLERANCE' and len(validation.get('cases',[]))==3,
      'companion_tr_clause12_no_results_preserved':validation.get('source_validation_results_clause_12')=='No results are available.',
      'no_source_validation_tolerance_invented':all(case.get('tolerance') is None and case.get('pass_fail')=='NOT_ASSESSED_NO_SOURCE_TOLERANCE' for case in validation.get('cases',[])),
    }
    result={
      'standard':'BS EN 15316-4-3:2017',
      'package_version':'v0.8_companion_TR_validation_and_external_reference_resolution',
      'audit_gate_status':'INCOMPLETE_PHASE_EXPECTED',
      'source_identity':source_manifest,
      'source_extraction_closure':len(source_gaps)==0,
      'source_extraction_gaps':source_gaps,
      'external_dependencies':external_dependencies,
      'equations':{'total_registered':len(equations),'implemented':len(implemented_equations),'unresolved':len(unresolved_equations),'unresolved_audit_ids':unresolved_equations,'implemented_formula_numbers':[r['equation_number'] for r in implemented_equations]},
      'tables':{'total_registered':len(tables),'implemented_or_reference':len(implemented_tables),'no_code':sum(r['implementation_status'] in {'no_code_informative','no_code_explanatory'} for r in tables),'external_reference_required':sum(r['implementation_status']=='external_reference_required' for r in tables),'unresolved':len(unresolved_tables),'unresolved_audit_ids':unresolved_tables},
      'procedures':{'total_registered':len(procedures),'implemented':len(implemented_procedures),'implemented_as_validation_reference':len(validation_reference_procedures),'external_reference_required':len(external_procedures),'external_reference_audit_ids':external_procedures,'unresolved':len(unresolved_procedures),'unresolved_audit_ids':unresolved_procedures},
      'cross_clause_audit':cross_clause,
      'public_api_docstrings':docstrings,
      'test_functions_detected':_count_test_functions(root/'tests'),
      'validation':validation,
      'gates':gates,
      'known_limitations':[
        'CEN/TR 15316-6-6:2017 is informative and explicitly contains no normative provision; its worked examples are validation references, not an independent normative acceptance specification.',
        'CEN/TR 15316-6-6 Clause 12 states that no validation-test results are available and supplies no numerical tolerance. v0.8 therefore reports printed-precision replay diagnostics but leaves normative pass/fail not assessed.',
        'The three accompanying .xlsm spreadsheets listed in CEN/TR 15316-6-6 Clause 11 are not supplied. Hidden spreadsheet precision and spreadsheet-specific branch behavior cannot be authoritatively reconstructed.',
        'Method 2 companion examples contain cross-document inconsistencies: printed Hloop=5.73 does not reproduce final Formula (34) from displayed inputs, and printed Vsto;sol values conflict with final Formula (30)/printed fsto behavior.',
        'Method 3 Table 9 applies auxiliary pump/controller branching opposite to final Clause 6.1.3.4.3 and prints Wh-magnitude values in a column labelled kWh. The core final-standard implementation is not changed to mimic the TR.',
        'Formula (58) remains explicitly unit-normalized in the core because its declared kWh, kg/s and J/(kg K) units are not dimensionally self-contained; Table 9 does not resolve that issue without the spreadsheet and hidden precision.',
        'The published informative Table B.2 omits the worst-case a1 value for an evacuated tubular collector with flat absorber; the data surface preserves that cell as null.',
        'Method 3 storage physics remains an external EN 15316-5 callback; v0.8 validates source-visible collector-loop equations, not the external storage model itself.',
        'Normative Annex A national/application choices are not populated automatically from informative Annex B defaults.',
        'Clause 8.2.3 same-range/order wording remains qualitative with no numerical threshold, and Clause 8 checklist completion is not certification or a legal compliance determination.'
      ],
      'required_implementation_wording':'Implemented and tested the selected equations, tables, and procedures from BS EN 15316-4-3:2017, with traceability and validation status documented in the audit report.'
    }
    reports=root/'reports'
    reports.mkdir(exist_ok=True)
    (reports/'final_audit_report.json').write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
    md=[
      '# Final Audit Report — v0.8_companion_TR_validation_and_external_reference_resolution','',
      f"Standard: **{result['standard']}**",'',
      f"Audit gate status: **{result['audit_gate_status']}**",'',
      'This release resolves and replays the supplied CEN/TR 15316-6-6:2017 worked examples as informative validation references, while preserving cross-document conflicts and the absence of a source-defined tolerance. It does not claim certification, legal compliance, or a normative validation pass.','',
      '## Source identity','',
      f"- SHA-256: `{source_manifest['source_sha256']}`",
      f"- Size: {source_manifest['source_size_bytes']} bytes",
      f"- PDF pages: {source_manifest['pdf_pages']}",
      '- Clause 8 visually verified: PDF page 56 / printed page 54',
      f"- Companion TR SHA-256: `{source_manifest['companion_technical_report']['sha256']}`",
      f"- Companion TR size/pages: {source_manifest['companion_technical_report']['source_size_bytes']} bytes / {source_manifest['companion_technical_report']['pdf_pages']} pages",
      '- Companion TR worked examples visually verified: PDF pages 27-31; Clause 11-13: PDF page 35','',
      '## Equation status','',
      f"- Total registered equations/formula rows: {result['equations']['total_registered']}",
      f"- Implemented equations: {result['equations']['implemented']}",
      f"- Unresolved equations: {result['equations']['unresolved']}",'',
      '## Table status','',
      f"- Total registered tables: {result['tables']['total_registered']}",
      f"- Implemented/reference tables: {result['tables']['implemented_or_reference']}",
      f"- External-reference tables: {result['tables']['external_reference_required']}",
      f"- Unresolved tables: {result['tables']['unresolved']}",'',
      '## Procedure status','',
      f"- Total registered procedures: {result['procedures']['total_registered']}",
      f"- Implemented procedures: {result['procedures']['implemented']}",
      f"- Validation-reference procedures: {result['procedures']['implemented_as_validation_reference']}",
      f"- External-reference procedures: {result['procedures']['external_reference_required']}",
      f"- Unresolved procedures: {result['procedures']['unresolved']}",'',
      '## Cross-clause Method 1-6 audit','',
      f"- Package-local cross-clause PASS: {cross_clause['package_local_pass']}",
      *[f"- Method {mid}: {'PASS' if item['package_local_pass'] else 'FAIL'} — {item['calculation_clause']} -> {item['quality_control_clause']} -> {item['compliance_clause']}" for mid,item in cross_clause['methods'].items()],'',
      '## Explicit source blockers','',
      *[f'- `{x}`' for x in source_gaps],'',
      '## Explicit external dependencies','',
      *[f'- `{x}`' for x in external_dependencies],'',
      '## Verification gates','',
      *[f"- {'PASS' if ok else 'FAIL'} — {name}" for name,ok in gates.items()],'',
      '## Public API docstrings','',
      f"- Public functions checked: {docstrings['public_functions_checked']}",
      f"- Public classes checked: {docstrings['public_classes_checked']}",
      f"- Docstrings passed: {docstrings['docstrings_passed']}",
      f"- Docstrings failed: {docstrings['docstrings_failed']}",'',
      '## Validation status','',
      f"- {validation['status']}",'',
      '## Known limitations','',
      *[f'- {x}' for x in result['known_limitations']],'',
      '## Required implementation wording','',
      result['required_implementation_wording'],'',
      'For v0.8, this statement applies only to items explicitly classified as implemented/implemented_as_data/implemented_as_validation_reference. The companion TR replay does not create a normative tolerance or legal compliance claim; external spreadsheets, the Table B.2 omission, external storage/solar modules, national choices, and qualitative criteria remain explicit limitations.',''
    ]
    (reports/'final_audit_report.md').write_text('\n'.join(md),encoding='utf-8')
    return result
