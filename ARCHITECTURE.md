# Findiger Architecture

This document has two halves: **what exists today** (sections 1-7, derived from reading the code, not from intent) and **where it is going** (sections 8-10). Statements marked _(inferred)_ are not verifiable from the repo. Unresolved decisions are collected in [OPEN_QUESTIONS.md](OPEN_QUESTIONS.md).

## 1. System overview

```mermaid
flowchart LR
    B["Beacon<br/>(iBeacon advert)"] -. BLE .-> S1["Station"]
    B -. BLE .-> S2["Station"]
    B -. BLE .-> S3["Station"]
    S1 & S2 & S3 -- "MQTT station/&lt;mac&gt;/e<br/>(WiFi, TCP 1883)" --> BE

    subgraph BE["Backend (single ASP.NET Core process)"]
        direction TB
        MQ["MQTTnet hosted broker<br/>:1883 TCP, /api/mqtt WS"]
        MC["MqttController"]
        FP["Floorplan<br/>(scan history + probe)"]
        NL["NLateration"]
        AU["Auth API<br/>Identity + JWT"]
        MQ --> MC --> FP --> NL
        MC -- "1 Hz tracking/floorplan" --> MQ
    end

    AU --- DB[("Postgres<br/>(Identity tables only)")]
    BE -- "MQTT over WebSocket" --> FE["Browser<br/>SvelteKit + OpenLayers"]
    FE -- "POST /api/authenticate/login" --> AU
```

Everything is one deployable backend process plus Postgres. There is **no persistence of tracking data**; positions exist only in memory for the 5 s window.

## 2. Components

### 2.1 Beacon (`beacon_esp`)

Adapted example code (circuitdigest iBeacon). Advertises a fake-Apple iBeacon frame (manufacturer ID `0x4C00`, one hard-coded UUID, major 1, minor 2) forever; deep sleep is commented out. Beacons are therefore distinguished **only by BLE MAC address**. Test/demo code, not a product beacon.

### 2.2 Station (`station_esp`)

ESP32, Arduino framework, PlatformIO. Libraries: PubSubClient, ArduinoJson 6, CommandParser.

Main loop (`main.cpp`), blocking and single-threaded:

```
loop():  log_wifi → connect_mqtt (blocking reconnect attempt) → ble_scan (1 s) → events_loop (publish) → settings_loop (serial)
```

- **Scan:** passive (`setActiveScan(false)`), 1 s per iteration, callback inserts `(mac, rssi)` into a `multimap` for **every** advertiser seen, no filtering by payload, UUID or whitelist. `BLEDevice::init` is re-run every iteration.
- **Publish:** one message per iteration to `station/<own-mac-without-colons>/e` (MQTT client id = username = station MAC; password from settings). If the broker is not connected the batch is dropped, there is no buffering. Max payload 2048 bytes; larger batches are dropped with a serial error.
- **Configuration:** persisted in NVS (`Preferences`, namespace `station`). Line-based serial console (`read`, `write`, `write_int`, `reboot`, `reset`) at 115200 baud. Keys: `WIFI_SSID`, `WIFI_PASSWORD`, `MQTT_SERVER`, `MQTT_PORT` (int, default 1883), `MQTT_PASSWORD`, `MQTT_META`.
- **Position is configuration, not measurement:** `MQTT_META` holds `[x, y]` in **EPSG:3857 (Web Mercator metres)** as written by hand/`config.sh` from `metas/8r`; the station echoes it in every message. Stations have no GPS, no clock, no health report.
- **Provisioning:** `config.sh <n>` drives the serial console through `tio`: `reset`, network lines, line *n* of the meta file, `reboot`. Network credentials live in git-ignored files under `networks/`.

Wire format of one station message:

```jsonc
// topic: station/<stationMac>/e
{
  "s": "<stationMac>",
  "m": [1215616, 6428334],              // station position, EPSG:3857 metres [x, y]
  "e": {                                // everything heard in this scan window
    "<advertiserMac>": { "r": [-71, -69, -72] }   // RSSI samples (dBm)
  }
}
```

### 2.3 Backend (`backend`)

