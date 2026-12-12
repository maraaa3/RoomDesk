# RoomDesk — Multi-Layered Automated Testing Project (.NET 10)

[![RoomDesk Automated Tests & Coverage](https://github.com/maraaa3/RoomDesk/actions/workflows/ci.yml/badge.svg)](https://github.com/maraaa3/RoomDesk/actions/workflows/ci.yml)

RoomDesk is a guesthouse room reservation web application built with ASP.NET Core Minimal API and a lightweight HTML/CSS/JS frontend, designed to evaluate a full four-layer automated testing strategy:

1. **Unit & Domain Testing** (`tests/RoomDesk.UnitTests`) — Equivalence Partitioning & Boundary Value Analysis on pricing, discounts, stay limits, and cancellation fees using xUnit (`[Fact]`, `[Theory]`).
2. **Test Doubles & Mocking** (`tests/RoomDesk.UnitTests`) — Hand-written Stub/Spy/Fake doubles alongside dynamic mocking with Moq (retry logic, strict call ordering, best-effort notifications).
3. **API Integration Testing** (`tests/RoomDesk.IntegrationTests`) — In-memory HTTP testing with `WebApplicationFactory<Program>` covering REST endpoints and status codes (`200`, `201`, `400`, `404`, `409`).
4. **End-to-End Browser Testing** (`tests/RoomDesk.E2ETests`) — Microsoft Playwright tests using the Page Object Model (`RoomDeskPage`), auto-waiting assertions, browser `confirm()` dialog handling, network mocking (`Page.RouteAsync`), and cross-browser runs (Chromium & Firefox).

## Running the Web App
```powershell
dotnet run --project src/RoomDesk.Web
```
Then open the printed `http://localhost:...` address in your browser.

## Running All Tests
```powershell
# All test suites via dotnet CLI
dotnet test RoomDesk.slnx

# Local automation script (timings + code coverage)
powershell -ExecutionPolicy Bypass -File .\run-tests.ps1

# Include Firefox cross-browser run or watch in headed mode
powershell -ExecutionPolicy Bypass -File .\run-tests.ps1 -IncludeFirefox
powershell -ExecutionPolicy Bypass -File .\run-tests.ps1 -Headed
```

## Continuous Integration
Every push and pull request triggers `.github/workflows/ci.yml` on GitHub Actions, executing all four test layers (including Chromium and Firefox E2E tests) and publishing an HTML code coverage report artifact.

## Empirical Results & Research Paper
Measured execution timings, per-layer and combined code coverage (94.8% line / 94.1% branch), and the 8-fault seeded detection matrix are documented in [docs/EXPERIMENTS.md](docs/EXPERIMENTS.md). The full research paper is available in [docs/RoomDesk_Thesis_Broscatan_Mara.docx](docs/RoomDesk_Thesis_Broscatan_Mara.docx).
