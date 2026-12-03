# Testing Guide — ANB Parksol Occupancy Dashboard (Mock)

This guide runs the full dashboard **without** contacting the Parksol production server.
All occupancy data comes from the embedded Mock fixtures.

## Prerequisites

- .NET 10 SDK
- Node.js 20+ (for the frontend)
- SQL Server LocalDB (default connection) **or** change `ConnectionStrings:DefaultConnection`
- Offline / no-internet: use `dotnet test --no-restore` and ensure NuGet packages are already cached

## 1. Backend (Mock mode)

```powershell
cd backend

# Optional: set a local admin key (User Secrets, never commit)
dotnet user-secrets set "AdminAuth:ApiKey" "dev-admin-key-change-me" --project src\ParksolOccupancy.Api

# Run API on http://localhost:5281
dotnet run --project src\ParksolOccupancy.Api --launch-profile http
```

Default `appsettings.json` already has `Parksol:Mode = Mock`. On first start the database is created and demo projects/floors/ZC mappings are seeded.

If you already had a LocalDB database from an earlier build, startup now adds missing columns/tables automatically (`EnsureCreated` does not upgrade existing databases). Restart the API once after pulling this change, then click Retry. If it still fails, drop the database:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "ALTER DATABASE ParksolOccupancyDb SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ParksolOccupancyDb;"
```

then start the API again so it recreates and seeds Mock data.

### Automated tests

```powershell
cd backend
dotnet test ParksolOccupancy.sln --no-restore
```

Expect **40** passing tests (occupancy rules, licence classification, composite sensor keys, cross-floor exclusion, controller health, TLS pin, sync/outage, admin key).

## 2. Frontend

```powershell
cd frontend
copy .env.example .env.local
# Edit .env.local:
#   ADMIN_API_KEY=dev-admin-key-change-me   (same as User Secrets)
#   VITE_PARKING_PROJECT_CODE=PRJ-ANB

npm install
npm run dev
```

Open http://localhost:5173/

You should see:

- Mock banner
- Project **ANB**
- Occupied / available totals and the same per floor
- Settings for SpaceGroup and ZC mapping

### Frontend production build

```powershell
cd frontend
npm run build
```

## 3. Quick API checks (Mock)

```powershell
Invoke-RestMethod http://localhost:5281/api/dashboard/overview
Invoke-RestMethod http://localhost:5281/api/dashboard/sync-status
Invoke-RestMethod http://localhost:5281/api/concentrators
Invoke-RestMethod http://localhost:5281/api/spacegroups
```

Admin write example (requires `X-Admin-Api-Key`):

```powershell
$h = @{ 'X-Admin-Api-Key' = 'dev-admin-key-change-me' }
Invoke-RestMethod -Method Post -Uri http://localhost:5281/api/sync/trigger -Headers $h
```

## 4. What Mock does **not** prove

- Live Parksol connectivity
- Licence-enabled REST API
- Real ANB ZC inventory (23 controllers)
- Certificate trust against 172.16.6.100:8080

Live integration remains blocked until Parksol activates the External REST API licence.
