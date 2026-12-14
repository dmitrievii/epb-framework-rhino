# EN 15265 integration plan for Annex J simple-hourly reproduction

## Current status

The ISO 13790 package contains:

- the Annex C 5R1C simple-hourly solver;
- the Annex J Table J.3 reference monthly results;
- a strict CSV schema for EN 15265 hourly climate data;
- a loader and validator for 8760-hour data;
- a comparison function against Annex J Table J.3.

The package does **not** include the EN 15265 hourly climate data. Add the data as:

```text
data/en15265/en15265_case6_hourly.csv
```

## Activation steps after adding data

1. Validate schema with `python main.py`.
2. Check the `en15265_integration_status` block in `reports/validation_report.json`.
3. Run `python -m pytest -q`.
4. Use `iso13790.en15265_integration.run_annex_j_simple_hourly_with_en15265_records(...)` with the Annex J / Case 6 network definition.
5. Compare output against Annex J Table J.3 with the supplied comparison helper.

## Caution

Day-of-week and hour-of-day conventions must match the EN 15265 source. Wrong indexing can reproduce annual totals poorly even if the solver equations are correct.

## v0.20 update — uploaded EN 15265 climate data integrated

The user-provided `Climate_15265.xlsx` file has been converted into:

```text
data/en15265/en15265_case6_hourly.csv
```

The CSV contains 8760 hourly records. The required ISO 13790 integration fields are:

```text
hour_index, month, day_of_week, hour_of_day, theta_e_degC, solar_west_w_m2
```

Additional preserved source fields are:

```text
direct_normal_w_m2, diffuse_horizontal_w_m2, solar_time_hour_of_day,
legal_time_offset_h, legal_day_of_week, legal_hour_of_day
```

The package now runs two checks:

1. Aggregation of the EN 15265 hourly climate data against ISO 13790 Annex J Table J.2.
2. Annex C 5R1C simple-hourly calculation against ISO 13790 Annex J Table J.3.

The Table J.3 check is reported with a 10 kWh/month tolerance because the published worked example uses rounded monthly values and the printed simple-hourly input block gives an inertia class rather than every internal dynamic parameter explicitly.