.NET 8 `Host` + `Startup` class. Kestrel listens on **:1883** (raw MQTT) and **:5000** (HTTP, MQTT-over-WebSocket at `/api/mqtt`, static files from `wwwroot`).

| Piece | Responsibility |
|---|---|
| `Program.cs` | Hosting, DI wiring, runs startup tasks (admin seeding). |
| `MqttController` | Attaches to the embedded MQTTnet server. Accepts **every** connection (`ValidateConnection` only logs). On publish to any topic starting with `station/` it deserialises `StationEvent` and feeds `Floorplan.AddScans`. Runs a 1 s timer that calls `Floorplan.Probe` and injects the result as retained-less message on `tracking/floorplan`. Optionally injects simulator traffic. |
| `Floorplan` (name is historical: this is the **tracker**, not a floor plan) | In-memory `ConcurrentDictionary<EmitterId, List<EmitterScan>>`. `AddScans` converts the station position into a local Cartesian frame and stores one `EmitterScan` per advertiser with the **mean** RSSI of the batch. `Probe` drops scans older than 5 s, removes advertisers with none left (reported as `LostEmitters`), and runs `NLateration` per advertiser. |
| `EmitterScan.Distance` | Log-distance path loss: `d = 10^((-50 - rssi) / (10 * 2.4))`. Calibration constants (`MeasuredPower = -50 dBm`, `n = 2.4`) are global and hard-coded. |
| `NLateration` | Gradient descent on `Σ(‖p - sᵢ‖ - dᵢ)²`, start at centroid of stations, step 0.1, max 1000 iterations, tolerance 1e-3. One sample returns the station position; zero samples throw. |
| `CoordinateConverter2` / `DynamicCartesianSpace` | Local tangent-plane approximation. Origin = min(lat), min(lon) over all stations seen so far; recomputed whenever a new station appears. |
| `Simulator` | `FINDIGER_SimulatorEnabled=true`: 4 virtual stations in a square, 6 virtual beacons (one orbiting), RSSI from `BleMath`. Published on `station/<id>`. |
| `Config` | Env-var config, `FINDIGER_<KeyTypeName>`; currently one key. |
| `Auth/ConfigureAuth.cs` | ASP.NET Identity on Postgres, JWT bearer auth, `POST /api/authenticate/{login,register,register-admin}`, `SeedUserTask` creates role `Admin` and user `admin`. |
| `Migrations/` | One EF migration: stock Identity tables. **No domain tables.** |

Tracking pipeline timing: station scan ≈ 1 s → backend window 5 s → probe 1 Hz. Expect roughly 3-6 s of latency and heavy smoothing by construction.

Output format on `tracking/floorplan` (PascalCase, default Newtonsoft):

```jsonc
{
  "TimeStamp": "2026-10-31T12:00:00+00:00",
  "LostEmitters":    [ { "Id": "aabbccddeeff" } ],
  "TrackedEmitters": [ { "Beacon": { "Id": "aabbccddeeff" }, "Coordinate": { "X": 1215596.0, "Y": 6428273.0 } } ]
}
```

### 2.4 Frontend (`frontend_svelte`)

SvelteKit 1 + Svelte 4 + Vite 4, OpenLayers 7, mqtt.js 4. Very small.

- `+page.svelte`: shows `TrackingMap` if `userStore` holds a login, else `LoginComponent`.
- `hooks/auth.ts`: login via `POST /api/authenticate/login`; the whole `{token, expiration}` is stored in `localStorage`. **The token is never sent on any request** and expiry is never checked.
- `MqttConnection.svelte`: connects to `ws(s)://<origin>/api/mqtt`, subscribes to `tracking/floorplan`, **without authentication**.
- `TrackingMap.svelte`: keeps one OpenLayers `Feature` per beacon id, updated/removed from the message. Map centre, zoom (19) and rotation are hard-coded to the original test site.
- `Map.svelte`: OSM tile layer plus a "draw point" tool that logs coordinates to the console. This is the authoring tool used to produce `station_esp/metas/8r` by hand.

### 2.5 Broker and deployment

