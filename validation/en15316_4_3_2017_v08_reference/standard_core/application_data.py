"""Normative Annex A application-data equations and table access for BS EN 15316-4-3:2017."""
from __future__ import annotations
import json
from pathlib import Path
from typing import Sequence

def _load() -> dict:
    return json.loads((Path(__file__).resolve().parents[1]/"data"/"annex_a_application_data.json").read_text(encoding="utf-8"))

def get_annex_a_application_table(table_number: int):
    """Return a populated Annex A table that is implemented as source data.

    Summary:
        Return a populated Annex A table that is implemented as source data.

    Standard reference:
        BS EN 15316-4-3:2017, normative Annex A.

    Parameters:
        table_number: Annex A table number without the A prefix. Source: caller. Unit: dimensionless integer.

    Returns:
        dict containing source-transcribed Annex A identifier, schema, or populated reference data.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        Units remain explicit in returned table metadata.

    Applicability:
        Source-populated Annex A table surfaces only.

    Limitations:
        Blank national/application-choice cells are not filled from Annex B.

    Raises:
        KeyError: The table is blank/application-choice data or not implemented.

    Examples:
        >>> get_annex_a_application_table(7)['rows'][0]['code']
        'SHS'

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    key=f"A.{int(table_number)}"
    tables=_load()["implemented_tables"]
    if key not in tables:
        raise KeyError(f"{key} requires external application/national data or is not implemented")
    return tables[key]

def annex_a_solar_pump_power_w(coefficient_c1_w: float, coefficient_c2_w_m2: float, collector_module_area_m2: float, collector_module_count_dimensionless: float):
    """Calculate default solar collector-pump power from application coefficients.

    Summary:
        Calculate default solar collector-pump power from application coefficients.

    Standard reference:
        Annex A.2.1.2, Formula (A.1), page 57.

    Parameters:
        coefficient_c1_w: Application coefficient c1. Source: Annex A / national application data. Unit: W.\n        coefficient_c2_w_m2: Application coefficient c2. Unit: W/m².\n        collector_module_area_m2: Reference area of one collector module. Unit: m².\n        collector_module_count_dimensionless: Number of applied collector modules. Unit: dimensionless.

    Returns:
        float, solar pump power in W.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        W + (W/m²)·m²·1 = W.

    Applicability:
        Normative Annex A application-data relation for Method 2.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_a_solar_pump_power_w

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return coefficient_c1_w + coefficient_c2_w_m2 * collector_module_area_m2 * collector_module_count_dimensionless

def annex_a_storage_heat_loss_coefficient_w_k(total_storage_volume_l: float, default_case_code: str = 'typical'):
    """Calculate the Annex A default storage heat-loss coefficient.

    Summary:
        Calculate the Annex A default storage heat-loss coefficient.

    Standard reference:
        Annex A.2.1.3, Formula (A.2), page 58.

    Parameters:
        total_storage_volume_l: Whole storage volume Vsto;tot. Unit: L.\n        default_case_code: Source branch, 'typical' or 'worst'. Unit: categorical.

    Returns:
        float, storage heat-loss coefficient in W/K.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        The source empirical expression is (constant + coefficient·V^0.4)/45 with V in litres and returns W/K.

    Applicability:
        Normative Annex A default relation; national annex values may replace it.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: Negative storage volume or unsupported default_case_code.

    Examples:
        >>> annex_a_storage_heat_loss_coefficient_w_k

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    if total_storage_volume_l < 0:
        raise ValueError("total_storage_volume_l must be non-negative")
    volume_term=total_storage_volume_l**0.4
    if default_case_code == 'typical':
        return (16.66 + 8.33*volume_term) / 45.0
    if default_case_code == 'worst':
        return (26.0 + 13.66*volume_term) / 45.0
    raise ValueError("default_case_code must be 'typical' or 'worst'")

def annex_a_storage_heat_exchanger_value_w_k(coefficient_c1_w_m2k: float, collector_module_area_m2: float, collector_module_count_dimensionless: float):
    """Calculate storage heat-exchanger heat-transfer value.

    Summary:
        Calculate storage heat-exchanger heat-transfer value.

    Standard reference:
        Annex A.2.1.3, Formula (A.3), page 58.

    Parameters:
        coefficient_c1_w_m2k: Application coefficient c1. Unit: W/(K·m²).\n        collector_module_area_m2: Collector module reference area. Unit: m².\n        collector_module_count_dimensionless: Number of collector modules. Unit: dimensionless.

    Returns:
        float, storage heat-exchanger heat-transfer value in W/K.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        W/(K·m²)·m²·1 = W/K.

    Applicability:
        Normative Annex A default relation.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_a_storage_heat_exchanger_value_w_k

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return coefficient_c1_w_m2k * collector_module_area_m2 * collector_module_count_dimensionless

