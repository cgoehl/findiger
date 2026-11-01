# Security and Threat Model

Status: **analysis only, nothing here is implemented.** Scope: the planned festival deployment (visitors, plus volunteers who use the system during preparation). Based on the code as of today ([ARCHITECTURE.md §5, §7](ARCHITECTURE.md#5-security-model-as-implemented)) and the target design in [ARCHITECTURE.md §8](ARCHITECTURE.md#8-target-architecture). Not legal advice (§7).

## 1. Context that shapes the threats

- **Hostile-ish, crowded, partly drunk environment.** Stations hang in tents, on poles and in corridors where anyone can reach them. Some visitors will poke at anything with a blinking light.
- **Unmanaged radio environment.** Thousands of phones and wristbands advertise BLE; WiFi is congested; anyone can run a BLE transmitter for a few euros.
- **Two user groups with different trust.** Volunteers (pre-event: placing stations, configuring, testing; during the event: operating) and visitors (pseudonymous, no account). Volunteer accounts are shared, rushed and rarely offboarded.
- **Location data of people is the crown jewel.** Its misuse risks are stalking, harassment, and de-anonymisation. Reputational damage to the festival also counts.
- **Small team, one deployment per site.** The defences must be cheap to operate. Simple beats comprehensive.
- **Availability is nice-to-have, not safety-critical**, and it must be communicated that way. Never promise that the system helps find a lost person.

## 2. Assets

| Asset | Why it matters |
|---|---|
| Live position of identified (pseudonymous) participants | Stalking, harassment, burglary of empty tents. |
| Mapping beacon MAC ↔ alias/identity | De-anonymisation; also lets someone follow a physical beacon. |
| Position history (trails), if stored | Same, plus after-the-fact abuse. |
| Crowd statistics | Low sensitivity; integrity matters (decisions on crowd safety). |
| Admin/volunteer accounts and station credentials | Gateway to everything. |
| Station fleet (hardware, firmware) | Theft, tampering, use as a foothold in the site network. |
| Site network (festival office WiFi, other systems) | The backend host and the stations may share it with other things. |
| Availability of the live view | Operational convenience during the event. |

## 3. Actors

| Actor | Capability | Likely motive |
|---|---|---|
| Curious visitor | Phone, browser, QR scanner | Tinkering, fun. |
| Malicious visitor / prankster | BLE dev board, laptop, WiFi tools | Spoof beacons, deface the map, inflate counts. |
| Stalker / harasser | Visual contact with the target, phone | Find a specific person. |
| Opportunistic attacker | Internet scanner, leaked credentials | Takeover of exposed services; extortion. |
| Insider (volunteer) | Valid account or station access | Curiosity, abuse, mistakes, ex-volunteer retaining access. |
| Thief | Physical access at night | Steal stations; harvest credentials from flash. |
| Competitor / activist (low) | Everything above | Disruption, embarrassment. |

## 4. Trust boundaries and attack surface

```mermaid
flowchart LR
    BCN["Beacons<br/>(untrusted RF)"] -. BLE adverts .-> ST
    PH["Other phones/devices<br/>(untrusted RF)"] -. BLE adverts .-> ST
    ST["Stations<br/>(physically exposed)"] -- "WiFi + MQTT" --> BE
    VIS["Visitor browser"] -- "HTTPS: join page, live view" --> BE
    VOL["Volunteer browser"] -- "HTTPS: admin UI" --> BE
    subgraph SITE["Site server (one deployment)"]
        BE["Backend + embedded broker"] --> DB[("Postgres")]
    end
```

Entry points, ranked by exposure: (1) **BLE adverts** (anyone in range), (2) **join page / public HTTP** (anyone on the site, perhaps the internet), (3) **MQTT port** (anyone on the stations' network; today anyone at all), (4) **admin UI/API**, (5) **physical stations** (serial console), (6) database and host.

## 5. Threats and mitigations

Priority: **P0** must be done before any real participant uses it; **P1** before the first festival; **P2** when time allows.

### 5.1 Participation and identity

| ID | Threat | Mitigation | Prio |
|---|---|---|---|
| T-JOIN-1 | **Beacon hijack:** QR/MAC is visible, attacker claims someone's beacon first and picks the alias, or reads their location. | Claim code ≠ MAC, random, hidden under battery cover/scratch label, single-use; claiming requires the claim code. Re-claim only via volunteer desk. Never print or encode the MAC on the beacon. | P0 |
| T-JOIN-2 | **De-anonymisation by observation:** attacker sees "the person in the red hat" has beacon X, opens the live view, sees alias "Fox" move; now knows Fox's whole history and whereabouts. Inherent to any pseudonymous location sharing. | Honest UI text. Default level = **hidden/aggregate**. Visibility to others only by explicit opt-in. No trails by default; trails visible only to the owner. Coarse positions (spot names, no exact coordinates). Delay or batch what *others* see. Easy "stop sharing" button. | P0 |
| T-JOIN-3 | **Location oracle / stalking:** attacker with a valid session queries "where is alias X?" repeatedly or enumerates all aliases. | No search by alias; show only on the map what the owner opted to share; rate limit; no API returning historic positions of others. | P0 |
| T-JOIN-4 | **Alias abuse:** offensive, impersonating ("Security", "Admin", another participant), or XSS payload in the alias. | Aliases chosen from a **word list** or restricted charset with filter; fixed icon set; reserved-name list; always HTML-escape when rendering; render in OpenLayers/DOM as text only. | P0 |
| T-JOIN-7 | **Uninvited participation** (festival wants only paying/invited/briefed people to join, e.g. volunteers). | Optional per-site **voucher** requirement: the join page additionally needs a voucher code, or the claim code is itself the voucher because beacons are only handed out at a desk. Visibility toward others can be tied to the voucher type (e.g. volunteer voucher → crew-visible). | P1 |
| T-JOIN-5 | **Mass signup / resource exhaustion** against the open join endpoint. | Rate limit per IP (in-memory, no log), claim code required (cannot create sessions without a real beacon), size limits. | P1 |
| T-JOIN-6 | **Session token theft** (shared phone, XSS). | Opaque, short-lived token; `HttpOnly`+`Secure`+`SameSite` cookie rather than `localStorage`; server-side session revocation; end-of-event purge. | P1 |

### 5.2 Radio layer

| ID | Threat | Mitigation | Prio |
|---|---|---|---|
| T-BCN-1 | **Beacon cloning/spoofing:** MAC and payload are public; anyone can impersonate a registered beacon (fake positions, put "someone" in the wrong room, hijack a volunteer tag). | Cannot be prevented with MAC-only identity. Accept, document, and treat location as *advisory*. Detect anomalies: same MAC heard in two distant rooms simultaneously, teleporting. Do not use location to grant anything (access, safety decisions). If a stronger identity is needed later: rotating/authenticated beacons (Eddystone-EID or vendor secure mode), which then requires the key-handling that MAC-only deliberately avoids. | accepted risk |
| T-BCN-2 | **Flooding with fake advertisers:** thousands of random MACs inflate crowd counts and swamp station memory/bandwidth. | Station-side: cap the in-RAM unknown-MAC set (e.g. 512), saturate the counter rather than grow; send count only (no MACs → payload is tiny, DoS on the backend impossible via payload size). Treat counts as estimates with a plausibility cap. | P1 |
| T-BCN-3 | **Radio jamming / battery drain** (long advertising, connectable beacons, scan-response abuse). | Cannot be prevented, only detected (station health shows silence). Choose non-connectable beacons. Fall back to "no data" state in UI. | accepted risk |
| T-BCN-4 | **Relay/replay** (attacker carries your beacon elsewhere or relays RF). | Same class as T-BCN-1; accepted. | accepted risk |
| T-BCN-5 | **Tracking of the beacon by outsiders** (anyone with a BLE scanner can follow a registered beacon's static MAC around the site and beyond). | Inherent to static MACs and physical beacons; it exists independently of our system. Mention in participant information: a beacon is a person-linked radio tag. Retire beacons after the event (collect or invalidate), don't reuse across events with the same pseudonym. | P1 |

### 5.3 Stations and network

| ID | Threat | Mitigation | Prio |
|---|---|---|---|
| T-STA-1 | **Stolen/tampered station yields credentials** (WiFi PSK, MQTT password in NVS, plaintext; serial console is unauthenticated). | Per-device MQTT password (decided) so one theft does not equal fleet compromise, with broker-side revocation. WiFi: dedicated SSID/VLAN for stations with client isolation and only the broker host reachable (so a stolen PSK is worth little). Enable ESP32 flash encryption + secure boot only if theft is a real concern (it is irreversible and costly to operate). Disable/guard the serial console after provisioning (for example require a physical button). | P1 |
| T-STA-2 | **Rogue broker / evil-twin AP:** station connects to the attacker's SSID/broker and feeds on fake data or leaks the MQTT password. | **No PKI.** One self-signed server certificate (long validity, created with `openssl`), stored in the station as its *only* trust anchor (pinned); stations authenticate with their per-device password inside that TLS channel. No CA, no client certificates, no revocation lists; rotation = reconfigure stations over serial. Open technical point: ESP time handling, see [ARCHITECTURE.md §8.8](ARCHITECTURE.md#88-broker-and-transport-options). **Fallback for a maker-scale setup:** dedicated WPA2 SSID with client isolation and per-device passwords, no TLS; residual risk = someone who steals the WiFi key can sniff station passwords (accepted, documented). | P0 for password auth (either variant) |
| T-STA-3 | **Anonymous MQTT today:** anyone can publish fake `station/*` or `tracking/floorplan`, or read every position (today's code accepts all connections and the browser subscribes anonymously). | Authenticate every MQTT client; ACLs: station may only write `station/<its id>/#`, read `station/<its id>/config`; no browser access to the broker (browser feed goes through the authenticated app endpoint). Bind the MQTT port to the station network interface only. | P0 |
| T-STA-4 | **Station impersonation** (attacker with the MAC and a guessed/leaked password). | Long random per-device password; broker enforces client-id = username = device id; rate-limit failed logins; rotate on suspected theft. | P1 |
| T-STA-5 | **Station as network foothold** (stations on the same WiFi as the festival office/payments). | Network separation (VLAN/SSID), firewall: stations → broker host:1883/8883 only. | P1 |
| T-STA-6 | **Firmware tampering / malicious OTA.** | No OTA at first. If added: signed images (ESP32 secure boot v2 signing), HTTPS, rollback. | P2 |
| T-STA-7 | **Time/clock issues** causing rejected TLS certificates. | Station syncs NTP once; tolerate clock skew in cert checks or pin the cert fingerprint instead of validating dates. | P1 |

### 5.4 Backend and web

| ID | Threat | Mitigation | Prio |
|---|---|---|---|
| T-WEB-1 | **Open admin registration** (`register-admin` needs no auth) and **default credentials** (`admin` / password in README, committed JWT secret). Anyone who reaches the server owns it. | Remove both endpoints; create the first admin via CLI/env at deployment; rotate JWT secret via env; treat everything in git history as compromised. | **P0** |
| T-WEB-2 | **JWT issued but not enforced;** live data open to everyone. | `[Authorize]` on all admin endpoints; role-based access; separate policies for volunteers and organisers. | P0 |
| T-WEB-3 | **Brute force / credential stuffing** on login. | Lockout + rate limit; long passwords; per-volunteer accounts, no shared "volunteer" login. | P1 |
| T-WEB-4 | **XSS/CSRF/injection** via aliases, station names, floorplan uploads. | Escape output; strict CSP; reject SVG uploads or sanitise (SVG can carry scripts); validate image type and size; serve uploads from a separate path with `Content-Disposition`/`nosniff`. | P1 |
| T-WEB-5 | **TLS missing:** HTTP and MQTT are plain text; session tokens and passwords sniffable on a festival WiFi. | HTTPS everywhere (reverse proxy such as Caddy or Kestrel with a certificate); HSTS; MQTT over TLS. | P0 |
| T-WEB-6 | **Internet exposure of the backend/Postgres** (default `postgres/postgres`, port 5432 published). | Bind Postgres to localhost/container network only; random DB password from env; firewall; no public MQTT. Consider running admin UI only on the site LAN/VPN. | P0 |
| T-WEB-7 | **IP and request logging** collects personal data without purpose. | Disable access logs or truncate IPs on the reverse proxy; the application never needs IPs; rate-limiter state stays in memory. | P1 |
| T-WEB-8 | **Outdated dependencies** (README states they may contain vulnerabilities). | Update before first public use; Dependabot/Renovate; `dotnet list package --vulnerable`, `npm audit`. | P1 |
| T-WEB-9 | **Verbose errors / secrets in logs** (NLog logs client ids and topics; JWT secret in config). | Log levels per environment; no payloads or tokens in logs; log rotation with short retention. | P2 |

### 5.5 Insiders and operations

| ID | Threat | Mitigation | Prio |
|---|---|---|---|
| T-INS-1 | **Volunteer with admin rights browses participants** or leaks the view. | Least privilege: roles *Setup* (stations, floorplans, no participant data) vs *Organiser* (live view) vs *Admin*. Hide aliases ↔ beacon mapping from everyone except one explicit role. Audit log of who looked at what (without becoming a surveillance tool itself). | P1 |
| T-INS-2 | **Accounts survive the event;** ex-volunteers keep access. | Time-boxed accounts (expire at event end); account list review in the checklist; credential rotation after each festival. | P1 |
| T-INS-3 | **Setup phase mistakes:** test data mixed with real, serial logs with passwords pasted in chats, `networks/*` secret files shared on messengers. | Distinct environments (test/prod DB), documented provisioning, secrets from a password manager, not committed. | P1 |
| T-INS-4 | **Data kept forever** (database, backups, logs, laptop copies). | Retention policy: participant sessions and claim mappings deleted N days after the event; backups with the same limits; scripted "end of event wipe" and verification. | P0 |
| T-INS-5 | **No incident plan** (stalking report, leaked data). | One-page runbook: kill switch to stop all location display (config flag), who to call, how to wipe quickly, how to inform participants. | P1 |

## 6. Cross-cutting design rules (proposed)

1. **Data minimisation as the main defence.** Store the mapping beacon ↔ pseudonym only while needed. Unknown-device MACs never leave the station. No trails by default.
2. **Default to hidden.** Location is shared only on explicit action, expires automatically, and can be switched off in one tap.
3. **Location is advisory.** Spoofable and imprecise by design. Do not use it for access control, safety, or accountability.
4. **One door for browsers.** Browsers talk only to the backend HTTPS endpoint; the broker is for stations only.
5. **Per-device identity for stations,** revocable without touching the others.
6. **Everything expires:** sessions, accounts, claims, logs.
7. **Kill switch** and wipe procedure exist before first use.

## 7. Legal and privacy review items

You decided to review this legally and from a security angle. This list is input for the legal review, **not a conclusion**; German/EU rules apply if the site is in Germany.

1. **Participant mapping (beacon MAC ↔ pseudonym ↔ location)** is personal data: pseudonymous data is still personal data under the GDPR. Needs a legal basis (consent is the natural fit for a voluntary scheme), purpose limitation, retention limit, information notice, right to withdraw/erase (Q18 in [OPEN_QUESTIONS.md](OPEN_QUESTIONS.md)), and a record of processing. Consider a DPIA (location tracking of many people).
2. **Crowd counting.** Your position (count only, nothing stored, no correlation of trajectories, so not treated as identifying) is a reasonable design goal and the station-side counting design in [ARCHITECTURE.md §8.5](ARCHITECTURE.md#85-estimating-unregistered-people) supports it strongly: MACs are never transmitted or stored, only an integer. Points for the lawyer: (a) a MAC is an identifier even for a short time; whether transient in-RAM de-duplication in the device counts as "processing" and what the legal basis is; (b) hashing alone is pseudonymisation, not anonymisation, which is why not collecting the identifier is better than hashing it; (c) national rules on accessing information from terminal equipment (TDDDG §25 in Germany) and their relation to broadcast adverts; (d) signage/information at the site even if the data is deemed anonymous.
3. **IP addresses** are personal data once processed (including in web server logs); the system itself needs none of them. Mitigation is practical: no access logging or truncated IPs, rate limit in memory (T-WEB-7). Then the question stays theoretical.
4. **Volunteers** are data subjects too (accounts, activity). Short retention and a role concept; check works-council/volunteer-agreement implications if relevant.
5. **Children and vulnerable people** at festivals: minimum age for joining, parental consent, and whether location sharing with other participants is appropriate for minors at all.
7. **Roles.** The organiser is the data controller and the project wants no liability but an informed opinion. Whether the project is a *processor* (if it operates the system for the organiser) or merely a software supplier (if the organiser hosts it) is the thing to clarify; a processor needs a data processing agreement. Ask the lawyer to say which role the project has in each setup.
6. **Processor agreements** if hosting is external (VPS provider), and data location (EU).

## 8. Suggested security work packages

In order, each independently shippable (all P0 first):

1. Lock down: remove open registration and committed secrets, enforce auth, HTTPS, bind Postgres to localhost. (T-WEB-1/2/5/6)
2. Authenticated MQTT with per-device passwords and ACLs, TLS with one pinned self-signed certificate (or the isolated-SSID fallback); browser feed moved to an authenticated endpoint. (T-STA-2/3, T-WEB-2)
3. Join flow with claim codes, safe aliases, default-hidden visibility, retention/wipe tooling. (T-JOIN-1..4, T-INS-4)
4. Station-side crowd counter with caps. (T-BCN-2)
5. Network segmentation guide and station provisioning guide (including serial-console handling). (T-STA-1/4/5)
6. Roles, expiring accounts, audit log, kill switch, runbook. (T-INS-*)
7. Dependency refresh and a repeatable `audit` step in CI. (T-WEB-8)

## 9. Out of scope / accepted risks

BLE spoofing, relay and jamming (physics, T-BCN-1/3/4); an attacker who physically destroys stations; nation-state adversaries; protecting the participant from being recognised visually. All should be named plainly in participant-facing text.
