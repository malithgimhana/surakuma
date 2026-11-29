# Surakuma end-to-end verification

The 29 November 2026 verification used GitHub `main` at `2b6b6e6` as its baseline. The corrected Edge suite passed all 63 checks against a fresh SQL Server LocalDB database with synthetic accounts. Application code was identical across the two runs.

| Check | Result |
| --- | --- |
| Baseline Edge suite | 60 passed, 3 failed, 0 skipped |
| Corrected Edge suite | 63 passed, 0 failed, 0 skipped in 4 minutes 41 seconds |
| Backend tests on the baseline | 258 passed, 0 failed, 0 skipped |
| Production frontend build on the baseline | Passed |
| Frontend tests on the baseline | 157 passed and 1 failed initially. The administrator notification badge test passed in isolation, and the full rerun passed all 158 tests. |
| Fresh local setup on the baseline | Database migrations, API readiness, frontend startup, and the frontend API proxy passed. |

## Corrected browser checks

| Scenario | Baseline failure | Verification after the correction |
| --- | --- | --- |
| Citizen request through delivery and case closure | The review dialog test expected a prefilled line for a single-item request. | The case manager sees the requested dry rations and quantity, adds the review line, and approves the case. Logistics delivers six packs and then four. The case closes and the citizen sees all ten packs delivered. |
| Administrator integration readiness | The test expected the mapping status to read `Unavailable`. | The administrator sees `Local search`, GeoNames, and guidance that reverse geocoding and driving routes need the online provider. |
| Mapping provider | The test expected offline place-name search to return HTTP 503. | Offline searches for Colombo, New Delhi, and Kathmandu return HTTP 200 with GeoNames results. Reverse geocoding and driving directions return HTTP 503 with explicit fallback messages. |

The corrected run also covered three-country submission and delivery, shelter placement, volunteer and partner handoffs, funding workflows, and responsive checks for 12 authenticated workspaces. Provider coverage was limited to local email capture, rules-based AI, and offline mapping.

[Per-test results for both Edge runs](2026-11-29-e2e-results.json)
