"""Informative Annex B default equations and explicit reference-data access."""
from __future__ import annotations
import json
from pathlib import Path
from typing import Sequence

def _load(name: str) -> dict:
    return json.loads((Path(__file__).resolve().parents[1]/"data"/name).read_text(encoding="utf-8"))

def get_annex_b_informative_table(table_number: int):
    """Return a complete informative Annex B table.

    Summary:
        Return a complete informative Annex B table.

    Standard reference:
        BS EN 15316-4-3:2017, informative Annex B.

    Parameters:
        table_number: Annex B table number without the B prefix. Source: caller. Unit: dimensionless integer.

    Returns:
        dict containing the selected informative table.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        Units are encoded in table-level or row-level metadata.

    Applicability:
        Source-transcribed Annex B tables. A source-omitted cell may be represented explicitly as null rather than invented.

    Limitations:
        Table B.2 contains one published-source omission represented explicitly as null; callers must not treat null as a default value.

    Raises:
        KeyError: Missing table.

    Examples:
        >>> get_annex_b_informative_table

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    payload=_load("annex_b_informative_defaults.json")
    key=f"B.{int(table_number)}"
    if key not in payload["tables"]:
        raise KeyError(key)
    return payload["tables"][key]

def get_annex_b_collector_efficiency_default(parameter_name: str, collector_type: str, default_case: str):
    """Look up one Table B.2 collector-efficiency default without masking a source-omitted cell.

    Summary:
        Look up one Table B.2 collector-efficiency default without masking a source-omitted cell.

    Standard reference:
        Informative Annex B.2.1.1, Table B.2, page 70.

    Parameters:
        parameter_name: One of eta_o, a1_w_m2k, a2_w_m2k2, or khem_50. Unit: categorical.
        collector_type: One of unglazed, glazed, evacuated_tubular_circular, or evacuated_tubular_flat. Unit: categorical.
        default_case: typical or worst. Unit: categorical.

    Returns:
        float, the published Table B.2 value when that source cell exists.

    Assumptions:
        Annex B is informative and lookup is explicit; no Annex B value is automatically applied to normative Annex A or a national choice.

    Sign convention:
        Values are returned with the sign printed in the source table.

    Unit convention:
        eta_o and khem_50 are dimensionless; a1 is W/(m²·K); a2 is W/(m²·K²).

    Applicability:
        Informative Table B.2 lookup only.

    Limitations:
        The published worst-case a1 cell for the evacuated tubular collector with flat absorber is absent. That branch raises ValueError rather than inventing a number.

    Raises:
        KeyError: If a requested parameter, collector type, or default case is not registered. ValueError: If the published source cell is explicitly unavailable.

    Examples:
        >>> get_annex_b_collector_efficiency_default('a1_w_m2k', 'glazed', 'typical')
        3.5

    Tests:
        Existence, lookup, source-omission, and consistency cases are registered in tests/test_remaining_source_blockers_v05.py.

    Implementation notes:
        The four collector columns are indexed exactly as stored in data/annex_b_informative_defaults.json; null remains a traceable published-source omission.
    """
    table = get_annex_b_informative_table(2)
    if default_case not in {'typical', 'worst'}:
        raise KeyError(default_case)
    if parameter_name not in table[default_case]:
        raise KeyError(parameter_name)
    try:
        index = table['columns'].index(collector_type)
    except ValueError as exc:
        raise KeyError(collector_type) from exc
    value = table[default_case][parameter_name][index]
    if value is None:
        raise ValueError('Table B.2 source cell is unavailable; no value is inferred')
    return float(value)

def get_annex_c_informative_table(table_number: int):
    """Return an informative Annex C photovoltaic reference table.

    Summary:
        Return an informative Annex C photovoltaic reference table.

    Standard reference:
        BS EN 15316-4-3:2017, informative Annex C, Tables C.1-C.4.

    Parameters:
        table_number: Annex C table number without the C prefix. Source: caller. Unit: dimensionless integer.

    Returns:
        dict containing the selected informative PV table.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        Units are preserved in table metadata.

    Applicability:
        Annex C Tables C.1-C.4.

    Limitations:
        Data are not automatically injected into PV calculations.

    Raises:
        KeyError: Requested table is unavailable.

    Examples:
        >>> get_annex_c_informative_table

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    payload=_load("annex_c_pv_reference.json")
    key=f"C.{int(table_number)}"
    if key not in payload["tables"]:
        raise KeyError(key)
    return payload["tables"][key]

