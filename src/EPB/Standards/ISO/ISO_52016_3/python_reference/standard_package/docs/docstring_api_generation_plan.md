# Docstring API generation plan — ISO 52016-3 v1.0

## Current enforcement

`tests/test_docstrings.py` inspects public functions, public classes and dataclasses in `standard_core` and fails if required docstring sections are missing.

Required function sections:

- `Summary:`
- `Standard reference:`
- `Parameters:`
- `Returns:`
- `Assumptions:`
- `Sign convention:`
- `Unit convention:`
- `Applicability:`
- `Limitations:`
- `Raises:`
- `Examples:`
- `Tests:`
- `Implementation notes:`

Required dataclass sections:

- `Summary:`
- `Standard reference:`
- `Fields:`
- `Validation:`
- `Used by:`

## Generation plan

- Use the structured docstrings as the source for API documentation.
- Generate one API page per module under `standard_core`.
- Link every public function back to the audit ID in the docstring.
- Cross-check generated documentation against `audit_inventory/implementation_map.csv`.
- Keep calculation-core documentation separate from runners and report generation.
