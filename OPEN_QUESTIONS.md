# Open Questions

Ordered by how much the answer changes the design. Items marked **(blocker)** should be answered before the matching phase in [ARCHITECTURE.md §9](ARCHITECTURE.md#9-suggested-phases) starts. Security-specific analysis lives in [SECURITY.md](SECURITY.md).

## Decided

See [ARCHITECTURE.md §10](ARCHITECTURE.md#10-decisions-taken-so-far). In short: ESP boards as stations, commercial beacons identified by **MAC**, a plain website with a QR code on the beacon links it to a pseudonym (no app), crowd data counted on the station and never recorded, room level via spots on the map/bitmap plan (no polygons), one deployment per site with embedded MQTT and per-device passwords, legal and security review planned.

## Beacons and pairing

1. Beacon model still **unknown** (fine for now). Checklist for when you shop: **stable public or static MAC** that survives battery swap and reset, non-connectable advertising, adjustable interval, enough TX power, room for a label under or on the battery cover. Buy 2-3 candidates and test with a station before ordering more.
2. Claim codes: you print them by hand, which is fine at this scale. Still open: a small script to generate random codes (and a hashed list for the DB), and the lost-beacon/re-claim procedure at a desk.
3. Beacon lifecycle between events: collect and reset (new claim code), or discard? Do beacons get reused by different people during one event?
4. Do volunteers use the same beacons and the same join flow, or a separate role/label?

## Hardware

5. Which ESP board do we standardise on? Needs a sustained-scan test (see [§8.7](ARCHITECTURE.md#87-hardware-direction)).
6. Power and enclosure for stations at festival sites (USB power banks, mains, rain protection)? Outdoor WiFi coverage?
7. Station placement without GPS: entered by hand on the map, accepted?
8. Station anti-theft: is flash encryption/secure boot worth the operational cost, or do we accept that a stolen station only exposes its own password plus the WiFi PSK (T-STA-1)?

## Room-level tracking and floorplans

9. Spot semantics: can several stations share one spot (for example two stations in a big tent), or is it strictly one station per spot? How are spot names defined?
10. What does the UI show when a tag is heard by no station for a while (last known, grey out, hide)? How long until a participant is "away"?
11. Multi-floor: floor selector per site? Do stations know their floor?
12. Floorplan image formats and size limits; SVG is dangerous (script), so propose PNG/JPG only. Offline maps at remote sites (local tile cache)?
13. Is the old trilateration code retired once spot-based tracking works?

## Participation

14. Who sees whom? Default proposal: nobody sees anybody unless the owner opts in (see T-JOIN-2). What is the reason to join: game, finding friends, organiser tooling?
15. Exact anonymity levels ([§8.4](ARCHITECTURE.md#84-zero-signup-participation)): is "pseudonym with trail" needed at all given the stalking risk? Can a user change level during a session?
16. Alias rules: pick from a **word list** (safe, proposed), or free text with filter? Icon set size and themes?
17. Session lifetime: one event or one day? Is a returning visitor recognised?
18. Right to leave and erase: participant can end sharing and delete the beacon mapping at any time (proposed: one-tap on the join page, plus at a desk).
19. Minimum age and minors: allowed to join? Parental consent? Location sharing with others disabled for minors?

## Crowd estimation

20. Confirm **station-side counting** ([§8.5](ARCHITECTURE.md#85-estimating-unregistered-people)): station keeps the unknown-MAC set only in RAM, sends one integer per interval. This needs an allow-list of registered MACs pushed to each station. OK?
21. Which outputs: site total, per-spot occupancy, trend? What reporting interval (for example 30-60 s)?
22. Calibration of the advertiser-to-person ratio: do you have any ground truth source (door counters, manual counts)? Otherwise the numbers are relative only.

## Legal and security review

23. Legal review: controller is the organiser (decided). Still open: who produces the opinion (organiser's counsel or DPO, or one you consult), and is the project a processor or just a software supplier in each setup ([SECURITY.md §7](SECURITY.md#7-legal-and-privacy-review-items) item 7)?
24. *(Answered: no deadline, done when done.)*
25. Voucher mechanics (decided in principle: opt-in by default, voucher where required). Open: is the claim code itself the voucher (beacons handed out at a desk), or a second code? Should voucher type control visibility (crew-only)?
26. Is a **kill switch** (stop showing locations for all participants) and an end-of-event wipe an acceptable mandatory feature?
27. Should we run a short external penetration test or an internal security day before the first festival?

## Backend and platform

28. Transport plan, no PKI: embedded MQTT, per-device password, **one self-signed server certificate pinned in each station**, browser feed through an authenticated endpoint ([§8.8](ARCHITECTURE.md#88-broker-and-transport-options)). Needs a one-day spike on the real board: connect time, RAM, and ESP clock handling (NTP from the backend, or relax the date check and keep the pin). If it fails, fall back to an isolated WPA2 SSID without TLS (accepted risk). Which do you prefer as default?
29. How are per-device passwords provisioned and rotated: serial console as today (needs a physical step per station) or a first-boot setup mode?
30. Remote config for stations (allow-list, position/spot, intervals): retained MQTT topic is proposed. OTA firmware updates: wanted at all (T-STA-6)?
31. Persistence: live only (proposed) or history of spots per participant? History is a privacy decision (and needs a retention rule).
32. Is it strictly one site per deployment, or may several sites share one deployment? (Affects the `Site` table.)
33. Deployment target per site: VPS in the EU, on-prem box at the festival, or both? Reverse proxy and certificate handling (for example Caddy)? Backups?
34. Keep or delete `broker/` (Mosquitto folder).
35. Update the outdated stack (SvelteKit 1, Svelte 4, EF 8, MQTTnet 4) in phase 0?
36. Licence and repository visibility (README says "no contributions").

## Repo and process

37. Commit `.idea/` and `*.user` files, or ignore?
38. Move NUnit tests to a test project; add CI (including dependency audit)?
39. Domain vocabulary: *beacon*, *emitter*, *tag*, *station*, *scanner*, *spot*, *room*. Pick one word each; the code mixes them (and `Floorplan` is the tracker).
