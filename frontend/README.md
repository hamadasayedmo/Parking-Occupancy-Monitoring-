# Parksol Occupancy Dashboard (frontend)

React 19 + TypeScript + Vite, Tailwind CSS v4, shadcn/ui, TanStack Query, Recharts, Lucide,
React Hook Form + Zod. Arabic (RTL) by default, English optional (toggle in the header).
Fonts are self-hosted npm packages (`@fontsource-variable/inter`, `@fontsource/ibm-plex-sans-arabic`);
no CDN is used.

Two screens only: **Live Dashboard** and **Settings – SpaceGroup mapping**.

## Run locally

```powershell
# 0. One-time: give the backend a dev admin key (stored outside the repo in User Secrets)
dotnet user-secrets set "AdminAuth:ApiKey" "<random value>" --project src/ParksolOccupancy.Api

# 1. Backend (Mock mode by default) - http://localhost:5281
dotnet run --project src/ParksolOccupancy.Api --launch-profile http

# 2. Frontend - http://localhost:5173
cd frontend
copy .env.example .env.local   # set ADMIN_API_KEY to the same value, and VITE_PARKING_PROJECT_CODE
npm install
npm run dev
```

`npm run build` type-checks and produces `dist/`.

## Configuration (`frontend/.env.local`, git-ignored)

| Variable | Visible to browser? | Purpose |
| --- | --- | --- |
| `VITE_PARKING_PROJECT_CODE` | yes (non-secret) | Project the dashboard monitors. See below. |
| `VITE_POLL_INTERVAL_MS` | yes (non-secret) | How often the page re-reads the backend. Default `5000`. |
| `API_PROXY_TARGET` | no | Backend URL the dev server proxies `/api` to. |
| `ADMIN_API_KEY` | **no** | Admin key added to state-changing calls by the dev proxy. |
| `ADMIN_API_KEY_HEADER` | no | Header name (default `X-Admin-Api-Key`). |

`VITE_*` values are compiled into the bundle, so changing them requires a rebuild.

## Which project is shown

The dashboard shows exactly one project, and every figure (KPIs, floors, special statuses, pending
count) comes from that project's own detail endpoint - never from system-wide totals.

* `VITE_PARKING_PROJECT_CODE` set → that project (code match is case-insensitive). If no active project
  has that code, a "project not found" state lists the available codes; no figures are shown.
* Not set and exactly one active project → that project.
* Not set and several active projects → a "configuration required" state; no figures are shown.
* No project → the dashboard points to Settings, where the project can be created
  (prefilled with the configured code).

Settings follows the same rule. SpaceGroups mapped to floors of a *different* project are shown
read-only with a label; they never affect this dashboard.

## How admin operations are protected (the key never reaches the browser)

* All browser code calls plain `/api/...` URLs and never sees or sends the admin key.
* Read endpoints (`GET`) for dashboard and mapping data are public in the backend, so the dashboard
  works without any key. **Exceptions:** `/api/parksol-diagnostics/*` (each call goes straight to the
  Parksol server) and `/api/spacegroups/{id}/raw` (raw Parksol payloads) require the admin key. The UI
  uses neither.
* Write endpoints (`POST/PUT/PATCH/DELETE`: Settings changes and "Sync now") require the backend's
  `X-Admin-Api-Key` header. In development the Vite dev server (a Node process) adds it from
  `ADMIN_API_KEY`. That variable has no `VITE_` prefix, so Vite never bundles it. Any key sent by a
  browser is stripped.
* If no key is configured, writes are rejected by the backend (401 / 503) and Settings shows a
  clear "not authorized" message; the Dashboard is unaffected.
* The dev proxy adds the key for **anyone** who can reach the dev server. Use it on your own machine
  only: never run `vite --host`, `vite preview`, or expose port 5173 while `ADMIN_API_KEY` is set.

## Production requirements (not provided by this repository)

The backend has no user accounts; the admin key is a shared service secret. Production therefore
needs a reverse proxy (IIS + ARR, nginx, ...) in front of both `dist/` and the API that:

1. Serves `dist/` and forwards the read-only `GET` endpoints the UI uses (`/api/dashboard/*`,
   `GET /api/projects`, `GET /api/spacegroups`) anonymously, or behind the hospital SSO if the
   dashboard itself is restricted.
2. **Authenticates the operator first** (Windows Integrated Auth / SSO / client certificates) for
   every non-GET `/api/*` request, `/api/parksol-diagnostics/*` and `/api/spacegroups/{id}/raw`, and only then adds
   `X-Admin-Api-Key` to the forwarded request. Unauthenticated write requests must be rejected at
   the proxy, and any client-supplied `X-Admin-Api-Key` header must be removed.
3. Keeps the key in the proxy's secret store / environment, and in the API's configuration via
   environment variables or a secret store (never `appsettings*.json` in source control).
4. Uses HTTPS.

Sketch (nginx; `auth_request` delegates to your SSO / identity gateway):

```nginx
location /api/ {
    proxy_set_header X-Admin-Api-Key "";          # never trust the browser
    if ($request_method !~ ^(GET|HEAD|OPTIONS)$) { rewrite ^ /__admin$uri last; }
    proxy_pass http://api_backend;
}
location /api/parksol-diagnostics/ { rewrite ^ /__admin$uri last; }
location ~ ^/api/spacegroups/\d+/raw$ { rewrite ^ /__admin$uri last; }
location /__admin/ {
    internal;
    auth_request /__sso_check;                    # 401/403 unless the operator is signed in
    rewrite ^/__admin(/.*)$ $1 break;
    proxy_set_header X-Admin-Api-Key $admin_api_key;  # from a secret include, not this file
    proxy_pass http://api_backend;
}
```

The Settings page itself is static and safe to load anonymously - without the proxy injecting the
key, every change it tries is rejected by the backend.

## Data refresh and freshness

* Dashboard: `GET /api/dashboard/overview` and `GET /api/dashboard/projects/{id}` every 5 s
  (TanStack Query de-duplicates requests; polling pauses while the tab is hidden).
  `GET /api/spacegroups` every 15 s (used only for the confirmed-overlap check).
* The browser only re-reads the backend. Figures change when the backend syncs with Parksol (every
  `Parksol:SyncIntervalSeconds`, 30 s by default), so the UI says "last successful sync", never
  "real-time".
* The header shows the **backend's** last successful sync time. It turns "stale" when that sync is
  older than 3 sync intervals (min 30 s), or when the browser cannot reach the server. The last
  successful data stays on screen, clearly flagged.
* A sync that fails for only some SpaceGroups still counts as successful in the backend; those
  groups keep their previous reading. The dashboard detects this (confirmed group not refreshed by
  the latest sync) and shows a "not updated in the latest sync" warning on the group and above the KPIs.
* Settings data refreshes every 15 s and after every change.

## Calculation rules (from the backend, unchanged)

* Only **Confirmed** mappings on **active** floors are counted, each SpaceGroup once.
* Occupied = Parksol `occupiedCount`; Available = `freeCount`.
* Reserved, failed, potentially failed, closed, sleeping and buffer are reported separately and are
  never added to Occupied or Available (unless the backend's reserved-space policy says otherwise,
  in which case the dashboard states it).
* Pending, excluded and unmapped SpaceGroups are not counted; the dashboard says how many exist.
* Overlap between SpaceGroups is checked by the backend when a mapping is confirmed. If two confirmed
  groups of the project later share sensors, the dashboard shows a double-counting warning.