def annex_a_collector_loop_pipe_heat_loss_coefficient_w_k(pipe_lengths_m: Sequence[float], pipe_heat_loss_coefficients_w_mk: Sequence[float]):
    """Sum pipe-segment heat-loss coefficients for the collector loop.

    Summary:
        Sum pipe-segment heat-loss coefficients for the collector loop.

    Standard reference:
        Annex A.2.2.5, Formula (A.4), page 60.

    Parameters:
        pipe_lengths_m: Pipe segment lengths Li. Unit: m.\n        pipe_heat_loss_coefficients_w_mk: Corresponding linear heat-loss coefficients Hpipe;i. Unit: W/(K·m).

    Returns:
        float, total collector-loop piping heat-loss coefficient in W/K.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        Σ m·W/(K·m) = W/K.

    Applicability:
        Normative Annex A relation when detailed pipe characteristics are known.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: Sequence lengths differ.

    Examples:
        >>> annex_a_collector_loop_pipe_heat_loss_coefficient_w_k

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    if len(pipe_lengths_m) != len(pipe_heat_loss_coefficients_w_mk):
        raise ValueError("pipe length and coefficient sequences must have equal length")
    return sum(l*c for l,c in zip(pipe_lengths_m, pipe_heat_loss_coefficients_w_mk))

def annex_a_default_collector_loop_pipe_heat_loss_coefficient_w_k(coefficient_c1_w_k: float, coefficient_c2_w_m2k: float, collector_module_area_m2: float, collector_module_count_dimensionless: float):
    """Calculate default collector-loop piping heat-loss coefficient.

    Summary:
        Calculate default collector-loop piping heat-loss coefficient.

    Standard reference:
        Annex A.2.2.5, Formula (A.5), page 60.

    Parameters:
        coefficient_c1_w_k: Application coefficient c1. Unit: W/K.\n        coefficient_c2_w_m2k: Application coefficient c2. Unit: W/(K·m²).\n        collector_module_area_m2: Collector module reference area. Unit: m².\n        collector_module_count_dimensionless: Number of collector modules. Unit: dimensionless.

    Returns:
        float, collector-loop piping heat-loss coefficient in W/K.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        W/K + W/(K·m²)·m²·1 = W/K.

    Applicability:
        Normative Annex A fallback when loop characteristics are not known.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_a_default_collector_loop_pipe_heat_loss_coefficient_w_k

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return coefficient_c1_w_k + coefficient_c2_w_m2k * collector_module_area_m2 * collector_module_count_dimensionless

