# Smart Water Monitoring System

A distributed water-monitoring project for registering ESP32 devices and zones,
recording flow telemetry and leak events, tracking valve state, and issuing
remote valve commands over MQTT.

## Project status

The current repository contains:

- An ASP.NET Core 9 backend with Domain, Application, Infrastructure, and API
  projects
- MQTT ingestion and an outbox-based MQTT publisher
- PostgreSQL persistence with EF Core migrations
- Docker Compose definitions for PostgreSQL and Mosquitto
- ESP32/PlatformIO firmware with Wi-Fi, MQTT command handling, and valve control
- xUnit tests for domain and application behavior

The `dashboard/` and `simulator/` directories are currently placeholders.

## Architecture

```text
ESP32 / other MQTT device
        |
        | telemetry, state, events, availability, acknowledgments
        v
Eclipse Mosquitto <- remote valve commands <- ASP.NET Core API
        |                                      |
        +---------- MQTT subscriptions --------+
                                               |
                                               v
                                         PostgreSQL
```

The API uses Carter HTTP modules and the ConduitR mediator. Incoming MQTT
messages are mapped to application commands and are processed with message
deduplication for repeated QoS 1 delivery. Valve commands are stored in the
database and then dispatched through a transactional outbox background service.

### MQTT topics

| Purpose | Topic |
|---|---|
| Telemetry | `smartwater/v1/devices/+/telemetry` |
| Leak or device events | `smartwater/v1/devices/+/events` |
| Device state | `smartwater/v1/devices/+/state` |
| Valve command acknowledgments | `smartwater/v1/devices/+/commands/ack` |
| Availability | `smartwater/v1/devices/+/availability` |
| Valve commands | `smartwater/v1/devices/{deviceId}/commands` |

MQTT subscriptions use QoS 1. The MQTT broker configuration permits anonymous
access and is intended for local development.

## Repository layout

```text
backend/
  src/
    SmartWater.Domain          Core entities and domain rules
    SmartWater.Application     Handlers, validation, endpoints, contracts
    SmartWater.Infrastructure  EF Core, PostgreSQL, migrations
    SmartWater.Api             API host and MQTT integration
  tests/SmartWater.Tests       Domain and application unit tests
firmware/                     ESP32 PlatformIO project
infrastructure/
  docker-compose.yml           PostgreSQL and Mosquitto services
  mosquitto/config/            Local Mosquitto configuration
dashboard/                    Reserved for the web dashboard
simulator/                    Reserved for sensor simulation
docs/                         Project notes and specification document
Makefile                      Convenience commands
```

## Prerequisites

- .NET SDK 9.0
- Docker with Docker Compose
- EF Core CLI tools, for example `dotnet tool install --global dotnet-ef`
- PlatformIO Core or the PlatformIO VS Code extension for the firmware

## Quick start

### 1. Start infrastructure

Set a database password and start PostgreSQL and Mosquitto:

```bash
export POSTGRES_PASSWORD='change-me'
docker compose -f infrastructure/docker-compose.yml up -d
```

The services are exposed as follows:

- PostgreSQL: `localhost:5433`
- Mosquitto MQTT: `localhost:1883`

### 2. Configure the API

The MQTT settings default to `localhost:1883`. PostgreSQL is configured through
the `SmartWater` connection string.

From the repository root, export a connection string that matches Docker
Compose:

```bash
export ASPNETCORE_ENVIRONMENT=Development
export ConnectionStrings__SmartWater='Host=localhost;Port=5433;Database=smart_waterdb;Username=smart_water_app;Password=change-me'
```

You can instead update `backend/src/SmartWater.Api/appsettings.Development.json`
locally, but avoid committing real credentials.

### 3. Apply database migrations

```bash
cd backend
dotnet ef database update \
  --project src/SmartWater.Infrastructure \
  --startup-project src/SmartWater.Api \
  --context ApplicationDbContext
```

### 4. Run the API

```bash
cd backend
dotnet run --project src/SmartWater.Api/SmartWater.Api.csproj
```

In Development mode, OpenAPI is available at `/openapi/v1.json` and the HTTP
examples in `backend/src/SmartWater.Api/SmartWater.Api.http` can be used from an
API-compatible editor.

## API

### Register a device

```http
POST /api/devices/register
Content-Type: application/json

{
  "hardwareId": "ESP32-DEVICE-001",
  "name": "Smart Water Controller",
  "firmwareVersion": "1.0.0",
  "zones": [
    {
      "hardwareZoneId": "zone-1",
      "name": "Garden"
    }
  ]
}
```

Registration creates or updates the device and creates zones and valves as
needed.

### Create a valve command

```http
POST /api/devices/ESP32-DEVICE-001/zones/zone-1/valve-commands
Content-Type: application/json

{
  "targetState": "Closed",
  "expiresAt": "2026-12-01T15:00:00Z"
}
```

`targetState` must be `Open` or `Closed`, and `expiresAt` must be in the future.
The command is persisted and published by the outbox dispatcher to:

```text
smartwater/v1/devices/ESP32-DEVICE-001/commands
```

## Firmware

The firmware is an ESP32 Arduino/PlatformIO project. The board is configured as
`esp32dev` with a serial monitor speed of `115200`.

Build and upload:

```bash
cd firmware
pio run
pio run --target upload
pio device monitor
```

The firmware subscribes to the configured device's `commands` topic, validates
command schema and expiry, routes `Open`/`Closed` requests to the matching zone
controller, and publishes `Acknowledged` followed by `Executed` or `Failed` to
the `commands/ack` topic. It reports device availability and valve state, and
provides matching MQTT reports for telemetry and leak events. Telemetry and
leak events need flow-meter and leak-sensor readings, which are not connected
in the current firmware. It requires a synchronized system clock to publish
time-stamped reports and execute commands safely.

Set `MqttClientId` in `firmware/src/config/NetworkConfig.h` to the registered
device hardware ID. Set `Zone1HardwareId` and `Zone2HardwareId` in
`firmware/include/config/HardwareConfig.h` to the registered zone hardware IDs.
The MQTT client ID and zone IDs must match the IDs used by the backend.

## Tests

Run all backend tests:

```bash
cd backend
dotnet test SmartWater.sln
```

Build only:

```bash
cd backend
dotnet build SmartWater.sln
```

## Docker commands

The Makefile provides shorthand targets for the Compose workflow:

```bash
make docker\ compose\ up
make docker\ compose\ logs
make docker\ compose\ down
make docker\ compose\ clean
```

The Makefile targets contain spaces, so quote or escape the target as shown
above. Equivalent direct Docker Compose commands are also available:

```bash
docker compose -f infrastructure/docker-compose.yml up -d
docker compose -f infrastructure/docker-compose.yml logs -f
docker compose -f infrastructure/docker-compose.yml down
docker compose -f infrastructure/docker-compose.yml down --volumes --remove-orphans
```

## Development notes

- `POSTGRES_PASSWORD` must be supplied to Docker Compose.
- PostgreSQL data is persisted in the `postgres_data` named volume.
- Mosquitto configuration and logs use named volumes plus a read-only config
  mount.
- The API uses EF Core migrations; migrations are not applied automatically
  when the application starts.
- The dashboard and sensor simulator have no implementation in the current
  repository snapshot.
