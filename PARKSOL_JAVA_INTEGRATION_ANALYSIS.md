# Parksol Java Files: Integration Analysis

**Project:** ANB Parking Occupancy Dashboard
**Date:** 2026-11-29
**Method:** static inspection only: file inventory, JAR directory listings, manifests, bundled XML and properties files, and UI text resources. No class was decompiled, nothing was executed, no network connection was made, and no credentials were used.

## Conclusion

> **INTEGRATION BLOCKED: vendor licence activation required.**

The copied files contain **no supported, read-only integration interface that works under the current licence**. The documented way to integrate is the External REST API, which ANB's licence disables. The only other supported option found, a Scenario "REST call" that pushes data out of Parksol, is also a licensed module and needs vendor configuration; its payload is undocumented. The only interface that would work today is the desktop client's internal SOAP API, and it is ruled out (see section 4.2).

---

## 1. Extracted files inventory

Location: `aipas_ui/`. Only the **desktop management client** was copied, which is the `aipas_ui.zip` package the Parksol web server offers. **The server application (`/opt/aipas/lib/aipas.jar`) and its configuration are not in the workspace.** Every finding below therefore comes from the client side.

| File | Type | Notes |
|---|---|---|
| `aipas_ui/lib/aipas_ui.jar` | Parksol client, v8.0.2, 7.4 MB, 3,565 entries | Main class `com.slabs.aipas.AIPAS`; vendor Singletonas UAB; built 2026-10-28 with JDK 21; **code-signed** (Sectigo, per-entry SHA-256 digests) |
| `aipas_ui/lib/aipas_common-8.0.2.jar` | Parksol shared library | 9 classes: `common/entity`, `common/util`, `common/xml` |
| `aipas_ui/lib/*.jar` (49 files) | Third-party libraries | JAX-WS/SOAP (`jaxws-rt`, `saaj-impl`, `jakarta.xml.ws-api`), JAXB, Jackson, Log4j 2.24, JasperReports 6.21.3, OpenPDF, JFreeChart, JHotDraw, Apache Commons, Jakarta Mail, jsoup. **No JDBC or PostgreSQL driver** |
| `aipas_ui/parksol.sh`, `parksol.bat` | Launch scripts | Accept `PARKSOL_OPTS`, documented example `wsServer=http://localhost:8080/ws?wsdl dataDir=.` |
| `aipas_ui/README.txt` | Launch instructions | No integration information |

Notable resources inside `aipas_ui.jar`:

| Resource | Content |
|---|---|
| `AipasConfig.xml` | Client settings, including the path and password of a bundled keystore (**the password is hard-coded; see section 7**) |
| `resources/ssl/client.jks` | Java keystore for the client's TLS connection to the web service. **Not opened** (credential material) |
| `JNLP-INF/APPLICATION_TEMPLATE.JNLP` | Java Web Start launcher, `all-permissions` |
| `resources/reports/**.jrxml` / `.jasper` | 20 JasperReports templates: occupancy, failures, circulation, parking, visitor, LPN events, average parking time |
| `resources/res_*.properties` | UI text in 7 languages; the source of the licence and REST evidence below |
| `resources/version.properties` | Parksol 8.0.2, build 2026-10-28 |
| `log4j2.xml` | Client logging to `AIPAS.log` |

The installed client is **8.0.2**; the REST documentation we have is titled "v6.8.3, API Version 1.0.0". Whether that documentation matches the server version is **UNKNOWN**.

## 2. Architecture discovered

```
Parksol Desktop UI (aipas_ui.jar, Java Swing)
        │  SOAP (JAX-WS) over HTTPS, endpoint wsServer=…/ws?wsdl
        ▼
AIPAS server (aipas.jar, Jetty 11, port 8080)  ── not in workspace
   ├── /ws         internal SOAP web services (used by the desktop UI)
   ├── /rest/ext   External REST API (licensed; disabled at ANB)
   └── PostgreSQL 17 (localhost only)
        │
        ▼
ZC controllers ── RS-485 ── UFO sensors
```

