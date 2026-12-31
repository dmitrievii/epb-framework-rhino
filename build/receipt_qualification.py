"""Classify receipt leaves independently of the exact replay gate."""
import calendar
import math
from build.precision_equivalence import tolerance, ulps

MONTHS = set(calendar.month_name[1:])
ENERGY = set("""EnergyKilowattHours MonthlyKilowattHours HeatingEnergyDemand
CoolingEnergyDemand FinalEnergyDemand PrimaryEnergyDemand PrimaryEnergyRenewable
PrimaryEnergyNonRenewable CompensationOnlyFinalEnergyDemand CompensationOnlyPrimaryEnergyDemand
SYS.HEATING.GENERATION_LOSS SYS.DHW.GENERATION_LOSS SYS.HEATING.GENERATOR_USEFUL
SYS.HEATING.HEB SYS.HEATING.HTEB SYS.HEATING.AUXILIARY""".split())
ANNUAL = {name + "KilowattHoursPerSquareMetreYear" for name in (
    "FinalEnergy", "HeatingDemand", "PrimaryEnergy", "PrimaryEnergyRenewable",
    "PrimaryEnergyNonRenewable", "CompensationOnlyFinalEnergy")}

INFORMATIONAL = frozenset({"ENGINEERING_EQUIVALENT", "ROUNDOFF_ONLY", "DIAGNOSTIC_WORDING"})


def is_blocking(row):
    return row["kind"] not in INFORMATIONAL


def classify(path, old, new):
    row = dict(path=path, expected=old, actual=new)
    parts = path.split("/")
    if (len(parts) >= 3 and parts[-3] == "Diagnostics" and parts[-2].isdigit()
            and parts[-1] == "Message" and isinstance(old, str) and isinstance(new, str)):
        return dict(row, kind="DIAGNOSTIC_WORDING")
    if any(isinstance(v, float) and not math.isfinite(v) for v in (old, new)):
        return dict(path=path, expected=str(old), actual=str(new), kind="NON_FINITE")
    if type(old) is not type(new) or type(old) is not float:
        return dict(row, kind="STRUCTURAL_OR_EXACT_VALUE")
    parent, key = ("/"+path).split("/")[-2:]
    absolute = abs(old-new)
    if not math.isfinite(absolute):
        return dict(row, kind="INVALID_DELTA")
    bound, _ = tolerance(old, new)
    scale = max(abs(old), abs(new))
    row.update(absolute=absolute, relative=absolute/scale if scale else 0,
               expectedBinary64=old.hex(), actualBinary64=new.hex(),
               ulps=ulps(old, new), analyticalBound=bound, withinRoundoff=absolute <= bound)
    if (parent in ENERGY and key in MONTHS) or (
            parent in {"Heb", "AuxiliaryHeating"} and key in map(str, range(12))):
        limit = 1e-6
    elif parent == "PublishedEnergy" and key in ANNUAL:
        limit = .01
    elif (parent in {"Ledger", "ConditionalHeatingLedger"} and key == "AnnualImportedKilowattHours"
          or parent in {"CarbonDioxideEquivalentKilograms", "TechnicalOperationalCarbonDioxideEquivalentKilograms"} and key in MONTHS
          or parent == "PublishedEnergy" and key in {"CarbonDioxideEquivalentKilogramsPerSquareMetreYear",
                                                     "TechnicalOperationalCarbonDioxideEquivalentKilogramsPerSquareMetreYear"}):
        return dict(row, kind="ROUNDOFF_ONLY" if absolute <= bound else "EXACT_QUANTITY_MISMATCH")
    else:
        return dict(row, kind="EXACT_QUANTITY_MISMATCH")
    return dict(row, limit=limit, kind="ENGINEERING_EQUIVALENT" if absolute <= limit else "MATERIAL")


def differences(old, new, path=""):
    if type(old) is not type(new):
        yield classify(path, old, new)
    elif isinstance(old, dict):
        for key in sorted(old.keys() | new.keys()):
            child = path + "/" + key.replace("~", "~0").replace("/", "~1")
            if key not in old or key not in new:
                yield dict(path=child, kind="MISSING_OR_EXTRA_FIELD", expected=key in old, actual=key in new)
            else:
                yield from differences(old[key], new[key], child)
    elif isinstance(old, list):
        if len(old) != len(new):
            yield classify(path+"/length", len(old), len(new))
        for i, (left, right) in enumerate(zip(old, new)):
            yield from differences(left, right, path+"/"+str(i))
    elif old != new or isinstance(old, float) and not math.isfinite(old):
        yield classify(path, old, new)
