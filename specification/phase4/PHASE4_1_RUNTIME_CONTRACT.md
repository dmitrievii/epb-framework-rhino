# Phase 4.1 runtime contract

## Supported runtime surface

The supported Grasshopper surface consists only of the 52 canonical entries in `grasshopper_component_registry_v1.csv` and the typed contracts in `grasshopper_typed_goo_contract_v1.json`.

Obsolete pre-Phase-4 components are not registered, their GUIDs are not reserved, and old `.gh` definitions are not supported.

## Runtime shell semantics

Each component shell provides:

- frozen component GUID, name, nickname, category and subcategory;
- frozen ordered inputs and outputs, access modes and optionality;
- typed Goo/Param contracts rather than JSON/dictionary/object hand-off;
- a typed diagnostic explaining the functional-completion phase when execution is not yet implemented.

## Functional completion

- panels `01 Project`, `02 Geometry`, `03 Profiles`: Phase 4.2;
- panels `04 Systems`, `04 Systems Advanced`, `05 Renewables`: Phase 4.3;
- panels `06 Calculate`, `07 Results`: Phase 4.4;
- panel `08 Audit`: Phase 4.5.

## Persistence

Root chunk: `IVANCALC_EAW_GOO`

Schema: `GH_IO_CHUNK_V1`

Persistent fields:

- `contract_type_id`;
- `schema_major`, `schema_minor`, `schema_patch`;
- `normative_edition`;
- `core_contract_fingerprint`;
- `payload`.

Result, scenario-result and validation-replay-result Goo values are nonpersistent. A contract-fingerprint mismatch is rejected with `EAW-GH-SER-003`.

## Dependency direction

`Grasshopper/Rhino API → IVANCALC.Eaw.Grasshopper → IVANCALC.Eaw.Grasshopper.Contracts`

Phase 4.1 shells do not duplicate normative equations and do not create a second calculation core.
