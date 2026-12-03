# Final Integration Status — ANB Parksol Occupancy Dashboard

**Date:** 2026-11-29  
**Live Parksol integration today:** **No** (External REST API licence disabled on production)

---

## 1. Integration decision

| Option | Verdict |
|--------|---------|
| **A. Documented External REST API** (`/rest/ext`) | **Recommended** once vendor enables the licence. Read-only occupancy + concentrators/sensors; HTTP Basic; already implemented as `Parksol:Mode=Real`. |
| **B. Scenario outbound REST** | **Not implemented.** Client UI strings exist; licence and occupancy payload support are **unproven**. Do not treat JAR method names as a supported contract. |
| **C. Other documented mechanism** | **None proven** from available files. Private SOAP `/ws` is ruled out (undocumented, can mutate settings/hardware). |
| **D. Mock preparation** | **Implemented and testable now.** Use until Option A is activated. |

**Recommendation:** Keep the application on Mock for local/ANB prep. When Parksol enables External REST, switch `Parksol:Mode` to `Real`, set BaseUrl/credentials/certificate pin, confirm ZC→floor mappings, then sync.

---

## 2. What was implemented

### Backend
- Error classification: `LicenseDisabled`, `Unauthorized`, network failures, TLS/certificate failures (`ParksolErrorCategory` / `ParksolApiException`).
- Documented Concentrator and Sensor DTOs + `IParksolApiClient` methods (HTTP + Mock).
- Composite sensor identity `(ConcentratorId, SensorId)` via `SensorKey`.
- ZC-to-floor mapping with **Pending / Confirmed / Excluded**.
- SpaceGroup validation against sensor→ZC membership; exclude cross-floor and unvalidated groups (`RequireConcentratorValidation` default).
- Offline/Unknown from **controller health** only (no invented sensor status fields).
- Mock JSON fixtures matching documented schemas.
- Admin concentrator mapping APIs (`GET /api/concentrators`, admin PUT/PATCH/DELETE).
- Certificate pinning option `TrustedServerCertificateSha256` (validation never disabled).
- Seed data: ZC 10→B1 Confirmed, 11→B2 Confirmed, 21→East Wing Pending.

### Frontend
- Types for validation / controller health / offline counts.
- Offline/unknown special status (EN + AR).
- Floor degraded pill when a controller is unavailable.
- Dashboard passes `sensorsOfflineOrUnknown` into the special panel.

### Explicitly **not** implemented
- Scenario inbound webhook (evidence insufficient that Parksol can push required occupancy).
- Per-sensor polling (await Parksol approval of request frequency).
- SOAP `/ws` client.
- Any licence or TLS bypass.

---

## 3. What was tested

| Suite | Result |
|-------|--------|
| Backend `dotnet test --no-restore` | **40 passed** (0 failed) |
| Frontend `npm run build` | **Succeeded** (`tsc -b` + Vite) |
| Coverage highlights | Occupied/available/reserved; failed & potentially failed; offline/unknown; duplicate sensor IDs across ZCs; cross-floor SpaceGroups; unmapped ZCs; empty Parksol responses; LicenseDisabled vs Unauthorized; network outage; stale sync; certificate pin; controller health |

Live Parksol was **not** contacted.

---

## 4. Live integration status

**Does not work today.** Production responds: `REST API service is disabled with this license.`

Remaining vendor blockers:
1. Enable External REST API licence on AIPAS/Parksol at 172.16.6.100:8080.
2. Confirm Basic Auth account for read-only `/rest/ext`.
3. Provide or confirm TLS certificate fingerprint for pinning.
4. Confirm concentrator IDs ↔ ANB ZC inventory and floor ownership.
5. Optional: confirm whether Scenario can push occupancy (only if REST remains unavailable).

---

## 5. Exact steps for a complete local test

See **[TESTING_GUIDE.md](./TESTING_GUIDE.md)**.

Short path:

```powershell
# Backend tests
cd backend
dotnet test ParksolOccupancy.sln --no-restore

# API (Mock)
dotnet run --project src\ParksolOccupancy.Api --launch-profile http

# Frontend (other terminal)
cd frontend
copy .env.example .env.local
npm install
npm run dev
```

---

## 6. ANB deployment checklist

1. Deploy API + DB (SQL Server); never commit secrets.
2. Set User Secrets / environment:
   - `ConnectionStrings__DefaultConnection`
   - `AdminAuth__ApiKey`
   - `Parksol__Mode` = `Mock` until REST licence is confirmed
3. When REST is enabled:
   - `Parksol__Mode` = `Real`
   - `Parksol__BaseUrl` = `https://172.16.6.100:8080/rest/ext` (confirm path with vendor)
   - `Parksol__Username` / `Parksol__Password` (read-only account)
   - `Parksol__TrustedServerCertificateSha256` = production cert SHA-256
   - Keep `Parksol__ValidateServerCertificate` = `true`
4. Confirm every ZC→floor mapping (**Confirmed** before counting).
5. Confirm SpaceGroups; exclude cross-floor groups.
6. Trigger sync; verify `GET /api/dashboard/overview` and sync-status (not LicenseDisabled).
7. Point frontend `VITE_API_BASE_URL` / proxy at the API; set admin key for Settings.
8. Smoke-test Arabic RTL and English LTR.
9. Do **not** enable Scenario push or SOAP without a written Parksol-supported contract.
10. Keep `aipas_ui/` / vendor JARs **out of Git** and out of build artifacts.
