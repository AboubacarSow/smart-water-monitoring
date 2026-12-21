#include <unity.h>
#include <cstdint>
#include <limits>

#include "Network/Mqtt/MqttConnectionManager.h"
#include "Network/Mqtt/IMqttClient.h"
#include "Network/IWiFiConnection.h"



class FakeMqttClient : public IMqttClient {
public:
    bool connected = false;

    int connectCalls = 0;
    int disconnectCalls = 0;

    void connect() override {
        ++connectCalls;
    }

    void disconnect() override {
        ++disconnectCalls;
        connected = false;
    }

    bool isConnected() const override {
        return connected;
    }
};

class FakeMqttWiFiConnection : public IWiFiConnection {
public:
    bool connected = false;

    void begin(const char*, const char*) override {}

    bool isConnected() const override {
        return connected;
    }

    WiFiConnectionState getState() const override {
        return connected
            ? WiFiConnectionState::Connected
            : WiFiConnectionState::NotStarted;
    }

    void reconnect() override {}
};

// --------------------------------------------------
// Tests
// --------------------------------------------------

void test_initial_state_is_waiting_for_wifi() {
    FakeMqttClient client;
    FakeMqttWiFiConnection wifi;

    MqttConnectionManager manager(client, wifi);

    TEST_ASSERT_EQUAL(
        static_cast<int>(MqttConnectionState::WaitingForWiFi),
        static_cast<int>(manager.getState())
    );
}

void test_does_not_connect_without_wifi() {
    FakeMqttClient client;
    FakeMqttWiFiConnection wifi;

    MqttConnectionManager manager(client, wifi);

    manager.update(1000);

    TEST_ASSERT_EQUAL(0, client.connectCalls);
    TEST_ASSERT_EQUAL(
        static_cast<int>(MqttConnectionState::WaitingForWiFi),
        static_cast<int>(manager.getState())
    );
}

void test_connects_when_wifi_becomes_available() {
    FakeMqttClient client;
    FakeMqttWiFiConnection wifi;

    MqttConnectionManager manager(client, wifi);

    wifi.connected = true;

    manager.update(1000);

    TEST_ASSERT_EQUAL(1, client.connectCalls);
    TEST_ASSERT_EQUAL(
        static_cast<int>(MqttConnectionState::Connecting),
        static_cast<int>(manager.getState())
    );
}

void test_detects_successful_mqtt_connection() {
    FakeMqttClient client;
    FakeMqttWiFiConnection wifi;

    MqttConnectionManager manager(client, wifi);

    wifi.connected = true;
    manager.update(1000);

    client.connected = true;
    manager.update(1100);

    TEST_ASSERT_EQUAL(
        static_cast<int>(MqttConnectionState::Connected),
        static_cast<int>(manager.getState())
    );
}

void test_retries_after_retry_interval() {
    FakeMqttClient client;
    FakeMqttWiFiConnection wifi;

    MqttConnectionManager manager(client, wifi, 5000);

    wifi.connected = true;

    manager.update(1000);

    TEST_ASSERT_EQUAL(1, client.connectCalls);

    manager.update(5999);

    TEST_ASSERT_EQUAL(1, client.connectCalls);

    manager.update(6000);

    TEST_ASSERT_EQUAL(2, client.connectCalls);
}

void test_does_not_retry_before_interval() {
    FakeMqttClient client;
    FakeMqttWiFiConnection wifi;

    MqttConnectionManager manager(client, wifi, 5000);

    wifi.connected = true;

    manager.update(1000);
    manager.update(2000);
    manager.update(3000);
    manager.update(5999);

    TEST_ASSERT_EQUAL(1, client.connectCalls);
}

void test_disconnects_mqtt_when_wifi_is_lost() {
    FakeMqttClient client;
    FakeMqttWiFiConnection wifi;

    MqttConnectionManager manager(client, wifi);

    wifi.connected = true;
    manager.update(1000);

    client.connected = true;
    manager.update(1100);

    wifi.connected = false;
    manager.update(1200);

    TEST_ASSERT_EQUAL(1, client.disconnectCalls);
    TEST_ASSERT_FALSE(client.connected);

    TEST_ASSERT_EQUAL(
        static_cast<int>(MqttConnectionState::WaitingForWiFi),
        static_cast<int>(manager.getState())
    );
}

void test_reconnects_immediately_when_wifi_recovers() {
    FakeMqttClient client;
    FakeMqttWiFiConnection wifi;

    MqttConnectionManager manager(client, wifi, 5000);

    wifi.connected = true;
    manager.update(1000);

    TEST_ASSERT_EQUAL(1, client.connectCalls);

    wifi.connected = false;
    manager.update(2000);

    wifi.connected = true;
    manager.update(3000);

    TEST_ASSERT_EQUAL(2, client.connectCalls);
}

void test_handles_timer_rollover() {
    FakeMqttClient client;
    FakeMqttWiFiConnection wifi;

    MqttConnectionManager manager(client, wifi, 5000);

    wifi.connected = true;

    const std::uint32_t startTime =
        std::numeric_limits<std::uint32_t>::max() - 2000;

    manager.update(startTime);

    TEST_ASSERT_EQUAL(1, client.connectCalls);

    manager.update(2998);

    TEST_ASSERT_EQUAL(1, client.connectCalls);

    manager.update(2999);

    TEST_ASSERT_EQUAL(2, client.connectCalls);
}

void test_does_not_reconnect_when_already_connected() {
    FakeMqttClient client;
    FakeMqttWiFiConnection wifi;

    MqttConnectionManager manager(client, wifi);

    wifi.connected = true;
    manager.update(1000);

    client.connected = true;

    manager.update(2000);
    manager.update(3000);
    manager.update(4000);

    TEST_ASSERT_EQUAL(1, client.connectCalls);
    TEST_ASSERT_EQUAL(
        static_cast<int>(MqttConnectionState::Connected),
        static_cast<int>(manager.getState())
    );
}

void run_mqtt_connection_manager_tests(){
    RUN_TEST(test_initial_state_is_waiting_for_wifi);
    RUN_TEST(test_does_not_connect_without_wifi);
    RUN_TEST(test_connects_when_wifi_becomes_available);
    RUN_TEST(test_detects_successful_mqtt_connection);
    RUN_TEST(test_retries_after_retry_interval);
    RUN_TEST(test_does_not_retry_before_interval);
    RUN_TEST(test_disconnects_mqtt_when_wifi_is_lost);
    RUN_TEST(test_reconnects_immediately_when_wifi_recovers);
    RUN_TEST(test_handles_timer_rollover);
    RUN_TEST(test_does_not_reconnect_when_already_connected);
}