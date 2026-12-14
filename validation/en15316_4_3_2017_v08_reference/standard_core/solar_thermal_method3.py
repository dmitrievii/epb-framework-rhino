"""BS EN 15316-4-3:2017 hourly solar thermal Method 3 selected core equations.

Formulas (58)-(60) remain implemented with explicit unit normalization; v0.6 adds the source-default four-pass storage-coupled iteration.
The printed equations omit conversions required by their declared kWh/W/h and J/(kg·K)
units. The implementation exposes those conversions rather than silently changing the model.
"""
from __future__ import annotations

def collector_loop_ambient_temperature_c(loop_location: str, heated_room_temperature_c: float, outside_air_temperature_c: float):
    """Determine ambient air temperature surrounding the collector loop.
    
        Summary:
            Determine ambient air temperature surrounding the collector loop.
    
        Standard reference:
            Clause 6.1.3.4.1, Formula (49), page 39.
    
        Parameters:
            loop_location: SOL_LOC code HS, NHS or OUT.
            heated_room_temperature_c: Heated-room air temperature, °C.
            outside_air_temperature_c: Hourly outside-air temperature, °C.
    
        Returns:
            float, collector-loop ambient temperature in °C.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Temperature arithmetic in °C.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> collector_loop_ambient_temperature_c("NHS", 20, 0)
            10.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    loc = loop_location.upper()
    if loc == "HS":
        return heated_room_temperature_c
    if loc == "NHS":
        return (heated_room_temperature_c + outside_air_temperature_c) / 2.0
    if loc == "OUT":
        return outside_air_temperature_c
    raise ValueError("loop_location must be HS, NHS or OUT")

def installed_collector_area_m2(collector_module_area_m2: float, collector_module_count: float):
    """Calculate installed collector reference area.
    
        Summary:
            Calculate installed collector reference area.
    
        Standard reference:
            Clause 6.1.3.4.1, Formula (50), page 40.
    
        Parameters:
            collector_module_area_m2: Reference area of one module, m².
            collector_module_count: Number of applied modules.
    
        Returns:
            float, installed area in m².
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            m² × count.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> installed_collector_area_m2(2, 5)
            10
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return collector_module_area_m2 * collector_module_count

def initial_average_collector_temperature_c(previous_loop_inlet_temperature_c: float, solar_irradiance_w_m2: float, collector_area_m2: float, collector_mass_flow_kg_s: float, water_specific_heat_j_kgk: float):
    """Calculate first estimate of average collector water temperature.
    
        Summary:
            Calculate first estimate of average collector water temperature.
    
        Standard reference:
            Clause 6.1.3.4.1, Formula (51), page 40.
    
        Parameters:
            previous_loop_inlet_temperature_c: Previous-hour final collector-loop inlet temperature, °C.
            solar_irradiance_w_m2: Hourly collector-plane irradiance, W/m².
            collector_area_m2: Installed collector area, m².
            collector_mass_flow_kg_s: Collector mass flow rate, kg/s.
            water_specific_heat_j_kgk: Water specific heat, J/(kg·K).
    
        Returns:
            float, estimated average collector temperature in °C.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            W/(kg/s·J/(kgK)) = K temperature rise.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> round(initial_average_collector_temperature_c(20, 500, 10, 0.1, 4186), 3)
            22.389
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    den = 2.0 * collector_mass_flow_kg_s * water_specific_heat_j_kgk
    if den == 0:
        raise ValueError("mass flow × heat capacity must be non-zero")
    return previous_loop_inlet_temperature_c + 0.4 * solar_irradiance_w_m2 * collector_area_m2 / den

def collector_efficiency(peak_collector_efficiency: float, incidence_angle_modifier: float, first_order_loss_w_m2k: float, second_order_loss_w_m2k2: float, reduced_temperature_difference_m2k_w: float, solar_irradiance_w_m2: float):
    """Calculate hourly collector efficiency.
    
        Summary:
            Calculate hourly collector efficiency.
    
        Standard reference:
            Clause 6.1.3.4.2, Formula (52), page 40.
    
        Parameters:
            peak_collector_efficiency: Peak collector efficiency η0.
            incidence_angle_modifier: Khem(50°).
            first_order_loss_w_m2k: a1, W/(m²·K).
            second_order_loss_w_m2k2: a2, W/(m²·K²).
            reduced_temperature_difference_m2k_w: Formula (53) T*, m²·K/W.
            solar_irradiance_w_m2: Collector-plane irradiance, W/m².
    
        Returns:
            float, dimensionless collector efficiency.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Each loss term is dimensionless.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> collector_efficiency(0.8, 0.9, 3, 0.01, 0.05, 500)
            0.5575
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    t = reduced_temperature_difference_m2k_w
    return peak_collector_efficiency * incidence_angle_modifier - first_order_loss_w_m2k * t - second_order_loss_w_m2k2 * t * t * solar_irradiance_w_m2

