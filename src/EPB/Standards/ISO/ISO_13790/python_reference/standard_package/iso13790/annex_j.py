"""Annex J validation data for ISO 13790:2008.

The values here are transcribed only for the Annex J worked example tables needed
for validation. Do not treat Annex J as normative: it is informative, but useful as
a regression benchmark.
"""
from __future__ import annotations
from dataclasses import dataclass
from typing import List, Dict
from .equations import annex_j_monthly_heating_need_from_table, annex_j_monthly_cooling_need_from_table

MONTHS = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"]

TABLE_J1_AREAS_M2 = {
    "external_wall_including_window": 10.08,
    "window_glazing": 7.0,
    "internal_wall_left": 15.4,
    "internal_wall_right": 15.4,
    "internal_wall_back": 10.08,
    "floor": 19.8,
    "ceiling": 19.8,
}

TABLE_J2_CLIMATE = [
    {"month":"Jan", "theta_e_degC":3.2, "i_sol_w_m2":20, "period_duration_Ms":2.678},
    {"month":"Feb", "theta_e_degC":4.8, "i_sol_w_m2":37, "period_duration_Ms":2.419},
    {"month":"Mar", "theta_e_degC":6.3, "i_sol_w_m2":85, "period_duration_Ms":2.678},
    {"month":"Apr", "theta_e_degC":7.8, "i_sol_w_m2":82, "period_duration_Ms":2.592},
    {"month":"May", "theta_e_degC":13.0, "i_sol_w_m2":99, "period_duration_Ms":2.678},
    {"month":"Jun", "theta_e_degC":15.4, "i_sol_w_m2":117, "period_duration_Ms":2.592},
    {"month":"Jul", "theta_e_degC":18.3, "i_sol_w_m2":125, "period_duration_Ms":2.678},
    {"month":"Aug", "theta_e_degC":17.0, "i_sol_w_m2":92, "period_duration_Ms":2.678},
    {"month":"Sep", "theta_e_degC":14.9, "i_sol_w_m2":68, "period_duration_Ms":2.592},
    {"month":"Oct", "theta_e_degC":10.1, "i_sol_w_m2":44, "period_duration_Ms":2.678},
    {"month":"Nov", "theta_e_degC":5.4, "i_sol_w_m2":21, "period_duration_Ms":2.592},
    {"month":"Dec", "theta_e_degC":4.2, "i_sol_w_m2":17, "period_duration_Ms":2.678},
]

TABLE_J3_SIMPLE_HOURLY_RESULTS_KWH = {
    "heating": [137, 91, 40, 25, 0, 0, 0, 0, 0, 20, 102, 120],
    "cooling": [0, 0, 0, 0, -5, -37, -82, -44, -8, 0, 0, 0],
    "internal_gains": [91, 79, 87, 83, 91, 83, 87, 91, 79, 91, 87, 83],
}

# Printed yearly values in ISO 13790:2008 Table J.3. These differ slightly from
# the sum of the printed rounded monthly values.
TABLE_J3_SIMPLE_HOURLY_YEARLY_RESULTS_KWH = {
    "heating": 537.0,
    "cooling": -177.0,
    "internal_gains": 1034.0,
}

# Table J.4 values, kWh except dimensionless columns.
TABLE_J4_MONTHLY_HEATING = [
    {"month":"Jan", "QH_tr":227, "QH_ve":96, "QH_ht":324, "QH_sol":21, "QH_int":123, "QH_gn":144, "gamma_H":0.44, "eta_H_gn":0.996, "a_red_H":0.81, "QH_nd":147},
    {"month":"Feb", "QH_tr":186, "QH_ve":79, "QH_ht":265, "QH_sol":36, "QH_int":111, "QH_gn":147, "gamma_H":0.63, "eta_H_gn":0.987, "a_red_H":0.77, "QH_nd":92},
    {"month":"Mar", "QH_tr":186, "QH_ve":78, "QH_ht":264, "QH_sol":91, "QH_int":123, "QH_gn":214, "gamma_H":1.00, "eta_H_gn":0.931, "a_red_H":0.66, "QH_nd":43},
    {"month":"Apr", "QH_tr":160, "QH_ve":68, "QH_ht":228, "QH_sol":85, "QH_int":119, "QH_gn":204, "gamma_H":1.57, "eta_H_gn":0.901, "a_red_H":0.63, "QH_nd":28},
    {"month":"May", "QH_tr":95, "QH_ve":40, "QH_ht":135, "QH_sol":106, "QH_int":123, "QH_gn":229, "gamma_H":3.15, "eta_H_gn":0.580, "a_red_H":0.30, "QH_nd":1},
    {"month":"Jun", "QH_tr":60, "QH_ve":26, "QH_ht":86, "QH_sol":121, "QH_int":119, "QH_gn":240, "gamma_H":6.11, "eta_H_gn":0.357, "a_red_H":0.30, "QH_nd":0},
    {"month":"Jul", "QH_tr":23, "QH_ve":10, "QH_ht":33, "QH_sol":134, "QH_int":123, "QH_gn":256, "gamma_H":8.78, "eta_H_gn":0.128, "a_red_H":0.30, "QH_nd":0},
    {"month":"Aug", "QH_tr":41, "QH_ve":17, "QH_ht":58, "QH_sol":98, "QH_int":123, "QH_gn":221, "gamma_H":7.96, "eta_H_gn":0.261, "a_red_H":0.30, "QH_nd":0},
    {"month":"Sep", "QH_tr":67, "QH_ve":28, "QH_ht":95, "QH_sol":70, "QH_int":119, "QH_gn":189, "gamma_H":3.58, "eta_H_gn":0.499, "a_red_H":0.30, "QH_nd":0},
    {"month":"Oct", "QH_tr":134, "QH_ve":57, "QH_ht":191, "QH_sol":47, "QH_int":123, "QH_gn":170, "gamma_H":1.32, "eta_H_gn":0.902, "a_red_H":0.63, "QH_nd":24},
    {"month":"Nov", "QH_tr":191, "QH_ve":81, "QH_ht":272, "QH_sol":22, "QH_int":119, "QH_gn":141, "gamma_H":0.58, "eta_H_gn":0.991, "a_red_H":0.78, "QH_nd":104},
    {"month":"Dec", "QH_tr":214, "QH_ve":91, "QH_ht":304, "QH_sol":18, "QH_int":123, "QH_gn":141, "gamma_H":0.40, "eta_H_gn":0.995, "a_red_H":0.81, "QH_nd":132},
]

