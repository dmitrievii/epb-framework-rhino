"""BS EN 15316-4-3:2017 monthly solar thermal Method 2 core equations.

Formula (38) is intentionally not implemented in v0.2 because the available
source extraction does not preserve its factor ordering with sufficient
certainty for an auditable transcription.
"""
from __future__ import annotations

def biaxial_hemispherical_incidence_angle_modifier(incidence_modifier_40_0: float, incidence_modifier_0_40: float):
    """Calculate hemispherical IAM from bi-/multi-axial IAM components.
    
        Summary:
            Calculate hemispherical IAM from bi-/multi-axial IAM components.
    
        Standard reference:
            Clause 6.1.2.3.1, Formula (13a), page 25.
    
        Parameters:
            incidence_modifier_40_0: IAM for the first 40°/0° axis condition.
            incidence_modifier_0_40: IAM for the orthogonal 0°/40° axis condition.
    
        Returns:
            float, dimensionless Khem(50°).
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless product.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> biaxial_hemispherical_incidence_angle_modifier(0.9, 0.8)
            0.7200000000000001
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return incidence_modifier_40_0 * incidence_modifier_0_40

def monthly_collector_plane_irradiance_w_m2(south_45_monthly_irradiance_w_m2: float, collector_orientation_factor: float):
    """Calculate monthly average collector-plane irradiance.
    
        Summary:
            Calculate monthly average collector-plane irradiance.
    
        Standard reference:
            Clause 6.1.2.5.1, Formula (14), page 28.
    
        Parameters:
            south_45_monthly_irradiance_w_m2: Monthly average irradiance on south-facing 45° plane, W/m².
            collector_orientation_factor: Collector orientation/shadowing factor.
    
        Returns:
            float, collector-plane monthly average irradiance in W/m².
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            W/m² × dimensionless factor.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> monthly_collector_plane_irradiance_w_m2(300, 0.8)
            240.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return south_45_monthly_irradiance_w_m2 * collector_orientation_factor

def water_heating_service_share(water_heating_use_kwh: float, space_heating_use_kwh: float, water_heating_only: bool = False):
    """Calculate the water-heating service share.
    
        Summary:
            Calculate the water-heating service share.
    
        Standard reference:
            Clause 6.1.2.5.2, Formula (15), page 29.
    
        Parameters:
            water_heating_use_kwh: Monthly water-heating heat use, kWh.
            space_heating_use_kwh: Monthly space-heating heat use, kWh.
            water_heating_only: True for the source branch where the share is fixed to 1.
    
        Returns:
            float, dimensionless service share.
    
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
            >>> water_heating_service_share(60, 40)
            0.6
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if water_heating_only:
        return 1.0
    den = water_heating_use_kwh + space_heating_use_kwh
    if den == 0:
        raise ValueError("combined service heat use must be non-zero")
    return water_heating_use_kwh / den

def water_heating_collector_area_m2(service_share: float, collector_module_area_m2: float, collector_module_count: float):
    """Calculate effective collector area assigned to water heating.
    
        Summary:
            Calculate effective collector area assigned to water heating.
    
        Standard reference:
            Clause 6.1.2.5.2, Formula (16), page 29.
    
        Parameters:
            service_share: Formula (15) share.
            collector_module_area_m2: Reference area of one collector module, m².
            collector_module_count: Number of installed collector modules.
    
        Returns:
            float, effective collector area in m².
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless × m² × count.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> water_heating_collector_area_m2(0.6, 2, 5)
            6.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_share * collector_module_area_m2 * collector_module_count

def water_heating_total_storage_volume_l(service_share: float, total_storage_volume_l: float):
    """Calculate effective total storage volume for water heating.
    
        Summary:
            Calculate effective total storage volume for water heating.
    
        Standard reference:
            Clause 6.1.2.5.2, Formula (17), page 30.
    
        Parameters:
            service_share: Formula (15) share.
            total_storage_volume_l: Whole storage volume, L.
    
        Returns:
            float, effective storage volume in L.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless × L.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> water_heating_total_storage_volume_l(0.6, 500)
            300.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_share * total_storage_volume_l

def water_heating_backup_storage_volume_l(service_share: float, backup_storage_volume_l: float):
    """Calculate effective backup-designated storage volume for water heating.
    
        Summary:
            Calculate effective backup-designated storage volume for water heating.
    
        Standard reference:
            Clause 6.1.2.5.2, Formula (18), page 30.
    
        Parameters:
            service_share: Formula (15) share.
            backup_storage_volume_l: Whole backup-designated volume, L.
    
        Returns:
            float, effective backup storage volume in L.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless × L.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> water_heating_backup_storage_volume_l(0.6, 200)
            120.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_share * backup_storage_volume_l