def reduced_collector_temperature_difference_m2k_w(average_collector_temperature_c: float, outside_air_temperature_c: float, solar_irradiance_w_m2: float):
    """Calculate reduced collector temperature difference.
    
        Summary:
            Calculate reduced collector temperature difference.
    
        Standard reference:
            Clause 6.1.3.4.2, Formula (53), page 40.
    
        Parameters:
            average_collector_temperature_c: Average collector water temperature, °C.
            outside_air_temperature_c: Outside-air temperature, °C.
            solar_irradiance_w_m2: Collector-plane irradiance, W/m².
    
        Returns:
            float, m²·K/W.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            K divided by W/m².
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> reduced_collector_temperature_difference_m2k_w(40, 20, 500)
            0.04
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if solar_irradiance_w_m2 == 0:
        raise ValueError("solar_irradiance_w_m2 must be non-zero")
    return (average_collector_temperature_c - outside_air_temperature_c) / solar_irradiance_w_m2

def collector_absorber_heat_input_kwh(peak_collector_efficiency: float, solar_irradiance_w_m2: float, collector_area_m2: float, calculation_interval_h: float):
    """Calculate heat generated in the collector absorber.
    
        Summary:
            Calculate heat generated in the collector absorber.
    
        Standard reference:
            Clause 6.1.3.4.2, Formula (54), page 40.
    
        Parameters:
            peak_collector_efficiency: η0.
            solar_irradiance_w_m2: Collector-plane irradiance, W/m².
            collector_area_m2: Installed collector area, m².
            calculation_interval_h: Calculation interval, h.
    
        Returns:
            float, absorber heat input in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            W/m²·m²·h·0.001 = kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> collector_absorber_heat_input_kwh(0.8, 500, 10, 1)
            4.0
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return peak_collector_efficiency * solar_irradiance_w_m2 * collector_area_m2 * calculation_interval_h * 0.001

def collector_heat_output_kwh(collector_efficiency_value: float, solar_irradiance_w_m2: float, collector_area_m2: float, calculation_interval_h: float):
    """Calculate hourly collector heat output.
    
        Summary:
            Calculate hourly collector heat output.
    
        Standard reference:
            Clause 6.1.3.4.2, Formula (55), page 41.
    
        Parameters:
            collector_efficiency_value: Formula (52) efficiency.
            solar_irradiance_w_m2: Collector-plane irradiance, W/m².
            collector_area_m2: Installed collector area, m².
            calculation_interval_h: Calculation interval, h.
    
        Returns:
            float, collector heat output in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            W/m²·m²·h·0.001 = kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> collector_heat_output_kwh(0.5, 500, 10, 1)
            2.5
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return collector_efficiency_value * solar_irradiance_w_m2 * collector_area_m2 * calculation_interval_h * 0.001

def collector_loop_heat_loss_kwh(loop_heat_loss_coefficient_w_k: float, average_collector_temperature_c: float, loop_ambient_temperature_c: float, calculation_interval_h: float):
    """Calculate hourly collector-loop piping heat losses.
    
        Summary:
            Calculate hourly collector-loop piping heat losses.
    
        Standard reference:
            Clause 6.1.3.4.2, Formula (56), page 41.
    
        Parameters:
            loop_heat_loss_coefficient_w_k: Collector-loop heat-loss coefficient, W/K.
            average_collector_temperature_c: Average collector temperature, °C.
            loop_ambient_temperature_c: Collector-loop ambient temperature, °C.
            calculation_interval_h: Calculation interval, h.
    
        Returns:
            float, loop heat loss in kWh; may be negative when loop is colder than ambient because the source expression is signed.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive when collector temperature exceeds ambient; negative if the source temperature difference reverses.
    
        Unit convention:
            W/K·K·h·0.001 = kWh.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> collector_loop_heat_loss_kwh(10, 40, 20, 1)
            0.2
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    return loop_heat_loss_coefficient_w_k * (average_collector_temperature_c - loop_ambient_temperature_c) * calculation_interval_h * 0.001

