# Docstring API generation plan

Package version: `v1.0_final_audit_validated`

All public functions and dataclasses use structured docstrings with standard references, audit IDs, units, sign conventions, assumptions, limitations, examples and test references. `tests/test_docstrings.py` enforces the required sections.

Future automatic documentation generation can parse these docstrings to build API pages grouped by:

1. equation kernels;
2. table/reference-data accessors;
3. coefficient builders;
4. sensible load-control and time-series tools;
5. latent-moisture time-series tools;
6. runners and audit/report utilities.