def annex_b_solar_pump_power_w(coefficient_c1_w: float, coefficient_c2_w_m2: float, collector_module_area_m2: float, collector_module_count_dimensionless: float):
    """Implement Formula (B.1) from informative Annex B.

    Summary:
        Implement Formula (B.1) from informative Annex B.

    Standard reference:
        Annex B.2.1.2, Formula (B.1), page 71.

    Parameters:
        coefficient_c1_w: Informative coefficient c1. Unit: W.\n        coefficient_c2_w_m2: Informative coefficient c2. Unit: W/m².\n        collector_module_area_m2: Reference module area. Unit: m².\n        collector_module_count_dimensionless: Collector count. Unit: dimensionless.

    Returns:
        float, pump power in W.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        W + W/m²·m² = W.

    Applicability:
        Informative Annex B default relation.

    Limitations:
        Annex B is informative and is never an implicit national choice.

    Raises:
        No equation-specific exception is raised.

    Examples:
        >>> annex_b_solar_pump_power_w

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return coefficient_c1_w + coefficient_c2_w_m2 * collector_module_area_m2 * collector_module_count_dimensionless

def annex_b_storage_heat_loss_coefficient_w_k(total_storage_volume_l: float, default_case_code: str = 'typical'):
    """Implement Formula (B.2) from informative Annex B.

    Summary:
        Implement Formula (B.2) from informative Annex B.

    Standard reference:
        Annex B.2.1.3, Formula (B.2), page 72.

    Parameters:
        total_storage_volume_l: Whole storage volume. Unit: L.\n        default_case_code: 'typical' or 'worst'. Unit: categorical.

    Returns:
        float, storage heat-loss coefficient in W/K.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        The source empirical expression is (constant + coefficient·V^0.4)/45 with V in litres and returns W/K.

    Applicability:
        Informative Annex B default relation.

    Limitations:
        Annex B is informative; other values may be specified in a national annex.

    Raises:
        ValueError: Negative storage volume or unsupported default_case_code.

    Examples:
        >>> annex_b_storage_heat_loss_coefficient_w_k

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    if total_storage_volume_l < 0:
        raise ValueError('total_storage_volume_l must be non-negative')
    volume_term=total_storage_volume_l**0.4
    if default_case_code=='typical': return (16.66+8.33*volume_term)/45.0
    if default_case_code=='worst': return (26.0+13.66*volume_term)/45.0
    raise ValueError("default_case_code must be 'typical' or 'worst'")

