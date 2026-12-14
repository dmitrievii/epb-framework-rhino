# ISO 13790 package — model capabilities and input requirements

Package status: `v0.21_model_documentation_and_input_schemas`.

This document describes the calculation models available in the package, the results they can deliver, and the minimum input data needed to run one monthly case and one simple-hourly 5R1C case. It is written as package-facing documentation, not as a replacement for ISO 13790:2008.

## 1. Available models

### 1.1 Monthly / seasonal quasi-steady-state model

The monthly model calculates heating and cooling energy needs from monthly heat-transfer terms, monthly heat gains, utilization factors, and indoor-condition corrections.

Main modules used:

| Package module | ISO 13790 source | Role |
|---|---|---|
| `boundaries_zones.py` | Clause 6 | building boundary, zoning, conditioned floor area, area-weighted setpoints |
| `energy_need.py` | Clause 7 | monthly/seasonal heating and cooling need workflow |
| `transmission.py` | Clause 8 | transmission heat-transfer coefficients and heat-transfer quantity |
| `ventilation.py` | Clause 9 | ventilation heat-transfer coefficients and heat-transfer quantity |
| `internal_gains.py` | Clause 10 | internal gains and recoverable system losses |
| `solar_gains.py` | Clause 11 | solar gains through glazed, opaque and special elements |
| `dynamic_parameters.py` | Clause 12 | time constant and monthly utilization factors |
| `indoor_conditions.py` | Clause 13 | setpoints, intermittency and unoccupied-period corrections |
| `energy_use.py` | Clause 14 | annual aggregation and system energy-use interface |

The simplest valid monthly input interface is an **aggregated heat-balance interface**: for each month, provide `Q_tr`, `Q_ve`, `Q_int`, `Q_sol`, and the appropriate utilization factors. More detailed raw-input interfaces are possible by calling Clauses 8–12 upstream.

### 1.2 Simple-hourly 5R1C model

The simple-hourly model is the Annex C 5R1C model. It solves one thermal zone using five conductances and one thermal capacitance.

Main modules used:

| Package module | ISO 13790 source | Role |
|---|---|---|
| `annex_c.py` | Annex C | one-hour and multi-hour 5R1C calculation |
| `dynamic_parameters.py` | Clause 12 | mass area, mass capacity and conductance split |
| `transmission.py` | Clause 8 | upstream derivation of `H_tr,w` and `H_tr,op` |
| `ventilation.py` | Clause 9 | upstream derivation of `H_ve` and `theta_sup` |
| `internal_gains.py` | Clause 10 | upstream derivation of hourly `Phi_int` |
| `solar_gains.py` | Clause 11 | upstream derivation of hourly `Phi_sol` |
| `en15265_integration.py` | EN 15265 integration scaffold | 8760-hour climate file loading and Annex J comparison hook |

The minimum Annex C input interface is a **network + hourly forcing interface**: network parameters are fixed for the zone or updated per hour, and each hour supplies external/supply temperature, internal gains, solar gains, setpoints and available power.

### 1.3 Supporting models and registries

| Module | Role |
|---|---|
| `annex_a.py` | reference-route selection for CEN / non-CEN standards |
| `annex_b.py` | thermally coupled multi-zone helper equations |
| `annex_d.py` | alternative monthly cooling formulation |
| `annex_e.py` | special solar/heat-transfer elements |
| `annex_f.py` | climate-data contracts and period lengths |
| `annex_g.py` | simplified informative defaults |
| `annex_h.py` | accuracy and validation diagnostics |
| `annex_i.py` | informative derivation of utilization factors |
| `annex_j.py` | worked-example reference data and monthly validation |
| `annex_k.py` | flow-chart metadata and balance decomposition helpers |
| `final_audit.py` | row-by-row implementation/classification audit |
| `reporting.py` | calculation report schemas and markdown rendering helpers |

## 2. Results deliverable by the models

### 2.1 Monthly / annual results

