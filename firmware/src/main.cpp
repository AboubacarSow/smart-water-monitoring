#include <Arduino.h>

void setup() {
    Serial.begin(115200);

    Serial.println();
    Serial.println("Smart Water Monitoring System");
    Serial.println("ESP32 firmware initialized");
}

void loop() {
    delay(1000);
}