- `broker/` contains a standalone Mosquitto config (`:1883`, WebSockets `:9001`, anonymous). The backend now embeds its own broker on the same port, so this is an older or alternative setup.
- `deploy/dev/docker-compose.yml` runs Postgres 15 with default credentials. There is no production deployment, TLS, container image, or CI.

## 3. Coordinate systems

Three systems are in play; the code does not always keep them apart.

| System | Where | Unit |
|---|---|---|
| EPSG:3857 (Web Mercator) | station `MQTT_META`, `TrackedEmitters` output, OpenLayers default view | metres (but Mercator-scaled: ~1.57 m of map per real metre at 50° N) |
| "Geo" (`Vec2<Geo>`, lon/lat) | `CoordinateConverter2` expects degrees | degrees |
| Local Cartesian (`Vec2<Cartesian>`) | trilateration | metres |

Real data enters as EPSG:3857 but is typed and converted as lon/lat degrees. The converter's own unit test uses degrees, the real pipeline uses Mercator metres. See §7.

## 4. Data flow and timing

```mermaid
sequenceDiagram
    participant St as Station
    participant Br as MQTT broker (backend)
    participant Fp as Floorplan
    participant Ui as Browser
    loop every ~1 s per station
        St->>Br: station/<mac>/e {s, m, e{mac: r[]}}
        Br->>Fp: AddScans (mean RSSI per advertiser, server timestamp)
    end
    loop every 1 s
        Fp->>Fp: Probe: drop >5 s, NLateration per advertiser
        Fp->>Br: tracking/floorplan {TrackedEmitters, LostEmitters}
        Br->>Ui: (WebSocket) same message
    end
```

Timestamps are taken on receipt in the backend; stations have no time source.

## 5. Security model (as implemented)

- MQTT: anonymous, no ACLs, no TLS. Any client can publish fake `station/*` data or `tracking/floorplan`, and anyone can subscribe to all positions.
- HTTP: JWT is issued but **no endpoint requires it**. `register` and `register-admin` are open (`register-admin` creates an Admin without authentication).
- Secrets: JWT secret in `appsettings.json`, admin password in source and in the README, Postgres default credentials.

Acceptable for a lab skeleton, not acceptable for any deployment with real participants. The full threat model for the festival use case is in [SECURITY.md](SECURITY.md).

## 6. Build, test, run

- Backend: `dotnet run --project backend`. NUnit tests (`NLateration`, `CoordinateConverter`) live inside the web project and compile into the app; `GenerateProgramFile=false` is set because of that. No test runner project.
- Frontend: Vitest / Playwright scaffolding exists, essentially no tests.
- Firmware: `pio run -d station_esp`. Hardware-in-the-loop only.
- No CI.

## 7. Known issues and technical debt

Observed while reading the code, ordered roughly by impact on the roadmap.

**Correctness**
1. **Mercator vs degrees:** `CoordinateConverter2` treats EPSG:3857 metres as lon/lat degrees. Distances therefore come out wrong by construction; only the simulator (which feeds the same wrong assumption consistently) looks plausible.
2. **Moving origin:** `DynamicCartesianSpace` recomputes the origin whenever a new station appears, but scans already stored keep their old Cartesian positions.
3. **Weighting by message count:** each station message becomes one `EmitterScan`, so a station that reports more often dominates the optimisation. No per-station deduplication within the window.
4. **Thread safety:** `Floorplan` stores `List<>` values inside a `ConcurrentDictionary`; MQTT publish callbacks and the timer mutate them concurrently. `Probe` also replaces `_scanHistory` wholesale.
5. **Under-determined fits:** two stations give two mirror solutions, one station returns the station's own position; there is no confidence/uncertainty output. The unit tests only cover noise-free geometry.
6. **Distance model:** one global path-loss model; no per-beacon TX power calibration, no per-station RSSI offset, no filtering (Kalman/median), no outlier rejection. Indoors with n=2.4 expect metre-scale error at best.
7. **Simulator topic mismatch:** simulator publishes `station/<id>`, real stations publish `station/<mac>/e`. Both match the `station/` prefix check, which is also the reason a non-station message under that prefix would crash JSON parsing.