def water_heating_storage_heat_loss_coefficient_w_k(service_share: float, total_storage_heat_loss_coefficient_w_k: float):
    """Calculate effective storage heat-loss coefficient for water heating.
    
        Summary:
            Calculate effective storage heat-loss coefficient for water heating.
    
        Standard reference:
            Clause 6.1.2.5.2, Formula (19), page 30.
    
        Parameters:
            service_share: Formula (15) share.
            total_storage_heat_loss_coefficient_w_k: Whole-storage heat-loss coefficient, W/K.
    
        Returns:
            float, W/K.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless × W/K.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> water_heating_storage_heat_loss_coefficient_w_k(0.6, 5)
            3.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_share * total_storage_heat_loss_coefficient_w_k

def water_heating_reference_temperature_c(service_temperature_c: float, cold_water_temperature_c: float, outside_air_temperature_c: float):
    """Calculate Method 2 water-heating reference temperature.
    
        Summary:
            Calculate Method 2 water-heating reference temperature.
    
        Standard reference:
            Clause 6.1.2.5.2, Formula (20), page 30.
    
        Parameters:
            service_temperature_c: Domestic hot-water service temperature, °C.
            cold_water_temperature_c: Monthly cold-water temperature, °C.
            outside_air_temperature_c: Monthly average outside-air temperature, °C.
    
        Returns:
            float, reference temperature in °C.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Temperatures in °C; linear empirical relation returns °C.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> water_heating_reference_temperature_c(40, 10, 5)
            90.8
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return 11.6 + 1.18 * service_temperature_c + 3.86 * cold_water_temperature_c - 1.32 * outside_air_temperature_c

def water_heating_pump_power_w(service_share: float, collector_pump_power_w: float):
    """Calculate effective collector-pump power for water heating.
    
        Summary:
            Calculate effective collector-pump power for water heating.
    
        Standard reference:
            Clause 6.1.2.5.2, Formula (21), page 30.
    
        Parameters:
            service_share: Formula (15) share.
            collector_pump_power_w: Collector-pump power, W.
    
        Returns:
            float, W.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless × W.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> water_heating_pump_power_w(0.6, 100)
            60.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_share * collector_pump_power_w

def space_heating_service_share(water_heating_use_kwh: float, space_heating_use_kwh: float, space_heating_only: bool = False):
    """Calculate the space-heating service share.
    
        Summary:
            Calculate the space-heating service share.
    
        Standard reference:
            Clause 6.1.2.5.3, Formula (22), page 31.
    
        Parameters:
            water_heating_use_kwh: Monthly water-heating heat use, kWh.
            space_heating_use_kwh: Monthly space-heating heat use, kWh.
            space_heating_only: True for the source branch where the share is fixed to 1.
    
        Returns:
            float, dimensionless service share.
    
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
            >>> space_heating_service_share(60, 40)
            0.4
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if space_heating_only:
        return 1.0
    den = water_heating_use_kwh + space_heating_use_kwh
    if den == 0:
        raise ValueError("combined service heat use must be non-zero")
    return space_heating_use_kwh / den

def space_heating_collector_area_m2(service_share: float, collector_module_area_m2: float, collector_module_count: float):
    """Calculate collector area assigned to space heating.
    
        Summary:
            Calculate collector area assigned to space heating.
    
        Standard reference:
            Clause 6.1.2.5.3, Formula (23), page 32.
    
        Parameters:
            service_share: Formula (22) share.
            collector_module_area_m2: Reference area per module, m².
            collector_module_count: Installed module count.
    
        Returns:
            float, m².
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless × m² × count.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> space_heating_collector_area_m2(0.4, 2, 5)
            4.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_share * collector_module_area_m2 * collector_module_count

def space_heating_total_storage_volume_l(service_share: float, total_storage_volume_l: float):
    """Calculate total storage volume assigned to space heating.
    
        Summary:
            Calculate total storage volume assigned to space heating.
    
        Standard reference:
            Clause 6.1.2.5.3, Formula (24), page 32.
    
        Parameters:
            service_share: Formula (22) share.
            total_storage_volume_l: Whole storage volume, L.
    
        Returns:
            float, L.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless × L.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> space_heating_total_storage_volume_l(0.4, 500)
            200.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_share * total_storage_volume_l

