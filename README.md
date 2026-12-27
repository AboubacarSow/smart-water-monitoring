# Smart Water Monitoring System

An ESP32-based water monitoring system that measures flow, detects leaks,
closes the valve locally when a leak sensor is triggered, and lets you monitor
and control devices remotely from a live web dashboard.

## Project status

| Component | Current state |
|---|---|
| **Firmware** | Flow and leak sensing, local leak shutoff, valve control with flow-based verification, on-device anomaly detection, MQTT reporting. One zone is wired (`zone-1`). |
| **Backend** | ASP.NET Core 9 API with MQTT ingestion, PostgreSQL persistence, transactional outbox, command expiration, and SignalR live updates. |
| **Dashboard** | React app for device registration, live telemetry, leak alerts, telemetry history, and valve commands. |
| **Tools** | MQTT telemetry simulator and Isolation Forest training/export script. |
| **Deployment** | Docker Compose stack for PostgreSQL, Mosquitto, the API, and the dashboard. |

See [Known limitations](#known-limitations) for what is not finished yet.

## Architecture

```text
ESP32 firmware / simulator
        |  ^
        |  |  telemetry, events, state, availability, acks  (up)
        v  |  valve commands                                (down)
Eclipse Mosquitto
        |  ^
        v  |
ASP.NET Core API  <------>  PostgreSQL
        |  ^
        |  |  REST + SignalR
        v  |
React dashboard
```

- Incoming MQTT messages are mapped to application commands and deduplicated by
  message ID, so repeated QoS 1 deliveries are safe.
- Valve commands are saved to the database, then published by an outbox
  background service. Another worker marks overdue commands as `Expired`.
- The API pushes new telemetry, leak events, and valve states to the dashboard
  through SignalR.
- Leak shutoff runs on the ESP32 and does not depend on Wi-Fi, MQTT, or the API.

### Leak detection

| | Physical leak sensor | Edge AI anomaly detection |
|---|---|---|
| Event source | `PhysicalSensor` | `AnomalyDetection` |
| Input | Debounced digital leak sensor | 30-second window of flow readings |
| Action | Closes the valve and locks the zone | Advisory alert only; the valve is not touched |
| Severity | `High` | `Medium` or `High` |
| Cleared by | `LeakCleared` event when the sensor is dry again | Not cleared automatically |

## Repository layout

```text
backend/
  src/
    SmartWater.Domain          Core entities and domain rules
    SmartWater.Application     Handlers, validation, endpoints, contracts
    SmartWater.Infrastructure  EF Core, PostgreSQL, migrations
    SmartWater.Api             API host, MQTT, SignalR hub, background workers
  tests/SmartWater.Tests       xUnit tests
dashboard/                     React + TypeScript + Vite web app
firmware/                      ESP32 PlatformIO project
  include/config/              Pin, timing, and network configuration
  lib/Domain                   Zone state, flow features, Isolation Forest
  lib/Application              Safety, leak, valve, and connection logic
  lib/Infrastructure           GPIO, sensors, Wi-Fi, and MQTT adapters
  test/                        Native Unity tests
infrastructure/mosquitto/      Mosquitto configuration
tools/
  ai_model/                    Isolation Forest trainer and C++ exporter
  mqtt_simulator.py            Telemetry simulator
docs/                          Project specification and notes
docker-compose.yml             Service definitions
docker-compose.override.yml    Ports and environment settings
```

## Quick start with Docker

Requires Docker with Docker Compose.

**1. Create a `.env` file in the repository root:**

```dotenv
POSTGRES_DB=smart_waterdb
POSTGRES_USER=smart_water_app
POSTGRES_PASSWORD=change-me
CORS_DASHBOARD_ORIGINS=http://localhost:3000,http://localhost:5173
VITE_API_BASE_URL=http://localhost:8080
```

Keep `POSTGRES_DB` as `smart_waterdb`; the API connection string in the Compose
file uses that name. `CORS_DASHBOARD_ORIGINS` is a comma-separated list.

**2. Start everything:**

```bash
docker compose up -d --build
```

| Service | Address |
|---|---|
| Dashboard | <http://localhost:3000> |
| API | <http://localhost:8080> |
| MQTT broker | `localhost:1883` |
| PostgreSQL | `localhost:5433` |

Database migrations are applied automatically when the API starts.

**3. Register a device** from the dashboard, or through the
[API](#register-a-device). Messages from unregistered devices are not recorded.

To open the dashboard from another machine, set `VITE_API_BASE_URL` to an
address that machine can reach and add the dashboard's origin to
`CORS_DASHBOARD_ORIGINS`. `VITE_API_BASE_URL` is embedded at build time, so
rebuild the dashboard after changing it.

## Local development

### Prerequisites

- .NET SDK 9.0
- Node.js 20.19+ or 22.12+
- Python 3 for the simulator and model trainer
- PlatformIO Core or the PlatformIO VS Code extension for the firmware

### API

With the root `.env` in place, start only the database and broker:

```bash
docker compose up -d postgres mosquitto
```

Then run the API:

```bash
export ConnectionStrings__SmartWater='Host=localhost;Port=5433;Database=smart_waterdb;Username=smart_water_app;Password=change-me'
export Cors__AllowedOrigins='http://localhost:5173'

cd backend
dotnet run --project src/SmartWater.Api/SmartWater.Api.csproj
```

The API listens on <http://localhost:5126>. `Cors__AllowedOrigins` is required;
the API does not start without it. MQTT defaults to `localhost:1883` and can be
changed with `Mqtt__Host`, `Mqtt__Port`, and `Mqtt__ClientId`.

In Development mode, the OpenAPI document is at `/openapi/v1.json`. Sample
requests are in `backend/src/SmartWater.Api/SmartWater.Api.http`.

### Dashboard

```bash
cd dashboard
cp .env.example .env
npm ci
npm run dev
```

Set `VITE_API_BASE_URL` in `dashboard/.env` to the API you are using:
`http://localhost:5126` for `dotnet run`, or `http://localhost:8080` for Docker.
The development server runs at <http://localhost:5173>.

### Simulator

The simulator publishes telemetry for `zone-1` and `zone-2` of device
`ESP32-002` every 5 seconds. Register that device and both zones first.

```bash
python3 -m venv tools/.venv
tools/.venv/bin/pip install "paho-mqtt>=2"
tools/.venv/bin/python tools/mqtt_simulator.py
```

It sends telemetry only. It does not simulate leaks or respond to valve
commands.

## Firmware

### Wiring

Defaults from `firmware/include/config/HardwareConfig.h`:

| Signal | GPIO | Notes |
|---|---|---|
| Valve control | 25 | Active high |
| Flow sensor | 27 | 450 pulses per liter |
| Leak sensor (digital output) | 34 | Active low |

### Configuration

Create `firmware/src/config/NetworkConfig.h`. It is ignored by Git, so your
credentials stay local:

```cpp
#pragma once

#include <cstdint>

namespace NetworkConfig {
    constexpr char WiFiSSID[] = "YOUR_WIFI_SSID";
    constexpr char WiFiPassword[] = "YOUR_WIFI_PASSWORD";
    constexpr char MqttBrokerHost[] = "YOUR_HOST_MACHINE_IP_ADDRESS";
    constexpr std::uint16_t MqttBrokerPort = 1883;
    constexpr char MqttClientId[] = "THE_DEVICE_ID";
}
```

- `MqttBrokerHost` must be reachable from the ESP32, so do not use `localhost`.
- `MqttClientId` must match the registered device hardware ID.
- `Zone1HardwareId` in `HardwareConfig.h` must match the registered zone ID.

The committed `NetworkConfig.example.h` contains only the Wi-Fi settings; the
MQTT settings above are also required.

### Build and upload

```bash
cd firmware
pio run -e esp32dev
pio run -e esp32dev --target upload
pio device monitor
```

For bench testing, send `o` or `c` in the serial monitor to open or close the
valve. Safety checks still apply to opening.

### Behavior

- **Sampling:** the leak sensor is read every 100 ms and needs 3 matching
  samples. Flow is measured every second and published every 5 seconds.
- **Opening the valve:** allowed only when the zone is not locked, the actuator
  is healthy, and the leak sensor reads dry.
- **Valve verification:** after a valve change, flow pulses are used to check
  the result. The outcome can be inconclusive, for example when no water is
  flowing.
- **After a leak:** the zone stays locked even once the sensor is dry. Use
  **Reset lockout** on the dashboard; it works only when the sensor is dry and
  leaves the valve closed. Restarting the ESP32 also clears the lockout.
- **Valve fault:** if water still flows 5 seconds after a close, the valve is
  marked faulty and cannot be opened. **Recover valve** retries the close and
  clears the fault once the flow stops.
- **Heartbeat:** the device publishes `Online` every 15 seconds.
- **Time sync:** the device needs NTP time before it can publish messages or
  execute remote commands.

### Edge AI model

The ESP32 scores a 30-second flow window with an Isolation Forest every 5
samples. It raises an alert after 3 consecutive anomalous results, at most once
per minute.

Retrain and export the model from the repository root:

```bash
# Synthetic normal-flow data
python3 tools/ai_model/train_isolation_forest.py

# Your own normal-flow data, sampled at 1 Hz
python3 tools/ai_model/train_isolation_forest.py --input-csv path/to/normal_flow.csv
```

This overwrites `firmware/lib/Domain/src/IsolationForestModelData.h`; rebuild
and upload the firmware afterwards. See
[`tools/ai_model/README.md`](tools/ai_model/README.md) for details.

## API

| Method | Path | Purpose |
|---|---|---|
| `GET` | `/api/dashboard` | Dashboard overview |
| `GET` | `/api/devices` | List devices |
| `GET` | `/api/devices/{deviceHardwareId}` | Get a device |
| `POST` | `/api/devices/register` | Register or update a device |
| `GET` | `/api/devices/{deviceHardwareId}/valves` | List a device's valves |
| `GET` | `/api/devices/{deviceHardwareId}/zones/{zoneHardwareId}/valve` | Get a zone's valve |
| `GET` | `/api/valves/{valveId}` | Get a valve by ID |
| `GET` | `/api/devices/{deviceHardwareId}/zones/{zoneHardwareId}/telemetry` | Telemetry history (`from`, `to`, `limit`) |
| `GET` | `/api/devices/{deviceHardwareId}/valve-commands` | A device's command history (`limit`) |
| `GET` | `/api/devices/{deviceHardwareId}/zones/{zoneHardwareId}/valve-commands` | A zone's command history (`limit`) |
| `POST` | `/api/devices/{deviceHardwareId}/zones/{zoneHardwareId}/valve-commands` | Create a valve command |
| `GET` | `/api/leak-events` | Leak events (`status`, `deviceHardwareId`, `zoneHardwareId`, `from`, `to`, `limit`) |
| `POST` | `/api/devices/{deviceHardwareId}/zones/{zoneHardwareId}/lockout-reset` | Reset a leak lockout |
| `POST` | `/api/devices/{deviceHardwareId}/zones/{zoneHardwareId}/actuator-recovery` | Retry a faulty valve |
| `POST` | `/api/leak-events/{id}/acknowledge` | Acknowledge an AI alert |
| `POST` | `/api/leak-events/{id}/resolve` | Resolve an AI alert |

`limit` defaults to 100 and is capped at 500.

### Register a device

```http
POST /api/devices/register
Content-Type: application/json

{
  "hardwareId": "ESP32-001",
  "name": "Smart Water Controller",
  "firmwareVersion": "1.0.0",
  "zones": [
    { "hardwareZoneId": "zone-1", "name": "Garden" }
  ]
}
```

### Create a valve command

```http
POST /api/devices/ESP32-001/zones/zone-1/valve-commands
Content-Type: application/json

{
  "targetState": "Closed",
  "expiresAt": "2030-01-01T12:00:00Z"
}
```

`targetState` is `Open` or `Closed`, and `expiresAt` must be in the future. A
command starts as `Pending`, becomes `Acknowledged`, and ends as `Executed`,
`Failed`, or `Expired`.

### SignalR

Connect to `/hubs/dashboard` to receive `TelemetryRecorded`,
`LeakEventRecorded`, `ValveStateRecorded`, and `DeviceStatusRecorded` events.

### Device heartbeat

Any MQTT message from a device marks it online, using the server's clock. After
45 seconds of silence the API marks it offline, and the dashboard updates live.
Change this with `DeviceHeartbeat__OfflineAfterSeconds` and
`DeviceHeartbeat__CheckIntervalSeconds` (default 5). Keep the timeout well above
the firmware's 15-second heartbeat. After an API restart, the first check waits
one full timeout.

## MQTT topics

All topics start with `smartwater/v1/devices/{deviceId}`.

| Topic suffix | Direction | Purpose |
|---|---|---|
| `/telemetry` | Device to API | Flow rate and total volume |
| `/events` | Device to API | `LeakDetected` and `LeakCleared` |
| `/state` | Device to API | Valve state, lockout, leak sensor and valve health |
| `/availability` | Device to API | `Online` (repeated as a heartbeat) or `Offline` |
| `/commands/ack` | Device to API | `Acknowledged`, `Executed`, or `Failed` |
| `/commands` | API to device | Valve commands |

## Tests

Run each block from the repository root:

```bash
# Backend
cd backend && dotnet test SmartWater.sln
```

```bash
# Dashboard
cd dashboard && npm test && npm run lint
```

```bash
# Firmware logic, on your computer (needs a C++17 compiler)
cd firmware && pio test -e native
```

## Makefile shortcuts

| Command | Action |
|---|---|
| `make up` | Build and start the stack |
| `make ps` | Show service status |
| `make logs` | Print service logs |
| `make build` | Build the images |
| `make restart` | Restart the services |
| `make down` | Stop and remove the containers |
| `make clean` | Same as `down`, and **deletes all stored data** (volumes) |

`make stop` stops only Mosquitto; use `docker compose stop` to stop every
service. Make prints warnings about overridden targets; the commands above
still work.

## Known limitations

- The AI model is trained with a simulated/synthetic dataset by default, not
  with data collected through experimental testing. It can accept real normal
  flow readings through the model trainer, but this project does not include a
  validated experimental dataset or independent model evaluation. The
  implementation is also a compact custom Python/C++ export pipeline rather
  than a full machine learning project structure.
- The firmware controls one zone, although the backend and dashboard support
  several per device.
- A leak lockout is kept in memory only, so restarting the ESP32 clears it.
- Only AI alerts can be acknowledged or resolved by hand. Physical leaks resolve
  when the sensor is dry.
- The API has no authentication, and Mosquitto accepts anonymous connections.
  Use the current setup only on a trusted development network.
