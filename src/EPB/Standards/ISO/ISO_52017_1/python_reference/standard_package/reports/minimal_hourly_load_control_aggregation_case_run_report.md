# Time-series aggregation report - minimal_hourly_load_control_aggregation_case

Model scope: ISO 52017-1 generic hourly/subhourly sensible-load post-processing support.

Initialization included in reported totals: `False`
Initialization steps: `1`
Actual steps: `2`
Included steps in reported totals: `2`

## Actual period

- Heating energy: `1.1225000000000789` kWh
- Cooling energy magnitude: `0.0` kWh
- Signed energy: `1.1225000000000789` kWh
- Peak heating load: `652.5000000000423` W
- Peak cooling load: `0.0` W

## Reported totals

- Heating energy: `1.1225000000000789` kWh
- Cooling energy magnitude: `0.0` kWh
- Signed energy: `1.1225000000000789` kWh
- Peak heating load: `652.5000000000423` W
- Peak cooling load: `0.0` W

## Initialization period

- Heating energy: `0.5300000000000427` kWh
- Cooling energy magnitude: `0.0` kWh
- Signed energy: `0.5300000000000427` kWh

Notes:
- Actual-period and initialization/warm-up loads are aggregated separately.
- Initialization loads are excluded from reported totals unless explicitly requested.

## Source time-series run

- Previous-state mode: `carry_forward_solution`
- Actual sensible loads [W]: `[652.5000000000423, 470.0000000000366]`

This v0.17 report integrates W to kWh using the explicit constant time interval and keeps initialization/warm-up loads auditable. It does not derive schedules, airflow rates, HVAC equipment behavior, ground coupling, multi-zone coupling or BESTEST validation.
