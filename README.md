# Findiger
Long dead project being resurrected. 

Currently alpha stage.

No contributions.

YOLO: Deps are still outdated and may have vulns.

Good Luck ;)

## Dev setup

- nodejs & npm
- podman & podman-compse (docker works as well)
- dotnet
  - `dotnet tool install --global dotnet-ef`
- platformio
- tio
- recommended
  - mosquitto

### Backend
- start postgres: `podman compose --file deploy/dev/docker-compose.yml up`
- update database for EF (only once): `dotnet ef --project backend database update`
- start BE: `dotnet run --project backend`

### Frontend
Shell inside `frontend_svelte`
- install deps: `npm i`
- run dev server: `npm run dev`
- Default user: admin
- Default password: AdminPanama@667 (Changing not implemented, yet. Set by database seeding, IIRC)

### Trackers / stations
- Flash via platfromio project `station_esp` to an ESP32.
- Create a network config inside `station_esp/networks` based on template and update last line of `station_esp/config.sh` to reflect your network.
- Pysical deployment locations (metadata) are inside `station_esp/meta/8r`
- Configure station by calling `station_esp/config.sh <n>` where `n` is the stationId / line inside the meta file. Must be in `station_esp` folder for the script to work.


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

### Add user to Fedora dailout group
To work around that, you can manually edit /etc/group and /etc/gshadow and add your user there:

/etc/group:

```dialout:x:18:username```

/etc/gshadow:

```dialout:::username```