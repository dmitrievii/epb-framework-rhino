# v0.95 monthly preprocessor contract schemas and facade stub

This document freezes the monthly raw-input interface before numerical raw monthly execution is enabled.

## Implemented

- Monthly contract schemas for climate/solar, use profile, element properties, ground, transparent elements, control, solver input, and solver result.
- Monthly public API dataclasses in `standard_core/monthly_preprocessor_contracts.py`.
- Monthly facade stub in `standard_core/monthly_solver_facade_stub.py`.
- Example contract bundle in `examples/monthly_preprocessor_contract_example_v095.json`.

## Not yet claimed

- Raw workbook monthly input to `Output_m` validation.
- Numerical monthly facade execution.
- Automatic long-unoccupied-period branch execution.

## Next step

`v0.96_monthly_preprocessor_orchestrator_and_contract_to_helper_binding`