- The client is a **thick SOAP client**: 13 generated web-service proxies (`com.slabs.aipas.ws.*WebService` / `*WebServiceService`) and their request and response classes (`com.slabs.aipas.ws.generated.<service>`).
- Package groups: `gui` (Swing UI, about 1,600 classes), `ws` (SOAP proxies, entities and enums, about 1,000 classes), `data` (client-side models and filters), `reports/data` (report data models), `utils`.
- No WebSocket, message queue, MQTT client, JDBC or embedded HTTP server was found in the client. MQTT appears only as a device configuration label, for MQTT sensor concentrators.

## 3. Relevant classes and operations (names only)

The SOAP operation names below come from the generated request/response class pairs in `com/slabs/aipas/ws/generated/<service>/`. Their parameters and behaviour are **undocumented**. This client uses 333 operations in total.

| Service class | Read operations relevant to occupancy | Write or control operations (examples) |
|---|---|---|
| `ConcentratorWebService` (99 ops) | `GetSystemConcentrators`, `GetSystemConcentrator`, `GetSystemConcentratorStates`, `GetSystemSensorDetectors`, `GetSystemSensorDetectorStates`, `GetSystemSensorStates`, `GetSystemIndicatorStates` | `RebootConcentrator`, `SetConcentratorIp`, `SetConcentratorServiceMode`, `SetConcentratorSensorsFailed`, `SetConcentratorSensorsReserved`, `SetConcentratorSensorsClosed`, `SetConcentratorSensorsSleeping`, `SetConcentratorSensorsEnabled`, `DeleteSystemSensors`, `CalibrateConcentratorSensors` (66 write ops) |
| `SpaceGroupWebService` (17) | `GetSystemSpaceGroups`, `GetSystemSpaceGroup`, `GetParkingSpaceGroupInfo`, `GetSystemSpaceGroupsForElements`, `GetSystemSpaceGroupListForDisplays` | `StoreSystemSpaceGroup`, `DeleteSystemSpaceGroup`, `SetLoopParkingSpacesGroupFreeCount` |
| `ZoneWebService` (30) | `GetZones`, `GetZone`, `GetZoneSensorDetectors`, `GetZoneParkingSpaceStatistic`, `GetGroupIdsForZone`, `GetAreaMaps`, `GetAreaMapStates` | `StoreZone`, `DeleteZone`, `StoreAreaMap` |
| `DisplayWebService` (42) | `GetSystemInfoDisplays`, `GetInfoDisplayStates`, `GetSystemInfoDisplaySpaceGroups` | `RebootInfoDisplay`, `SetDisplayIp`, `ShowVmsDisplayMessage` |
| `ReportWebService` (7) | `GetReports`, `GetReport` | `StoreReport`, `DeleteReport` |
| `ScenarioWebService` (42) | `GetScenarios`, `GetRestCalls` | `StoreScenario`, `ExecuteRestCalls`, `StoreReservation` |
| `BaseWebService` (30) | `CheckLogin`, `GetServerState`, `GetLicenseParams`, `GetSystemSettings` | `StoreSystemSetting`, `ExportSystemData`, `ImportSystemData`, `ExecuteSystemMaintenance`, `StoreOperator` |
| `EventWebService` (11) | `GetEvents`, `GetActiveEventsForElement` | — |

These names suggest that **zones** (`GetZoneParkingSpaceStatistic`, `GetZoneSensorDetectors`) are where floor-level data lives inside Parksol, matching the "Zones and maps" section of the UI. This is an inference from names only.

## 4. Integration interfaces found

### 4.1 External REST API (`/rest/ext`): documented and supported, **blocked by the licence**

| Question | Answer |
|---|---|
| Location | Server-side (not in workspace); documented in `backend/Parksol API v6.8.3.html` |
| Data | Concentrators (ID, IP, status), sensors (occupied, reserved, failed, closed, sleeping, enabled, active), SpaceGroup counts |
| Read-only? | Mostly GET. The documented reservation PUT/DELETE must not be used |
| Authentication | HTTP Basic (the only scheme in the documentation). The UI text `edit_user_dlg.msg.ext_cred = "External REST API credentials:"` shows the credentials are **set per Parksol user** |
| Supported? | **Yes**: the vendor documents it as the External REST API |
| Depends on licence? | **Yes.** The UI text `license.restapi.disabled = "REST API service is disabled with this license."` is exactly what ANB's server returned |
| Runs inside Parksol's JVM? | No; a normal HTTPS client |
| Usable from ASP.NET Core? | **Yes**: our existing `HttpParksolApiClient` already implements this |
| Risk | Low once enabled with a read-only user |

