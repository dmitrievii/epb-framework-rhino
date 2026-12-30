"""Check ordinary Calculate service boundaries in a completed 44-case national export."""
import json
import math
import sys
from pathlib import Path


def balance(actual, expected):
    if len(actual) != 12 or len(expected) != 12:
        raise ValueError("Missing monthly evidence")
    for month, (a, b) in enumerate(zip(actual, expected), 1):
        if not math.isfinite(a - b) or abs(a - b) > 1e-6:
            raise ValueError(f"Month {month} energy imbalance {a} vs {b}")


def verify(cases):
    def states(name):
        rows, = (c["States"] for c in cases if c["configuration"] == name)
        if sorted(s["Scenario"] for s in rows if s["Published"]) != list(range(6)):
            raise ValueError(name)
        return rows

    def stage(state, key):
        row, = (x for x in state["ThermalStageDeltas"] if x["Stage"] == key)
        return row

    for name in ("11--base", "12--base"):
        state, = (s for s in states(name) if s["Scenario"] == 2)
        cells = [c for z in state["IndependentHeatPumpIntervalTrace"] for c in z["CrossClassCells"]]
        drive = [math.fsum(c["DhwDrive"] for c in cells if c["Month"] == m) for m in range(1, 13)]
        balance(stage(state, "SYS.DHW.GENERATOR_FINAL")["Current"], drive)

        # Reconstruct the frozen rating sensitivity only. Extrapolating Table 44
        # past full occupancy is diagnostic and cannot be used for settlement.
        rating = state["ReferenceHpCapacity"]["DesignCandidateKw"]
        volume = state["IndependentDhwPhysicalOperands"][0]["StorageVolumePerSystemLitres"]
        if not (rating > 0 and volume >= 30 * rating):
            raise ValueError("Unexpected Table 44 storage row")
        projected = [0.0] * 12
        overload = False
        for cell in cells:
            duty = (cell["HeatingHours"] + cell["DhwHours"]) / cell["CalendarHours"]
            fraction = duty * cell["Ref6qNominalRatingKw"] / rating
            if not 0 <= duty <= 1 or not math.isfinite(fraction):
                raise ValueError("Invalid joint heat pump duty")
            overload |= fraction > 1
            factor = 0.888 + 0.222 * max(0, fraction - 0.5)
            projected[cell["Month"] - 1] += cell["DhwDrive"] * cell["PhysicalDhwPartLoad"] / factor
        if not overload:
            raise ValueError("Missing infeasible design interval")
        balance(projected, stage(state, "SYS.DHW.GENERATOR_FINAL")["Baseline"])

    # Residential heating charts include the Eq. 244 fan even when its
    # purchased electricity is reported under the ventilation service.
    for case in cases:
        for s in case["States"]:
            if s.get("ResidentialFanCalendar"):
                for key in ("AUXILIARY", "HEB", "HTEB"):
                    row = stage(s, "SYS.HEATING." + key)
                    balance(row["Current"], row["Baseline"])

    for s in states("36--ordinary-editor"):
        row = stage(s, "SYS.HEATING.AUXILIARY")
        balance(row["Current"], row["Baseline"])

    for s in states("42--ordinary-editor"):
        h = s["HeatingBoundary"]
        if h["ProcessRecoveryCalendar"]:
            raise ValueError("Comparison calendar leaked into ordinary heating")
        probe = h["CalendarProbe"]
        row = stage(s, "SYS.HEATING.GENERATOR_USEFUL")
        balance([m["actual"] for m in probe], row["Current"])
        if s["Scenario"] in (0, 3):
            balance([m["CalendarOnly"] for m in probe], row["Current"])
            # Historical attribution only. Never settle the exchanger twice.
            balance([m["TransferOnly"] for m in probe], row["Baseline"])

    for s in states("43--ordinary-editor"):
        useful = stage(s, "SYS.COOLING.GENERATOR_USEFUL")["Current"]
        heat = stage(s, "SYS.COOLING.ABSORPTION_HEAT")
        # H 5058-1 Tables 8/9 machine input and H 5056-1 Annex B plant purchase.
        machine = [q / (0.71 * 1.20) for q in useful]
        balance(heat["Baseline"], machine)
        balance(heat["Current"], [q * 1.05 * 1.02 for q in machine])
        purchase, = (r for r in s["MonthlyServiceDeltas"] if r["Use"] == "Cooling"
                     and r["Carrier"] == "DistrictHeatRenewable" and not r["IsExport"])
        balance(purchase["Current"], heat["Current"])


if __name__ == "__main__":
    verify(json.loads(Path(sys.argv[1]).read_bytes())["cases"])
    for bad in ([0] * 11, [math.nan] * 12, [1.01e-6] * 12):
        try:
            balance(bad, [0] * 12)
        except ValueError:
            continue
        raise AssertionError("Invalid monthly evidence accepted")
    print("PASS heating, DHW, ventilation and absorption service boundaries")
