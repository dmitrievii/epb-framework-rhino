"""Informative Annex F Ecodesign/Energy-labelling equations, procedures and reference data."""
from __future__ import annotations
import json
from pathlib import Path

def _load() -> dict:
    return json.loads((Path(__file__).resolve().parents[1]/"data"/"annex_f_reference.json").read_text(encoding="utf-8"))

def get_annex_f_informative_table(table_number: int):
    """Return a source-closed Annex F reference table.

    Summary:
        Return a source-closed Annex F reference table.

    Standard reference:
        BS EN 15316-4-3:2017, informative Annex F.

    Parameters:
        table_number: Annex F table number without the F prefix. Unit: dimensionless integer.

    Returns:
        dict containing the selected source-closed Annex F table.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        Units are preserved in returned metadata.

    Applicability:
        Informative Annex F Tables F.1-F.6 that are source-closed in this release.

    Limitations:
        Annex F is informative and this interface is not legal certification.

    Raises:
        KeyError: Requested table is not implemented.

    Examples:
        >>> get_annex_f_informative_table

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    payload=_load(); key=f"F.{int(table_number)}"
    if key not in payload["tables"]:
        raise KeyError(f"{key} is not implemented as reference data")
    return payload["tables"][key]

def annex_f_auxiliary_electricity_kwh_year(pump_power_w: float, controller_power_w: float):
    """Calculate annual auxiliary electricity consumption for Annex F.

    Summary:
        Calculate annual auxiliary electricity consumption for Annex F.

    Standard reference:
        Annex F.3, Formula (F.1), page 93.

    Parameters:
        pump_power_w: Rated electrical collector-loop pump power. Unit: W.\n        controller_power_w: Rated inactive-state controller power. Unit: W.

    Returns:
        float, annual auxiliary electricity Qaux in kWh/year.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        W·h/1000 = kWh, using the printed 2000 h pump term and 24·365 h controller term.

    Applicability:
        Informative Annex F Ecodesign/Energy-labelling calculation.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_f_auxiliary_electricity_kwh_year

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return (pump_power_w * 2000.0 + controller_power_w * 24.0 * 365.0) / 1000.0

def annex_f_external_boiler_water_heating_efficiency(reference_heat_use_kwh_day: float, fuel_consumption_kwh_day: float, conversion_coefficient_dimensionless: float, electricity_consumption_kwh_day: float, ambient_correction_kwh_day: float):
    """Calculate external-boiler water-heating efficiency without solar contribution.

    Summary:
        Calculate external-boiler water-heating efficiency without solar contribution.

    Standard reference:
        Annex F.4.2, Formula (F.2), page 94.

    Parameters:
        reference_heat_use_kwh_day: Qref. Unit: kWh/day.\n        fuel_consumption_kwh_day: Qfuel. Unit: kWh/day.\n        conversion_coefficient_dimensionless: CC. Unit: dimensionless.\n        electricity_consumption_kwh_day: Qelec. Unit: kWh/day.\n        ambient_correction_kwh_day: Qcor. Unit: kWh/day.

    Returns:
        float, dimensionless ηwh,nonsol.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        kWh/(kWh + 1·kWh + kWh) = dimensionless.

    Applicability:
        Informative Annex F external boiler branch.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_f_external_boiler_water_heating_efficiency

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    den=fuel_consumption_kwh_day + conversion_coefficient_dimensionless*electricity_consumption_kwh_day + ambient_correction_kwh_day
    if den==0: raise ValueError('efficiency denominator must be non-zero')
    return 0.95 * reference_heat_use_kwh_day / den

def annex_f_external_boiler_fuel_kwh_day(reference_heat_use_kwh_day: float, rated_heat_output_kw: float, standby_heat_loss_kw: float, useful_efficiency_percent: float):
    """Calculate daily fuel consumption for the external boiler branch.

    Summary:
        Calculate daily fuel consumption for the external boiler branch.

    Standard reference:
        Annex F.4.2, Formula (F.3), page 94.

    Parameters:
        reference_heat_use_kwh_day: Qref. Unit: kWh/day.\n        rated_heat_output_kw: P4. Unit: kW.\n        standby_heat_loss_kw: Pstby. Unit: kW.\n        useful_efficiency_percent: η4 as printed percent. Unit: %.

    Returns:
        float, Qfuel in kWh/day.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        kWh + h·kW = kWh, multiplied by 100/percent.

    Applicability:
        Informative Annex F external boiler branch.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_f_external_boiler_fuel_kwh_day

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    if rated_heat_output_kw==0: raise ValueError('rated_heat_output_kw must be non-zero')
    if useful_efficiency_percent==0: raise ValueError('useful_efficiency_percent must be non-zero')
    return (reference_heat_use_kwh_day + (24.0-reference_heat_use_kwh_day/rated_heat_output_kw)*standby_heat_loss_kw) * (100.0/useful_efficiency_percent)

