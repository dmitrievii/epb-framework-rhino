# EN ISO 52010-1 — Phase 7.7

Country-neutral M1-13 owner for hourly external-climate conversion.

Implemented:

- Formulae (1)–(43);
- solar path and surface incidence;
- GHI/DNI/DHI reconstruction including default Method 1;
- simplified Perez anisotropic-sky transposition;
- ground reflection and circumsolar split;
- optional simplified distant-object direct shading;
- default illuminance Method 1;
- Annex-A choice contract and Annex-B defaults;
- Table 8 and Table 9 data;
- hourly/monthly/annual result contracts;
- EPW external-source adapter without an ISO 15927-4 compliance claim.

Boundaries:

- detailed direct+diffuse shading remains an ISO 52016-1 dependency;
- ISO 15927-4 owns normative preparation of climatic/reference-year source data;
- AT2025 B 8110 climate remains an independent national specialization;
- `ISO52010-SRC-001` preserves normative Perez K=1.014 versus public demo spreadsheet K=1.104;
- `ISO52010-SRC-002` records the printed Formula (20)/(27) cross-reference and Gsol,c description defects.