**Firmware**
8. BLE init + 1 s blocking scan in the main loop; WiFi/MQTT reconnect is also blocking. Batches are dropped when disconnected.
9. Every advertiser is reported with no filter or cap. In crowded places the 2048-byte payload limit will drop whole batches (≈ 40 devices × ~45 bytes).
10. `write_int`/`write` type-check errors do not abort the write; `settings_write_command` is a leftover debug stub.

**Security** (see §5): open MQTT, open admin registration, committed secrets, unused JWT, JWT issuer/audience config keys in code do not match `appsettings.json`.

**Operations/Hygiene**: `Floorplan` naming collides with the planned floorplan feature; connection string is called `SqlServerDbCon` but is Postgres; `.idea/` and `*.user` files are committed; dependencies outdated (SvelteKit 1, EF 8.0.15, NLog, etc.).

## 8. Target architecture

Goal: grow the skeleton into a multi-site platform without rewriting the core data flow. The existing station → MQTT → tracker → map flow stays; what changes is that it becomes **site-scoped, persisted, authenticated and observable**.

### 8.1 Domain model (new)

```mermaid
erDiagram
    SITE ||--o{ FLOORPLAN : has
    SITE ||--o{ STATION : hosts
    SITE ||--o{ PARTICIPANT : admits
    SITE ||--o{ JOIN_CODE : issues
    FLOORPLAN ||--o{ STATION : "places"
    STATION ||--o{ STATION_HEALTH : reports
    PARTICIPANT ||--o{ TAG : carries
    PARTICIPANT }o--|| ANONYMITY_LEVEL : "chose"
    STATION ||--o{ OBSERVATION : produces
    TAG ||--o{ OBSERVATION : "matched by"

    SITE { uuid id string name geometry bounds }
    FLOORPLAN { uuid id image_ref georef_transform float rotation int z_order }
    STATION { uuid id string device_id geometry position uuid floorplan_id string hw_rev string fw_version }
    PARTICIPANT { uuid id string alias string icon string anonymity_level datetime expires_at }
    TAG { string identifier string kind }
    OBSERVATION { datetime t string hashed_mac float rssi }
```

Only identities and configuration are persisted long-term. Raw observations are short-lived (see §8.5).

### 8.2 Floorplans in the browser

- Floorplan = image (PNG/JPG/SVG) + a **georeferencing transform**. Simplest robust authoring: user drops the image, drags it with OpenLayers `ol/source/ImageStatic` + `Translate`/`Modify` (scale, rotate), or sets 2-3 anchor points that map image pixels to map points and the transform is solved from them.
- Stored as image blob (object storage or Postgres `bytea`) plus transform JSON per site; delivered to the map as an additional layer.
- Frontend work: editor mode on `Map.svelte` (the draw tool there is already a seed for placing stations). Backend work: `Site`/`Floorplan` CRUD and asset upload.
- Indoor positions then refer to floorplan-local metres via the transform, which also resolves the Mercator-vs-degrees problem (§7.1) by making the local metric frame explicit per site.

### 8.3 Fleet management

- **Placement:** stations are placed on the map in the browser (replacing `metas/8r` + `config.sh`). The backend owns `position`; stations learn it via a retained config topic (`station/<id>/config`) instead of NVS, or keep NVS as fallback.
- **Identity and auth:** per-device credentials (MQTT username/password or client certificate) provisioned once; broker validates and enforces ACLs (station may only publish under `station/<own id>/#`).
- **Health:** new topic `station/<id>/health` (uptime, fw version, hw revision, free heap, WiFi RSSI, scan count, dropped batches, queue depth) plus MQTT Last Will on `station/<id>/status`. Backend derives `online | degraded | offline` and exposes it on the map and a fleet table.
- **Passive health from data:** a station that reports nothing for N seconds, or whose RSSI to reference beacons drifts, is flagged. Fixed "reference beacons" per site give a calibration and verification signal.
- **Firmware updates:** out of scope initially; keep a `fw_version`/`board` field so OTA (ESP32 native) can be added later.

### 8.4 Zero-signup participation

Flow:

