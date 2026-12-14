#!/usr/bin/env python3
"""Independent audit of the shared EN ISO 52016-1 monthly balance used by AT2025.

This script intentionally does not import production code. It recomputes the ISO 52016-1
monthly utilization-factor equations from the pipeline terms written by the B 8110 executor,
then applies the Austrian B 8110-6-1 f_corr national cooling multiplier separately.
"""
from __future__ import annotations

import argparse
import json
import math
from pathlib import Path
from typing import Any

TOL = 1.0e-10


def numerical_parameter(tau: float) -> float:
    return 1.0 + tau / 15.0


def safe_gamma(q_gain: float, q_ht: float) -> float:
    if abs(q_ht) > 1.0e-12:
        return q_gain / q_ht
    if abs(q_gain) <= 1.0e-12:
        return 0.0
    return math.copysign(float("inf"), q_gain)


def heating_eta(gamma: float, a: float, q_gain: float) -> tuple[float, str]:
    if math.isfinite(gamma) and gamma > 0.0 and abs(gamma - 1.0) > 1.0e-12:
        if gamma > 1.0:
            inv = gamma ** (-a)
            return (1.0 - inv) / (gamma - inv), "general_gt1"
        p = gamma**a
        return (1.0 - p) / (1.0 - gamma * p), "general_lt1"
    if math.isfinite(gamma) and abs(gamma - 1.0) <= 1.0e-12:
        return a / (1.0 + a), "gamma_one"
    if (not math.isfinite(gamma) or gamma <= 0.0) and q_gain > 0.0:
        if not math.isfinite(gamma):
            return 0.0, "infinite_gamma_limit"
        if abs(gamma) <= 1.0e-12:
            raise ValueError("gamma_H=0 with positive gains is undefined under production RejectUndefined policy")
        return 1.0 / gamma, "nonpositive_reciprocal"
    return 1.0, "fallback_unity"


def heating_need(q_ht: float, q_gain: float, tau: float) -> tuple[float, dict[str, Any]]:
    gamma = safe_gamma(q_gain, q_ht)
    a = numerical_parameter(tau)
    eta, branch = heating_eta(gamma, a, q_gain)
    if (math.isfinite(gamma) and gamma <= 0.0 and q_gain > 0.0) or (not math.isfinite(gamma)):
        q = 0.0
        zero = True
    elif math.isfinite(gamma) and gamma > 2.0:
        q = 0.0
        zero = True
    else:
        q = q_ht - eta * q_gain
        zero = False
    return q, {"gamma": gamma, "a": a, "eta": eta, "branch": branch, "zero": zero}


def cooling_eta(gamma: float, a: float) -> tuple[float, str]:
    if math.isfinite(gamma) and gamma > 0.0 and abs(gamma - 1.0) > 1.0e-12:
        if gamma < 1.0:
            p = gamma ** (a + 1.0)
            return (gamma - p) / (1.0 - p), "general_lt1"
        return (1.0 - gamma ** (-a)) / (1.0 - gamma ** (-(a + 1.0))), "general_gt1"
    if math.isfinite(gamma) and abs(gamma - 1.0) <= 1.0e-12:
        return a / (1.0 + a), "gamma_one"
    return 1.0, "fallback_unity"


def cooling_correction_at2025(tau: float) -> float:
    if tau <= 90.0:
        return 1.4
    if tau <= 130.0:
        return -0.01 * tau + 2.3
    return 1.0


def cooling_need_at2025(q_ht: float, q_gain: float, tau: float) -> tuple[float, dict[str, Any]]:
    gamma = safe_gamma(q_gain, q_ht)
    a = numerical_parameter(tau)
    eta, branch = cooling_eta(gamma, a)
    if (math.isfinite(gamma) and abs(gamma) <= 1.0e-12) or (math.isfinite(gamma) and gamma != 0.0 and 1.0 / gamma > 2.0):
        base = 0.0
        zero = True
    elif not math.isfinite(gamma):
        # q_ht -> 0, positive q_gain: 1/gamma -> 0, eta -> 0, base -> q_gain
        base = q_gain
        zero = False
    else:
        base = q_gain - eta * q_ht
        zero = False
    f_corr = cooling_correction_at2025(tau)
    return f_corr * base, {
        "gamma": gamma,
        "a": a,
        "eta": eta,
        "iso52016_unadjusted_need_kwh": base,
        "national_f_corr": f_corr,
        "branch": branch,
        "zero": zero,
    }


