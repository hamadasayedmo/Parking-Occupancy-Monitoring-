# Production (Parksol REST)

The app is ready. Occupancy numbers come from Parksol after the REST licence is on.

## Mock (now)

`Parksol:Mode` = `Mock`  
`Occupancy:SeedDemoProjectsInMockMode` = `true`

Mock data lives in:

`backend/src/ParksolOccupancy.Infrastructure/Parksol/MockData/parksol-mock-v6.8.3.json`

The yellow banner means Mock. It is not ANB live occupancy.

## Switch to production

1. Parksol enables the API licence and gives a read-only account.
2. Set secrets (do not commit):

```powershell
dotnet user-secrets set "Parksol:Mode" "Real" --project src\ParksolOccupancy.Api
dotnet user-secrets set "Parksol:BaseUrl" "https://172.16.6.100:8080/rest/ext" --project src\ParksolOccupancy.Api
dotnet user-secrets set "Parksol:Username" "READ_ONLY_USER" --project src\ParksolOccupancy.Api
dotnet user-secrets set "Parksol:Password" "READ_ONLY_PASSWORD" --project src\ParksolOccupancy.Api
dotnet user-secrets set "Occupancy:SeedDemoProjectsInMockMode" "false" --project src\ParksolOccupancy.Api
dotnet user-secrets set "AdminAuth:ApiKey" "YOUR_ADMIN_KEY" --project src\ParksolOccupancy.Api
```

Optional certificate pin:

`Parksol:TrustedServerCertificateSha256`

3. Drop the Mock database once, then start the API so ANB floors are not mixed with demo rows:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "ALTER DATABASE ParksolOccupancyDb SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ParksolOccupancyDb;"
```

On SQL Server production, use a new empty database.

4. In Settings: confirm each floor SpaceGroup (parent floor group, not zone A/B) and each ZC.
5. Trigger sync. The Mock banner must disappear.

You do not delete Mock JSON from the repo. `Mode=Real` never uses it.