def annex_b_storage_heat_exchanger_value_w_k(coefficient_c1_w_m2k: float, collector_module_area_m2: float, collector_module_count_dimensionless: float):
    """Implement Formula (B.3) from informative Annex B.

    Summary:
        Implement Formula (B.3) from informative Annex B.

    Standard reference:
        Annex B.2.1.3, Formula (B.3), page 72.

    Parameters:
        coefficient_c1_w_m2k: Informative c1. Unit: W/(K·m²).\n        collector_module_area_m2: Module area. Unit: m².\n        collector_module_count_dimensionless: Collector count. Unit: dimensionless.

    Returns:
        float, heat-exchanger heat-transfer value in W/K.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        W/(K·m²)·m² = W/K.

    Applicability:
        Informative Annex B default relation.

    Limitations:
        Annex B is informative.

    Raises:
        No equation-specific exception is raised.

    Examples:
        >>> annex_b_storage_heat_exchanger_value_w_k

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return coefficient_c1_w_m2k * collector_module_area_m2 * collector_module_count_dimensionless

def annex_b_collector_loop_pipe_heat_loss_coefficient_w_k(pipe_lengths_m: Sequence[float], pipe_heat_loss_coefficients_w_mk: Sequence[float]):
    """Implement Formula (B.4) from informative Annex B.

    Summary:
        Implement Formula (B.4) from informative Annex B.

    Standard reference:
        Annex B.2.2.5, Formula (B.4), page 74.

    Parameters:
        pipe_lengths_m: Pipe segment lengths. Unit: m.\n        pipe_heat_loss_coefficients_w_mk: Linear heat-loss coefficients. Unit: W/(K·m).

    Returns:
        float, total piping heat-loss coefficient in W/K.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        Σm·W/(K·m)=W/K.

    Applicability:
        Informative Annex B detailed relation.

    Limitations:
        Annex B is informative.

    Raises:
        ValueError: Sequence lengths differ.

    Examples:
        >>> annex_b_collector_loop_pipe_heat_loss_coefficient_w_k

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    if len(pipe_lengths_m)!=len(pipe_heat_loss_coefficients_w_mk): raise ValueError('pipe length and coefficient sequences must have equal length')
    return sum(l*c for l,c in zip(pipe_lengths_m,pipe_heat_loss_coefficients_w_mk))

def annex_b_default_collector_loop_pipe_heat_loss_coefficient_w_k(coefficient_c1_w_k: float, coefficient_c2_w_m2k: float, collector_module_area_m2: float, collector_module_count_dimensionless: float):
    """Implement Formula (B.5) from informative Annex B.

    Summary:
        Implement Formula (B.5) from informative Annex B.

    Standard reference:
        Annex B.2.2.5, Formula (B.5), page 74.

    Parameters:
        coefficient_c1_w_k: c1. Unit: W/K.\n        coefficient_c2_w_m2k: c2. Unit: W/(K·m²).\n        collector_module_area_m2: Module area. Unit: m².\n        collector_module_count_dimensionless: Collector count. Unit: dimensionless.

    Returns:
        float, piping heat-loss coefficient in W/K.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        W/K + W/(K·m²)·m² = W/K.

    Applicability:
        Informative Annex B default relation.

    Limitations:
        Annex B is informative.

    Raises:
        No equation-specific exception is raised.

    Examples:
        >>> annex_b_default_collector_loop_pipe_heat_loss_coefficient_w_k

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return coefficient_c1_w_k + coefficient_c2_w_m2k * collector_module_area_m2 * collector_module_count_dimensionless

def annex_b_collector_loop_efficiency(peak_collector_efficiency_dimensionless: float, first_order_heat_loss_w_m2k: float, installed_collector_area_m2: float, storage_heat_exchanger_value_w_k: float):
    """Implement Formula (B.6) from informative Annex B.

    Summary:
        Implement Formula (B.6) from informative Annex B.

    Standard reference:
        Annex B.2.2.6, Formula (B.6), page 74.

    Parameters:
        peak_collector_efficiency_dimensionless: ηo. Unit: dimensionless.\n        first_order_heat_loss_w_m2k: a1. Unit: W/(m²·K).\n        installed_collector_area_m2: Asol. Unit: m².\n        storage_heat_exchanger_value_w_k: Hs;sto;hx. Unit: W/K.

    Returns:
        float, dimensionless loop efficiency.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        Dimensionless after W/K ratio.

    Applicability:
        Informative Annex B relation.

    Limitations:
        Annex B is informative; no clipping is added.

    Raises:
        ValueError: Heat-exchanger value is zero.

    Examples:
        >>> annex_b_collector_loop_efficiency

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    if storage_heat_exchanger_value_w_k==0: raise ValueError('storage_heat_exchanger_value_w_k must be non-zero')
    return 1.0 - peak_collector_efficiency_dimensionless*first_order_heat_loss_w_m2k*installed_collector_area_m2/storage_heat_exchanger_value_w_k