| Result | Typical unit | Source/module |
|---|---:|---|
| monthly transmission heat transfer, `Q_tr` | kWh or MJ | Clause 8 |
| monthly ventilation heat transfer, `Q_ve` | kWh or MJ | Clause 9 |
| monthly total heat transfer, `Q_ht` | kWh or MJ | Clause 7 |
| monthly internal gains, `Q_int` | kWh or MJ | Clause 10 |
| monthly solar gains, `Q_sol` | kWh or MJ | Clause 11 |
| monthly total gains, `Q_gn` | kWh or MJ | Clause 7 |
| heating gain utilization factor, `eta_H_gn` | dimensionless | Clause 12 |
| cooling loss utilization factor, `eta_C_ls` | dimensionless | Clause 12 |
| monthly heating need, `Q_H,nd` | kWh or MJ | Clause 7 |
| monthly cooling need, `Q_C,nd` | kWh or MJ | Clause 7 |
| annual heating/cooling need | kWh/year or MJ/year | Clause 14 |
| system energy use via efficiency interface | kWh/year or MJ/year | Clause 14 |

### 2.2 Simple-hourly 5R1C results

| Result | Unit | Source/module |
|---|---:|---|
| actual heating/cooling power need, `Phi_HC,nd,ac` | W | Annex C |
| hourly heating/cooling energy need, `Q_HC,nd` | MJ or kWh after conversion | Annex C |
| air temperature, `theta_air` | °C | Annex C |
| surface/central-node temperature, `theta_s` | °C | Annex C |
| mass-node temperature, `theta_m` | °C | Annex C |
| operative temperature, `theta_op` | °C | Annex C |
| heating/cooling mode | text enum | Annex C |
| available-power limitation flag | boolean | Annex C |

### 2.3 Audit and validation results

| Result | Output file |
|---|---|
| validation report | `reports/validation_report.md`, `reports/validation_report.json` |
| final audit report | `reports/final_audit_report.md`, `reports/final_audit_report.json` |
| row-by-row audit classification | `reports/final_audit_classification_matrix.csv` |
| Annex J monthly comparison | inside validation report |
| EN 15265 / Annex J simple-hourly comparison | inside validation report when climate file is present |

## 3. Input-data requirements

## 3.1 Monthly case input schema

Machine-readable schema:

```text
schemas/monthly_case.schema.json
```

Example instance:

```text
examples/monthly_case_example.json
```

The schema describes the minimum **aggregated monthly heat-balance interface**. It is suitable when upstream modules or external preprocessing already provide monthly `Q_tr`, `Q_ve`, `Q_int`, `Q_sol`, and utilization factors.

Minimum required fields:

| Field | Unit | Description |
|---|---:|---|
| `metadata.case_id` | — | unique case name |
| `metadata.standard` | — | expected `ISO 13790:2008` |
| `units.energy` | — | `kWh` or `MJ`; all monthly energy fields must use this unit consistently |
| `zones[].zone_id` | — | thermal-zone identifier |
| `zones[].conditioned_floor_area_m2` | m² | conditioned floor area |
| `zones[].months[]` | — | 12 monthly records |
| `months[].q_tr` | selected energy unit | transmission heat transfer |
| `months[].q_ve` | selected energy unit | ventilation heat transfer |
| `months[].q_int` | selected energy unit | internal gains |
| `months[].q_sol` | selected energy unit | solar gains |
| `months[].eta_h_gn` | — | heating gain utilization factor |
| `months[].eta_c_ls` | — | cooling loss utilization factor |

Optional monthly fields:

| Field | Use |
|---|---|
| `q_h_nd_interm` | precomputed intermittent heating need from Clause 13 |
| `q_c_nd_interm` | precomputed intermittent cooling need from Clause 13 |
| `heating_intermittent` | dispatch to Eq. (4) instead of continuous Eq. (3) |
| `cooling_intermittent` | dispatch to Eq. (6) instead of continuous Eq. (5) |
| `theta_e_deg_c` | external temperature for reporting/diagnostics |
| `period_duration_ms` | monthly period duration in megaseconds |
| `notes` | free-text audit note |