def annex_f_external_boiler_electricity_kwh_day(on_mode_electricity_kwh_day: float, standby_electricity_kwh_day: float):
    """Sum external-boiler daily electricity consumption.

    Summary:
        Sum external-boiler daily electricity consumption.

    Standard reference:
        Annex F.4.2, Formula (F.4), page 94.

    Parameters:
        on_mode_electricity_kwh_day: Qelec,On. Unit: kWh/day.\n        standby_electricity_kwh_day: Qelec,Stby. Unit: kWh/day.

    Returns:
        float, total Qelec in kWh/day.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        kWh/day + kWh/day.

    Applicability:
        Informative Annex F external boiler branch.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_f_external_boiler_electricity_kwh_day

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return on_mode_electricity_kwh_day + standby_electricity_kwh_day

def annex_f_external_boiler_on_time_h_day(reference_heat_use_kwh_day: float, rated_heat_output_kw: float, standby_heat_loss_kw: float):
    """Calculate external-boiler on-time used by the Annex F electricity split.

    Summary:
        Calculate external-boiler on-time used by the Annex F electricity split.

    Standard reference:
        Annex F.4.2, first printed Formula (F.5), page 94.

    Parameters:
        reference_heat_use_kwh_day: Qref. Unit: kWh/day.\n        rated_heat_output_kw: P4. Unit: kW.\n        standby_heat_loss_kw: Pstby. Unit: kW.

    Returns:
        float, on-time ton in h/day.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        kWh/kW = h.

    Applicability:
        Informative Annex F external boiler branch.

    Limitations:
        The standard also prints another Formula (F.5) in F.4.3; the duplicate label is separately audited and not silently renumbered.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_f_external_boiler_on_time_h_day

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    if rated_heat_output_kw==0: raise ValueError('rated_heat_output_kw must be non-zero')
    return (reference_heat_use_kwh_day + (24.0-reference_heat_use_kwh_day/rated_heat_output_kw)*standby_heat_loss_kw) / rated_heat_output_kw

def annex_f_external_heat_pump_water_heating_efficiency(reference_heat_use_kwh_day: float, nominal_cop_dimensionless: float, adjustment_factor_dimensionless: float, conversion_coefficient_dimensionless: float, standing_loss_power_kw: float):
    """Calculate nonsolar water-heating efficiency for the external heat-pump backup branch.

    Summary:
        Calculate nonsolar water-heating efficiency for the external heat-pump backup branch.

    Standard reference:
        Informative Annex F.4.3, second source occurrence labelled Formula (F.5), page 95.

    Parameters:
        reference_heat_use_kwh_day: Daily reference heat use Qref. Unit: kWh/day.
        nominal_cop_dimensionless: Nominal coefficient of performance COP_N from the referenced regulatory/product data. Unit: dimensionless.
        adjustment_factor_dimensionless: Adjustment factor f selected from Table F.5. Unit: dimensionless.
        conversion_coefficient_dimensionless: Conversion coefficient CC from the referenced regulatory data. Unit: dimensionless.
        standing_loss_power_kw: Standing-loss quantity S represented as power so that S×24 h is daily energy. Unit: kW.

    Returns:
        float, nonsolar water-heating efficiency eta_wh,nonsol as a dimensionless fraction.

    Assumptions:
        COP_N, CC and S are supplied from the external CDR/product-data basis referenced by Annex F; the package does not invent or default them. The caller explicitly supplies Table F.5 factor f.

    Sign convention:
        The printed positive numerator and additive denominator are preserved; no cap or clipping is added.

    Unit convention:
        Qref and S×24 h are both daily energies in kWh/day; all other factors are dimensionless.

    Applicability:
        Informative Annex F.4.3 external electrically driven heat-pump backup method under the source simplifications, including charging the tank at 60 °C.

    Limitations:
        Annex F states that the remaining parameters are defined in CDR 811/2013 or CDR 812/2013 and product data. Those external definitions are not bundled. The source duplicates the label (F.5); this function preserves that duplicate occurrence in audit metadata rather than renumbering it.

    Raises:
        ValueError: If the denominator is zero.

    Examples:
        >>> round(annex_f_external_heat_pump_water_heating_efficiency(10, 3, 0.919, 2.5, 0.1), 6)
        1.123153

    Tests:
        Normal, zero/boundary, unit-consistency and sign/sensitivity cases are registered in tests/test_remaining_source_blockers_v05.py.

    Implementation notes:
        The source expression is 0.95×COP_N×Qref /(f×CC×Qref + S×24 h). No external regulatory value is inferred and the duplicate Formula (F.5) label is retained in the inventory.
    """
    denominator_kwh_day = (
        adjustment_factor_dimensionless
        * conversion_coefficient_dimensionless
        * reference_heat_use_kwh_day
        + standing_loss_power_kw * 24.0
    )
    if denominator_kwh_day == 0:
        raise ValueError("external heat-pump Formula (F.5) denominator must be non-zero")
    return 0.95 * nominal_cop_dimensionless * reference_heat_use_kwh_day / denominator_kwh_day

