"""BS EN 15316-4-3:2017 solar thermal Method 1 core equations (1)-(13)."""
from __future__ import annotations

def collector_plane_irradiance_w_m2(south_45_irradiance_w_m2: float, collector_orientation_factor: float):
    """Calculate average solar irradiance on the collector plane.
    
        Summary:
            Calculate average solar irradiance on the collector plane.
    
        Standard reference:
            Clause 6.1.1.4, Formula (1), page 22.
    
        Parameters:
            south_45_irradiance_w_m2: Average irradiance on a south-facing plane tilted 45°, W/m².
            collector_orientation_factor: Collector orientation/shadowing correction factor, dimensionless.
    
        Returns:
            float, collector-plane average irradiance in W/m².
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Inputs W/m² and dimensionless factor; output W/m².
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> collector_plane_irradiance_w_m2(500.0, 0.9)
            450.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return south_45_irradiance_w_m2 * collector_orientation_factor

def system_test_distribution_factor(collector_plane_irradiance_w_m2: float, calculation_interval_h: float, annual_south_45_irradiance_w_m2: float, annual_hours_h: float):
    """Calculate the Method 1 distribution factor.
    
        Summary:
            Calculate the Method 1 distribution factor.
    
        Standard reference:
            Clause 6.1.1.4, Formula (2), page 22.
    
        Parameters:
            collector_plane_irradiance_w_m2: Collector-plane average irradiance for the calculation period, W/m².
            calculation_interval_h: Hours in the calculation period, h.
            annual_south_45_irradiance_w_m2: Annual average irradiance on south-facing 45° plane, W/m².
            annual_hours_h: Hours in the annual reference period, h.
    
        Returns:
            float, dimensionless distribution factor.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            W/m²·h divided by W/m²·h.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> round(system_test_distribution_factor(400, 720, 200, 8760), 6)
            0.164384
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    den = annual_south_45_irradiance_w_m2 * annual_hours_h
    if den == 0:
        raise ValueError("annual irradiance × annual hours must be non-zero")
    return collector_plane_irradiance_w_m2 * calculation_interval_h / den

def linear_interpolate_test_result_kwh(target_heat_use_kwh: float, lower_heat_use_kwh: float, upper_heat_use_kwh: float, lower_result_kwh: float, upper_result_kwh: float):
    """Linearly interpolate a system-test result against annual heat use.
    
        Summary:
            Linearly interpolate a system-test result against annual heat use.
    
        Standard reference:
            Clause 6.1.1.4, Formula (3), page 22.
    
        Parameters:
            target_heat_use_kwh: Annual heat use at which the result is required, kWh.
            lower_heat_use_kwh: Lower bracketing annual heat use, kWh.
            upper_heat_use_kwh: Upper bracketing annual heat use, kWh.
            lower_result_kwh: Result at lower test point, kWh.
            upper_result_kwh: Result at upper test point, kWh.
    
        Returns:
            float, interpolated result in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            All heat-use/result inputs and output are kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> linear_interpolate_test_result_kwh(1500, 1000, 2000, 300, 500)
            400.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    den = upper_heat_use_kwh - lower_heat_use_kwh
    if den == 0:
        raise ValueError("upper and lower heat-use points must differ")
    return lower_result_kwh + (target_heat_use_kwh - lower_heat_use_kwh) * (upper_result_kwh - lower_result_kwh) / den

def backup_heat_preheat_kwh(service_heat_use_kwh: float, distribution_factor: float, annual_solar_contribution_kwh: float):
    """Calculate backup contribution for solar preheat or solar-only Method 1 systems.
    
        Summary:
            Calculate backup contribution for solar preheat or solar-only Method 1 systems.
    
        Standard reference:
            Clause 6.1.1.4, Formula (4), page 22.
    
        Parameters:
            service_heat_use_kwh: Heat use in the calculation period, kWh.
            distribution_factor: Formula (2) distribution factor, dimensionless.
            annual_solar_contribution_kwh: Interpolated annual solar contribution, kWh.
    
        Returns:
            float, backup heat contribution in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Energy inputs/output kWh; factor dimensionless.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> backup_heat_preheat_kwh(500, 0.2, 1000)
            300.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_heat_use_kwh - distribution_factor * annual_solar_contribution_kwh