def collector_loop_heat_output_kwh(collector_heat_output_kwh: float, collector_loop_heat_loss_kwh: float, collector_pump_power_w: float, calculation_interval_h: float):
    """Calculate collector-loop heat output and apply the source minimum-output threshold.
    
        Summary:
            Calculate collector-loop heat output and apply the source minimum-output threshold.
    
        Standard reference:
            Clause 6.1.3.4.2, Formula (57) and immediately following threshold rule, page 41.
    
        Parameters:
            collector_heat_output_kwh: Formula (55) collector output, kWh.
            collector_loop_heat_loss_kwh: Formula (56) piping loss, kWh.
            collector_pump_power_w: Collector-pump power used in the threshold, W.
            calculation_interval_h: Calculation interval, h.
    
        Returns:
            float, loop heat output in kWh, zero below the source threshold.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            kWh difference; threshold W·h·0.001.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> collector_loop_heat_output_kwh(2.5, 0.2, 50, 1)
            2.3
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    raw = collector_heat_output_kwh - collector_loop_heat_loss_kwh
    threshold = collector_pump_power_w * calculation_interval_h * 3.0 * 0.001
    return 0.0 if raw < threshold else raw

def iterated_average_collector_temperature_c(previous_loop_inlet_temperature_c: float, current_loop_inlet_temperature_c: float, collector_loop_output_kwh: float, collector_mass_flow_kg_s: float, water_specific_heat_j_kgk: float):
    """Calculate the updated average collector-water temperature during Method 3 iteration.

    Summary:
        Calculate the updated average collector-water temperature during Method 3 iteration.

    Standard reference:
        Clause 6.1.3.4.2, Formula (58), page 41; Table 17 fixes the Method 3 interval to 1 h and Table 18 gives water specific heat in J/(kg·K).

    Parameters:
        previous_loop_inlet_temperature_c: Collector-loop inlet temperature from the preceding state/iteration. Unit: °C.
        current_loop_inlet_temperature_c: Current collector-loop inlet temperature returned by the storage module. Unit: °C.
        collector_loop_output_kwh: Collector-loop heat output Qsol;loop;out,h over the one-hour interval. Unit: kWh.
        collector_mass_flow_kg_s: Collector-loop mass flow rate. Unit: kg/s.
        water_specific_heat_j_kgk: Water specific heat. Unit: J/(kg·K).

    Returns:
        float, updated average collector-water temperature in °C.

    Assumptions:
        The Method 3 calculation interval is the source-prescribed 1 h. The energy term is normalized to the source-declared SI units before evaluating the printed temperature-rise relation.

    Sign convention:
        The algebraic sign of collector_loop_output_kwh is preserved; a negative energy term lowers the calculated average temperature.

    Unit convention:
        For the fixed one-hour interval, kWh is converted to J and kg/s to kg/h explicitly: Q·3.6e6 /(m_dot·3600·c_w·2), equivalent to Q·1000 /(m_dot·c_w·2), gives K.

    Applicability:
        Hourly solar-thermal Method 3 iterative calculation only.

    Limitations:
        The source prints Q/(m_dot·c_w·2) while declaring Q in kWh, m_dot in kg/s and c_w in J/(kg·K). This function is therefore a dimensionally explicit one-hour specialization, not a claim that the printed dimensional notation is self-consistent.

    Raises:
        ValueError: If collector_mass_flow_kg_s or water_specific_heat_j_kgk is zero.

    Examples:
        >>> round(iterated_average_collector_temperature_c(20, 22, 1, 0.1, 4186), 3)
        22.194

    Tests:
        Normal, zero/boundary, unit-consistency and sign cases are registered in tests/test_remaining_source_blockers_v05.py.

    Implementation notes:
        No empirical correction is introduced. The only added factors are exact unit conversions implied by the source-declared units and its fixed one-hour time step.
    """
    if collector_mass_flow_kg_s == 0 or water_specific_heat_j_kgk == 0:
        raise ValueError("collector_mass_flow_kg_s and water_specific_heat_j_kgk must be non-zero")
    mean_inlet_temperature_c = (previous_loop_inlet_temperature_c + current_loop_inlet_temperature_c) / 2.0
    temperature_rise_k = collector_loop_output_kwh * 1000.0 / (
        collector_mass_flow_kg_s * water_specific_heat_j_kgk * 2.0
    )
    return mean_inlet_temperature_c + temperature_rise_k


def controller_auxiliary_energy_kwh(controller_power_w: float, calculation_interval_h: float):
    """Calculate Method 3 controller auxiliary energy.

    Summary:
        Calculate Method 3 controller auxiliary energy.

    Standard reference:
        Clause 6.1.3.4.3, Formula (59), page 42.

    Parameters:
        controller_power_w: Collector-pump controller power Psol;ctr. Unit: W.
        calculation_interval_h: Calculation interval t_ci. Unit: h.

    Returns:
        float, controller auxiliary energy in kWh.

    Assumptions:
        Inputs use the units declared by the source; Method 3 normally uses a one-hour interval.

    Sign convention:
        The printed algebraic sign is preserved; the function does not clamp a signed caller value.

    Unit convention:
        The source prints P×t with output kWh while P is W and t is h. The implementation performs the exact W·h to kWh conversion by dividing by 1000.

    Applicability:
        Hourly solar-thermal Method 3 final calculation.

    Limitations:
        The /1000 factor is not printed in Formula (59); it is an explicit unit normalization required by the source-declared units, not an inferred model coefficient.

    Raises:
        No equation-specific exception is raised.

    Examples:
        >>> controller_auxiliary_energy_kwh(10, 1)
        0.01

    Tests:
        Normal, zero/boundary, unit-consistency and sign cases are registered in tests/test_remaining_source_blockers_v05.py.

    Implementation notes:
        The source-dimensional discrepancy is retained in audit documentation; the implementation makes the unit conversion visible in code.
    """
    return controller_power_w * calculation_interval_h / 1000.0


def controller_and_pump_auxiliary_energy_kwh(controller_power_w: float, collector_pump_power_w: float, calculation_interval_h: float):
    """Calculate Method 3 controller-plus-pump auxiliary energy for the zero-loop-output branch.

    Summary:
        Calculate Method 3 controller-plus-pump auxiliary energy for the zero-loop-output branch.

    Standard reference:
        Clause 6.1.3.4.3, Formula (60), page 42.

    Parameters:
        controller_power_w: Collector-pump controller power Psol;ctr. Unit: W.
        collector_pump_power_w: Collector-pump power Psol;pmp. Unit: W.
        calculation_interval_h: Calculation interval t_ci. Unit: h.

    Returns:
        float, controller-plus-pump auxiliary energy in kWh.

    Assumptions:
        This equation is used under the source condition Qsol;loop;out,h = 0; branch selection is available in method3_auxiliary_energy_kwh.

    Sign convention:
        The printed additive sign convention is preserved; no absolute-value or zero clamp is added.

    Unit convention:
        (W + W)·h /1000 = kWh. The /1000 is the explicit conversion required by the source-declared units.

    Applicability:
        Hourly solar-thermal Method 3 final calculation, specifically the source's zero-loop-output branch.

    Limitations:
        The source condition is preserved exactly even though adding pump energy when loop output is zero may appear counter-intuitive; no control logic is rewritten.

    Raises:
        No equation-specific exception is raised.

    Examples:
        >>> controller_and_pump_auxiliary_energy_kwh(10, 40, 1)
        0.05

    Tests:
        Normal, zero/boundary, unit-consistency and sign cases are registered in tests/test_remaining_source_blockers_v05.py.

    Implementation notes:
        Formula (60) is implemented as printed apart from the explicit W·h to kWh unit conversion.
    """
    return (controller_power_w + collector_pump_power_w) * calculation_interval_h / 1000.0


def method3_auxiliary_energy_kwh(collector_loop_output_kwh: float, controller_power_w: float, collector_pump_power_w: float, calculation_interval_h: float):
    """Apply the Method 3 Formula (59)/(60) auxiliary-energy branch exactly as stated.

    Summary:
        Apply the Method 3 Formula (59)/(60) auxiliary-energy branch exactly as stated.

    Standard reference:
        Clause 6.1.3.4.3, Formulae (59) and (60) and the intervening condition, page 42.

    Parameters:
        collector_loop_output_kwh: Final collector-loop heat output Qsol;loop;out,h. Unit: kWh.
        controller_power_w: Collector-pump controller power. Unit: W.
        collector_pump_power_w: Collector-pump power. Unit: W.
        calculation_interval_h: Calculation interval. Unit: h.

    Returns:
        float, selected Method 3 auxiliary energy in kWh.

    Assumptions:
        Equality to zero is evaluated on the caller-supplied final loop-output value; no tolerance is invented.

    Sign convention:
        The source branch and additive signs are preserved exactly.

    Unit convention:
        Delegates to Formula (59)/(60) helpers using explicit W·h to kWh conversion.

    Applicability:
        Hourly Method 3 final-calculation branch after the collector/storage iteration has produced final Qsol;loop;out,h.

    Limitations:
        This helper does not implement the four-pass storage iteration itself and does not invent a floating-point zero tolerance.

    Raises:
        No equation-specific exception is raised.

    Examples:
        >>> method3_auxiliary_energy_kwh(0, 10, 40, 1)
        0.05

    Tests:
        Branch, boundary and unit cases are registered in tests/test_remaining_source_blockers_v05.py.

    Implementation notes:
        The source applies Formula (60) when Qsol;loop;out,h equals zero; otherwise Formula (59) applies. That condition is not reversed or rationalized.
    """
    if collector_loop_output_kwh == 0:
        return controller_and_pump_auxiliary_energy_kwh(controller_power_w, collector_pump_power_w, calculation_interval_h)
    return controller_auxiliary_energy_kwh(controller_power_w, calculation_interval_h)

def recoverable_collector_loop_heat_loss_kwh(collector_loop_heat_loss_kwh: float, space_heating_demand_kwh: float):
    """Calculate recoverable collector-loop heat loss.
    
        Summary:
            Calculate recoverable collector-loop heat loss.
    
        Standard reference:
            Clause 6.1.3.4.3, Formula (61), page 42.
    
        Parameters:
            collector_loop_heat_loss_kwh: Formula (56) collector-loop heat loss, kWh.
            space_heating_demand_kwh: Hourly space-heating demand, kWh; source sets recovery to zero when this is zero.
    
        Returns:
            float, recoverable heat loss in kWh.
    
        Assumptions:
            Inputs correspond to the quantities named by the cited formula; no Annex B default is inserted implicitly.
    
        Sign convention:
            Positive heat/energy values follow the positive output/use/loss convention of the cited clause unless noted otherwise.
    
        Unit convention:
            Output equals the loss quantity when the source condition permits recovery.
    
        Applicability:
            Use only within the method and time basis stated by the cited BS EN 15316-4-3:2017 clause.
    
        Limitations:
            This is an equation-level implementation. Upstream climate, storage, product and national/application data remain separate inputs.
    
        Raises:
            ValueError: If a denominator is zero, a required fraction is outside its physical range, or a categorical branch is unsupported.
    
        Examples:
            >>> recoverable_collector_loop_heat_loss_kwh(0.2, 1)
            0.2
    
        Tests:
            Normal, boundary, unit-scaling and sign cases are registered in tests/test_core_equations.py.
    
        Implementation notes:
            The implementation follows the source expression and explicit bounds/branches; it does not silently import informative Annex B values.
        """
    if space_heating_demand_kwh == 0:
        return 0.0
    return collector_loop_heat_loss_kwh




def validate_method3_alternative_iteration_count(iteration_count: int):
    """Validate an externally resolved alternative Method 3 iteration count.

    Summary:
        Validate an externally resolved alternative Method 3 iteration count against the minimum stated in Annex A.3.3.

    Standard reference:
        Annex A.3.3, page 68; the source presets four iterations, permits optional alternative finalization criteria, and requires at least two iteration steps.

    Parameters:
        iteration_count: Externally resolved number of iteration steps. Unit: count/no physical unit.

    Returns:
        int, the validated iteration count.

    Assumptions:
        Any alternative finalization criterion and its threshold have already been resolved outside this function; the standard does not provide a numerical criterion or tolerance here.

    Sign convention:
        Not applicable; this is an iteration-count validation helper.

    Unit convention:
        Dimensionless integer count.

    Applicability:
        Optional Method 3 finalization policies under Annex A.3.3; the source-default runner in this package remains fixed at four calls.

    Limitations:
        This function does not calculate a change rate or convergence threshold because the source gives only an example of such a criterion and no numerical definition.

    Raises:
        ValueError: If iteration_count is not an integer or is smaller than two.

    Examples:
        >>> validate_method3_alternative_iteration_count(2)
        2

    Tests:
        Boundary and invalid-count cases are registered in tests/test_method3_iteration_and_quality_control_v06.py.

    Implementation notes:
        The helper preserves the source minimum of two without inventing an optional finalization threshold; the default four-pass orchestration uses Nsol;it=0,1,2,3 with the fourth call final.
    """
    if isinstance(iteration_count, bool) or not isinstance(iteration_count, int):
        raise ValueError("iteration_count must be an integer")
    if iteration_count < 2:
        raise ValueError("Annex A.3.3 requires at least two iteration steps")
    return iteration_count


def run_method3_four_pass_iteration(
    loop_location: str,
    heated_room_temperature_c: float,
    outside_air_temperature_c: float,
    solar_irradiance_w_m2: float,
    collector_module_area_m2: float,
    collector_module_count: float,
    peak_collector_efficiency: float,
    incidence_angle_modifier: float,
    first_order_loss_w_m2k: float,
    second_order_loss_w_m2k2: float,
    collector_mass_flow_kg_s: float,
    water_specific_heat_j_kgk: float,
    collector_pump_power_w: float,
    controller_power_w: float,
    loop_heat_loss_coefficient_w_k: float,
    calculation_interval_h: float,
    previous_loop_inlet_temperature_c: float,
    previous_storage_accepted_heat_kwh: float,
    space_heating_demand_kwh: float,
    storage_module,
):
    """Execute the source-default four-pass hourly Method 3 collector/storage iteration.

    Summary:
        Execute the fixed four collector-to-storage calls of Method 3, including the final-call request cap, storage feedback, output threshold, Formula (58) update, and final auxiliary/recoverable-loss calculations.

    Standard reference:
        Clauses 6.1.3.4.1-6.1.3.4.3, pages 39-42; Table 14, page 37; Annex A.3.3, page 68.

    Parameters:
        loop_location: SOL_LOC code HS, NHS, or OUT. Unit: code.
        heated_room_temperature_c: Heated-room air temperature. Unit: °C.
        outside_air_temperature_c: Hourly outside-air temperature. Unit: °C.
        solar_irradiance_w_m2: Hourly irradiance on collector plane. Unit: W/m².
        collector_module_area_m2: Reference area of one collector module. Unit: m².
        collector_module_count: Number of applied collector modules. Unit: count.
        peak_collector_efficiency: Peak collector efficiency eta_o. Unit: dimensionless.
        incidence_angle_modifier: Hemispherical incidence-angle modifier. Unit: dimensionless.
        first_order_loss_w_m2k: First-order collector loss coefficient a1. Unit: W/(m²·K).
        second_order_loss_w_m2k2: Second-order collector loss coefficient a2. Unit: W/(m²·K²).
        collector_mass_flow_kg_s: Collector-loop mass flow rate. Unit: kg/s.
        water_specific_heat_j_kgk: Water specific heat. Unit: J/(kg·K).
        collector_pump_power_w: Collector-pump electrical power. Unit: W.
        controller_power_w: Collector-pump-controller electrical power. Unit: W.
        loop_heat_loss_coefficient_w_k: Collector-loop piping heat-loss coefficient. Unit: W/K.
        calculation_interval_h: Calculation interval; Method 3 source value is 1 h. Unit: h.
        previous_loop_inlet_temperature_c: Final collector-loop inlet temperature from hour h-1. Unit: °C.
        previous_storage_accepted_heat_kwh: Source quantity Qsto;sol;in,h-1 used by the final-iteration request cap. Unit: kWh.
        space_heating_demand_kwh: Hourly space-heating demand used by Formula (61). Unit: kWh.
        storage_module: Callable storage interface accepting storage_heat_input_request_kwh, iteration_number, and sol_final, and returning bottom temperature, loop inlet temperature, and accepted storage heat.

    Returns:
        dict containing four iteration records plus final Table-14-aligned outputs and final storage feedback.

    Assumptions:
        The external M3-7/M8-7 storage module supplies the three response quantities required by the source. The previous-hour values are caller inputs and are not reinterpreted as previous-iteration values.

    Sign convention:
        Equation kernels retain their source algebra. When the source minimum-output threshold is not met, all four heat-output quantities calculated before the storage call are set to zero.

    Unit convention:
        Method 3 is enforced at tci=1 h. Equation helpers retain their documented W, J, °C and kWh conventions, including the explicit v0.5 unit normalization of Formulae (58)-(60).

    Applicability:
        Source-default hourly solar-thermal Method 3 with four storage-coupled iteration calls; Nsol;it=3 and SOL_FINAL=True identify the fourth/final call.

    Limitations:
        Storage physics is external. Annex A.3.3 permits alternative finalization criteria, but no numerical change-rate definition/tolerance is supplied, so this runner does not invent one.

    Raises:
        ValueError: If tci is not 1 h, a physical denominator is zero, the storage callback is invalid, or a returned storage response is missing/non-numeric.

    Examples:
        >>> responses = [{"storage_bottom_temperature_c": 35, "collector_loop_inlet_temperature_c": 30, "accepted_storage_heat_kwh": 0.5}] * 4
        >>> def storage_module(**kw): return responses[kw["iteration_number"]]
        >>> result = run_method3_four_pass_iteration("HS", 20, 10, 500, 2, 2, 0.75, 0.95, 3.5, 0.01, 0.05, 4186, 40, 5, 8, 1, 30, 0.5, 1, storage_module)
        >>> len(result["iterations"]), result["iterations"][-1]["Nsol;it"], result["iterations"][-1]["SOL_FINAL"]
        (4, 3, True)

    Tests:
        Four-pass ordering, final-cap, threshold/zero-output feedback, callback contract, final calculations, and source-interface semantics are tested in tests/test_method3_iteration_and_quality_control_v06.py.

    Implementation notes:
        Formula (51) is evaluated once from the h-1 final loop inlet. Formulae (52)-(58) are repeated. The final storage request is capped only by the literal source h-1 accepted-storage quantity when loop output exceeds it. Formulae (59)-(61) run after the fourth pass.
    """
    if calculation_interval_h != 1:
        raise ValueError("Method 3 Table 17 fixes calculation_interval_h to 1 h")
    if not callable(storage_module):
        raise ValueError("storage_module must be callable")
    if previous_storage_accepted_heat_kwh < 0:
        raise ValueError("previous_storage_accepted_heat_kwh must be non-negative")

    collector_area_m2 = installed_collector_area_m2(collector_module_area_m2, collector_module_count)
    loop_ambient_temperature_c = collector_loop_ambient_temperature_c(
        loop_location, heated_room_temperature_c, outside_air_temperature_c
    )
    average_collector_temperature_c = initial_average_collector_temperature_c(
        previous_loop_inlet_temperature_c,
        solar_irradiance_w_m2,
        collector_area_m2,
        collector_mass_flow_kg_s,
        water_specific_heat_j_kgk,
    )

    iterations = []
    for iteration_number in range(4):
        reduced_temperature_difference = reduced_collector_temperature_difference_m2k_w(
            average_collector_temperature_c,
            outside_air_temperature_c,
            solar_irradiance_w_m2,
        )
        efficiency = collector_efficiency(
            peak_collector_efficiency,
            incidence_angle_modifier,
            first_order_loss_w_m2k,
            second_order_loss_w_m2k2,
            reduced_temperature_difference,
            solar_irradiance_w_m2,
        )
        absorber_heat_kwh = collector_absorber_heat_input_kwh(
            peak_collector_efficiency,
            solar_irradiance_w_m2,
            collector_area_m2,
            calculation_interval_h,
        )
        collector_output_kwh = collector_heat_output_kwh(
            efficiency,
            solar_irradiance_w_m2,
            collector_area_m2,
            calculation_interval_h,
        )
        loop_loss_kwh = collector_loop_heat_loss_kwh(
            loop_heat_loss_coefficient_w_k,
            average_collector_temperature_c,
            loop_ambient_temperature_c,
            calculation_interval_h,
        )
        raw_loop_output_kwh = collector_output_kwh - loop_loss_kwh
        threshold_kwh = collector_pump_power_w * calculation_interval_h * 3.0 * 0.001
        threshold_applied = raw_loop_output_kwh < threshold_kwh
        if threshold_applied:
            absorber_heat_kwh = 0.0
            collector_output_kwh = 0.0
            loop_loss_kwh = 0.0
            loop_output_kwh = 0.0
        else:
            loop_output_kwh = raw_loop_output_kwh

        sol_final = iteration_number == 3
        storage_heat_input_request_kwh = loop_output_kwh
        final_request_capped = False
        if sol_final and loop_output_kwh > previous_storage_accepted_heat_kwh:
            storage_heat_input_request_kwh = previous_storage_accepted_heat_kwh
            final_request_capped = True

        response = storage_module(
            storage_heat_input_request_kwh=storage_heat_input_request_kwh,
            iteration_number=iteration_number,
            sol_final=sol_final,
        )
        if not isinstance(response, dict):
            raise ValueError("storage_module must return a dict")
        required = {
            "storage_bottom_temperature_c",
            "collector_loop_inlet_temperature_c",
            "accepted_storage_heat_kwh",
        }
        missing = required - set(response)
        if missing:
            raise ValueError("storage_module response missing: " + ", ".join(sorted(missing)))
        for key in required:
            if isinstance(response[key], bool) or not isinstance(response[key], (int, float)):
                raise ValueError(f"storage_module response {key} must be numeric")
        if response["accepted_storage_heat_kwh"] < 0:
            raise ValueError("accepted_storage_heat_kwh must be non-negative")

        current_loop_inlet_temperature_c = float(response["collector_loop_inlet_temperature_c"])
        zero_output_return_override = loop_output_kwh == 0
        if zero_output_return_override:
            current_loop_inlet_temperature_c = float(response["storage_bottom_temperature_c"])

        updated_average_collector_temperature_c = iterated_average_collector_temperature_c(
            previous_loop_inlet_temperature_c,
            current_loop_inlet_temperature_c,
            loop_output_kwh,
            collector_mass_flow_kg_s,
            water_specific_heat_j_kgk,
        )
        record = {
            "Nsol;it": iteration_number,
            "SOL_FINAL": sol_final,
            "Qsol;loop;out;req": storage_heat_input_request_kwh,
            "Qsol;gen": absorber_heat_kwh,
            "Qsol;col;out": collector_output_kwh,
            "Qsol;loop;out": loop_output_kwh,
            "Qsol;loop;ls": loop_loss_kwh,
            "collector_efficiency": efficiency,
            "reduced_temperature_difference_m2k_w": reduced_temperature_difference,
            "average_collector_temperature_c": average_collector_temperature_c,
            "updated_average_collector_temperature_c": updated_average_collector_temperature_c,
            "storage_bottom_temperature_c": float(response["storage_bottom_temperature_c"]),
            "collector_loop_inlet_temperature_c": current_loop_inlet_temperature_c,
            "accepted_storage_heat_kwh": float(response["accepted_storage_heat_kwh"]),
            "minimum_output_threshold_kwh": threshold_kwh,
            "threshold_applied": threshold_applied,
            "final_request_capped": final_request_capped,
            "zero_output_return_override": zero_output_return_override,
        }
        iterations.append(record)
        average_collector_temperature_c = updated_average_collector_temperature_c

    final_record = iterations[-1]
    auxiliary_energy_kwh = method3_auxiliary_energy_kwh(
        final_record["Qsol;loop;out"],
        controller_power_w,
        collector_pump_power_w,
        calculation_interval_h,
    )
    recoverable_loss_kwh = recoverable_collector_loop_heat_loss_kwh(
        final_record["Qsol;loop;ls"],
        space_heating_demand_kwh,
    )
    final_outputs = {
        "Qsol;loop;out;req": final_record["Qsol;loop;out;req"],
        "Nsol;it": final_record["Nsol;it"],
        "Qsol;gen": final_record["Qsol;gen"],
        "Qsol;col;out": final_record["Qsol;col;out"],
        "Qsol;loop;out": final_record["Qsol;loop;out"],
        "Qsol;loop;ls": final_record["Qsol;loop;ls"],
        "Qsol;loop;ls;rbl": recoverable_loss_kwh,
        "Esol;aux": auxiliary_energy_kwh,
        "SOL_FINAL": True,
        "Qsto;sol;in": final_record["accepted_storage_heat_kwh"],
        "theta_sol;loop;in_c": final_record["collector_loop_inlet_temperature_c"],
        "theta_sto;vol1_c": final_record["storage_bottom_temperature_c"],
    }
    return {
        "iterations": iterations,
        "final_outputs": final_outputs,
        "collector_area_m2": collector_area_m2,
        "loop_ambient_temperature_c": loop_ambient_temperature_c,
        "source_default_iteration_count": 4,
    }