def annex_b_monthly_water_heating_heat_use_kwh(days_in_month_dimensionless: float, daily_water_heating_heat_use_kwh_day: float):
    """Implement Formula (B.7) from informative Annex B.

    Summary:
        Implement Formula (B.7) from informative Annex B.

    Standard reference:
        Annex B.2.3.3, Formula (B.7), page 79.

    Parameters:
        days_in_month_dimensionless: Nm. Unit: dimensionless day count.\n        daily_water_heating_heat_use_kwh_day: Daily heat use. Unit: kWh/day.

    Returns:
        float, monthly heat use in kWh/month.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        day·0.6·kWh/day = kWh/month.

    Applicability:
        Informative Annex B application-data relation.

    Limitations:
        Annex B is informative.

    Raises:
        No equation-specific exception is raised.

    Examples:
        >>> annex_b_monthly_water_heating_heat_use_kwh

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return days_in_month_dimensionless * 0.6 * daily_water_heating_heat_use_kwh_day

def annex_b_controller_power_source_literal_w(controller_factor_dimensionless: float, installed_collector_area_m2: float):
    """Implement Formula (B.8) from informative Annex B.

    Summary:
        Implement Formula (B.8) from informative Annex B.

    Standard reference:
        Annex B.3.1.3, Formula (B.8), page 80.

    Parameters:
        controller_factor_dimensionless: Table B.27 c1, printed dimensionless.\n        installed_collector_area_m2: Asol. Unit: m².

    Returns:
        float, numeric source-literal value labelled W.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        SOURCE CONFLICT: c1 is printed dimensionless and Asol in m² while output is labelled W.

    Applicability:
        Informative Annex B source-literal audit helper.

    Limitations:
        Dimensional inconsistency remains unresolved; no W/m² unit is invented.

    Raises:
        No equation-specific exception is raised.

    Examples:
        >>> annex_b_controller_power_source_literal_w

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return controller_factor_dimensionless * installed_collector_area_m2

def annex_b_installed_collector_area_m2(collector_module_area_m2: float, collector_module_count_dimensionless: float):
    """Implement Formula (B.9) from informative Annex B.

    Summary:
        Implement Formula (B.9) from informative Annex B.

    Standard reference:
        Annex B.3.2.2, Formula (B.9), page 81.

    Parameters:
        collector_module_area_m2: Module reference area. Unit: m².\n        collector_module_count_dimensionless: Collector count. Unit: dimensionless.

    Returns:
        float, installed collector area in m².

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        m²·1 = m².

    Applicability:
        Informative Annex B Method 3 design relation.

    Limitations:
        Annex B is informative.

    Raises:
        No equation-specific exception is raised.

    Examples:
        >>> annex_b_installed_collector_area_m2

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return collector_module_area_m2 * collector_module_count_dimensionless

def annex_b_collector_loop_mass_flow_kg_s(collector_test_mass_flow_kg_s_m2: float, installed_collector_area_m2: float):
    """Implement Formula (B.10) from informative Annex B.

    Summary:
        Implement Formula (B.10) from informative Annex B.

    Standard reference:
        Annex B.3.2.3, Formula (B.10), page 81.

    Parameters:
        collector_test_mass_flow_kg_s_m2: Φsol. Unit: kg/(s·m²).\n        installed_collector_area_m2: Asol. Unit: m².

    Returns:
        float, collector-loop mass flow in kg/s.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        kg/(s·m²)·m² = kg/s.

    Applicability:
        Informative Annex B Method 3 design relation.

    Limitations:
        Annex B is informative.

    Raises:
        No equation-specific exception is raised.

    Examples:
        >>> annex_b_collector_loop_mass_flow_kg_s

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return collector_test_mass_flow_kg_s_m2 * installed_collector_area_m2

