"""ISO 13790:2008 Annex F climate-related data.

Implemented source references
-----------------------------
- Annex F.1: common period lengths for months, year, and season-length
  periods.
- Annex F.2.1.1: climate data required for monthly and seasonal methods.
- Annex F.2.1.2: climate data required for simple-hourly and detailed
  simulation methods.
- Annex F.2.2: selection/conversion requirements and the dependency on
  ISO 15927-4 / recognized solar-radiation conversion procedures.

Audit notes
-----------
Annex F contains no numbered equations. It is still normative and therefore
belongs in code as data tables, input contracts and validation helpers. The
standard does not prescribe a complete solar-position or tilted-plane irradiance
algorithm here; it requires a recognized procedure and references ISO 15927-4
for representative hourly weather data selection. This module therefore does
not invent a Perez or other transposition model. It provides strict data
contracts and aggregation helpers for climate data that have already been
selected/converted by an accepted external procedure.
"""
from __future__ import annotations

from dataclasses import dataclass
from math import isfinite, isclose
from typing import Mapping, Sequence, Iterable, Any


class AnnexFValueError(ValueError):
    """Raised when Annex F climate-related input data are invalid."""


@dataclass(frozen=True)
class PeriodLength:
    """Length of a calculation period according to Annex F.1.

    Attributes
    ----------
    days:
        Period length in days.
    hours:
        Period length in hours.
    megaseconds:
        Period length in megaseconds (Ms). ISO 13790 commonly uses MJ and Ms
        in monthly/seasonal heat-balance calculations.
    """

    days: float
    hours: float
    megaseconds: float


@dataclass(frozen=True)
class HourlyClimateRecord:
    """Minimum hourly climate record after external weather conversion.

    This is a pragmatic data contract for Annex F.2.1.2 and F.2.2. It stores
    the climate quantities that the rest of ISO 13790 needs once the weather
    year has already been selected and solar radiation has already been
    converted to relevant planes by a recognized procedure.
    """

    dry_bulb_air_temperature_deg_c: float
    solar_irradiance_by_plane_w_m2: Mapping[str, float]
    solar_height_deg: float | None = None
    solar_azimuth_deg: float | None = None
    day_of_week: int | None = None
    wind_speed_m_s: float | None = None
    wind_direction_deg: float | None = None
    albedo: float | None = None
    relative_humidity_percent: float | None = None


IMPLEMENTED_ANNEX_F_EQUATION_IDS: set[str] = set()
IMPLEMENTED_ANNEX_F_TABLE_IDS: set[str] = {"TABLE_F_1"}

# Annex F.1. Table values. Month keys are 1--12.
MONTH_PERIODS: dict[int, PeriodLength] = {
    1: PeriodLength(days=31, hours=744, megaseconds=2.6784),
    2: PeriodLength(days=28, hours=672, megaseconds=2.4192),
    3: PeriodLength(days=31, hours=744, megaseconds=2.6784),
    4: PeriodLength(days=30, hours=720, megaseconds=2.5920),
    5: PeriodLength(days=31, hours=744, megaseconds=2.6784),
    6: PeriodLength(days=30, hours=720, megaseconds=2.5920),
    7: PeriodLength(days=31, hours=744, megaseconds=2.6784),
    8: PeriodLength(days=31, hours=744, megaseconds=2.6784),
    9: PeriodLength(days=30, hours=720, megaseconds=2.5920),
    10: PeriodLength(days=31, hours=744, megaseconds=2.6784),
    11: PeriodLength(days=30, hours=720, megaseconds=2.5920),
    12: PeriodLength(days=31, hours=744, megaseconds=2.6784),
}

YEAR_PERIOD = PeriodLength(days=365, hours=8760, megaseconds=31.536)

TABLE_F_1_PERIOD_LENGTHS: dict[str, Any] = {
    "months": MONTH_PERIODS,
    "year": YEAR_PERIOD,
    "heating_season": "days_from_clause_7_4_times_24_hours_times_3_6e_minus_3_Ms",
    "cooling_season": "days_from_clause_7_4_times_24_hours_times_3_6e_minus_3_Ms",
}

REQUIRED_MONTHLY_SEASONAL_CLIMATE_DATA = {
    "monthly_mean_external_air_temperature_deg_c",
    "monthly_mean_incident_solar_radiation_by_relevant_plane_w_m2",
}