def annex_f_integrated_fuel_water_heating_efficiency(measured_water_heating_efficiency_dimensionless: float, reference_heat_use_kwh_day: float, storage_heat_loss_coefficient_w_k: float, auxiliary_storage_fraction_dimensionless: float, test_temperature_difference_k: float):
    """Correct integrated fuel-fired water-heater efficiency to exclude auxiliary storage losses.

    Summary:
        Correct integrated fuel-fired water-heater efficiency to exclude auxiliary storage losses.

    Standard reference:
        Annex F.4.4, Formula (F.6), page 96.

    Parameters:
        measured_water_heating_efficiency_dimensionless: ηwh,tot from the water-heater test. Unit: dimensionless.\n        reference_heat_use_kwh_day: Qref. Unit: kWh/day.\n        storage_heat_loss_coefficient_w_k: Overall storage heat-loss coefficient. Unit: W/K.\n        auxiliary_storage_fraction_dimensionless: faux. Unit: dimensionless.\n        test_temperature_difference_k: ΔT during test. Unit: K.

    Returns:
        float, ηwh,nonsol capped at the source maximum of 1.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        W/K·K·0.024 = kWh/day (24 h / 1000); the energy correction is added to Qref before forming the ratio.

    Applicability:
        Informative Annex F integrated fuel-fired backup branch.

    Limitations:
        The source cap ηwh,nonsol ≤ 1 is applied explicitly.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_f_integrated_fuel_water_heating_efficiency

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    if reference_heat_use_kwh_day==0: raise ValueError('reference_heat_use_kwh_day must be non-zero')
    corrected=measured_water_heating_efficiency_dimensionless * (reference_heat_use_kwh_day + storage_heat_loss_coefficient_w_k*auxiliary_storage_fraction_dimensionless*test_temperature_difference_k*0.024) / reference_heat_use_kwh_day
    return min(corrected,1.0)

def annex_f_integrated_fuel_consumption_kwh_day(reference_heat_use_kwh_day: float, nonsolar_water_heating_efficiency_dimensionless: float):
    """Calculate daily fuel consumption for integrated fuel-fired backup.

    Summary:
        Calculate daily fuel consumption for integrated fuel-fired backup.

    Standard reference:
        Annex F.4.4, Formula (F.7), page 96.

    Parameters:
        reference_heat_use_kwh_day: Qref. Unit: kWh/day.\n        nonsolar_water_heating_efficiency_dimensionless: ηwh,nonsol. Unit: dimensionless.

    Returns:
        float, Qfuel in kWh/day.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        kWh/day ÷ dimensionless = kWh/day.

    Applicability:
        Informative Annex F integrated fuel-fired backup branch.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_f_integrated_fuel_consumption_kwh_day

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    if nonsolar_water_heating_efficiency_dimensionless==0: raise ValueError('nonsolar_water_heating_efficiency_dimensionless must be non-zero')
    return reference_heat_use_kwh_day / nonsolar_water_heating_efficiency_dimensionless