def space_heating_backup_storage_volume_l(service_share: float, backup_storage_volume_l: float):
    """Calculate backup storage volume assigned to space heating.
    
        Summary:
            Calculate backup storage volume assigned to space heating.
    
        Standard reference:
            Clause 6.1.2.5.3, Formula (25), page 32.
    
        Parameters:
            service_share: Formula (22) share.
            backup_storage_volume_l: Whole backup-designated volume, L.
    
        Returns:
            float, L.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless × L.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> space_heating_backup_storage_volume_l(0.4, 200)
            80.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_share * backup_storage_volume_l

def space_heating_storage_heat_loss_coefficient_w_k(service_share: float, total_storage_heat_loss_coefficient_w_k: float):
    """Calculate storage heat-loss coefficient assigned to space heating.
    
        Summary:
            Calculate storage heat-loss coefficient assigned to space heating.
    
        Standard reference:
            Clause 6.1.2.5.3, Formula (26), page 32.
    
        Parameters:
            service_share: Formula (22) share.
            total_storage_heat_loss_coefficient_w_k: Whole-storage heat-loss coefficient, W/K.
    
        Returns:
            float, W/K.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless × W/K.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> space_heating_storage_heat_loss_coefficient_w_k(0.4, 5)
            2.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_share * total_storage_heat_loss_coefficient_w_k

def space_heating_pump_power_w(service_share: float, collector_pump_power_w: float):
    """Calculate collector-pump power assigned to space heating.
    
        Summary:
            Calculate collector-pump power assigned to space heating.
    
        Standard reference:
            Clause 6.1.2.5.3, Formula (28), page 32.
    
        Parameters:
            service_share: Formula (22) share.
            collector_pump_power_w: Collector-pump power, W.
    
        Returns:
            float, W.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless × W.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> space_heating_pump_power_w(0.4, 100)
            40.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_share * collector_pump_power_w

def space_heating_reference_temperature_c(distribution_return_temperature_c: float):
    """Calculate Method 2 space-heating reference temperature.
    
        Summary:
            Calculate Method 2 space-heating reference temperature.
    
        Standard reference:
            Clause 6.1.2.5.3, Formula (27), page 32.
    
        Parameters:
            distribution_return_temperature_c: Space-heating distribution return temperature, °C.
    
        Returns:
            float, reference temperature in °C.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Input/output °C.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> space_heating_reference_temperature_c(40)
            85.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return 0.75 * distribution_return_temperature_c + 55.0

def storage_capacity_correction_factor(service_collector_area_m2: float, solar_dedicated_storage_volume_l: float):
    """Calculate storage-tank capacity correction factor.
    
        Summary:
            Calculate storage-tank capacity correction factor.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (29), page 33.
    
        Parameters:
            service_collector_area_m2: Collector area assigned to the service, m².
            solar_dedicated_storage_volume_l: Storage volume dedicated to solar heat, L.
    
        Returns:
            float, dimensionless correction factor.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            The source empirical relation uses 75 with the stated m²/L inputs and returns a dimensionless factor.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> round(storage_capacity_correction_factor(10, 750), 6)
            1.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if solar_dedicated_storage_volume_l <= 0:
        raise ValueError("solar_dedicated_storage_volume_l must be positive")
    return (75.0 * service_collector_area_m2 / solar_dedicated_storage_volume_l) ** 0.25

def solar_dedicated_storage_volume_l(system_layout: str, service_total_storage_volume_l: float, backup_storage_fraction_value: float):
    """Calculate storage volume dedicated to solar heat according to system layout.
    
        Summary:
            Calculate storage volume dedicated to solar heat according to system layout.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (30), page 33.
    
        Parameters:
            system_layout: SOL_TYPE branch: SER or PAR.
            service_total_storage_volume_l: Service-designated total storage volume, L.
            backup_storage_fraction_value: Formula (31) backup fraction; used for PAR.
    
        Returns:
            float, solar-dedicated volume in L.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Volume in L; fraction dimensionless.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> solar_dedicated_storage_volume_l("PAR", 500, 0.2)
            400.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    layout = system_layout.upper()
    if layout == "SER":
        return service_total_storage_volume_l
    if layout == "PAR":
        if not 0 <= backup_storage_fraction_value <= 1:
            raise ValueError("backup_storage_fraction_value must be in [0,1]")
        return service_total_storage_volume_l * (1.0 - backup_storage_fraction_value)
    raise ValueError("system_layout must be SER or PAR")

