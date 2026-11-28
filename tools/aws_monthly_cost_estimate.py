#!/usr/bin/env python3
"""Post-credit AWS Mumbai scenario model for the proposed Amplify architecture.

Rates are readable planning inputs, not an account-specific AWS Calculator quote
or a spend cap. Free-tier allowances, promotional credits, credits from account
sign-up, and CloudFront flat-rate plans are deliberately excluded.
"""

from dataclasses import dataclass
import argparse


@dataclass(frozen=True)
class Scenario:
    name: str
    amplify_ssr_requests: int
    amplify_transfer_gib: float
    amplify_build_minutes: int
    amplify_storage_gib: float
    api_requests: int
    api_transfer_gib: float
    artifact_storage_gib: float
    artifact_requests_usd: float
    artifact_download_gib: float
    secrets_endpoint_gib: float
    log_ingestion_gib: float
    scan_jobs: int
    scan_seconds: int
    factory_jobs: int
    factory_seconds: int


HOURS_PER_MONTH = 730
GST_RATE = 0.18
UPPER_PLANNING_REFERENCE_USD = 129.26
SECRETS_ENDPOINT_AZS = 2

SCENARIOS = (
    Scenario("very_low", 100_000, 5, 20, 1, 100_000, 1, 10, 0.05, 1, 0.1, 0.5, 100, 5, 100, 60),
    Scenario("small_launch", 500_000, 20, 60, 2, 500_000, 5, 20, 0.50, 10, 0.5, 2, 500, 5, 500, 120),
    Scenario("high_usage", 2_000_000, 100, 180, 5, 2_000_000, 20, 50, 2.50, 100, 2, 10, 1_000, 10, 1_000, 300),
)


def estimate(s: Scenario) -> dict[str, float]:
    # AWS public ap-south-1 RDS price-list planning values.
    rds_compute = 0.021 * HOURS_PER_MONTH
    rds_storage = 0.131 * 20

    # Published Amplify Hosting rates after all Free Tier and introductory usage.
    amplify_build = 0.01 * s.amplify_build_minutes
    amplify_storage = 0.023 * s.amplify_storage_gib
    amplify_transfer = 0.15 * s.amplify_transfer_gib
    amplify_requests = 0.30 * s.amplify_ssr_requests / 1_000_000
    amplify_compute = (s.amplify_ssr_requests * 0.5 * 0.3 / 3600) * 0.20

    api_gateway = s.api_requests / 1_000_000
    api_lambda = s.api_requests * (0.20 / 1_000_000 + 1.0 * 0.150 * 0.0000166667)
    scanner_lambda = s.scan_jobs * (0.20 / 1_000_000 + 2.0 * s.scan_seconds * 0.0000166667)
    factory_lambda = s.factory_jobs * (0.20 / 1_000_000 + 2.0 * s.factory_seconds * 0.0000166667)

    items = {
        "RDS PostgreSQL db.t4g.micro Single-AZ": rds_compute,
        "RDS gp3 20 GiB": rds_storage,
        "RDS managed master secret": 0.40,
        "JWT Secrets Manager secret": 0.40,
        "Secrets Manager interface endpoint (two AZs)": 0.01 * HOURS_PER_MONTH * SECRETS_ENDPOINT_AZS,
        "Secrets Manager endpoint data processing": 0.01 * s.secrets_endpoint_gib,
        "API Gateway HTTP API": api_gateway,
        ".NET API Lambda": api_lambda,
        "Amplify builds": amplify_build,
        "Amplify SSR storage": amplify_storage,
        "Amplify data transfer": amplify_transfer,
        "Amplify SSR requests": amplify_requests,
        "Amplify SSR compute": amplify_compute,
        "CloudWatch logs": 0.50 * s.log_ingestion_gib,
        "CloudWatch alarms": 1.00,  # ten standard metric alarms
        "SNS alert email": 0.01,
        "ECR scanner and factory images": 0.10,  # 1 GiB combined
        "Private S3 artifact storage": 0.025 * s.artifact_storage_gib,
        "Private S3 requests": s.artifact_requests_usd,
        "API response transfer": 0.12 * s.api_transfer_gib,
        "Direct artifact download transfer": 0.12 * s.artifact_download_gib,
        "On-demand ClamAV Lambda": scanner_lambda,
        "On-demand Product Factory Lambda": factory_lambda,
    }
    subtotal = sum(items.values())
    tax = subtotal * GST_RATE
    return {**items, "Subtotal before GST": subtotal, "India GST planning allowance": tax, "Estimated total": subtotal + tax}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--enforce-upper-reference", action="store_true",
                        help="return exit code 2 when a rounded scenario exceeds the accepted USD 129.26 planning reference")
    args = parser.parse_args()
    print("AWS Mumbai post-credit estimate (USD/month; no free-tier credits)")
    over_target = False
    for scenario in SCENARIOS:
        costs = estimate(scenario)
        print(f"\n{scenario.name}: SSR {scenario.amplify_ssr_requests:,}, API {scenario.api_requests:,}, "
              f"frontend transfer {scenario.amplify_transfer_gib:g} GiB, scans {scenario.scan_jobs:,}, "
              f"factory jobs {scenario.factory_jobs:,}")
        for name, amount in costs.items():
            print(f"  {name:39} ${amount:8.3f}")
        exceeds_reference = round(costs["Estimated total"], 2) > UPPER_PLANNING_REFERENCE_USD
        status = "ABOVE ACCEPTED PLANNING REFERENCE" if exceeds_reference else "WITHIN ACCEPTED PLANNING SCENARIOS"
        over_target |= exceeds_reference
        print(f"  Status: {status}")
    print("\nAssumptions: 730 RDS hours, 20 GiB gp3, 150 ms API at 1 GiB, Amplify SSR at 512 MiB/300 ms, "
          "one standard build minute rate, 1 GiB combined ECR image storage, ten alarms, and 18% India GST planning.")
    print(f"Accepted upper planning reference: ${UPPER_PLANNING_REFERENCE_USD:.2f}/month; this is not a bill cap.")
    print("Not included: RDS CPU-credit surcharges, extra snapshots/backups, currency conversion, DB I/O, "
          "S3 growth/version copies, log/traffic spikes, signature update downloads, and scans/jobs above the scenario. "
          "AWS Budgets notify; they do not stop charges. These scenarios are not guarantees or hard caps.")
    return 2 if args.enforce_upper_reference and over_target else 0


if __name__ == "__main__":
    raise SystemExit(main())