def audit(candidate: dict[str, Any]) -> dict[str, Any]:
    rows: list[dict[str, Any]] = []
    max_heat = 0.0
    max_cool = 0.0
    heat_checks = 0
    cool_checks = 0
    national_factor_values: set[float] = set()

    def audit_pipeline(case_id: str, scenario: str, pipe: dict[str, Any], *, check_cooling: bool) -> None:
        nonlocal max_heat, max_cool, heat_checks, cool_checks
        qh = pipe["heatLoss"]["totalHeatingKWh"]
        gh = pipe["totalGains"]["totalHeatingKWh"]
        tauh = pipe["storage"]["tauHeatingHours"]
        actual_h = pipe["demand"]["heatingKWh"]
        for m in range(12):
            expected, meta = heating_need(float(qh[m]), float(gh[m]), float(tauh[m]))
            delta = float(actual_h[m]) - expected
            max_heat = max(max_heat, abs(delta))
            heat_checks += 1
            rows.append({"caseId": case_id, "scenario": scenario, "month": m + 1, "mode": "heating", "expectedIndependentKWh": expected, "actualProductionKWh": actual_h[m], "deltaKWh": delta, **meta})

        if check_cooling:
            qc = pipe["heatLoss"]["totalCoolingKWh"]
            gc = pipe["totalGains"]["totalCoolingKWh"]
            tauc = pipe["storage"]["tauCoolingHours"]
            actual_c = pipe["demand"]["coolingKWh"]
            for m in range(12):
                expected, meta = cooling_need_at2025(float(qc[m]), float(gc[m]), float(tauc[m]))
                delta = float(actual_c[m]) - expected
                max_cool = max(max_cool, abs(delta))
                cool_checks += 1
                national_factor_values.add(float(meta["national_f_corr"]))
                rows.append({"caseId": case_id, "scenario": scenario, "month": m + 1, "mode": "cooling", "expectedIndependentKWh": expected, "actualProductionKWh": actual_c[m], "deltaKWh": delta, **meta})

    for case in candidate["cases"]:
        cid = case["caseId"]
        for h in case["heatingCases"]:
            audit_pipeline(cid, f"heating-{h['caseNumber']}", h["pipeline"], check_cooling=False)
        if case.get("coolingDemand") is not None:
            audit_pipeline(cid, "cooling", case["coolingDemand"]["pipeline"], check_cooling=True)

    passed = max(max_heat, max_cool) <= TOL
    return {
        "schemaVersion": "1.0.0",
        "auditId": "AT2025-ISO52016-COMMON-MONTHLY-INDEPENDENT-REPLAY-v1",
        "candidateId": candidate.get("candidateId"),
        "externalTransferMode": candidate.get("externalTransferMode"),
        "methodStatement": "Independent reimplementation of EN ISO 52016-1 monthly utilization/balance; Austrian f_corr applied only after ISO cooling base.",
        "productionImportsUsed": False,
        "checks": {"heatingMonths": heat_checks, "coolingMonths": cool_checks, "total": heat_checks + cool_checks},
        "maxAbsDeltaKWh": {"heating": max_heat, "cooling": max_cool},
        "nationalCoolingFactorsObserved": sorted(national_factor_values),
        "status": "PASS" if passed else "FAIL",
        "rows": rows,
    }


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--candidate", required=True)
    ap.add_argument("--output", required=True)
    ns = ap.parse_args()
    candidate = json.loads(Path(ns.candidate).read_text(encoding="utf-8"))
    report = audit(candidate)
    Path(ns.output).write_text(json.dumps(report, indent=2, ensure_ascii=False, allow_nan=False) + "\n", encoding="utf-8")
    print(f"Common monthly audit: {report['status']}; checks={report['checks']['total']}; max H={report['maxAbsDeltaKWh']['heating']:.3g} kWh; max C={report['maxAbsDeltaKWh']['cooling']:.3g} kWh")
    return 0 if report["status"] == "PASS" else 1


if __name__ == "__main__":
    raise SystemExit(main())