```mermaid
sequenceDiagram
    participant P as Participant phone
    participant W as Web app (public)
    participant B as Backend
    P->>W: Scan QR code on the beacon → /join?c=<claimCode>
    W->>P: Alias + icon picker, anonymity choice
    P->>B: POST /api/join {claimCode, alias, icon, level}
    B->>P: Participant token (opaque, short-lived)
    P->>W: Shows own marker / opt-in features
    Note over P,B: The beacon's MAC is now linked to the pseudonym; stations already hear it
```

**Decided:** a participant carries a **physical beacon** (hand-out or own). A regular website links the beacon to a pseudonymous identity; **no app** for now. The beacon carries a **QR code** that opens the join page. Consequences:

- The beacon's MAC is the tracking identity (§8.7); the join page only maintains the mapping `MAC → participant (alias, icon, level)`.
- **The QR code must not simply encode the MAC.** The MAC is broadcast over the air, so anyone nearby could "claim" a stranger's beacon. Use a separate random **claim code** printed on/in the beacon, optionally under the battery cover or a scratch label, valid for one claim; the backend maps claim code → MAC. See [SECURITY.md](SECURITY.md) (T-JOIN-1).
- The join page is the only public surface of the system; keep it a plain, static-ish page with strict input rules.
- An advertising phone app stays a possible later extension (iOS background advertising is restricted); not designed now.

**Voucher (optional per site):** joining may additionally require a voucher code, or the claim code itself acts as the voucher because beacons are only handed out at a desk. Voucher type can later gate who may see whom (for example crew-only visibility).

Principles: no email, no password; a participant is a pseudonymous **session** with token, alias and icon; everything expires. Aliases are unique per site and per session; icons come from a fixed curated set (so no uploaded content to moderate).

Anonymity levels (proposal, to be decided):

| Level | What the system retains | What others see |
|---|---|---|
| 0 Hidden | Nothing linkable; participant only gets aggregate data | Nobody sees them |
| 1 Aggregate | Counted in crowd statistics only | Nobody sees them individually |
| 2 Pseudonym | Live position tied to alias + icon, deleted at session end | Others see alias + icon |
| 3 Pseudonym + trail | As 2 plus trail history for the session | Alias + icon + trail |

### 8.5 Estimating unregistered people

