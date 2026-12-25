#if defined(ARDUINO_ARCH_ESP32)

#include <Arduino.h>
#include <ArduinoJson.h>
#include <cstdio>
#include <cstring>
#include <ctime>

#include "Network/Mqtt/MqttCommandProcessor.h"

namespace {

bool parseTimestamp(const char* value, std::int64_t& timestamp) {
    if (value == nullptr || std::strlen(value) < 20) {
        return false;
    }

    int year;
    int month;
    int day;
    int hour;
    int minute;
    int second;
    if (std::sscanf(
            value,
            "%4d-%2d-%2dT%2d:%2d:%2d",
            &year,
            &month,
            &day,
            &hour,
            &minute,
            &second
        ) != 6 ||
        month < 1 || month > 12 ||
        day < 1 ||
        hour < 0 || hour > 23 ||
        minute < 0 || minute > 59 ||
        second < 0 || second > 60) {
        return false;
    }

    const bool isLeapYear =
        year % 4 == 0 && (year % 100 != 0 || year % 400 == 0);
    const int daysInMonth[] = {
        31, isLeapYear ? 29 : 28, 31, 30, 31, 30,
        31, 31, 30, 31, 30, 31
    };
    if (day > daysInMonth[month - 1]) {
        return false;
    }

    const char* timezone = value + 19;
    if (*timezone == '.') {
        ++timezone;
        while (*timezone >= '0' && *timezone <= '9') {
            ++timezone;
        }
    }

    int offsetSeconds = 0;
    if (std::strcmp(timezone, "Z") != 0) {
        if ((*timezone != '+' && *timezone != '-') ||
            timezone[1] < '0' || timezone[1] > '9' ||
            timezone[2] < '0' || timezone[2] > '9' ||
            timezone[3] != ':' ||
            timezone[4] < '0' || timezone[4] > '9' ||
            timezone[5] < '0' || timezone[5] > '9' ||
            timezone[6] != '\0') {
            return false;
        }

        const int offsetHours =
            (timezone[1] - '0') * 10 + timezone[2] - '0';
        const int offsetMinutes =
            (timezone[4] - '0') * 10 + timezone[5] - '0';
        if (offsetHours > 23 || offsetMinutes > 59) {
            return false;
        }

        offsetSeconds = (offsetHours * 60 + offsetMinutes) * 60;
        if (*timezone == '-') {
            offsetSeconds = -offsetSeconds;
        }
    }

    int adjustedYear = year;
    const unsigned adjustedMonth = static_cast<unsigned>(month);
    adjustedYear -= adjustedMonth <= 2;
    const int era =
        (adjustedYear >= 0 ? adjustedYear : adjustedYear - 399) / 400;
    const unsigned yearOfEra =
        static_cast<unsigned>(adjustedYear - era * 400);
    const unsigned shiftedMonth =
        adjustedMonth > 2 ? adjustedMonth - 3 : adjustedMonth + 9;
    const unsigned dayOfYear =
        (153 * shiftedMonth + 2) / 5 +
        static_cast<unsigned>(day - 1);
    const unsigned dayOfEra =
        yearOfEra * 365 + yearOfEra / 4 - yearOfEra / 100 + dayOfYear;
    const std::int64_t daysSinceEpoch =
        static_cast<std::int64_t>(era) * 146097 +
        static_cast<std::int64_t>(dayOfEra) - 719468;

    timestamp = daysSinceEpoch * 86400 +
        hour * 3600 + minute * 60 + second - offsetSeconds;
    return true;
}

JsonVariantConst getCommandField(
    const JsonDocument& message,
    const char* camelCaseName,
    const char* pascalCaseName
) {
    JsonVariantConst value = message[camelCaseName];
    return value.isNull() ? message[pascalCaseName] : value;
}

}

MqttCommandProcessor::MqttCommandProcessor(
    MqttDeviceReporter& deviceReporter,
    ValveCommandHandler& valveCommandHandler,
    const char* deviceId
)
    : deviceReporter(deviceReporter),
      valveCommandHandler(valveCommandHandler),
      deviceId(deviceId) {
}

void MqttCommandProcessor::handleMessage(
    const char* topic,
    const std::uint8_t* payload,
    std::size_t length
) {
    char expectedTopic[128];
    std::snprintf(
        expectedTopic,
        sizeof(expectedTopic),
        "smartwater/v1/devices/%s/commands",
        deviceId
    );
    if (topic == nullptr || std::strcmp(topic, expectedTopic) != 0) {
        Serial.println("[MQTT] Ignoring command on unexpected topic.");
        return;
    }

    JsonDocument message;
    const DeserializationError error =
        deserializeJson(message, payload, length);
    const int schemaVersion =
        getCommandField(message, "schemaVersion", "SchemaVersion").as<int>();
    if (error ||
        (schemaVersion != 1 && schemaVersion != 2) ||
        (schemaVersion == 2 &&
         !getCommandField(message, "commandType", "CommandType")
              .is<const char*>()) ||
        !getCommandField(message, "commandId", "CommandId").is<const char*>() ||
        !getCommandField(message, "deviceId", "DeviceId").is<const char*>() ||
        !getCommandField(message, "issuedAt", "IssuedAt").is<const char*>() ||
        !getCommandField(message, "expiresAt", "ExpiresAt").is<const char*>() ||
        !getCommandField(message, "zoneId", "ZoneId").is<const char*>() ||
        !getCommandField(message, "targetState", "TargetState").is<const char*>()) {
        Serial.println("[MQTT] Invalid valve command payload.");
        return;
    }

    const char* commandId =
        getCommandField(message, "commandId", "CommandId");
    const char* commandDeviceId =
        getCommandField(message, "deviceId", "DeviceId");
    const char* issuedAt =
        getCommandField(message, "issuedAt", "IssuedAt");
    const char* expiresAt =
        getCommandField(message, "expiresAt", "ExpiresAt");
    const char* zoneId =
        getCommandField(message, "zoneId", "ZoneId");
    const char* targetState =
        getCommandField(message, "targetState", "TargetState");

    if (commandId[0] == '\0' ||
        std::strcmp(commandDeviceId, deviceId) != 0) {
        Serial.println("[MQTT] Command ID or device ID is invalid.");
        return;
    }

    std::int64_t issuedAtSeconds;
    std::int64_t expiresAtSeconds;
    if (!parseTimestamp(issuedAt, issuedAtSeconds) ||
        !parseTimestamp(expiresAt, expiresAtSeconds) ||
        expiresAtSeconds <= issuedAtSeconds) {
        Serial.println("[MQTT] Command timestamps are invalid.");
        return;
    }

    const std::time_t currentTime = std::time(nullptr);
    if (currentTime < 1577836800) {
        Serial.println("[MQTT] Waiting for system time synchronization.");
        return;
    }

    if (static_cast<std::int64_t>(currentTime) >= expiresAtSeconds) {
        deviceReporter.publishCommandAcknowledgment(
            commandId,
            "Failed",
            "Command expired before execution"
        );
        return;
    }

    deviceReporter.publishCommandAcknowledgment(
        commandId,
        "Acknowledged",
        nullptr
    );

    const ValveCommandResult result =
        schemaVersion == 2
            ? valveCommandHandler.handleSafetyCommand(
                commandDeviceId,
                zoneId,
                getCommandField(message, "commandType", "CommandType"),
                millis()
            )
            : valveCommandHandler.handle(
                commandDeviceId,
                zoneId,
                targetState,
                millis()
            );
    deviceReporter.publishCommandAcknowledgment(
        commandId,
        result.succeeded ? "Executed" : "Failed",
        result.reason
    );
}

#endif
