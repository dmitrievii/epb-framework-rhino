# Project schema changelog

## 1.2.0

- added `building.referenceFloorAreaBasis`;
- added optional `building.conditionedNetFloorAreaSquareMetres`;
- added optional `useZones[].conditionedNetFloorAreaSquareMetres`;
- default for omitted basis remains `grossFloorAreaFactor` when reading 1.1.0 JSON through C#;
- 1.2.0 schema examples explicitly declare the basis;
- added B 8110 section 5 geometry result contract.

## 1.1.0

- scalar typed identifiers;
- zone-specific external transfers;
- prepared envelope, thermal bridge, airtightness and ventilation contracts.


## 1.4.0

Added to each `VentilationDefinition`:

- `heatRecoveryMoistureEfficiency`;
- `heatRecoveryDuctCorrectionFactor`;
- `mechanicalVentilatedVolumeFraction`;
- `groundHeatExchangerEfficiencyHeating`;
- `groundHeatExchangerEfficiencyCooling`.

Defaults preserve deserialization of earlier project contracts. Canonical schema `1.4.0` requires the
non-null scalar fields so that normalized projects are explicit and deterministic.

## 1.5.0

- added optional `building.numberOfDwellingUnits` for the simplified section 9.3.1.2.2 shading branch;
- added `normativePrecautionaryManual` and `normativeReactiveManual` movable-shading controls from Table 18;
- added optional `shading.lowTotalSolarEnergyTransmittanceJustification`;
- `g_tot < 0.10` is accepted only with the explicit justification required by section 9.4.2;
- active movable-shading modes require an explicit prepared `g_tot` for non-residential cooling calculations;
- added the B 8110 section 9.3 solar-gain result boundary without coupling solar tables to Rhino geometry.