def backup_storage_fraction(service_backup_storage_volume_l: float, backup_control_factor: float, service_total_storage_volume_l: float):
    """Calculate fraction of storage volume used for backup heating.
    
        Summary:
            Calculate fraction of storage volume used for backup heating.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (31), page 33.
    
        Parameters:
            service_backup_storage_volume_l: Service-designated backup storage volume, L.
            backup_control_factor: Back-up heater control factor f_bu.
            service_total_storage_volume_l: Service-designated total storage volume, L.
    
        Returns:
            float, dimensionless backup storage fraction.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            L/(dimensionless·L).
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> backup_storage_fraction(100, 1, 500)
            0.2
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    den = backup_control_factor * service_total_storage_volume_l
    if den == 0:
        raise ValueError("backup control factor × total storage volume must be non-zero")
    return service_backup_storage_volume_l / den

def backup_designated_storage_heat_loss_kwh(storage_heat_loss_coefficient_w_k: float, service_total_storage_volume_l: float, solar_dedicated_storage_volume_l: float, backup_set_temperature_c: float, storage_ambient_temperature_c: float, calculation_interval_h: float, storage_loss_already_in_backup_efficiency: bool = False):
    """Calculate heat loss of the backup-designated storage part.
    
        Summary:
            Calculate heat loss of the backup-designated storage part.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (32), page 33.
    
        Parameters:
            storage_heat_loss_coefficient_w_k: Service storage heat-loss coefficient, W/K.
            service_total_storage_volume_l: Service-designated total volume, L.
            solar_dedicated_storage_volume_l: Solar-designated volume, L.
            backup_set_temperature_c: Backup thermostat set temperature, °C.
            storage_ambient_temperature_c: Monthly storage ambient temperature, °C.
            calculation_interval_h: Hours in month, h.
            storage_loss_already_in_backup_efficiency: If true, applies the source note and returns zero to avoid double counting.
    
        Returns:
            float, backup-designated storage loss in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            W/K·K·h/1000 = kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> backup_designated_storage_heat_loss_kwh(5, 500, 400, 60, 20, 720)
            28.8
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if storage_loss_already_in_backup_efficiency:
        return 0.0
    if service_total_storage_volume_l == 0:
        raise ValueError("service_total_storage_volume_l must be non-zero")
    return storage_heat_loss_coefficient_w_k * ((service_total_storage_volume_l - solar_dedicated_storage_volume_l) / service_total_storage_volume_l) * (backup_set_temperature_c - storage_ambient_temperature_c) * calculation_interval_h / 1000.0

def solar_part_heat_use_kwh(service_solar_heat_use_kwh: float, backup_storage_heat_loss_kwh: float):
    """Calculate heat use applied to the solar part of the system.
    
        Summary:
            Calculate heat use applied to the solar part of the system.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (32a), page 33.
    
        Parameters:
            service_solar_heat_use_kwh: Service heat use, kWh.
            backup_storage_heat_loss_kwh: Backup-designated storage heat loss, kWh.
    
        Returns:
            float, kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh + kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> solar_part_heat_use_kwh(500, 20)
            520.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_solar_heat_use_kwh + backup_storage_heat_loss_kwh

def x_factor(service_collector_area_m2: float, collector_loop_heat_loss_coefficient_w_m2k: float, collector_loop_efficiency: float, reference_temperature_c: float, outside_air_temperature_c: float, storage_capacity_correction_factor_value: float, calculation_interval_h: float, solar_part_heat_use_kwh: float):
    """Calculate Method 2 factor X with its source bounds.
    
        Summary:
            Calculate Method 2 factor X with its source bounds.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (33), pages 33-34.
    
        Parameters:
            service_collector_area_m2: Service collector area, m².
            collector_loop_heat_loss_coefficient_w_m2k: Formula (34) H_loop, W/(m²·K).
            collector_loop_efficiency: Collector-loop efficiency η_loop.
            reference_temperature_c: Service reference temperature, °C.
            outside_air_temperature_c: Monthly outside-air temperature, °C.
            storage_capacity_correction_factor_value: Formula (29) f_sto,m.
            calculation_interval_h: Hours in month, h.
            solar_part_heat_use_kwh: Formula (32a) Q_sol;ls;us, kWh.
    
        Returns:
            float, dimensionless X bounded to [0,18].
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            m²·W/(m²K)·K·h/(1000·kWh) is dimensionless.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> x_factor(10, 5, 0.9, 60, 10, 1, 720, 1000)
            1.62
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if solar_part_heat_use_kwh == 0:
        raise ValueError("solar_part_heat_use_kwh must be non-zero")
    x = service_collector_area_m2 * collector_loop_heat_loss_coefficient_w_m2k * collector_loop_efficiency * (reference_temperature_c - outside_air_temperature_c) * storage_capacity_correction_factor_value * calculation_interval_h / (1000.0 * solar_part_heat_use_kwh)
    return min(18.0, max(0.0, x))

