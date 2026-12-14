# v0.94 Monthly raw-input chain gap audit

The monthly method route is currently a **preprocessed-input helper chain**. The core monthly equations and cached `.xlsm` monthly-method consistency checks have passed for BEST600 v3.00 and BEST940 v2.93, but the package must not yet claim a full raw workbook/preprocessor input to `Output_m` monthly solver route.

Required next implementation areas:

1. Monthly preprocessor contract schemas.
2. Monthly public API dataclasses.
3. Monthly preprocessor orchestrator.
4. Monthly solver facade.
5. Climate/solar monthly aggregation from ISO 52010-1.
6. Envelope, ground, transparent-element and capacity binding from external preprocessors.
7. Intermittency / long-unoccupied branch selection.
8. BEST600/BEST940 raw `.xlsm` monthly-input extraction to monthly contracts and validation against `Calc_H_m`, `Calc_C_m`, and `Output_m`.

Recommended next version: `v0.95_monthly_preprocessor_contract_schemas_and_facade_stub`.
