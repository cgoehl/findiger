# Findiger

Skeleton for tracking objects indoors and outdoors with cheap BLE hardware.

Fixed **stations** listen for BLE advertisements from **beacons**, report signal strengths (RSSI) over MQTT to a **backend**, which estimates positions by multilateration and streams them live to a **map in the browser**.

> **Status: alpha, long-dead project being resurrected.** No contributions, dependencies are outdated and may have vulnerabilities, security is not production-grade (see [ARCHITECTURE.md](ARCHITECTURE.md#7-known-issues-and-technical-debt)). YOLO. Good luck ;)

## How it works (30 seconds)

```
 beacon ))) BLE advert ))) station ──MQTT/WiFi──▶ backend ──MQTT/WebSocket──▶ browser map
 (iBeacon)                 (scans 1s,             (MQTT broker + RSSI→distance   (OpenLayers,
                            reports RSSI)          + trilateration, ASP.NET)      Svelte)
```

1. A beacon advertises continuously.
2. Every station scans for about a second, batches all RSSI samples per advertiser MAC, and publishes one JSON message.
3. The backend keeps a 5 s sliding window per advertiser, converts RSSI to distance (log-distance path loss), solves for position by gradient descent and publishes `tracking/floorplan` once per second.
4. The browser subscribes to that topic over MQTT-over-WebSocket and moves dots on an OpenStreetMap layer.

Details, data formats and design decisions: **[ARCHITECTURE.md](ARCHITECTURE.md)**. Threat model for the festival use case: **[SECURITY.md](SECURITY.md)**. Unresolved design questions: **[OPEN_QUESTIONS.md](OPEN_QUESTIONS.md)**.

## Repository layout

| Path | What | Tech |
|---|---|---|
| `backend/` | Embedded MQTT broker, tracking engine, auth, static file hosting | .NET 8, ASP.NET Core, MQTTnet, EF Core + Postgres, ASP.NET Identity + JWT |
| `frontend_svelte/` | Login + live tracking map | SvelteKit 1 / Svelte 4, OpenLayers 7, mqtt.js |
| `station_esp/` | Station firmware (BLE scanner → MQTT), serial-console configuration | PlatformIO, Arduino-ESP32 |
| `beacon_esp/` | Test beacon firmware (iBeacon advertiser) | PlatformIO, Arduino-ESP32 |
| `broker/` | Standalone Mosquitto config (older/alternative to the embedded broker) | Mosquitto |
| `deploy/dev/` | Postgres for local development | docker-compose / podman |

### Hardware

| Role | Hardware | Notes |
|---|---|---|
| Station | Off-the-shelf ESP32 dev boards (currently ESP32 DevKit v3, PlatformIO `esp32dev`) | No custom PCB. Any cheap ESP32-family board with BLE can do; newer/cheaper chips (e.g. ESP32-C3/C6/S3) are candidates, see [ARCHITECTURE.md §8.7](ARCHITECTURE.md#87-hardware-direction). |
| Beacon (target) | Off-the-shelf iBeacon/Eddystone-style beacons with button cells | The ESP32 firmware in `beacon_esp` is only a development stand-in. |
| Participant tag (target) | Hand-out beacon, or a phone app that advertises | See [ARCHITECTURE.md §8.4](ARCHITECTURE.md#84-zero-signup-participation). |

## Roadmap

Long-term goals (none implemented yet, see [ARCHITECTURE.md §8](ARCHITECTURE.md#8-target-architecture)):

- **Floorplans** — draw/upload a custom image in the browser and overlay it, georeferenced, on the map.
- **Fleet management** — place stations on the map and health-check them.
- **Zero-signup participation** — scan the QR code on your beacon, pick an alias and an icon (e.g. an animal), take part; with selectable levels of anonymity.
- **Crowd estimation** — count (not record) BLE advertisers that are *not* registered with us to estimate how many people are on the site.

## Dev setup

Prerequisites:

- nodejs & npm
- podman & podman-compose (docker works as well)
- dotnet 8 SDK
  - `dotnet tool install --global dotnet-ef`
- platformio
- tio
- recommended: mosquitto (CLI clients)

### Backend

- start postgres: `podman compose --file deploy/dev/docker-compose.yml up`
- update database for EF (only once): `dotnet ef --project backend database update`
- start BE: `dotnet run --project backend`
  - HTTP on `:5000`, MQTT on `:1883`, MQTT-over-WebSocket on `:5000/api/mqtt`
  - Set `FINDIGER_SimulatorEnabled=true` to run with four simulated stations and six simulated beacons (no hardware needed).

### Frontend

Shell inside `frontend_svelte`:

- install deps: `npm i`
- run dev server: `npm run dev`
- default user: `admin`
- default password: `AdminPanama@667` (changing not implemented yet; set by startup seeding)

### Stations / trackers

- Flash the PlatformIO project `station_esp` to an ESP32.
- Create a network config in `station_esp/networks` based on `template` and update the last line of `station_esp/config.sh` to point at it.
- Physical deployment locations (metadata, Web-Mercator coordinates) are in `station_esp/metas/8r`, one line per station.
- Configure a station with `station_esp/config.sh <n>`, where `n` is the line number in the meta file. Must be run from inside `station_esp`.

## Useful commands

### Log all MQTT traffic

```shell
mosquitto_sub --id debug -t '#' -F "%t %p"
```

### ESP32 serial logger

```shell
# dnf install tio
tio -e --input-mode line /dev/ttyUSB0
# warning: line input mode will strip `[` from input!
```

### Add user to Fedora dialout group

If the usual way does not work, manually edit `/etc/group` and `/etc/gshadow` and add your user there:

`/etc/group`: `dialout:x:18:username`

`/etc/gshadow`: `dialout:::username`
