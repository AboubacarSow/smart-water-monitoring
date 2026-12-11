
import json
import random
import time
import uuid
from datetime import datetime, timezone

import paho.mqtt.client as mqtt

BROKER_HOST = "localhost"
BROKER_PORT = 1883

DEVICE_ID = "ESP32-002"
INTERVAL_SECONDS = 5

zones = {
    "zone-1": {
        "total_volume": 100.0,
        "min_flow": 2.0,
        "max_flow": 5.0,
    },
    "zone-2": {
        "total_volume": 200.0,
        "min_flow": 10.0,
        "max_flow": 14.0,
    },
}

client = mqtt.Client(
    mqtt.CallbackAPIVersion.VERSION2,
    client_id="smart-water-simulator",
)

def on_connect(client, userdata, flags, reason_code, properties):
    print(f"MQTT connection result: {reason_code}")

def on_disconnect(client, userdata, disconnect_flags, reason_code, properties):
    print(f"MQTT disconnected: {reason_code}")

def on_publish(client, userdata, mid, reason_code, properties):
    print(f"Message published: mid={mid}, result={reason_code}")


client.on_connect = on_connect
client.on_disconnect = on_disconnect
client.on_publish = on_publish

client.connect(BROKER_HOST, BROKER_PORT, 60)
client.loop_start()

print(f"Simulator connected to {BROKER_HOST}:{BROKER_PORT}")
print(f"Device: {DEVICE_ID}")
print("Publishing telemetry every 5 seconds. Press Ctrl+C to stop.")

try:
    while True:
        for zone_id, zone in zones.items():
            flow_rate = round(
                random.uniform(zone["min_flow"], zone["max_flow"]), 2
            )

            zone["total_volume"] += (
                flow_rate * INTERVAL_SECONDS / 60
            )

            payload = {
                "schemaVersion": 1,
                "messageId": str(uuid.uuid4()),
                "deviceId": DEVICE_ID,
                "zoneId": zone_id,
                "measurements": {
                    "flowRateLitersPerMinute": flow_rate,
                    "totalVolumeLiters": round(
                        zone["total_volume"], 3
                    ),
                },
                "occurredAt": datetime.now(
                    timezone.utc
                ).isoformat(timespec="seconds").replace("+00:00", "Z"),
            }

            topic = (
                f"smartwater/v1/devices/{DEVICE_ID}/telemetry"
            )

            result = client.publish(
                topic,
                json.dumps(payload),
                qos=1,
            )


            if result.rc == mqtt.MQTT_ERR_SUCCESS:
                result.wait_for_publish(timeout=5)
                print(
                    f"[{zone_id}] "
                    f"Flow: {flow_rate} L/min | "
                    f"Total: {zone['total_volume']:.3f} L"
                )
            else:
                print(f"Publish failed for {zone_id}: {result.rc}")

        time.sleep(INTERVAL_SECONDS)

except KeyboardInterrupt:
    print("\nStopping simulator...")

finally:
    client.loop_stop()
    client.disconnect()