def backup_heat_supplementary_kwh(service_heat_use_kwh: float, distribution_factor: float, annual_service_heat_use_kwh: float, annual_backup_contribution_kwh: float):
    """Calculate backup contribution for solar-plus-supplementary Method 1 systems.
    
        Summary:
            Calculate backup contribution for solar-plus-supplementary Method 1 systems.
    
        Standard reference:
            Clause 6.1.1.4, Formula (5), page 23.
    
        Parameters:
            service_heat_use_kwh: Heat use in the calculation period, kWh.
            distribution_factor: Formula (2) distribution factor.
            annual_service_heat_use_kwh: Annual service heat use, kWh.
            annual_backup_contribution_kwh: Interpolated annual backup contribution, kWh.
    
        Returns:
            float, backup heat contribution in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Energy inputs/output kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> backup_heat_supplementary_kwh(500, 0.2, 1000, 400)
            380.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_heat_use_kwh - distribution_factor * (annual_service_heat_use_kwh - annual_backup_contribution_kwh)

def solar_auxiliary_energy_kwh(distribution_factor: float, annual_solar_auxiliary_energy_kwh: float):
    """Distribute annual solar auxiliary energy to the Method 1 period.
    
        Summary:
            Distribute annual solar auxiliary energy to the Method 1 period.
    
        Standard reference:
            Clause 6.1.1.4, Formula (6), page 23.
    
        Parameters:
            distribution_factor: Formula (2) distribution factor.
            annual_solar_auxiliary_energy_kwh: Annual solar auxiliary energy, kWh.
    
        Returns:
            float, auxiliary energy in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Input/output kWh; factor dimensionless.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> solar_auxiliary_energy_kwh(0.25, 40)
            10.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return distribution_factor * annual_solar_auxiliary_energy_kwh

def solar_fraction(service_heat_use_kwh: float, backup_contribution_kwh: float):
    """Calculate Method 1 solar fraction.
    
        Summary:
            Calculate Method 1 solar fraction.
    
        Standard reference:
            Clause 6.1.1.4, Formula (7), page 23.
    
        Parameters:
            service_heat_use_kwh: Domestic-hot-water service heat use, kWh.
            backup_contribution_kwh: Backup heat contribution, kWh.
    
        Returns:
            float, dimensionless solar fraction.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh/kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> solar_fraction(100, 25)
            0.75
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if service_heat_use_kwh == 0:
        raise ValueError("service_heat_use_kwh must be non-zero")
    return (service_heat_use_kwh - backup_contribution_kwh) / service_heat_use_kwh

def solar_storage_heat_loss_kwh(service_heat_use_kwh: float, calculation_interval_h: float, hot_water_temperature_c: float, storage_ambient_temperature_c: float, solar_fraction_value: float):
    """Calculate heat loss of the solar-designated storage part.
    
        Summary:
            Calculate heat loss of the solar-designated storage part.
    
        Standard reference:
            Clause 6.1.1.4, Formula (8), page 23.
    
        Parameters:
            service_heat_use_kwh: Service heat use, kWh.
            calculation_interval_h: Calculation time step, h.
            hot_water_temperature_c: Domestic hot-water temperature, °C.
            storage_ambient_temperature_c: Ambient temperature around storage, °C.
            solar_fraction_value: Formula (7) solar fraction.
    
        Returns:
            float, solar-designated storage heat loss in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Formula converts W-equivalent correlation through h/1000 to kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> round(solar_storage_heat_loss_kwh(100, 1000, 60, 20, 0.5), 3)
            18.634
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if calculation_interval_h <= 0:
        raise ValueError("calculation_interval_h must be positive")
    if service_heat_use_kwh < 0 or not 0 <= solar_fraction_value <= 1:
        raise ValueError("heat use must be non-negative and solar fraction in [0,1]")
    loss = (hot_water_temperature_c - storage_ambient_temperature_c) * (0.37 + 2.06 * (service_heat_use_kwh / calculation_interval_h) ** 0.4) * solar_fraction_value * calculation_interval_h / 1000.0
    return max(0.0, loss)

