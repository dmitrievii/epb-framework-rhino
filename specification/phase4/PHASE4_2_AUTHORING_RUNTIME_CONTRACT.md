# Phase 4.2 Authoring Runtime Contract

## Boundary

Phase 4.2 converts Grasshopper authoring data into Rhino-independent SI-domain contracts. It does not duplicate B 8110/H 5056/H 5057/H 5058/H 5059/H 5050 equations.

## Functional flow

`Project + Location + Use Profile -> Zone Use -> Zone -> Constructions/Shading -> Envelope -> Building -> Ventilation/Lighting -> Building Systems -> EAW Model`

## Units

Rhino document length units are converted to metres. Areas and volumes use squared/cubed scale factors. Supported names include metres, millimetres, centimetres, decimetres, kilometres, inches, feet and yards. Unknown units fail back to a visible metres context and must be checked in Rhino.

## Geometry

Test/runtime proxy contracts can supply exact floor area, volume, boundary area, surface area and normal. Real Rhino geometry uses reflection so the core remains free of RhinoCommon references. Surface area/orientation are calculated from Rhino mass properties and `NormalAt`. Zone volume and boundary area are calculated from closed Breps; gross floor area currently uses volume divided by bounding-box height and is explicitly reported.

## Source closure

Opaque U-values and window U/g-values are declared inputs. Material layers supply evidence and resistance diagnostics only. Thermal bridges require `CalculatedDeclared` signed psi/chi until a source-closed table resolver is added. Non-outdoor temperature-correction factors remain source-open under the frozen surface contract.

## Persistence

Persistent typed values serialize the complete concrete payload under `IVANCALC_EAW_GOO/payload/payload_json`, guarded by normative edition and core-contract fingerprint.