def annex_a_collector_loop_efficiency(peak_collector_efficiency_dimensionless: float, first_order_heat_loss_w_m2k: float, installed_collector_area_m2: float, storage_heat_exchanger_value_w_k: float):
    """Calculate collector-loop efficiency when heat-exchanger data are known.

    Summary:
        Calculate collector-loop efficiency when heat-exchanger data are known.

    Standard reference:
        Annex A.2.2.6, Formula (A.6), page 60.

    Parameters:
        peak_collector_efficiency_dimensionless: Peak collector efficiency ηo. Unit: dimensionless.\n        first_order_heat_loss_w_m2k: First-order collector heat-loss coefficient a1. Unit: W/(m²·K).\n        installed_collector_area_m2: Applied collector area Asol. Unit: m².\n        storage_heat_exchanger_value_w_k: Heat-exchanger heat-transfer value Hs;sto;hx. Unit: W/K.

    Returns:
        float, dimensionless collector-loop efficiency.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        [1] − [1]·W/(m²·K)·m²/(W/K) = dimensionless.

    Applicability:
        Normative Annex A relation when heat-exchanger value is known.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_a_collector_loop_efficiency

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    if storage_heat_exchanger_value_w_k == 0:
        raise ValueError("storage_heat_exchanger_value_w_k must be non-zero")
    return 1.0 - (peak_collector_efficiency_dimensionless * first_order_heat_loss_w_m2k * installed_collector_area_m2 / storage_heat_exchanger_value_w_k)

def annex_a_monthly_water_heating_heat_use_kwh(days_in_month_dimensionless: float, daily_water_heating_heat_use_kwh_day: float):
    """Calculate monthly solar water-heating heat use from the Annex A daily profile.

    Summary:
        Calculate monthly solar water-heating heat use from the Annex A daily profile.

    Standard reference:
        Annex A.2.3.3, Formula (A.7), page 65.

    Parameters:
        days_in_month_dimensionless: Number of days Nm. Unit: dimensionless day count.\n        daily_water_heating_heat_use_kwh_day: Daily source profile heat use. Unit: kWh/day.

    Returns:
        float, monthly heat use in kWh/month.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        day·0.6·kWh/day = kWh/month for the monthly source relation.

    Applicability:
        Normative Annex A water-heating application-data calculation.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_a_monthly_water_heating_heat_use_kwh

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return days_in_month_dimensionless * 0.6 * daily_water_heating_heat_use_kwh_day

def annex_a_controller_power_source_literal_w(controller_factor_dimensionless: float, installed_collector_area_m2: float):
    """Evaluate the printed Annex A collector-pump controller-power relation literally.

    Summary:
        Evaluate the printed Annex A collector-pump controller-power relation literally.

    Standard reference:
        Annex A.3.1.3, Formula (A.8), page 66.

    Parameters:
        controller_factor_dimensionless: Source Table A.27 declares c1 as dimensionless.\n        installed_collector_area_m2: Applied collector area Asol. Unit: m².

    Returns:
        float, numeric source-literal value labelled W by Formula (A.8).

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        Numeric sign follows c1×area; the source does not add clipping.

    Unit convention:
        SOURCE CONFLICT: c1 is printed dimensionless and Asol in m², while Formula (A.8) labels the result W. The code preserves the numeric printed relation and does not invent W/m² for c1.

    Applicability:
        Normative Annex A source-literal audit helper; use only with awareness of the printed unit conflict.

    Limitations:
        The source dimensional inconsistency is unresolved; this function is not a dimensional correction.

    Raises:
        No equation-specific exception is raised.

    Examples:
        >>> annex_a_controller_power_source_literal_w

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return controller_factor_dimensionless * installed_collector_area_m2

def annex_a_installed_collector_area_m2(collector_module_area_m2: float, collector_module_count_dimensionless: float):
    """Calculate installed collector reference area.

    Summary:
        Calculate installed collector reference area.

    Standard reference:
        Annex A.3.2.2, Formula (A.9), page 67.

    Parameters:
        collector_module_area_m2: Reference area of one collector module. Unit: m².\n        collector_module_count_dimensionless: Number of applied collectors. Unit: dimensionless.

    Returns:
        float, installed collector area in m².

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        m²·1 = m².

    Applicability:
        Normative Annex A Method 3 system-design data.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_a_installed_collector_area_m2

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return collector_module_area_m2 * collector_module_count_dimensionless

def annex_a_collector_loop_mass_flow_kg_s(collector_test_mass_flow_kg_s_m2: float, installed_collector_area_m2: float):
    """Calculate collector-loop mass flow rate.

    Summary:
        Calculate collector-loop mass flow rate.

    Standard reference:
        Annex A.3.2.3, Formula (A.10), page 67.

    Parameters:
        collector_test_mass_flow_kg_s_m2: Mass-flow rate per collector area from test, Φsol. Unit: kg/(s·m²).\n        installed_collector_area_m2: Installed collector area Asol. Unit: m².

    Returns:
        float, collector-loop mass flow in kg/s.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        kg/(s·m²)·m² = kg/s.

    Applicability:
        Normative Annex A Method 3 system-design data.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_a_collector_loop_mass_flow_kg_s

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return collector_test_mass_flow_kg_s_m2 * installed_collector_area_m2