### 3.2 Simple-hourly 5R1C input schema

Machine-readable schema:

```text
schemas/simple_hourly_5r1c_case.schema.json
```

Example instance:

```text
examples/simple_hourly_5r1c_case_example.json
```

The schema describes the minimum **Annex C network + hourly forcing interface**. A real annual run should provide either 8760 `hours[]` records or a `climate_file_path` plus documented rules for generating the hourly records.

Minimum required fields:

| Field | Unit | Description |
|---|---:|---|
| `metadata.case_id` | — | unique case name |
| `metadata.standard` | — | expected `ISO 13790:2008` |
| `network.area_floor_m2` | m² | conditioned floor area |
| `network.area_total_internal_m2` | m² | total internal surface area |
| `network.area_mass_m2` | m² | effective mass area |
| `network.heat_capacity_m_j_k` | J/K | internal heat capacity |
| `network.h_tr_w_w_k` | W/K | window/glazed transmission coefficient |
| `network.h_tr_op_w_k` | W/K | opaque transmission coefficient before dynamic split |
| `network.h_ve_w_k` | W/K | ventilation heat-transfer coefficient |
| `network.h_tr_is_w_k` | W/K | air/surface coupling conductance |
| `network.h_tr_ms_w_k` | W/K | surface/mass coupling conductance |
| `network.h_tr_em_w_k` | W/K | mass/exterior conductance |
| `initial_state.theta_m_t_prev_deg_c` | °C | initial previous mass-node temperature |
| `hours[].theta_e_deg_c` | °C | external temperature |
| `hours[].theta_sup_deg_c` | °C | supply-air temperature |
| `hours[].phi_int_w` | W | internal heat-flow rate |
| `hours[].phi_sol_w` | W | solar heat-flow rate |
| `hours[].theta_air_h_set_deg_c` | °C | heating setpoint |
| `hours[].theta_air_c_set_deg_c` | °C | cooling setpoint |
| `hours[].phi_h_max_w` | W | maximum heating power; use large number for unlimited |
| `hours[].phi_c_max_w` | W | maximum cooling power; negative value; use large negative number for unlimited |

Optional fields:

| Field | Use |
|---|---|
| `time_convention` | documents solar/legal time alignment |
| `climate_file_path` | path to 8760-hour EN 15265-style climate CSV |
| `generation_rules` | documents how `Phi_int`, `Phi_sol`, setpoints and ventilation are generated from schedules |
| `validation_reference` | expected annual or monthly values for validation |

## 4. Practical use pattern

### Monthly case

1. Prepare a JSON input matching `schemas/monthly_case.schema.json`.
2. Use upstream modules or external preprocessing to calculate monthly `q_tr`, `q_ve`, `q_int`, `q_sol`, `eta_h_gn`, and `eta_c_ls`.
3. For each month call the Clause 7 monthly workflow in `iso13790.energy_need`.
4. Aggregate annual needs with `iso13790.energy_use`.
5. Generate a calculation report using `iso13790.reporting`.

### Simple-hourly 5R1C case

1. Prepare a JSON input matching `schemas/simple_hourly_5r1c_case.schema.json`.
2. Build an `AnnexCNetwork` from `network`.
3. Iterate through `hours[]` in chronological order.
4. For each hour call `calculate_actual_load_one_hour(...)`.
5. Feed `theta_m_t_deg_c` from the previous result into the next hour.
6. Aggregate hourly heating/cooling power into monthly and annual energy.

## 5. Current limitations

- The JSON schemas describe input contracts. They do not yet include a full command-line runner for arbitrary JSON cases.
- Monthly schemas use aggregated heat-balance terms. Fully raw geometry/climate-to-monthly preprocessing is available in modules but not yet exposed as one unified schema.
- Simple-hourly schemas assume that `Phi_int` and `Phi_sol` are already prepared. The EN 15265 integration module contains one special generator for the Annex J / Test Case 6 validation path.
- The package is an audit-driven development package, not certified calculation software.