def annex_f_immersion_water_heating_efficiency():
    """Return the fixed Annex F nonsolar efficiency for an electrical immersion backup heater.

    Summary:
        Return the fixed Annex F nonsolar efficiency for an electrical immersion backup heater.

    Standard reference:
        Annex F.4.5, Formula (F.8), page 96.

    Parameters:


    Returns:
        float, fixed dimensionless efficiency 0.40.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        40% is represented as fraction 0.40.

    Applicability:
        Informative Annex F electrical immersion backup branch.

    Limitations:
        The source notes the 40% value reflects the then-applicable European generation-efficiency convention.

    Raises:
        No equation-specific exception is raised.

    Examples:
        >>> annex_f_immersion_water_heating_efficiency

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return 0.40

def annex_f_immersion_electricity_kwh_day(reference_heat_use_kwh_day: float):
    """Calculate daily electricity consumption for the immersion-heater branch.

    Summary:
        Calculate daily electricity consumption for the immersion-heater branch.

    Standard reference:
        Annex F.4.5, Formula (F.9), page 96.

    Parameters:
        reference_heat_use_kwh_day: Qref. Unit: kWh/day.

    Returns:
        float, Qelec in kWh/day.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        kWh/day = kWh/day.

    Applicability:
        Informative Annex F electrical immersion backup branch.

    Limitations:
        Equation-level implementation; external product/national data are not inferred.

    Raises:
        ValueError: If an explicitly required denominator is zero or a categorical branch is unsupported.

    Examples:
        >>> annex_f_immersion_electricity_kwh_day

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    return reference_heat_use_kwh_day

def annex_f_rated_pump_power_w(motor_power_w: float, control_mode_code: str):
    """Apply the Annex F.3 pump-rating rule before Formula (F.1).

    Summary:
        Apply the Annex F.3 pump-rating rule before Formula (F.1).

    Standard reference:
        Annex F.3 prose immediately following Formula (F.1), page 93.

    Parameters:
        motor_power_w: Pump motor electrical power. Unit: W.\n        control_mode_code: 'on_off', 'three_or_more_steps', or 'continuous'. Unit: categorical.

    Returns:
        float, rated pump power in W used by Formula (F.1).

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        W multiplied by source rating factor 1 or 0.5.

    Applicability:
        Informative Annex F auxiliary-electricity preparation procedure.

    Limitations:
        The rule does not infer a control mode from product data.

    Raises:
        ValueError: Unsupported control_mode_code.

    Examples:
        >>> annex_f_rated_pump_power_w

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    if control_mode_code=='on_off': return motor_power_w
    if control_mode_code in {'three_or_more_steps','continuous'}: return 0.5*motor_power_w
    raise ValueError('unsupported control_mode_code')

def annex_f_backup_heater_route_evidence(configuration_code: str):
    """Return the Annex F.4.1 backup-heater route while exposing the printed immersion cross-reference conflict.

    Summary:
        Return the Annex F.4.1 backup-heater route while exposing the printed immersion cross-reference conflict.

    Standard reference:
        Annex F.4.1 scenarios, pages 93-94, and heading F.4.5 on page 96.

    Parameters:
        configuration_code: One explicit source scenario code: 'preheater', 'solar_plus_backup_tested_with_storage', 'external_boiler_space_heater_test', 'external_heat_pump_space_heater_test', 'integrated_fuel_fired', or 'integrated_electrical_immersion'. Unit: categorical.

    Returns:
        dict with source route evidence and whether Formula (32) storage loss is set to zero.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        No physical units; categorical procedure evidence.

    Applicability:
        Informative Annex F route selection only.

    Limitations:
        The function does not silently correct the printed F.4.4 immersion cross-reference; it returns both printed and heading-consistent references.

    Raises:
        ValueError: Unsupported configuration_code.

    Examples:
        >>> annex_f_backup_heater_route_evidence

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    routes={
     'preheater': {'printed_reference':'appropriate water-heater test','heading_consistent_reference':'appropriate water-heater test','set_formula_32_zero':False,'source_cross_reference_conflict':False},
     'solar_plus_backup_tested_with_storage': {'printed_reference':'appropriate water-heater test','heading_consistent_reference':'appropriate water-heater test','set_formula_32_zero':True,'source_cross_reference_conflict':False},
     'external_boiler_space_heater_test': {'printed_reference':'F.4.2','heading_consistent_reference':'F.4.2','set_formula_32_zero':False,'source_cross_reference_conflict':False},
     'external_heat_pump_space_heater_test': {'printed_reference':'F.4.3','heading_consistent_reference':'F.4.3','set_formula_32_zero':False,'source_cross_reference_conflict':False},
     'integrated_fuel_fired': {'printed_reference':'F.4.4','heading_consistent_reference':'F.4.4','set_formula_32_zero':False,'source_cross_reference_conflict':False},
     'integrated_electrical_immersion': {'printed_reference':'F.4.4','heading_consistent_reference':'F.4.5','set_formula_32_zero':False,'source_cross_reference_conflict':True},
    }
    if configuration_code not in routes: raise ValueError('unsupported configuration_code')
    return dict(routes[configuration_code])

