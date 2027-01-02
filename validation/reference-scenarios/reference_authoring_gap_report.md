# GH R2.0 reference authoring gap report

Generated from 48 checked-in monthly fixture files.

## Quantified inventory

- Scenario fixture files: 48
- Historical state slots: 288
- Parameter leaves: 35439
- Blind catalogue: 32 configurations / 192 states

The matrix is conservative: fixture presence does not prove a public Grasshopper field, a connection editor, or an ordinary-Calculate consumer.

## UI01–UI13

| ID | Requirement | Evidence path | Calculation linkage | Status |
|---|---|---|---|---|
| UI01 | Energy services navigation | `ZoneManagerAndAssignmentComponents.cs` | Building/Heating/Cooling/DHW/Ventilation/Lighting workspaces | PARTIAL |
| UI02 | Default system and preserve overrides | `CanonicalSystemAuthoringRuntime.cs` | default materialization and reconciliation | PARTIAL |
| UI03 | Generator editor | `BuildingEquipmentDialog.cs; EquipmentEditor.cs` | generator fields and Apply | PARTIAL |
| UI03.1 | Temperature-dependent performance | `SharedPlantDraft.cs` | heat-pump source/sink fields | UNQUALIFIED |
| UI04 | Distribution circuits | `CanonicalSystemAuthoringRuntime.cs` | circuit reconciliation | PARTIAL |
| UI05 | Storage | `BuildingEquipmentDialog.cs` | storage draft and connections | PARTIAL |
| UI06 | Multiple zone emitters | `ZoneManagerAndAssignmentComponents.cs` | terminal assignment | UNQUALIFIED |
| UI07 | Independent DHW and mixed supply | `NormativeBuildingServiceDrafts.cs` | DHW service drafts | PARTIAL |
| UI08 | Modular AHU builder | `AhuWorkspace.cs` | AHU component authoring | PARTIAL |
| UI09 | Zone ventilation and air distribution | `ZoneManagerAndAssignmentComponents.cs; AhuWorkspace.cs` | ventilation ownership | PARTIAL |
| UI10 | Lighting groups | `ZoneManagerAndAssignmentComponents.cs` | lighting service workspace | UNQUALIFIED |
| UI11 | System controls | `BuildingEquipmentDialog.cs` | operation and dispatch fields | UNQUALIFIED |
| UI12 | Transactional editing | `EquipmentEditor.cs; BuildingEquipmentDialog.cs` | Apply/OK/Cancel | COMPLETE |
| UI13 | Transparent normative usage profiles | `UsageProfiles; NormativeBuildingServiceDrafts.cs` | effective/default values | PARTIAL |

## Verified first improvement

The compact Zone Manager surface now resolves optional inputs by semantic name and persists advanced-input visibility, preserving connected advanced inputs. This is source-qualified by the existing wire-compatibility and UI interface suites; native Rhino UI remains unqualified here.

## Remaining gaps

Parameter-level public authoring, topology connections, temperature-dependent performance maps, lighting-group editing and complete usage-profile transparency require focused native/editor qualification. No hidden validation inputs or historical result substitution are used by these deliverables.
