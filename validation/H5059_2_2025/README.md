# ÖNORM H 5059-2:2025-10 validation — EAW Lighting

The official validation building is a non-residential **office**. For the H 5059 calculation the relevant use-profile inputs are resolved from B 8110-5 by `EAW Zone` / the orchestration core:

- usage profile: `OFFICE`;
- BGF: `3033.8676 m²`;
- maintained illuminance `Em = 380 lx`;
- `tBel,D = 2250 h/a`;
- `tBel,N = 250 h/a`;
- monthly usage days: `23,20,23,22,23,22,23,23,22,23,22,23`.

For all official variants use `Calculation Method = FastTrack`, `Specific Connected Power = 0` so Tables 2–3 / equation (1) are used, and the standard B 8110 room-load luminaire path (`μL=1`) unless explicitly testing B 8110 Table 11 separately.

## Variant 1

Create two `EAW Lighting` definitions referencing the same OFFICE zone:

| Area Share | Luminaire Construction | Lamp Type | Occupancy Control | Constant-Light System | Emergency |
|---:|---|---|---|---|---|
| 90% | `ClosedOpalBatten` | `CompactFluorescentEvg` | `ManualOnOff` | `NonDimmable` | false |
| 10% | `DirectIndirectPendant` | `StandardIncandescent` | `ManualOnOff` | `NonDimmable` | false |

Expected aggregate:

- `BelEB = 32.1 kWh/(m²a)` published (unrounded solver value ≈ `32.1097916667`);
- `QBelEB,a = 97416.9 kWh/a` published;
- monthly kWh: `8329.3, 7242.9, 8329.3, 7967.2, 8329.3, 7967.2, 8329.3, 8329.3, 7967.2, 8329.3, 7967.2, 8329.3`.

## Variant 2

One `EAW Lighting` definition:

| Area Share | Luminaire Construction | Lamp Type | Occupancy Control | Constant-Light System | Emergency |
|---:|---|---|---|---|---|
| 100% | `RasterPrismatic` | `LedUnspecified` | `AutoOnDimmed` | `LedL80DimmableEnclosedSurfaceClean` | true |

Expected:

- `BelEB = 12.5 kWh/(m²a)` published (unrounded ≈ `12.4868310185`);
- `QBelEB,a = 37883.4 kWh/a`;
- monthly kWh: `3239.1, 2816.6, 3239.1, 3098.3, 3239.1, 3098.3, 3239.1, 3239.1, 3098.3, 3239.1, 3098.3, 3239.1`.

## Variant 3

Three definitions:

| Area Share | Luminaire Construction | Lamp Type | Occupancy Control | Constant-Light System | Emergency |
|---:|---|---|---|---|---|
| 80% | `RasterPrismatic` | `LedUnspecified` | `AutoOnDimmed` | `LedL80DimmableEnclosedSurfaceClean` | true |
| 10% | `ClosedOpalBatten` | `FluorescentT16Evg` | `ManualOnOffMotionAutoOff` | `FluorescentOpenSuspendedHfDimmableVeryClean` | true |
| 10% | `DirectIndirectPendant` | `StandardIncandescent` | `ManualOnOff` | `NonDimmable` | true |

Expected:

- `BelEB = 17.7 kWh/(m²a)` published (unrounded ≈ `17.7343278050`);
- `QBelEB,a = 53803.6 kWh/a`;
- monthly kWh: `4600.3, 4000.3, 4600.3, 4400.3, 4600.3, 4400.3, 4600.3, 4600.3, 4400.3, 4600.3, 4400.3, 4600.3`.

The immutable machine-readable oracle is `h5059-2-office-validation.json`. The release gate is `scripts/static_h5059_stage2_audit.py`; compiled C# validation is `tests/IVANCALC.Eaw.H5059.Validation.Tests`.