### 4.2 Internal SOAP web services (`/ws`): **internal implementation detail, not supported for third parties**

| Question | Answer |
|---|---|
| Location | `com.slabs.aipas.ws.*WebService` in `aipas_ui.jar`; endpoint `wsServer=…/ws?wsdl` (launch scripts) |
| Data | Everything the desktop UI shows: concentrators, sensors and their states, SpaceGroups, zones, displays |
| Read-only? | **No.** 333 operations, most of them writes or hardware control (reboot, IP change, mark sensors failed or reserved, data import, maintenance) |
| Authentication | Parksol operator login (`CheckLogin`) plus a client keystore whose password is hard-coded in `AipasConfig.xml`. The exact scheme is UNKNOWN |
| Supported? | **No.** Not documented for integrators; it is the private protocol between the vendor's client and server |
| Depends on the REST licence? | Apparently not, but using it to get the data the REST licence covers would **sidestep the licence restriction**, which this project must not do |
| Runs inside Parksol's JVM? | No, but a client would need code generated from the private WSDL and a full-privilege operator account |
| Usable from ASP.NET Core? | Technically yes (SOAP), but **not permitted** |
| Risk | High: undocumented and can change without notice; an account able to reboot or reconfigure hardware; possible load on the server; probably breaches the licence and support terms |

**Verdict: technically possible but unsupported, and excluded.** It could be reconsidered only if Parksol states in writing that it is an approved integration interface with a restricted read-only account.

### 4.3 Scenario "REST call" action (outbound push): **supported product feature, needs vendor configuration and licence checks**

| Question | Answer |
|---|---|
| Evidence | UI text `btn.rest.tip = "Send rest request to selected Url"`, `dlg.restCallEntries`, fields `restCall.url / method / data / responseCodes / lastResponseCode`; SOAP operations `GetRestCalls` and `ExecuteRestCalls` in `ScenarioWebService` |
| Data | **UNKNOWN.** Whether the request body can carry occupancy counts per SpaceGroup or zone, and how often it can fire, is not documented |
| Direction | Parksol → our backend (we would expose an authenticated receiving endpoint) |
| Read-only toward Parksol? | Yes from our side; Parksol pushes and we never call it |
| Supported? | It is a visible feature of the vendor's UI, but not documented for this use. Configuring it means **creating a scenario on the production Parksol server**, which is vendor or ANB work, not ours |
| Depends on licence? | **Yes: the Scenario module.** UI text: "Scenarios module is disabled with this license." Whether ANB's licence includes it is UNKNOWN |
| Risk | Medium: driven by events rather than full snapshots, so totals can drift if a push is missed; the payload format is unknown; it needs a reachable, authenticated endpoint on our server |

### 4.4 Reports and export (JasperReports): **supported, but manual and not live**

| Question | Answer |
|---|---|
| Evidence | `resources/reports/occupancy/*`, `failures/*`, `ReportWebService`; UI text "Report is exported to file {0}", "Reports are exported to directory {0}" |
| Data | Historical and summary occupancy, failures, parking time |
| Supported? | Yes, as an operator feature in the desktop UI |
| Depends on licence? | **Yes: the Reports module** ("Reports module is disabled with this license.") |
| Suitable for the dashboard? | **No.** It's manual, for history only, and not near-real-time. It could serve for one-off validation |

### 4.5 Database interface: **none found**

The client has no JDBC driver or database configuration; all data goes through `/ws`. PostgreSQL listens only on localhost on the server. **No documented read-only database view or reporting interface exists** in the inspected files. Direct database access remains unapproved.

### 4.6 Other interfaces

No WebSocket, message queue or event-streaming interface was found. Port 8999 on the server remains **UNKNOWN**; nothing in the client configuration refers to it.

## 5. Is integration possible with the current licence?

**No supported method.**