REQUIRED_SIMPLE_HOURLY_CLIMATE_DATA = {
    "hourly_external_air_temperature_deg_c",
    "hourly_incident_solar_radiation_by_relevant_plane_w_m2",
    "solar_height_deg",
    "solar_azimuth_deg",
    "day_of_week",
}

CONDITIONALLY_REQUIRED_SIMPLE_HOURLY_CLIMATE_DATA = {
    "wind_speed_m_s",
    "wind_direction_deg",
    "albedo",
    "relative_humidity_external_air",
}

REPRESENTATIVE_WEATHER_FILE_REQUIRED_HOURLY_VALUES = {
    "dry_bulb_air_temperature_deg_c",
    "direct_normal_solar_irradiance_w_m2",
    "diffuse_solar_irradiance_horizontal_w_m2",
    "external_air_humidity_measure",
    "wind_speed_10m_m_s",
}

REPRESENTATIVE_WEATHER_FILE_REQUIRED_METADATA = {
    "latitude_deg",
    "longitude_deg",
    "altitude_m",
    "day_of_week_of_january_1",
}


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise AnnexFValueError(f"{name} must be finite, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise AnnexFValueError(f"{name} must be >= 0, got {value!r}")
    return value


def hours_to_megaseconds(hours: float) -> float:
    """Convert hours to megaseconds using Annex F.1 convention.

    ``Ms = hours * 3600 / 1_000_000 = hours * 3.6e-3``.
    """

    return _non_negative("hours", hours) * 3.6e-3


def days_to_hours(days: float) -> float:
    """Convert days to hours for Annex F period handling."""

    return _non_negative("days", days) * 24.0


def period_length_from_days(days: float) -> PeriodLength:
    """Return a heating/cooling season period length from Clause 7.4 days.

    Annex F.1 defines season hours as ``days * 24`` and season time in Ms as
    ``days * 24 * 3.6e-3``.
    """

    d = _non_negative("days", days)
    h = days_to_hours(d)
    return PeriodLength(days=d, hours=h, megaseconds=hours_to_megaseconds(h))


def month_period(month: int) -> PeriodLength:
    """Return Annex F.1 period length for month number 1--12."""

    if month not in MONTH_PERIODS:
        raise AnnexFValueError("month must be an integer from 1 to 12")
    return MONTH_PERIODS[month]


def month_hour_slices() -> dict[int, slice]:
    """Return zero-based hour-index slices for a non-leap ISO 13790 year."""

    start = 0
    out: dict[int, slice] = {}
    for month, period in MONTH_PERIODS.items():
        end = start + int(period.hours)
        out[month] = slice(start, end)
        start = end
    if start != int(YEAR_PERIOD.hours):
        raise AssertionError("internal Annex F month-hour table does not sum to 8760 h")
    return out


def arithmetic_mean(values: Sequence[float], *, name: str = "values") -> float:
    """Arithmetic mean used for monthly mean climate data."""

    if not values:
        raise AnnexFValueError(f"{name} must not be empty")
    total = 0.0
    for idx, value in enumerate(values):
        total += _finite(f"{name}[{idx}]", value)
    return total / len(values)


def monthly_means_from_hourly(values_8760: Sequence[float]) -> dict[int, float]:
    """Aggregate a 365-day hourly series to monthly arithmetic means.

    Use this for quantities whose monthly input is defined as a monthly mean,
    e.g. external air temperature or already-transposed incident solar
    irradiance on a relevant plane.
    """

    if len(values_8760) != int(YEAR_PERIOD.hours):
        raise AnnexFValueError("values_8760 must contain exactly 8760 hourly values")
    return {month: arithmetic_mean(values_8760[s], name=f"month_{month}") for month, s in month_hour_slices().items()}


def monthly_mean_climate_from_hourly_records(records: Sequence[HourlyClimateRecord]) -> dict[str, Any]:
    """Build monthly mean Annex F climate data from converted hourly records.

    Solar radiation is averaged per named plane. The set of plane keys must be
    identical for every hourly record, otherwise downstream monthly solar-gain
    calculations would silently mix different orientations/tilts.
    """

    if len(records) != int(YEAR_PERIOD.hours):
        raise AnnexFValueError("records must contain exactly 8760 hourly records")
    temperature = [r.dry_bulb_air_temperature_deg_c for r in records]
    plane_keys = set(records[0].solar_irradiance_by_plane_w_m2.keys())
    if not plane_keys:
        raise AnnexFValueError("solar_irradiance_by_plane_w_m2 must not be empty")
    for idx, record in enumerate(records):
        if set(record.solar_irradiance_by_plane_w_m2.keys()) != plane_keys:
            raise AnnexFValueError(f"solar plane keys differ at record {idx}")
        for key, value in record.solar_irradiance_by_plane_w_m2.items():
            _non_negative(f"records[{idx}].solar_irradiance_by_plane_w_m2[{key!r}]", value)
    monthly_temp = monthly_means_from_hourly(temperature)
    monthly_solar = {
        key: monthly_means_from_hourly([r.solar_irradiance_by_plane_w_m2[key] for r in records])
        for key in sorted(plane_keys)
    }
    return {
        "monthly_mean_external_air_temperature_deg_c": monthly_temp,
        "monthly_mean_incident_solar_radiation_by_plane_w_m2": monthly_solar,
    }


def validate_hourly_climate_records(records: Sequence[HourlyClimateRecord], *, require_optional_relevant_data: bool = False) -> None:
    """Validate hourly climate records against Annex F.2.1.2 data contract.

    The optional wind/albedo/humidity data are only required where relevant by
    the calculation. Set ``require_optional_relevant_data=True`` when the caller
    uses models that need them.
    """

    if len(records) != int(YEAR_PERIOD.hours):
        raise AnnexFValueError("records must contain exactly 8760 hourly records")
    for idx, record in enumerate(records):
        _finite(f"records[{idx}].dry_bulb_air_temperature_deg_c", record.dry_bulb_air_temperature_deg_c)
        if record.day_of_week is None or not (1 <= int(record.day_of_week) <= 7):
            raise AnnexFValueError(f"records[{idx}].day_of_week must be in 1..7")
        if record.solar_height_deg is None:
            raise AnnexFValueError(f"records[{idx}].solar_height_deg is required")
        if record.solar_azimuth_deg is None:
            raise AnnexFValueError(f"records[{idx}].solar_azimuth_deg is required")
        _finite(f"records[{idx}].solar_height_deg", record.solar_height_deg)
        _finite(f"records[{idx}].solar_azimuth_deg", record.solar_azimuth_deg)
        if not record.solar_irradiance_by_plane_w_m2:
            raise AnnexFValueError(f"records[{idx}].solar_irradiance_by_plane_w_m2 must not be empty")
        for key, value in record.solar_irradiance_by_plane_w_m2.items():
            _non_negative(f"records[{idx}].solar_irradiance_by_plane_w_m2[{key!r}]", value)
        if require_optional_relevant_data:
            if record.wind_speed_m_s is None:
                raise AnnexFValueError(f"records[{idx}].wind_speed_m_s is required for this calculation")
            if record.wind_direction_deg is None:
                raise AnnexFValueError(f"records[{idx}].wind_direction_deg is required for this calculation")
            if record.albedo is None:
                raise AnnexFValueError(f"records[{idx}].albedo is required for this calculation")
            if record.relative_humidity_percent is None:
                raise AnnexFValueError(f"records[{idx}].relative_humidity_percent is required for this calculation")
            _non_negative(f"records[{idx}].wind_speed_m_s", record.wind_speed_m_s)
            _finite(f"records[{idx}].wind_direction_deg", record.wind_direction_deg)
            _non_negative(f"records[{idx}].albedo", record.albedo)
            rh = _finite(f"records[{idx}].relative_humidity_percent", record.relative_humidity_percent)
            if not (0.0 <= rh <= 100.0):
                raise AnnexFValueError(f"records[{idx}].relative_humidity_percent must be in 0..100")


def validate_representative_weather_file_metadata(metadata: Mapping[str, Any]) -> None:
    """Validate station metadata required by Annex F.2.2."""

    missing = sorted(REPRESENTATIVE_WEATHER_FILE_REQUIRED_METADATA - set(metadata.keys()))
    if missing:
        raise AnnexFValueError(f"missing representative-weather metadata: {missing}")
    lat = _finite("latitude_deg", metadata["latitude_deg"])
    lon = _finite("longitude_deg", metadata["longitude_deg"])
    _finite("altitude_m", metadata["altitude_m"])
    dow = int(metadata["day_of_week_of_january_1"])
    if not (-90.0 <= lat <= 90.0):
        raise AnnexFValueError("latitude_deg must be in -90..90")
    if not (-180.0 <= lon <= 180.0):
        raise AnnexFValueError("longitude_deg must be in -180..180")
    if not (1 <= dow <= 7):
        raise AnnexFValueError("day_of_week_of_january_1 must be in 1..7")


def run_annex_f_self_checks() -> dict[str, Any]:
    """Run deterministic self-checks for Annex F implementation."""

    jan = month_period(1)
    feb = month_period(2)
    apr = month_period(4)
    season_10 = period_length_from_days(10)
    slices = month_hour_slices()
    # Construct a simple deterministic hourly climate year.
    temp = [float(i % 24) for i in range(int(YEAR_PERIOD.hours))]
    monthly_temp = monthly_means_from_hourly(temp)
    records = [
        HourlyClimateRecord(
            dry_bulb_air_temperature_deg_c=float(i % 24),
            solar_irradiance_by_plane_w_m2={"south_90": float(max(0, (i % 24) - 6) * 10)},
            solar_height_deg=30.0,
            solar_azimuth_deg=180.0,
            day_of_week=(i // 24) % 7 + 1,
            wind_speed_m_s=3.0,
            wind_direction_deg=180.0,
            albedo=0.2,
            relative_humidity_percent=50.0,
        )
        for i in range(int(YEAR_PERIOD.hours))
    ]
    validate_hourly_climate_records(records, require_optional_relevant_data=True)
    monthly = monthly_mean_climate_from_hourly_records(records)
    validate_representative_weather_file_metadata({
        "latitude_deg": 48.0,
        "longitude_deg": 16.0,
        "altitude_m": 200.0,
        "day_of_week_of_january_1": 1,
    })
    checks = [
        {"check": "table_f1_january_period", "pass": jan.days == 31 and jan.hours == 744 and isclose(jan.megaseconds, 2.6784)},
        {"check": "table_f1_february_period", "pass": feb.days == 28 and feb.hours == 672 and isclose(feb.megaseconds, 2.4192)},
        {"check": "table_f1_30_day_month_period", "pass": apr.days == 30 and apr.hours == 720 and isclose(apr.megaseconds, 2.5920)},
        {"check": "table_f1_year_period", "pass": YEAR_PERIOD.days == 365 and YEAR_PERIOD.hours == 8760 and isclose(YEAR_PERIOD.megaseconds, 31.536)},
        {"check": "season_period_from_days", "pass": season_10.days == 10 and season_10.hours == 240 and isclose(season_10.megaseconds, 0.864)},
        {"check": "month_slices_sum_to_8760", "pass": slices[1].start == 0 and slices[12].stop == 8760},
        {"check": "monthly_means_from_hourly", "pass": isclose(monthly_temp[1], sum(temp[:744]) / 744)},
        {"check": "hourly_record_validation_and_monthly_aggregation", "pass": 1 in monthly["monthly_mean_external_air_temperature_deg_c"] and "south_90" in monthly["monthly_mean_incident_solar_radiation_by_plane_w_m2"]},
        {"check": "required_data_contracts_present", "pass": "solar_height_deg" in REQUIRED_SIMPLE_HOURLY_CLIMATE_DATA and "latitude_deg" in REPRESENTATIVE_WEATHER_FILE_REQUIRED_METADATA},
    ]
    return {
        "implemented_annex_f_equation_ids": sorted(IMPLEMENTED_ANNEX_F_EQUATION_IDS),
        "implemented_annex_f_equation_count": len(IMPLEMENTED_ANNEX_F_EQUATION_IDS),
        "implemented_annex_f_table_ids": sorted(IMPLEMENTED_ANNEX_F_TABLE_IDS),
        "implemented_annex_f_table_count": len(IMPLEMENTED_ANNEX_F_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "january": jan.__dict__,
            "february": feb.__dict__,
            "april": apr.__dict__,
            "year": YEAR_PERIOD.__dict__,
            "ten_day_season": season_10.__dict__,
            "required_monthly_seasonal_data": sorted(REQUIRED_MONTHLY_SEASONAL_CLIMATE_DATA),
            "required_simple_hourly_data": sorted(REQUIRED_SIMPLE_HOURLY_CLIMATE_DATA),
            "representative_weather_file_required_hourly_values": sorted(REPRESENTATIVE_WEATHER_FILE_REQUIRED_HOURLY_VALUES),
            "representative_weather_file_required_metadata": sorted(REPRESENTATIVE_WEATHER_FILE_REQUIRED_METADATA),
        },
    }
