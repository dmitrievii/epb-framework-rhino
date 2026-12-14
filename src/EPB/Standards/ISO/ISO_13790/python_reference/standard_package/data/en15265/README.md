# EN 15265 hourly climate data integration

ISO 13790 Annex J uses EN 15265:2007 Test Case 6 for the simple-hourly worked example. ISO 13790 includes Table J.3 monthly reference results, but the hourly climate data are located in EN 15265 and are intentionally not bundled here.

## Add data file

Place the hourly data here:

```text
data/en15265/en15265_case6_hourly.csv
```

Required columns:

```text
hour_index,month,day_of_week,hour_of_day,theta_e_degC,solar_west_w_m2
```

Optional columns:

```text
solar_north_w_m2,solar_east_w_m2,solar_south_w_m2,solar_horizontal_w_m2,solar_height_deg,solar_azimuth_deg
```

Requirements:

- exactly 8760 rows;
- `hour_index` exactly 1..8760 in order;
- `month` in 1..12;
- `day_of_week` in 1..7; document the convention used by the source data;
- `hour_of_day` in 0..23 or 1..24; document the convention used by the source data;
- all required numeric fields populated.

After adding the file, run:

```bash
python main.py
python -m pytest -q
```

The final report will show whether the data file is present and schema-valid. The Annex J simple-hourly reproduction path can then compare monthly heating/cooling/internal-gain results against Table J.3.