| Option | Status now |
|---|---|
| External REST API | Disabled by the licence (confirmed by the server response and the vendor's UI text) |
| Internal SOAP `/ws` | Works only by sidestepping the licence through a private protocol; **excluded** |
| Scenario REST push | Depends on the Scenario module (UNKNOWN for ANB) and vendor configuration; payload UNKNOWN |
| Report export | Depends on the Reports module; manual; not live |
| Database | No documented interface |

ANB can check, read-only and without changing anything, which modules are enabled: the client's licence information shows "Licensed for", "Concentrators limit", "Scenario module", "Reports module" and "REST API service" (UI keys `license.*`). The licence can't be the basic one, which allows only one concentrator, because 23 ZCs are running.

## 6. Supported alternatives to the External REST API

| | Option | Feasible? | What's needed |
|---|---|---|---|
| **A** | Enable the External REST API licence | **Recommended.** Our client already implements it | Vendor licence activation; a read-only Parksol user with "External REST API credentials"; confirmed base URL and certificate |
| **B** | Another supported read-only interface | **None found.** `/ws` is internal and full-control | Only if Parksol officially approves and documents a restricted read-only use |
| **C** | Supported reporting or export | Partial: Scenario REST push (near-live, needs the Scenario module and vendor-built scenario); report export (manual, not live) | Vendor confirmation of the modules, payload templates (can they include SpaceGroup or zone free/occupied/failed counts?), and how often it fires |
| **D** | Documented read-only database interface | **None exists** | Would need vendor-provided views and a read-only role; PostgreSQL is localhost-only, so it would also require a server change by the vendor |

## 7. Security and production risks

1. **Hard-coded keystore password in the vendor client.** `AipasConfig.xml` inside the signed `aipas_ui.jar`, which the Parksol web server distributes, contains the keystore password in plain text (the value is deliberately left out of this report). Anyone who can download the client can read it. **Report this to Parksol.** It also reached a local command output during this analysis; nothing was sent outside the machine.
2. **The internal SOAP API allows hardware control** (reboot, IP change, sensor state overrides, data import). Any integration through it would need an account that is far too powerful. Never use it.
3. **The vendor client runs with `all-permissions`** (JNLP) and the server JVM runs as root (observed earlier). These are ANB security observations, outside our scope.
4. **Version mismatch risk.** The client is 8.0.2 and our REST documentation is labelled 6.8.3 / 1.0.0. Fields and endpoints must be confirmed against the installed server.
5. **The ZC API key** (from the ZC configuration page) has no link to External REST API authentication in any inspected file. REST credentials are per-user Basic credentials. Don't use the key; any rotation should be done by the vendor or engineer, because it may protect ZC-to-server communication.
6. **The copied binaries are signed vendor property.** Keep them out of source control (the workspace is not a git repository yet; add `aipas_ui/` to `.gitignore` before creating one), and don't redistribute them.

## 8. Recommendation

1. **Proceed with Option A.** Ask Parksol through ANB to:
   - enable the "REST API service" licence module on the production server, and state whether a restart or downtime is involved
   - create a dedicated **read-only** Parksol user with "External REST API credentials", with no operator or administrator rights
   - confirm the base URL (`https://172.16.6.100:8080/rest/ext`?), provide the TLS certificate or its CA, and confirm that the REST endpoints and fields in documentation 6.8.3 / 1.0.0 match server 8.0.2 (or send the current documentation)
   - send real example responses for concentrators, sensors and SpaceGroup status
2. **Ask, as a parallel fallback (Option C):** does ANB's licence include the Scenario module? Can a vendor-configured scenario push SpaceGroup or zone occupancy counts (free, occupied, failed) to an HTTPS endpoint, in what format, and how often?
3. **Ask about zones:** is per-zone (floor) occupancy data available in the External REST API? The internal names `GetZoneParkingSpaceStatistic` and `GetZoneSensorDetectors` suggest zones are Parksol's floor model, but the REST documentation has no zone endpoint.
4. **Report** the hard-coded keystore password in `aipas_ui.jar` to Parksol.
5. **Do not** use the internal `/ws` SOAP interface, the client keystore, the ZC API key, or PostgreSQL without explicit written vendor approval.
6. **Keep developing our application meanwhile** (TLS trust configuration, separate reporting of licence-disabled errors, concentrator read endpoints, composite sensor key, ZC-to-floor validation), using mock data shaped like the documented REST schemas, so integration can start as soon as the licence is active.

## Not inspected, or not determinable from these files

- The server application `aipas.jar`, server configuration, licence file, and the `/rest/ext` implementation: not copied, and the licence file must not be inspected or altered.
- Exact SOAP message formats and parameters: they would require the private WSDL or decompilation; deliberately not done.
- The keystore contents (`client.jks`): not opened.
- What service listens on port 8999.
