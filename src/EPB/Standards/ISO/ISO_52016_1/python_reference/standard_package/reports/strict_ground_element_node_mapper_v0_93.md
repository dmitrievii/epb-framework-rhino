# v0.93 — strict ground element node mapper

Package version: `v0.93_strict_ground_element_node_mapper_and_ground_contract_extension`

## Strict ground policy

- Strict ISO 52016-1 ground-node route active: `True`
- Equivalent-boundary ground route allowed: `False`
- Simplified ground facade removed from public contract: `True`

## Equations used by mapper

- Eq. 48 used: `True`
- Eq. 49 used: `True`
- Eq. 50 used: `True`

## Example mapped values

- h_pl2: `1.0` W/(m²·K)
- combined virtual-ground conductance: `0.25` W/(m²·K)

## Remaining controlled omissions / dummies

- preprocessor_orchestrator_stub: controlled_stub — Bind SolverInputContract to the existing hourly solver facade in v0.94 or later.
- BEST640/BEST900 Clause 7.2: validation_pending — Resume case validation after facade contracts are stable.
- Annex F Method 2 direct/diffuse shading: external_reference_required — Connect ISO 52022/solar-shading preprocessor through transparent/adaptive contracts.
- Annex G dynamic transparent product-property route: external_reference_required — Connect ISO 52022 / ISO 52016-3 preprocessors through transparent/adaptive contracts.
- Clause 6.5.10 supply-air moisture dependency: external_reference_required — Connect ventilation/moisture preprocessor before latent route claims.
- Monthly raw-input chain: partly helper_based — Monthly method passed cached workbook core checks, but full preprocessor-to-monthly raw chain is not yet claimed.

## Next step

`v0.94_solver_facade_binding_from_contracts_to_existing_hourly_time_loop_without_external_package_runtime_dependency`