def collector_loop_heat_loss_coefficient_w_m2k(first_order_collector_loss_w_m2k: float, second_order_collector_loss_w_m2k2: float, piping_heat_loss_coefficient_w_k: float, service_collector_area_m2: float):
    """Calculate collector-loop heat-loss coefficient H_loop.
    
        Summary:
            Calculate collector-loop heat-loss coefficient H_loop.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (34), page 34.
    
        Parameters:
            first_order_collector_loss_w_m2k: Collector first-order loss coefficient a1, W/(m²·K).
            second_order_collector_loss_w_m2k2: Temperature-dependent loss coefficient a2, W/(m²·K²).
            piping_heat_loss_coefficient_w_k: Overall collector-loop piping heat-loss coefficient, W/K.
            service_collector_area_m2: Service collector area, m².
    
        Returns:
            float, W/(m²·K).
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            All terms reduce to W/(m²·K).
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> collector_loop_heat_loss_coefficient_w_m2k(3, 0.01, 10, 10)
            4.4
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if service_collector_area_m2 == 0:
        raise ValueError("service_collector_area_m2 must be non-zero")
    return first_order_collector_loss_w_m2k + 40.0 * second_order_collector_loss_w_m2k2 + piping_heat_loss_coefficient_w_k / service_collector_area_m2

def y_factor(service_collector_area_m2: float, incidence_angle_modifier: float, peak_collector_efficiency: float, collector_loop_efficiency: float, monthly_collector_irradiance_w_m2: float, calculation_interval_h: float, solar_part_heat_use_kwh: float):
    """Calculate Method 2 factor Y with its source minimum.
    
        Summary:
            Calculate Method 2 factor Y with its source minimum.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (35), page 34.
    
        Parameters:
            service_collector_area_m2: Service collector area, m².
            incidence_angle_modifier: Khem(50°).
            peak_collector_efficiency: η0.
            collector_loop_efficiency: η_loop.
            monthly_collector_irradiance_w_m2: Monthly average collector-plane irradiance, W/m².
            calculation_interval_h: Hours in month, h.
            solar_part_heat_use_kwh: Formula (32a) heat use, kWh.
    
        Returns:
            float, dimensionless Y >= 0.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            m²·W/m²·h/(1000·kWh) is dimensionless.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> y_factor(10, 0.9, 0.8, 0.9, 200, 720, 1000)
            0.93312
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if solar_part_heat_use_kwh == 0:
        raise ValueError("solar_part_heat_use_kwh must be non-zero")
    y = service_collector_area_m2 * incidence_angle_modifier * peak_collector_efficiency * collector_loop_efficiency * monthly_collector_irradiance_w_m2 * calculation_interval_h / (1000.0 * solar_part_heat_use_kwh)
    return max(0.0, y)

def first_solar_contribution_estimate_kwh(correction_factor: float, correlation_a: float, correlation_b: float, correlation_c: float, correlation_d: float, correlation_e: float, correlation_f: float, x_factor_value: float, y_factor_value: float, solar_part_heat_use_kwh: float):
    """Calculate first estimate of the Method 2 solar contribution.
    
        Summary:
            Calculate first estimate of the Method 2 solar contribution.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (36), page 34.
    
        Parameters:
            correction_factor: Application correction factor f_app.
            correlation_a: Correlation factor a.
            correlation_b: Correlation factor b.
            correlation_c: Correlation factor c.
            correlation_d: Correlation factor d.
            correlation_e: Correlation factor e.
            correlation_f: Correlation factor f.
            x_factor_value: Formula (33) X.
            y_factor_value: Formula (35) Y.
            solar_part_heat_use_kwh: Formula (32a) heat use, kWh.
    
        Returns:
            float, temporary solar contribution in kWh, minimum zero.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless polynomial × kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> first_solar_contribution_estimate_kwh(1, 1, 0, 0, 0, 0, 0, 0.2, 0.5, 100)
            50.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    poly = (correlation_a * y_factor_value + correlation_b * x_factor_value + correlation_c * y_factor_value**2 + correlation_d * x_factor_value**2 + correlation_e * y_factor_value**3 + correlation_f * x_factor_value**3)
    return max(0.0, correction_factor * poly * solar_part_heat_use_kwh)

def temporary_solar_fraction(temporary_solar_contribution_kwh: float, solar_part_heat_use_kwh: float):
    """Calculate first-estimate solar fraction.
    
        Summary:
            Calculate first-estimate solar fraction.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (37), page 35.
    
        Parameters:
            temporary_solar_contribution_kwh: Formula (36) temporary solar contribution, kWh.
            solar_part_heat_use_kwh: Formula (32a) heat use, kWh.
    
        Returns:
            float, dimensionless fraction capped at 1.
    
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
            >>> temporary_solar_fraction(120, 100)
            1.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if solar_part_heat_use_kwh == 0:
        raise ValueError("solar_part_heat_use_kwh must be non-zero")
    return min(1.0, temporary_solar_contribution_kwh / solar_part_heat_use_kwh)

