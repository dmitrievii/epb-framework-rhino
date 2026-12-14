"""BS EN 15316-4-3:2017 photovoltaic Methods 4-6 core equations (62)-(69)."""
from __future__ import annotations

def pv_annual_electricity_kwh(pv_plane_irradiation_kwh_m2: float, peak_power_kw: float, system_performance_factor: float, reference_irradiance_kw_m2: float):
    """Calculate annual photovoltaic electrical energy output.
    
        Summary:
            Calculate annual photovoltaic electrical energy output.
    
        Standard reference:
            Clause 6.2.2.4, Formula (62), page 43.
    
        Parameters:
            pv_plane_irradiation_kwh_m2: PV-plane solar irradiation for the annual period, kWh/m².
            peak_power_kw: PV peak power, kW.
            system_performance_factor: System performance factor f_perf.
            reference_irradiance_kw_m2: Reference irradiance I_ref, kW/m².
    
        Returns:
            float, electrical energy output in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh/m²·kW/(kW/m²) = kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> pv_annual_electricity_kwh(100, 5, 0.8, 1)
            400.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if reference_irradiance_kw_m2 == 0:
        raise ValueError("reference_irradiance_kw_m2 must be non-zero")
    return pv_plane_irradiation_kwh_m2 * peak_power_kw * system_performance_factor / reference_irradiance_kw_m2

def pv_annual_plane_irradiation_kwh_m2(horizontal_irradiation_kwh_m2: float, tilt_orientation_factor: float):
    """Calculate annual solar irradiation on the photovoltaic modules.
    
        Summary:
            Calculate annual solar irradiation on the photovoltaic modules.
    
        Standard reference:
            Clause 6.2.2.5, Formula (63), page 44.
    
        Parameters:
            horizontal_irradiation_kwh_m2: Annual global irradiation on horizontal plane, kWh/m².
            tilt_orientation_factor: Annual tilt/orientation conversion factor f_tlt.
    
        Returns:
            float, annual PV-plane irradiation in kWh/m².
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh/m² × dimensionless factor.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> pv_annual_plane_irradiation_kwh_m2(1000, 1.1)
            1100.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return horizontal_irradiation_kwh_m2 * tilt_orientation_factor

def pv_annual_peak_power_kw(peak_power_coefficient_kw_m2: float, module_area_m2: float):
    """Calculate annual-method PV peak power if not otherwise available.
    
        Summary:
            Calculate annual-method PV peak power if not otherwise available.
    
        Standard reference:
            Clause 6.2.2.6, Formula (64), page 44.
    
        Parameters:
            peak_power_coefficient_kw_m2: Peak-power coefficient K_pk, kW/m².
            module_area_m2: Total PV module area without frames/gaps, m².
    
        Returns:
            float, peak power in kW.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kW/m² × m².
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> pv_annual_peak_power_kw(0.2, 20)
            4.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return peak_power_coefficient_kw_m2 * module_area_m2

def pv_monthly_electricity_kwh(pv_plane_monthly_irradiation_kwh_m2: float, peak_power_kw: float, system_performance_factor: float, reference_irradiance_kw_m2: float):
    """Calculate monthly photovoltaic electrical energy output.
    
        Summary:
            Calculate monthly photovoltaic electrical energy output.
    
        Standard reference:
            Clause 6.2.3.5, Formula (65), page 46.
    
        Parameters:
            pv_plane_monthly_irradiation_kwh_m2: PV-plane solar irradiation for the monthly period, kWh/m².
            peak_power_kw: PV peak power, kW.
            system_performance_factor: System performance factor f_perf.
            reference_irradiance_kw_m2: Reference irradiance I_ref, kW/m².
    
        Returns:
            float, electrical energy output in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh/m²·kW/(kW/m²) = kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> pv_monthly_electricity_kwh(100, 5, 0.8, 1)
            400.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if reference_irradiance_kw_m2 == 0:
        raise ValueError("reference_irradiance_kw_m2 must be non-zero")
    return pv_plane_monthly_irradiation_kwh_m2 * peak_power_kw * system_performance_factor / reference_irradiance_kw_m2

def pv_monthly_plane_irradiation_kwh_m2(horizontal_monthly_irradiation_kwh_m2: float, monthly_tilt_orientation_factor: float):
    """Calculate monthly solar irradiation on the photovoltaic modules.
    
        Summary:
            Calculate monthly solar irradiation on the photovoltaic modules.
    
        Standard reference:
            Clause 6.2.3.6, Formula (66), page 47.
    
        Parameters:
            horizontal_monthly_irradiation_kwh_m2: Monthly horizontal global irradiation, kWh/m².
            monthly_tilt_orientation_factor: Monthly conversion factor f_tlt,m.
    
        Returns:
            float, monthly PV-plane irradiation in kWh/m².
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh/m² × dimensionless factor.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> pv_monthly_plane_irradiation_kwh_m2(100, 1.1)
            110.00000000000001
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return horizontal_monthly_irradiation_kwh_m2 * monthly_tilt_orientation_factor

def pv_monthly_peak_power_kw(peak_power_coefficient_kw_m2: float, module_area_m2: float):
    """Calculate monthly-method PV peak power if not otherwise available.
    
        Summary:
            Calculate monthly-method PV peak power if not otherwise available.
    
        Standard reference:
            Clause 6.2.3.7, Formula (67), page 47.
    
        Parameters:
            peak_power_coefficient_kw_m2: Peak-power coefficient K_pk, kW/m².
            module_area_m2: Total PV module area, m².
    
        Returns:
            float, kW.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kW/m² × m².
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> pv_monthly_peak_power_kw(0.2, 20)
            4.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return peak_power_coefficient_kw_m2 * module_area_m2

def pv_hourly_electricity_kwh(pv_plane_hourly_irradiation_kwh_m2: float, peak_power_kw: float, system_performance_factor: float, reference_irradiance_kw_m2: float):
    """Calculate hourly photovoltaic electrical energy output.
    
        Summary:
            Calculate hourly photovoltaic electrical energy output.
    
        Standard reference:
            Clause 6.2.4.7.2, Formula (68), page 51.
    
        Parameters:
            pv_plane_hourly_irradiation_kwh_m2: PV-plane solar irradiation for the hourly period, kWh/m².
            peak_power_kw: PV peak power, kW.
            system_performance_factor: System performance factor f_perf.
            reference_irradiance_kw_m2: Reference irradiance I_ref, kW/m².
    
        Returns:
            float, electrical energy output in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh/m²·kW/(kW/m²) = kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> pv_hourly_electricity_kwh(100, 5, 0.8, 1)
            400.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if reference_irradiance_kw_m2 == 0:
        raise ValueError("reference_irradiance_kw_m2 must be non-zero")
    return pv_plane_hourly_irradiation_kwh_m2 * peak_power_kw * system_performance_factor / reference_irradiance_kw_m2

def pv_hourly_peak_power_kw(peak_power_coefficient_kw_m2: float, module_area_m2: float):
    """Calculate hourly-method PV peak power if not otherwise available.
    
        Summary:
            Calculate hourly-method PV peak power if not otherwise available.
    
        Standard reference:
            Clause 6.2.4.7.4, Formula (69), page 51.
    
        Parameters:
            peak_power_coefficient_kw_m2: Peak-power coefficient K_pk, kW/m².
            module_area_m2: Total PV module area, m².
    
        Returns:
            float, kW.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kW/m² × m².
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> pv_hourly_peak_power_kw(0.2, 20)
            4.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return peak_power_coefficient_kw_m2 * module_area_m2

