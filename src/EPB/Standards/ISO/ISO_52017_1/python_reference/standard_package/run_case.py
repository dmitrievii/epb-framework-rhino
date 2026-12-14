from __future__ import annotations

import argparse
from standard_core.runner_support import run_case_file


def main() -> None:
    parser = argparse.ArgumentParser(description="Run an ISO 52017-1 v0.6 calculation-procedure scaffold case.")
    parser.add_argument("case_file", help="Path to a JSON case file, e.g. examples/minimal_case_example.json")
    args = parser.parse_args()
    result = run_case_file(args.case_file)
    print(f"Case {result.case_id}: {result.status}")
    print(f"Outputs: {result.report_files['case_outputs_json']}")
    print(f"Report: {result.report_files['case_report_md']}")


if __name__ == "__main__":
    main()
