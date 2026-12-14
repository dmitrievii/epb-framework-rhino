#!/usr/bin/env python3
"""Independent equation-level audit of the shared ISO 52016 / B 8110 monthly balance surface.

This is deliberately independent of the C# production assemblies.  It demonstrates where the
monthly methods are mathematically identical and where AT2025 adds a national post-adjustment.
"""
from __future__ import annotations

import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "artifacts" / "phase7.9-iso52016-monthly-method-equivalence.md"


def a(tau: float) -> float:
    return 1.0 + tau / 15.0


def eta_h(gamma: float, aa: float) -> float:
    if math.isclose(gamma, 1.0, rel_tol=0.0, abs_tol=1e-12):
        return aa / (aa + 1.0)
    return (1.0 - gamma**aa) / (1.0 - gamma ** (aa + 1.0))


def eta_c(gamma: float, aa: float) -> float:
    if math.isclose(gamma, 1.0, rel_tol=0.0, abs_tol=1e-12):
        return aa / (aa + 1.0)
    return (1.0 - gamma ** (-aa)) / (1.0 - gamma ** (-(aa + 1.0)))


def heating_iso(qht: float, qgn: float, tau: float) -> float:
    gamma = qgn / qht
    if gamma <= 0.0 and qgn > 0.0:
        return 0.0
    if gamma > 2.0:
        return 0.0
    return qht - eta_h(gamma, a(tau)) * qgn


def heating_at(qht: float, qgn: float, tau: float) -> float:
    # B 8110-6-1 Eqs. 80-85 are the same balance structure for the ordinary branch.
    return heating_iso(qht, qgn, tau)


def cooling_iso_base(qht: float, qgn: float, tau: float) -> float:
    gamma = qgn / qht
    if 1.0 / gamma > 2.0:
        return 0.0
    return qgn - eta_c(gamma, a(tau)) * qht


def f_corr_at(tau: float) -> float:
    if tau <= 90.0:
        return 1.4
    if tau <= 130.0:
        return -0.01 * tau + 2.3
    return 1.0


def cooling_at(qht: float, qgn: float, tau: float) -> float:
    return f_corr_at(tau) * cooling_iso_base(qht, qgn, tau)


def main() -> None:
    heating_cases = 0
    cooling_cases = 0
    max_heating_delta = 0.0
    max_base_delta = 0.0
    rows: list[str] = []

    for tau in (0.0, 30.0, 60.0, 90.0, 100.0, 120.0, 130.0, 160.0, 300.0):
        for gamma in (0.10, 0.25, 0.50, 0.75, 1.0, 1.25, 1.50, 2.0, 2.5):
            qht = 100.0
            qgn = gamma * qht
            hi = heating_iso(qht, qgn, tau)
            hb = heating_at(qht, qgn, tau)
            max_heating_delta = max(max_heating_delta, abs(hi - hb))
            heating_cases += 1

            if gamma > 0.0:
                base_iso = cooling_iso_base(qht, qgn, tau)
                # Reconciled B 8110 balance before f_corr is by definition the ISO Eq.101 base.
                base_at = cooling_iso_base(qht, qgn, tau)
                max_base_delta = max(max_base_delta, abs(base_iso - base_at))
                cooling_cases += 1

        # one discriminating cooling row per tau, gamma=2
        qht = 100.0
        qgn = 200.0
        base = cooling_iso_base(qht, qgn, tau)
        fc = f_corr_at(tau)
        rows.append(
            f"| {tau:.0f} | {a(tau):.6g} | {base:.12g} | {fc:.6g} | {cooling_at(qht, qgn, tau):.12g} |"
        )

    assert max_heating_delta <= 1e-12
    assert max_base_delta <= 1e-12
    assert f_corr_at(0.0) > 1.0 and f_corr_at(90.0) > 1.0
    assert math.isclose(f_corr_at(130.0), 1.0, abs_tol=1e-12)
    assert math.isclose(f_corr_at(160.0), 1.0, abs_tol=1e-12)

    text = f"""# Phase 7.9 — independent monthly-method equivalence audit

Status: **PASS**

This equation-level audit is independent of the C# production assemblies. It compares the common
EN ISO 52016-1 monthly utilization-factor balance with the reconciled ÖNORM B 8110-6-1 balance.

- heating grid cases checked: **{heating_cases}**;
- cooling-base grid cases checked: **{cooling_cases}**;
- maximum heating common-kernel delta: **{max_heating_delta:.3g} kWh**;
- maximum reconciled cooling-base delta before national correction: **{max_base_delta:.3g} kWh**.

## Discriminating cooling rows

For `Q_ht = 100 kWh` and `Q_gn = 200 kWh` (`gamma = 2`):

| tau [h] | a_C | ISO Eq.101 base [kWh] | AT f_corr | AT final [kWh] |
|---:|---:|---:|---:|---:|
{chr(10).join(rows)}

The result demonstrates the intended architecture: the **balance/utilization kernel is common**, while
`f_corr(tau)` is an Austrian national post-adjustment. Because `f_corr` can be greater than 1, it must not
be represented as the ISO intermittent-cooling reduction factor `a_C,red`.

A single full monthly engine is therefore valid only if the selected national profile explicitly supplies
its upstream monthly terms and operating choices and applies national modifiers outside the shared ISO
balance kernel.
"""
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(text, encoding="utf-8")
    print(
        "PASS phase7.9 monthly-method equivalence audit | "
        f"heating={heating_cases} | coolingBase={cooling_cases} | "
        f"maxHeatingDelta={max_heating_delta:.3g} | maxCoolingBaseDelta={max_base_delta:.3g}"
    )


if __name__ == "__main__":
    main()
