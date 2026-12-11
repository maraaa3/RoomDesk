# RoomDesk — Empirical Evaluation Results

All measurements below were collected directly on the RoomDesk .NET 10 solution using `run-tests.ps1 -IncludeFirefox`, Coverlet (`XPlat Code Coverage`), ReportGenerator (`5.6.3`), and an automated 8-fault seeding script.

## 1. Test Pyramid Distribution & Execution Speed

| Test Layer | Framework / Tools | Test Count | Share | Test Runner Time | End-to-End CLI Time |
|---|---|---:|---:|---:|---:|
| Unit + Domain + Test Doubles & Moq | xUnit 2.9.3 + Moq 4.21.0 | 45 | 70.3% | 84 ms | 2.25 s |
| API Integration | xUnit + `WebApplicationFactory` | 10 | 15.6% | 387 ms | 2.52 s |
| E2E Browser (Chromium) | xUnit + Playwright 1.64.1 | 9 | 14.1% | ~2.0 s | 4.96 s |
| **Total Unique Tests** | **All Layers (Chromium)** | **64** | **100%** | **~2.5 s** | **9.73 s** |
| E2E Cross-Browser (Firefox) | xUnit + Playwright 1.64.1 | 9 | — | ~5.0 s | — *(24.17 s incl. first install)* |

**Key takeaway:** Unit tests represent 70.3% of the test suite yet execute in **84 ms** (~24× faster than Chromium E2E tests and ~60× faster than Firefox E2E tests).

## 2. Code Coverage by Layer and Combined

| Scope | `RoomDesk.Core` Line | `RoomDesk.Core` Branch | `RoomDesk.Web` Line | `RoomDesk.Web` Branch |
|---|---:|---:|---:|---:|
| Unit + Domain + Mocks only | 82.7% | **87.8%** | — | — |
| API Integration only | 90.0% | 67.6% | **84.6%** | 66.7% |
| E2E Playwright (Chromium / Firefox) | **91.1%** | 67.6% | 75.2% | 66.7% |
| **Combined (All Layers)** | **97.6%** | **95.0%** *(overall)* | **84.6%** | **95.0%** *(overall)* |

Overall merged solution coverage (`ReportGenerator`):
- **Line coverage:** **94.5%** (471 / 498 coverable lines)
- **Branch coverage:** **95.0%** (76 / 80 branches)
- **Method coverage:** **98.9%** (92 / 93 methods)

**Key takeaway:** E2E and API integration tests reach high *line* coverage on happy paths (90–91%), but achieve only 67.6% *branch* coverage. Unit tests with Boundary Value Analysis and Moq push branch coverage up to **87.8%** alone and **95.0%** combined.

## 3. Seeded-Fault Detection Matrix (8 Realistic Defects)

Each defect was injected individually into the codebase and tested against all three layers:

| ID | Seeded Defect | Location | Unit / Mock | API Integration | Playwright E2E |
|---|---|---|:---:|:---:|:---:|
| **F1** | Early-bird boundary off-by-one (`>=` → `>`) | `PriceCalculator.cs` | **CAUGHT** | missed | missed |
| **F2** | 48h cancellation boundary off-by-one (`>=` → `>`) | `CancellationPolicy.cs` | **CAUGHT** | missed | missed |
| **F3** | Discounts stacked instead of selecting max | `PriceCalculator.cs` | **CAUGHT** | missed | missed |
| **F4** | Room date-overlap check disabled | `BookingService.cs` | **CAUGHT** | **CAUGHT** | **CAUGHT** |
| **F5** | Payment retry removed (`MaxPaymentAttempts = 1`) | `BookingService.cs` | **CAUGHT** | missed | missed |
| **F6** | Wrong HTTP status (`400` instead of `409 Conflict`) | `Program.cs` | missed | **CAUGHT** | missed |
| **F7** | Frontend wipes cancellation confirmation banner | `wwwroot/app.js` | missed | missed | **CAUGHT** |
| **F8** | Frontend skips browser `confirm()` dialog on cancel | `wwwroot/app.js` | missed | missed | **CAUGHT** |
| **Total** | **Faults Detected (out of 8)** | — | **5 / 8 (62.5%)** | **2 / 8 (25.0%)** | **3 / 8 (37.5%)** |

**Combined Multi-Layered Detection Rate:** **8 / 8 (100.0%)**.

**Key takeaway:** No single test layer detects all defect classes. Boundary and mock-controlled retry faults (F1–F3, F5) are caught solely by Unit/Mock tests; HTTP contract defects (F6) are caught by API Integration tests; and frontend UX / browser dialog defects (F7–F8) are caught exclusively by Playwright E2E tests.
