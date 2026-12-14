# Latent moisture report - minimal_latent_moisture_time_series_case

Model scope: ISO 52017-1 Formulae (33)-(34) hourly/subhourly latent-moisture post-processing support.

Time interval [s]: `3600.0`
Previous-state mode: `carry_forward_solution`
Latent heat of vaporization [J/kg]: `2466000.0`
Initialization included in reported totals: `False`
Initialization steps: `1`
Actual steps: `2`

## Actual period

- Humidification mass: `0.6047999999999999` kg
- Dehumidification mass magnitude: `0.3671999999999997` kg
- Signed moisture mass: `0.23760000000000017` kg
- Humidification latent energy: `0.41428799999999993` kWh
- Dehumidification latent energy magnitude: `0.2515319999999998` kWh
- Formula (33) ventilation latent heat, actual period: `-0.20714400000000008` kWh

## Reported totals

- Humidification mass: `0.6047999999999999` kg
- Dehumidification mass magnitude: `0.3671999999999997` kg
- Signed latent energy: `0.16275600000000012` kWh

Notes:
- Actual-period and initialization/warm-up moisture loads are aggregated separately.
- Initialization loads are excluded from reported totals unless explicitly requested.
- Ventilation latent heat flow from Formula (33) is reported separately from humidification/dehumidification load.

## Source latent-moisture time-series run

- Actual moisture loads [kg/s]: `[0.00016799999999999996, -0.00010199999999999992]`
- Actual latent loads [W]: `[414.2879999999999, -251.53199999999978]`

This v0.17 report handles ISO 52017-1 Formulae (33)-(34) with explicit moisture setpoints or prescribed moisture loads. Absorption/desorption remains explicit input or external-reference-required; no material buffering model, relative-humidity conversion, HVAC equipment behavior, multi-zone coupling or BESTEST validation is inferred.
