# v0.91 preprocessor contract schema hardening

ISO 52016-1 remains the hourly zone solver. External standards packages must connect through explicit, versioned, traceable contracts.

## Hardened contract blocks

- `hourly_climate_and_solar` from ISO 52010-1
- `use_profile` from EN 16798-1
- `element_thermal_properties` from ISO 6946 / ISO 13786 / ISO 13789
- `ground_boundary` from ISO 13370
- `transparent_element_properties` from ISO 10077 / ISO 52022
- `adaptive_state` from ISO 52016-3
- `solver_settings` from the orchestration layer
- `solver_result` from the ISO 52016-1 solver

## Public API policy

The public API dataclasses in `standard_core/preprocessor_contracts.py` are the stable names downstream packages should target. Internal helpers remain changeable.

## Claim gate

This step does not validate external package numerical outputs and does not claim full standard validation.
