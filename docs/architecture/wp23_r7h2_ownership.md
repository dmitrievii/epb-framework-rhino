# R7H2 technical ownership and UI contract

## Scoped editors
| Scope | Entity | Ownership | Editable here | Link |
|---|---|---|---|---|
| Zone | Emitter | Zone | Installed, rated capacity including 0 W, type, local control | Circuit ID |
| Building | Circuit | Building | 35/20 or 75/55 design temperatures, curve, distribution data | Terminal IDs, plant sources |
| Building | Generator | Building | Type, nameplate, performance evidence, dispatch group | Circuit / plant references |
| Building | Storage | Building | Volume, state limits, charging and discharging connections | Generator/circuit IDs |
| Zone | System Set | Assignment only | Zone membership, terminal profile defaults | Building physical assets by ID |

## Migration invariants
1. A physical generator ID has exactly one authoring object in a project.
2. Identical legacy plant definitions can be consolidated, retaining legacy set references only as provenance.
3. Conflicting definitions for the same ID cause a fail-closed migration hold and preserve the source .gh data.
4. Legacy Set membership remains intact and is not translated into generator ownership.
5. Removing a zone emitter does not delete a generator, circuit or storage.
6. Generator/circuit/storage references use physical IDs, not positional indices.

## Physical-solver boundary
R7H2 changes authoring and migration but not the accepted hourly plant dispatch. The R7H1 EawTechnicalSystemModel remains the resolved canonical graph; R7H3–6 will qualify topology, temperature coupling, storage and coupled hourly energy ledger.
