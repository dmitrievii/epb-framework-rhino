# WP-23 R7H6 D1B — Direct-plant active dry AHU coil research candidate

## Native evidence
.NET SDK 8.0.423; ordinary Grasshopper stub build and topology test target compiled with 0 warnings and 0 errors. Final coupled suite 226/226 (14 new assertions); generation 130/130; storage 113/113; WP05 R5 matrix 63/63; Stage J/J2 71/71. Total 603 focused assertions. Legacy Stage J2 annual regression 8760/8760 hours PASS, distinct from short combined D1B fixtures. Monolithic build not rerun; Windows/Rhino runtime not tested.

## Executed cases
- Heating, target 30 °C: 0.8 kWh coil delivery, 20.03816134207885 °C actual supply, 0 W emitter delivery (coil priority), 0.22131085763232056 kWh total purchased electricity.
- Shared heating: coil 0.2 kWh, room 399.189763555114 W over one hour (0.399189763555114 kWh); combined 0.599189763555114 kWh under 0.8 kWh capacity.
- Dry cooling: 21.06444569285443 °C supply, 0.8838720000965997 kWh cooling; zero condensate.
- Actual coil ledger/matrix closure, existing passive humidity/CO2, exclusive target, outlet mismatch rejection, wet-coil rejection, failed-hour state immutability all pass.
- During development a new test had a duplicate local variable name (CS0128); corrected before final successful build. Earlier build/test evidence is not represented as final.

## Boundary
See R7H6D1B_README.md. Only ideal sensible coil capacity/approach and direct-only whole-hour plant dispatch are implemented. No competition against storage or DHW yet, no water-side coil UA/flow/return model, no complete ventilation enthalpy ledger. No automatic Zone Manager coil UI materialization. No production Calculate admission. Existing HF1 regression blockers and hydraulic restrictions unchanged. No external normative compliance claim; tests qualify the implemented mathematical/source contracts only.
