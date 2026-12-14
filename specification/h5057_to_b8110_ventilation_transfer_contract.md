# H 5057 to B 8110 ventilation transfer contract

## Purpose

B 8110-6-1 equations (42) and (43) require mean monthly mechanical air-change rates. The calculation
of the RLT operating balance remains an H 5057 responsibility. The two modules exchange only the
following immutable object:

```text
NonResidentialRltAirChangeTransfer
├── VentilationId
├── HeatingAirChangeRates[12]  1/h
├── CoolingAirChangeRates[12]  1/h
└── SourceId
```

## Reference volume

Both monthly vectors refer to the mechanically served effective air volume of the associated
`VentilationDefinition`, not to the gross building volume and not to the full effective volume when the
system is mixed.

## Contract rules

- exactly one transfer per mechanical or mixed non-residential ventilation definition;
- no transfer is required for a purely natural definition;
- all 12 values must be finite and non-negative;
- `SourceId` must identify the H 5057 result or validation fixture;
- no fan energy, heating energy, cooling energy, humidification energy or supply-air temperature is
  transferred through this contract;
- B 8110 does not modify the transferred monthly rates.

## Validation fixtures

Before the H 5057 production module exists, B 8110-6-2 fixtures may supply the transfer explicitly.
The fixture source ID must be preserved in the calculation trace so that test-supplied values cannot be
mistaken for H 5057 production results.
