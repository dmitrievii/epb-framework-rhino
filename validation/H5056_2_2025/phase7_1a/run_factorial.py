"""Reconstruct the HF7.1B net/gross and credit/no-credit Eq. 3 factorial.

This is a non-posting diagnostic. It consumes only the recovered Phase510
trace and does not call or alter ordinary Calculate.
"""
import argparse, json, math
from pathlib import Path

MONTHS = ("january", "february", "march", "april", "may", "june",
          "july", "august", "september", "october", "november", "december")
DAYS = (31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31)

def value(d, name, month):
    return float(d[name][MONTHS[month]])

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("trace", type=Path)
    ap.add_argument("output", type=Path)
    args = ap.parse_args()
    traces = json.loads(args.trace.read_text(encoding="utf-8"))
    rows = []
    for item in traces:
        data = item["data"]
        zone = data["zone"]
        losses = zone["dhwLosses"]
        aux = zone["auxiliaryEnergy"]
        pipe = losses["twoPipe"]
        for month, name in enumerate(MONTHS):
            qh = value(zone, "usefulSpaceHeatingDemandKilowattHours", month)
            qw = value(zone, "usefulDhwHeatDemandKilowattHours", month)
            emission = value(losses, "emissionLosses", month)
            branch = value(losses, "branchTemperatureChangeLosses", month)
            storage = value(losses, "storageLosses", month)
            full_conditioned = value(pipe, "fullTimeConditionedSharedLosses", month)
            full_unconditioned = value(pipe, "fullTimeUnconditionedSharedLosses", month)
            full_shared = full_conditioned + full_unconditioned
            credit = 0.5 * (value(aux, "dhwDistributionAuxiliary", month) +
                            value(aux, "dhwHeatExchangerAuxiliary", month))
            power = float(pipe["combinedHeatExchangerPowerPerSystemKilowatts"]) * 36.0
            hours = DAYS[month] * 24.0
            denominator = power * hours - full_shared
            gross_base = qw + emission + branch + storage
            for runtime_basis in ("net", "gross"):
                for credit_applied in (False, True):
                    numerator = qh + gross_base
                    if runtime_basis == "net" and credit_applied:
                        numerator -= credit
                    fraction = numerator / denominator
                    if not 0 <= fraction <= 1:
                        status = "PHYSICAL_CALENDAR_OVERLOAD"
                    else:
                        status = "OK"
                    weighted_shared = fraction * full_shared
                    dhw_after_credit = gross_base + weighted_shared - (credit if credit_applied else 0)
                    rows.append({
                        "case": item["id"], "month": month + 1,
                        "runtimeBasis": runtime_basis,
                        "auxiliaryCreditApplied": credit_applied,
                        "status": status,
                        "stages": {
                            "01UsefulHeatDemands": {"heatingKWh": qh, "dhwKWh": qw},
                            "02CommonPipeGeometry": "recovered trace",
                            "03ThermalAuthority": "H5056-2 §5.2.17 Eq.(1)-(3) diagnostic",
                            "04GrossDhwComponents": {"emissionKWh": emission, "branchKWh": branch, "storageKWh": storage, "grossKWh": gross_base},
                            "05Eq3Runtime": {"numeratorKWh": numerator, "denominatorKWh": denominator, "fraction": fraction, "hours": fraction * hours},
                            "06PipeLosses": {"fullKWh": full_shared, "weightedKWh": weighted_shared},
                            "07Storage": {"storageLossKWh": storage},
                            "08PumpAndRuntime": {"distributionAuxiliaryKWh": value(aux, "dhwDistributionAuxiliary", month), "exchangerAuxiliaryKWh": value(aux, "dhwHeatExchangerAuxiliary", month), "creditKWh": credit},
                            "09ConditionedRecovery": {"conditionedSharedKWh": fraction * full_conditioned},
                            "10Utilization": "unavailable in printed source",
                            "11GeneratorInlet": {"dhwAfterCreditKWh": dhw_after_credit},
                            "12HeatExchanger": {"combinedPowerKiloWatts": power / 36.0},
                            "13HEBAndAuxiliaries": "unavailable as an independent normative intermediate"
                        }
                    })
    if len(rows) != 192:
        raise RuntimeError(f"Expected 192 factorial states, got {len(rows)}")
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps({"schema": "epb.hf7.1b.factorial.v1", "states": rows}, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"states": len(rows), "ok": sum(r["status"] == "OK" for r in rows), "overloads": sum(r["status"] != "OK" for r in rows)}))

if __name__ == "__main__":
    main()
