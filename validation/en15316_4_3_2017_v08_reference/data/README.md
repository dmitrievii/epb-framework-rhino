# Data directory — v0.4_annex_equations_and_procedures

The package keeps source-backed data in separate provenance layers:

- `main_method_tables.json`: main-body method tables.
- `annex_a_application_data.json`: normative Annex A identifiers/schemas/source-populated reference data; blank application/national-choice cells remain blank or external.
- `annex_b_informative_defaults.json`: informative Annex B defaults/reference data, opt-in only.
- `annex_c_pv_reference.json`: informative photovoltaic reference data.
- `annex_f_reference.json`: source-closed informative Annex F tables, including Tables F.1 and F.3 added to the implemented data surface in v0.4.
- `external_reference_requirements.json`: explicit external/national application-data requirements.

Annex B/C/F data are never automatically substituted for Annex A or national/application choices. Source-incomplete Annex B Tables B.2 and B.22 remain explicit blockers.

- `quality_control_requirements.json`: source-bounded Clause 7 report/evidence requirements for Methods 1-6; no invented tolerance.

- `compliance_requirements.json`: Clause 8 Method 1-6 evidence/check requirements.
- `method_cross_clause_map.json`: Method 1-6 input/equation/output/Clause 7/Clause 8 traceability map.