- Stations already hear every advertiser, registered or not (§2.2). Backend splits observations into **known** (registered tag/participant) and **unknown**.
- **Hard constraint:** modern phones advertise with **randomised, rotating MACs** (rotation about every 15 min on Android/iOS, and many devices only advertise sporadically or not at all). The raw count of unique MACs over-counts people, and unique MACs cannot be tracked over long periods. Estimates must be statistical: concurrent distinct advertisers per time slice per station/zone, corrected by a calibration factor (observed ratio of advertisers to ground-truth headcount).
- **Privacy by design:** hash MACs with a **per-day (or shorter) rotating salt** at the earliest point (ideally the station), keep only counts and coarse zone/time buckets, discard raw identifiers quickly, no re-identification across salt periods. Treat this as personal-data processing under GDPR (the original site coordinates are in Germany): needs a legal basis, retention limit and signage; counts only may fall under anonymous data but this should be verified, not assumed.
- **Decided:** crowd packets are **not recorded**; estimates are statistical; no trajectories are correlated. Design proposal: **count on the station**. The station keeps a set of non-registered addresses seen during one interval (RAM only), sends only the integer `n`, and clears the set. MACs of unknown devices then never leave the device, never reach the network, broker or database, and the 2048-byte payload limit stops mattering. Registered beacons are excluded via a MAC allow-list pushed to stations. The only "correlation" left is de-duplicating within one interval, which should be documented as such for the legal review ([SECURITY.md §7](SECURITY.md#7-legal-and-privacy-review-items)). Hashing becomes unnecessary; if backend-side counting were ever chosen instead, hash with a short-lived random salt.
- Output: zone occupancy / heatmap per time bucket, not individual dots. Does not use the trilateration engine; per-station counts weighted by RSSI threshold are enough at room level.

### 8.6 Room-level tracking

**Decided:** room-level accuracy is sufficient, and **no polygons for now**: a station is a *spot* on the map (or on the bitmap floorplan), and a spot is the unit of location. A tag is "at" the spot whose station hears it best; the label of that spot ("Stage tent", "Kitchen") is the room. This turns the tracker's job from "estimate x/y" into "which spot, and how sure are we":

- Per tag, smooth RSSI per station (median/EMA over a few seconds), pick the strongest station, add hysteresis/dwell time to avoid flapping.
- Trilateration becomes optional; keep the code only if a coarse x/y is wanted later.
- Tolerates the weak RSSI model (§7.6) far better than metre positioning; needs about one station per room.
- Output becomes `{tag, station/spot, confidence}`; the existing `tracking/floorplan` message can be extended rather than replaced.
- Polygons/zones can be added later as a pure UI/data layer on top (map spot → named area) without changing the pipeline.

### 8.7 Hardware direction

- **Stations:** stay on off-the-shelf ESP boards, no custom PCB. Pick one firmware target and keep the board a build flag. ESP32-C3/C6/S3 are cheaper/newer and fine for BLE scanning; classic ESP32 (current DevKit v3) has the most mature Arduino BLE stack but a larger footprint. Test any new board for sustained scan duty cycle before committing.
- **Beacons:** commercial iBeacon/Eddystone beacons on button cells. Implications:
  - Advertising intervals are long (typically 0.5-2 s, sometimes 100 ms) to save battery. The current 1 s scan window per loop iteration will miss adverts; the station needs **continuous scanning** (scan window ≈ interval, no re-init per loop) and a longer aggregation window.
  - **Identity = MAC address (decided).** The advertising format then does not matter for tracking. Conditions: (1) the MAC must be **stable** over the beacon's life. Check at purchase: some chips use a random static address that changes on reset or battery swap, and Eddystone-EID/privacy-mode beacons rotate on purpose; (2) the MAC must be readable at registration time (print it/encode it in a database, not the QR; see §8.4); (3) the MAC is **spoofable**, so a tracked identity is a convenience, not proof of who holds the beacon ([SECURITY.md](SECURITY.md) T-BCN-1). Only the advertising *interval* and TX power still matter (for scan strategy and battery).
  - Stations filter by an allow-list of registered MACs; everything else only increments the crowd counter (§8.5).
  - Some beacons expose battery level (Eddystone-TLM or vendor frames); parsing it would give battery health for free.
  - Dev stand-in: keep `beacon_esp`, but it should mimic the chosen commercial format.
- **Mains vs. battery stations** stays open for outdoor sites; ESP boards with WiFi are mains/USB-powered in practice.

### 8.8 Broker and transport options

Constraint: one deployment per site; embedded MQTT was chosen to keep security tight. Options:

| Option | Security story | Cost / risk |
|---|---|---|
| **A. Keep embedded MQTTnet (recommended)** | One process, one identity store. Implement `ValidatingConnection` against the station registry (per-device credential or client cert), enforce topic ACLs in `InterceptingPublish`/`InterceptingSubscription`, terminate TLS in Kestrel. The auth hooks already exist and are simply unused today. | Not yet done: all current "tight security" is still to be built. MQTTnet 5 has breaking API changes; pin 4.x and plan the migration. Broker restarts with the backend, so stations must reconnect cleanly (they do, blocking). |
| **B. Stations speak HTTPS/WebSocket to the backend** | Fewest moving parts: standard ASP.NET auth (device token or mTLS), validation and rate limits in one pipeline, no broker at all. | Loses pub/sub: config push needs polling or a WebSocket. More firmware work (HTTP client/TLS on ESP, batching, back-pressure). MQTT's keepalive, LWT and QoS must be reimplemented for health. |
| **C. External Mosquitto/EMQX with ACL or dynamic-security** | Mature auth/ACL tooling, clustering if ever needed. | Second component per site to deploy, patch and secure; ACLs and the station registry must be synced. Overkill for one site per deployment. |

Independent of A/B/C, **take the browser off the broker**: the live feed to the UI should go through an authenticated backend endpoint (SignalR/WebSocket/SSE with the JWT) so that browsers never get MQTT access and cannot see or inject station topics. That shrinks the broker's audience to stations only and makes tight ACLs trivial.

**TLS without a PKI (decided direction):** one self-signed certificate on the server, pinned in each station's NVS as the sole trust anchor; per-device **password** (decided) inside the channel; no client certs. To verify in a spike on the real board: the ESP has no clock after boot, so either sync NTP from the backend host before connecting, or relax the validity-date check while keeping the pin. Fallback for a pure maker setup: isolated WPA2 SSID + per-device passwords without TLS (accepted risk, [SECURITY.md](SECURITY.md) T-STA-2). Browsers use a normal publicly trusted certificate (for example Caddy + Let's Encrypt), which is independent of the station certificate.

Recommendation: A for stations (per-device password, ACL `station/<id>/#` write-only, `station/<id>/config` read-only) plus an authenticated push channel for the browser; revisit B only if ESP-side MQTT/TLS proves too heavy on the cheaper chips.

### 8.9 Target component view

```mermaid
flowchart LR
    ST["Stations<br/>(ESP32 boards)"] -- "MQTT + TLS, per-device auth" --> BR["Broker<br/>(ACLs)"]
    BR --> ING["Ingest"]
    ING --> TR["Tracker<br/>(known tags, room level)"]
    ING --> CR["Crowd estimator<br/>(unknown, hashed)"]
    ING --> HL["Health monitor"]
    TR & CR & HL --> API["API + live push"]
    API <--> DB[("Postgres / PostGIS<br/>sites, floorplans, stations,<br/>participants")]
    API <--> OBJ[("Floorplan images")]
    API --> ADM["Admin UI<br/>floorplan editor, fleet, stats"]
    API --> PUB["Public join UI<br/>(QR landing, picker)"]
```

Pragmatic first step: keep the monolith and fold these in as modules. Splitting the broker or ingest out is an optimisation to take only if load requires it.

## 9. Suggested phases

Ordered so that each phase is demo-able and later phases build on earlier ones. **No work has started on any of them.**

0. **Hygiene and foundations** (prerequisite for everything): fix coordinate handling (§7.1-7.2) and thread safety (§7.4); lock down MQTT and the open admin endpoints; move secrets to env; add `Site` concept and DB tables; CI with the existing NUnit tests in a proper test project; rename `Floorplan` → `Tracker`.
1. **Stations as first-class objects:** station registry in DB, per-device MQTT auth, health topic and Last Will, fleet table + map placement in the browser, retained config topic.
2. **Floorplans:** image upload, georeferencing editor, per-site layers.
3. **Participation:** QR-on-beacon join page, claim codes, alias/icon picker, participant sessions, anonymity levels 0-2.
4. **Crowd estimation:** salted hashing, per-zone counts, calibration, heatmap and privacy documentation.
5. **Tracking quality:** filtering, per-station calibration, confidence output, optional fingerprinting or sensor fusion.

## 10. Decisions taken so far

| Topic | Decision |
|---|---|
| Station hardware | Off-the-shelf ESP boards (currently ESP32 DevKit v3); no custom PCB. |
| Beacons | Commercial button-cell beacons for assets; `beacon_esp` is only a stand-in. |
| Participant locating | Physical beacon identified by MAC; a regular website links it to a pseudonym via a claim code on/in the beacon. No app for now. |
| Beacon format | Irrelevant; MAC-based, provided the MAC is stable. |
| Crowd data | Not recorded; statistical counts only (§8.5). |
| Accuracy | Room level; stations are spots on the map/bitmap plan, no polygons yet (§8.6). |
| Station auth | Per-device password; TLS via one pinned self-signed certificate, no PKI (§8.8). |
| Visibility | Opt-in by default; optional voucher for situations that need it (§8.4). |
| Controller | The festival organiser; project is not liable but wants an informed opinion ([SECURITY.md §7](SECURITY.md#7-legal-and-privacy-review-items)). |
| Scale | Maker project, hand-printed labels, no scaling yet. |
| Crowd counting | On the station, count only, never leaves the device (§8.5). |
| Deployment | One deployment per site; embedded MQTT kept for tight security (§8.8). |

Remaining uncertainties are in [OPEN_QUESTIONS.md](OPEN_QUESTIONS.md).