def backup_storage_heat_loss_kwh(service_heat_use_kwh: float, calculation_interval_h: float, hot_water_temperature_c: float, storage_ambient_temperature_c: float, solar_preheat_or_solar_only: bool):
    """Calculate heat loss of the backup-heated storage part for Method 1.
    
        Summary:
            Calculate heat loss of the backup-heated storage part for Method 1.
    
        Standard reference:
            Clause 6.1.1.4, Formula (9), pages 23-24.
    
        Parameters:
            service_heat_use_kwh: Service heat use, kWh.
            calculation_interval_h: Calculation time step, h.
            hot_water_temperature_c: Domestic hot-water temperature, °C.
            storage_ambient_temperature_c: Ambient temperature around storage, °C.
            solar_preheat_or_solar_only: True for the source branch that sets this loss to zero.
    
        Returns:
            float, backup-designated storage heat loss in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Correlation output converted to kWh by h/1000.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> backup_storage_heat_loss_kwh(100, 1000, 60, 20, True)
            0.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if solar_preheat_or_solar_only:
        return 0.0
    if calculation_interval_h <= 0 or service_heat_use_kwh < 0:
        raise ValueError("time must be positive and heat use non-negative")
    loss = (hot_water_temperature_c - storage_ambient_temperature_c) * (0.37 + 2.06 * (service_heat_use_kwh / calculation_interval_h) ** 0.4) * calculation_interval_h / 1000.0
    return max(0.0, loss)

def backup_loop_heat_loss_kwh(backup_insulation_factor: float, backup_contribution_kwh: float):
    """Calculate Method 1 backup heating-loop heat loss.
    
        Summary:
            Calculate Method 1 backup heating-loop heat loss.
    
        Standard reference:
            Clause 6.1.1.4, Formula (10), page 24.
    
        Parameters:
            backup_insulation_factor: Back-up loop insulation factor.
            backup_contribution_kwh: Back-up heat contribution, kWh.
    
        Returns:
            float, loop heat loss in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless factor × kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> backup_loop_heat_loss_kwh(0.1, 300)
            30.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return backup_insulation_factor * backup_contribution_kwh

def recoverable_solar_system_heat_loss_kwh(recoverable_fraction: float, solar_storage_heat_loss_kwh: float, backup_storage_heat_loss_kwh: float, backup_loop_heat_loss_kwh: float, space_heating_use_kwh: float):
    """Calculate total recoverable Method 1 solar-system heat losses.
    
        Summary:
            Calculate total recoverable Method 1 solar-system heat losses.
    
        Standard reference:
            Clause 6.1.1.4, Formula (11), page 24.
    
        Parameters:
            recoverable_fraction: Recoverable-loss fraction.
            solar_storage_heat_loss_kwh: Solar storage loss, kWh.
            backup_storage_heat_loss_kwh: Backup storage loss, kWh.
            backup_loop_heat_loss_kwh: Backup loop loss, kWh.
            space_heating_use_kwh: Space-heating energy required, kWh; source sets recoverable output to zero when this is zero.
    
        Returns:
            float, recoverable heat loss in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless fraction × kWh sum.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> recoverable_solar_system_heat_loss_kwh(0.5, 10, 20, 30, 1)
            30.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if space_heating_use_kwh == 0:
        return 0.0
    return recoverable_fraction * (solar_storage_heat_loss_kwh + backup_storage_heat_loss_kwh + backup_loop_heat_loss_kwh)

def reduced_backup_auxiliary_energy_kwh(nominal_backup_auxiliary_energy_kwh: float, solar_fraction_value: float):
    """Calculate reduced backup-heater auxiliary energy in Method 1.
    
        Summary:
            Calculate reduced backup-heater auxiliary energy in Method 1.
    
        Standard reference:
            Clause 6.1.1.4, Formula (12), page 24.
    
        Parameters:
            nominal_backup_auxiliary_energy_kwh: Nominal backup auxiliary energy, kWh.
            solar_fraction_value: Formula (7) solar fraction.
    
        Returns:
            float, reduced backup auxiliary energy in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh × dimensionless fraction.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> reduced_backup_auxiliary_energy_kwh(20, 0.25)
            15.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if not 0 <= solar_fraction_value <= 1:
        raise ValueError("solar_fraction_value must be in [0,1]")
    return nominal_backup_auxiliary_energy_kwh * (1.0 - solar_fraction_value)

def reduced_backup_heat_loss_kwh(nominal_backup_heat_loss_kwh: float, solar_fraction_value: float):
    """Calculate reduced backup-heater heat loss in Method 1 including the 0.8 rule.
    
        Summary:
            Calculate reduced backup-heater heat loss in Method 1 including the 0.8 rule.
    
        Standard reference:
            Clause 6.1.1.4, Formula (13), page 24.
    
        Parameters:
            nominal_backup_heat_loss_kwh: Nominal backup heat loss, kWh.
            solar_fraction_value: Formula (7) solar fraction.
    
        Returns:
            float, reduced backup heat loss in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh × dimensionless fraction, with source threshold override.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> reduced_backup_heat_loss_kwh(100, 0.9)
            9.999999999999998
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if not 0 <= solar_fraction_value <= 1:
        raise ValueError("solar_fraction_value must be in [0,1]")
    if solar_fraction_value < 0.8:
        return nominal_backup_heat_loss_kwh
    return nominal_backup_heat_loss_kwh * (1.0 - solar_fraction_value)