def annex_f_method2_prescribed_settings(collector_area_m2: float, peak_collector_efficiency_dimensionless: float, first_order_heat_loss_w_m2k: float, load_profile_code: str, climate_zone_name: str, storage_location_code: str):
    """Materialize the source-closed prescribed Method 2 settings from Annex F Table F.1.

    Summary:
        Materialize the source-closed prescribed Method 2 settings from Annex F Table F.1.

    Standard reference:
        Annex F.2, Table F.1, page 92, with Tables F.2-F.4.

    Parameters:
        collector_area_m2: Installed collector reference area Asol. Unit: m².\n        peak_collector_efficiency_dimensionless: ηo. Unit: dimensionless.\n        first_order_heat_loss_w_m2k: a1. Unit: W/(m²·K).\n        load_profile_code: M, L, XL or XXL. Unit: categorical.\n        climate_zone_name: Average, Colder or Warmer. Unit: categorical.\n        storage_location_code: HS or OUTSIDE. Unit: categorical.

    Returns:
        dict containing prescribed constants, calculated settings and monthly climate arrays.

    Assumptions:
        Inputs are caller-supplied source quantities; no informative default is injected unless the function is explicitly an Annex B/F implementation.

    Sign convention:
        The printed algebraic sign convention is preserved; no absolute-value or clipping operation is added unless explicitly stated by the source.

    Unit convention:
        Table F.1 units are preserved per setting; Qref is in kWh/day and the printed 30.5·0.6·1.09 relation yields the prescribed monthly kWh setting.

    Applicability:
        Informative Annex F Method 2 regulatory implementation.

    Limitations:
        This materializes only Table F.1 settings; it does not constitute regulation compliance or certification.

    Raises:
        ValueError: Unsupported load profile, climate zone, or storage location.

    Examples:
        >>> annex_f_method2_prescribed_settings

    Tests:
        Normal, boundary, unit-consistency and sign cases are registered in tests/test_annex_equations_and_procedures.py.

    Implementation notes:
        The relation is transcribed from the cited source. Source ambiguities or dimensional conflicts are exposed rather than silently corrected.
    """
    payload=_load(); qref=payload['tables']['F.2']['rows'].get(load_profile_code)
    if qref is None: raise ValueError('unsupported load_profile_code')
    if climate_zone_name not in payload['tables']['F.3']['rows'] or climate_zone_name not in payload['tables']['F.4']['rows']: raise ValueError('unsupported climate_zone_name')
    if storage_location_code not in {'HS','OUTSIDE'}: raise ValueError('storage_location_code must be HS or OUTSIDE')
    return {
     'monthly_water_heating_use_kwh':30.5*0.6*qref*1.09,
     'cold_water_temperature_c':10.0,
     'solar_irradiance_w_m2':payload['tables']['F.3']['rows'][climate_zone_name],
     'outside_air_temperature_c':payload['tables']['F.4']['rows'][climate_zone_name],
     'storage_location_code':storage_location_code,
     'service_share_dimensionless':1.0,
     'collector_loop_heat_loss_coefficient_w_k':6.0+0.3*collector_area_m2,
     'collector_loop_efficiency_dimensionless':1.0-peak_collector_efficiency_dimensionless*first_order_heat_loss_w_m2k/100.0,
     'application_correction_factor_dimensionless':1.08,
     'high_temperature_c':40.0,
     'backup_set_temperature_c':60.0,
     'heated_room_temperature_c':20.0,
     'water_service_temperature_c':40.0,
    }