def solar_storage_heat_loss_kwh(storage_heat_loss_coefficient_w_k: float, solar_dedicated_storage_volume_l: float, service_total_storage_volume_l: float, low_temperature_c: float, high_temperature_c: float, temporary_solar_fraction_dimensionless: float, storage_ambient_temperature_c: float, calculation_interval_h: float):
    """Calculate Method 2 storage heat losses assigned to the solar part.

    Summary:
        Calculate Method 2 storage heat losses assigned to the solar part.

    Standard reference:
        Clause 6.1.2.5.4, Formula (38), page 35.

    Parameters:
        storage_heat_loss_coefficient_w_k: Effective storage heat-loss coefficient Hx;sto;ls. Unit: W/K.
        solar_dedicated_storage_volume_l: Storage volume dedicated to solar heat Vx;sto;sol. Unit: L.
        service_total_storage_volume_l: Total storage volume designated to the service Vx;sto;tot. Unit: L.
        low_temperature_c: Lower reference temperature theta_x;low. Unit: °C.
        high_temperature_c: Upper reference temperature theta_x;high. Unit: °C.
        temporary_solar_fraction_dimensionless: Formula (37) temporary solar fraction f_tmp,m. Unit: dimensionless.
        storage_ambient_temperature_c: Monthly storage ambient temperature theta_sto;amb,m. Unit: °C.
        calculation_interval_h: Monthly calculation interval t_ci,m. Unit: h.

    Returns:
        float, solar-designated storage heat loss in kWh.

    Assumptions:
        The caller supplies the service-designated quantities produced by the preceding Method 2 steps; no Annex B default is inserted implicitly.

    Sign convention:
        The printed algebra is preserved. If the effective storage temperature is below ambient, the returned algebraic heat loss can be negative; no zero clamp is added.

    Unit convention:
        W/K × K × h / 1000 = kWh; the storage-volume ratio and solar fraction are dimensionless.

    Applicability:
        Monthly solar-thermal Method 2 calculation for one service under Clause 6.1.2.5.4.

    Limitations:
        Equation-level implementation only; the function does not select service parameters, storage type, national choices, or informative Annex B defaults.

    Raises:
        ValueError: If service_total_storage_volume_l is zero.

    Examples:
        >>> solar_storage_heat_loss_kwh(2, 200, 300, 20, 60, 0.5, 15, 720)
        12.0

    Tests:
        Normal, boundary, unit-scaling and sign cases are registered in tests/test_remaining_source_blockers_v05.py.

    Implementation notes:
        v0.5 source reinspection established the factor order as H × (Vsol/Vtot) × [theta_low + (theta_high-theta_low)×f_tmp - theta_amb] × f_tmp × t_ci / 1000. No factor is inferred beyond the printed expression and the explicit W·h to kWh conversion already shown by /1000.
    """
    if service_total_storage_volume_l == 0:
        raise ValueError("service_total_storage_volume_l must be non-zero")
    effective_temperature_difference_k = (
        low_temperature_c
        + (high_temperature_c - low_temperature_c) * temporary_solar_fraction_dimensionless
        - storage_ambient_temperature_c
    )
    return (
        storage_heat_loss_coefficient_w_k
        * (solar_dedicated_storage_volume_l / service_total_storage_volume_l)
        * effective_temperature_difference_k
        * temporary_solar_fraction_dimensionless
        * calculation_interval_h
        / 1000.0
    )

