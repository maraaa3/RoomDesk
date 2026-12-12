# RoomDesk — Empirical Evaluation Results

All measurements below were collected directly on the RoomDesk .NET 10 solution using `run-tests.ps1 -IncludeFirefox`, Coverlet (`XPlat Code Coverage`), ReportGenerator (`5.6.3`), and an automated 8-fault seeding script.

## 1. Test Pyramid Distribution & Execution Speed

| Test Layer | Framework / Tools | Test Count | Share | Test Runner Time | End-to-End CLI Time |
|---|---|---:|---:|---:|---:|
| Unit + Domain + Test Doubles & Moq | xUnit 2.9.3 + Moq 4.21.0 | 56 | 70.9% | 230 ms | 2.99 s |
| API Integration | xUnit + `WebApplicationFactory` | 10 | 12.7% | 383 ms | 2.29 s |
| E2E Browser (Chromium) | xUnit + Playwright 1.64.1 | 13 | 16.5% | ~2.0 s | 6.43 s |
| **Total Unique Tests** | **All Layers (Chromium)** | **79** | **100%** | **~2.6 s** | **11.71 s** |
| E2E Cross-Browser (Firefox) | xUnit + Playwright 1.64.1 | 13 | — | ~7.0 s | 10.07 s |

**Key takeaway:** Unit tests represent 70.9% of the test suite yet execute in **230 ms** (~9× faster than Chromium E2E tests and ~30× faster than Firefox E2E tests).

## 2. Code Coverage by Layer and Combined

| Scope | `RoomDesk.Core` Line | `RoomDesk.Core` Branch | `RoomDesk.Web` Line | `RoomDesk.Web` Branch |
|---|---:|---:|---:|---:|
| Unit + Domain + Mocks only | 82.2% | **87.5%** | — | — |
| API Integration only | 90.6% | 66.2% | **84.6%** | 66.7% |
| E2E Playwright (Chromium / Firefox) | **91.6%** | 66.2% | 75.2% | 66.7% |
| **Combined (All Layers)** | **97.7%** | **94.1%** *(overall)* | **84.6%** | **94.1%** *(overall)* |

Overall merged solution coverage (`ReportGenerator`):
- **Line coverage:** **94.8%** (494 / 521 coverable lines)
- **Branch coverage:** **94.1%** (81 / 86 branches)
- **Method coverage:** **98.9%** (95 / 96 methods)

**Key takeaway:** E2E and API integration tests reach high *line* coverage on happy paths (90–91%), but achieve only 66.2% *branch* coverage. Unit tests with Boundary Value Analysis and Moq push branch coverage up to **87.5%** alone and **94.1%** combined.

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