TABLE_J5_MONTHLY_COOLING = [
    {"month":"Jan", "QC_tr":309, "QC_ve":131, "QC_ht":439, "QC_sol":21, "QC_int":123, "QC_gn":144, "gamma_C":0.33, "eta_C_ls":0.328, "a_red_C":0.94, "QC_nd":0},
    {"month":"Feb", "QC_tr":259, "QC_ve":110, "QC_ht":369, "QC_sol":36, "QC_int":111, "QC_gn":147, "gamma_C":0.40, "eta_C_ls":0.396, "a_red_C":0.93, "QC_nd":0},
    {"month":"Mar", "QC_tr":267, "QC_ve":113, "QC_ht":380, "QC_sol":91, "QC_int":123, "QC_gn":214, "gamma_C":0.56, "eta_C_ls":0.555, "a_red_C":0.90, "QC_nd":3},
    {"month":"Apr", "QC_tr":238, "QC_ve":101, "QC_ht":339, "QC_sol":85, "QC_int":119, "QC_gn":204, "gamma_C":0.60, "eta_C_ls":0.589, "a_red_C":0.89, "QC_nd":3},
    {"month":"May", "QC_tr":176, "QC_ve":74, "QC_ht":251, "QC_sol":106, "QC_int":123, "QC_gn":229, "gamma_C":0.91, "eta_C_ls":0.816, "a_red_C":0.84, "QC_nd":20},
    {"month":"Jun", "QC_tr":139, "QC_ve":59, "QC_ht":198, "QC_sol":121, "QC_int":119, "QC_gn":240, "gamma_C":1.21, "eta_C_ls":0.926, "a_red_C":0.78, "QC_nd":44},
    {"month":"Jul", "QC_tr":104, "QC_ve":44, "QC_ht":148, "QC_sol":134, "QC_int":123, "QC_gn":256, "gamma_C":1.73, "eta_C_ls":0.984, "a_red_C":0.70, "QC_nd":77},
    {"month":"Aug", "QC_tr":122, "QC_ve":52, "QC_ht":173, "QC_sol":98, "QC_int":123, "QC_gn":221, "gamma_C":1.27, "eta_C_ls":0.939, "a_red_C":0.77, "QC_nd":45},
    {"month":"Sep", "QC_tr":145, "QC_ve":62, "QC_ht":207, "QC_sol":70, "QC_int":119, "QC_gn":189, "gamma_C":0.91, "eta_C_ls":0.816, "a_red_C":0.84, "QC_nd":17},
    {"month":"Oct", "QC_tr":215, "QC_ve":91, "QC_ht":306, "QC_sol":47, "QC_int":123, "QC_gn":170, "gamma_C":0.55, "eta_C_ls":0.547, "a_red_C":0.90, "QC_nd":2},
    {"month":"Nov", "QC_tr":270, "QC_ve":114, "QC_ht":384, "QC_sol":22, "QC_int":119, "QC_gn":141, "gamma_C":0.37, "eta_C_ls":0.365, "a_red_C":0.93, "QC_nd":0},
    {"month":"Dec", "QC_tr":295, "QC_ve":125, "QC_ht":420, "QC_sol":18, "QC_int":123, "QC_gn":141, "gamma_C":0.34, "eta_C_ls":0.335, "a_red_C":0.94, "QC_nd":0},
]


def validate_monthly_heating(tolerance_kwh: float = 2.0):
    """Validate Annex J monthly heating table arithmetic with tolerance.

    Annex J publishes rounded intermediate values; exact reconstruction from those
    printed values is therefore not guaranteed.
    """
    rows=[]
    for row in TABLE_J4_MONTHLY_HEATING:
        calc = annex_j_monthly_heating_need_from_table(row["QH_tr"], row["QH_ve"], row["QH_sol"], row["QH_int"], row["eta_H_gn"], row["a_red_H"])
        error = calc - row["QH_nd"]
        rows.append({**row, "calculated_QH_nd": calc, "error_kwh": error, "abs_error_kwh": abs(error), "pass": abs(error) <= tolerance_kwh})
    return rows


def validate_monthly_cooling(tolerance_kwh: float = 2.0):
    """Validate Annex J monthly cooling table arithmetic with tolerance.

    Annex J publishes rounded intermediate values; exact reconstruction from those
    printed values is therefore not guaranteed.
    """
    rows=[]
    for row in TABLE_J5_MONTHLY_COOLING:
        calc = annex_j_monthly_cooling_need_from_table(row["QC_tr"], row["QC_ve"], row["QC_sol"], row["QC_int"], row["eta_C_ls"], row["a_red_C"])
        error = calc - row["QC_nd"]
        rows.append({**row, "calculated_QC_nd": calc, "error_kwh": error, "abs_error_kwh": abs(error), "pass": abs(error) <= tolerance_kwh})
    return rows