def solar_contribution_kwh(temporary_solar_contribution_kwh: float, solar_storage_heat_loss_kwh: float, solar_part_heat_use_kwh: float):
    """Calculate final solar contribution after storage losses.
    
        Summary:
            Calculate final solar contribution after storage losses.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (39), page 35.
    
        Parameters:
            temporary_solar_contribution_kwh: Formula (36) estimate, kWh.
            solar_storage_heat_loss_kwh: Formula (38) storage loss supplied by caller, kWh.
            solar_part_heat_use_kwh: Formula (32a) heat use defining the maximum, kWh.
    
        Returns:
            float, final solar contribution in kWh bounded by source minimum/maximum.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh − kWh, bounded to [0,Q_sol;ls;us].
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> solar_contribution_kwh(80, 10, 100)
            70
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    value = temporary_solar_contribution_kwh - solar_storage_heat_loss_kwh
    return min(solar_part_heat_use_kwh, max(0.0, value))

def backup_contribution_kwh(service_heat_use_kwh: float, solar_contribution_kwh: float, backup_storage_heat_loss_kwh: float):
    """Calculate backup-heater contribution to heat use.
    
        Summary:
            Calculate backup-heater contribution to heat use.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (40), page 35.
    
        Parameters:
            service_heat_use_kwh: Service heat use, kWh.
            solar_contribution_kwh: Final solar contribution, kWh.
            backup_storage_heat_loss_kwh: Backup-designated storage loss, kWh.
    
        Returns:
            float, backup contribution in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh arithmetic.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> backup_contribution_kwh(100, 70, 5)
            35
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_heat_use_kwh - solar_contribution_kwh + backup_storage_heat_loss_kwh

def combined_output_series_kwh(service_heat_use_kwh: float, backup_contribution_kwh: float):
    """Calculate combined system output to distribution for serial layout.
    
        Summary:
            Calculate combined system output to distribution for serial layout.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (41), page 35.
    
        Parameters:
            service_heat_use_kwh: Service heat use, kWh.
            backup_contribution_kwh: Back-up contribution, kWh.
    
        Returns:
            float, output to distribution in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh − kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> combined_output_series_kwh(100, 35)
            65
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_heat_use_kwh - backup_contribution_kwh

def combined_output_parallel_kwh(service_heat_use_kwh: float):
    """Calculate combined system output to distribution for parallel layout.
    
        Summary:
            Calculate combined system output to distribution for parallel layout.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (41b), page 35.
    
        Parameters:
            service_heat_use_kwh: Service heat use, kWh.
    
        Returns:
            float, output to distribution in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Output equals input kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> combined_output_parallel_kwh(100)
            100
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_heat_use_kwh

def backup_distribution_loop_heat_loss_kwh(backup_insulation_factor: float, backup_contribution_kwh: float):
    """Calculate backup heating-loop heat loss in Method 2.
    
        Summary:
            Calculate backup heating-loop heat loss in Method 2.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (42), page 35.
    
        Parameters:
            backup_insulation_factor: Back-up loop insulation factor.
            backup_contribution_kwh: Back-up contribution, kWh.
    
        Returns:
            float, kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless × kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> backup_distribution_loop_heat_loss_kwh(0.1, 35)
            3.5
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return backup_insulation_factor * backup_contribution_kwh

def recoverable_system_losses_kwh(recoverable_fraction: float, solar_storage_heat_loss_kwh: float, backup_storage_heat_loss_kwh: float, backup_loop_heat_loss_kwh: float, space_heating_use_kwh: float):
    """Calculate total recoverable Method 2 solar-system losses.
    
        Summary:
            Calculate total recoverable Method 2 solar-system losses.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (43), page 35.
    
        Parameters:
            recoverable_fraction: Recoverable fraction f_rbl.
            solar_storage_heat_loss_kwh: Solar-designated storage loss, kWh.
            backup_storage_heat_loss_kwh: Backup-designated storage loss, kWh.
            backup_loop_heat_loss_kwh: Backup-loop loss, kWh.
            space_heating_use_kwh: Space-heating use; source sets result zero when this is zero.
    
        Returns:
            float, recoverable losses in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Dimensionless × kWh sum.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> recoverable_system_losses_kwh(0.5, 10, 20, 30, 1)
            30.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if space_heating_use_kwh == 0:
        return 0.0
    return recoverable_fraction * (solar_storage_heat_loss_kwh + backup_storage_heat_loss_kwh + backup_loop_heat_loss_kwh)

def collector_pump_auxiliary_energy_kwh(service_pump_power_w: float, monthly_pump_operation_time_h: float):
    """Calculate monthly collector-pump auxiliary energy.
    
        Summary:
            Calculate monthly collector-pump auxiliary energy.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (44), page 36.
    
        Parameters:
            service_pump_power_w: Service-assigned pump power, W.
            monthly_pump_operation_time_h: Monthly pump operation time, h.
    
        Returns:
            float, kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            W·h/1000 = kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> collector_pump_auxiliary_energy_kwh(100, 50)
            5.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return service_pump_power_w * monthly_pump_operation_time_h / 1000.0

def monthly_collector_pump_operation_time_h(annual_pump_operation_time_h: float, monthly_solar_irradiance_w_m2: float, annual_monthly_irradiance_sum_w_m2: float):
    """Distribute annual collector-pump operation time by monthly irradiance.
    
        Summary:
            Distribute annual collector-pump operation time by monthly irradiance.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (45), page 36.
    
        Parameters:
            annual_pump_operation_time_h: Annual pump operating time, h.
            monthly_solar_irradiance_w_m2: Monthly average solar irradiance term I_sol,m, W/m².
            annual_monthly_irradiance_sum_w_m2: Sum of the 12 monthly I_sol,m values, W/m².
    
        Returns:
            float, monthly pump operation time in h.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            h × (W/m²)/(W/m²).
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> monthly_collector_pump_operation_time_h(1200, 100, 1200)
            100.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if annual_monthly_irradiance_sum_w_m2 == 0:
        raise ValueError("annual_monthly_irradiance_sum_w_m2 must be non-zero")
    return annual_pump_operation_time_h * monthly_solar_irradiance_w_m2 / annual_monthly_irradiance_sum_w_m2

def reduced_backup_auxiliary_energy_monthly_kwh(nominal_backup_auxiliary_energy_kwh: float, monthly_solar_fraction_value: float):
    """Calculate reduced monthly backup auxiliary energy.
    
        Summary:
            Calculate reduced monthly backup auxiliary energy.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (46), page 36.
    
        Parameters:
            nominal_backup_auxiliary_energy_kwh: Nominal monthly backup auxiliary energy, kWh.
            monthly_solar_fraction_value: Formula (47) solar fraction.
    
        Returns:
            float, kWh.
    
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
            >>> reduced_backup_auxiliary_energy_monthly_kwh(20, 0.25)
            15.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if not 0 <= monthly_solar_fraction_value <= 1:
        raise ValueError("monthly_solar_fraction_value must be in [0,1]")
    return nominal_backup_auxiliary_energy_kwh * (1.0 - monthly_solar_fraction_value)

def monthly_solar_fraction(solar_output_kwh: float, solar_part_heat_use_kwh: float):
    """Calculate monthly solar fraction.
    
        Summary:
            Calculate monthly solar fraction.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (47), page 36.
    
        Parameters:
            solar_output_kwh: Solar output Q_x;sol;out,m, kWh.
            solar_part_heat_use_kwh: Formula (32a) heat use, kWh.
    
        Returns:
            float, dimensionless fraction.
    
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
            >>> monthly_solar_fraction(40, 100)
            0.4
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if solar_part_heat_use_kwh == 0:
        raise ValueError("solar_part_heat_use_kwh must be non-zero")
    return solar_output_kwh / solar_part_heat_use_kwh

def reduced_backup_heat_loss_monthly_kwh(nominal_backup_heat_loss_kwh: float, monthly_solar_fraction_value: float):
    """Calculate reduced monthly backup heat loss including the 0.8 rule.
    
        Summary:
            Calculate reduced monthly backup heat loss including the 0.8 rule.
    
        Standard reference:
            Clause 6.1.2.5.4, Formula (48), page 36.
    
        Parameters:
            nominal_backup_heat_loss_kwh: Nominal monthly backup heat loss, kWh.
            monthly_solar_fraction_value: Formula (47) solar fraction.
    
        Returns:
            float, kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh × dimensionless fraction with source threshold override.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> reduced_backup_heat_loss_monthly_kwh(100, 0.9)
            9.999999999999998
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if not 0 <= monthly_solar_fraction_value <= 1:
        raise ValueError("monthly_solar_fraction_value must be in [0,1]")
    if monthly_solar_fraction_value < 0.8:
        return nominal_backup_heat_loss_kwh
    return nominal_backup_heat_loss_kwh * (1.0 - monthly_solar_fraction_value)

