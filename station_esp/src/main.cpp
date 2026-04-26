#include "Arduino.h"
#include <WiFi.h>
#include <BLEDevice.h>
#include <BLEUtils.h>
#include <BLEScan.h>
#include <BLEAdvertisedDevice.h>
#include <PubSubClient.h>
#define MQTT_BUFFER_SIZE 2048
#include <ArduinoJson.h>

#include <vector>
#include <iostream>
#include <iterator>
#include <utility>
#include <map>
#include <string>
#include <algorithm>

#include "settings.h"

static std::string format_mac(std::string mac) {
	auto copy = mac;
	copy.erase(std::remove(copy.begin(), copy.end(), ':'), copy.end());
	return copy;
}

static auto device_name = format_mac(WiFi.macAddress().c_str());

class ScanResult {
	public:
	std::string mac;
	std::string name;
	int rssi;
};

// static std::vector<ScanResult> scan_results;
static std::multimap<std::string, int> scan_results;

class AdvertisementHandler : public BLEAdvertisedDeviceCallbacks {
public:

  void onResult(BLEAdvertisedDevice device) {
		auto result = ScanResult();
		
		result.mac = format_mac(device.getAddress().toString());
		result.name = device.getName();
		result.rssi = device.getRSSI();

    // Serial.printf(
		// 	"SCAN: Queue: %4u, MAC: %s, name: %s, RSSI: %d\n\r", 
		// 	scan_results.size(),
		// 	result.mac.c_str(),
		// 	result.name.c_str(),
		// 	result.rssi);
		
		scan_results.insert(std::pair<std::string, int>(result.mac, result.rssi));
  }
};

static auto advertisement_handler = AdvertisementHandler();

static void ble_scan_continue_forever() {
	BLEDevice::getScan()->start(5, ble_scan_continue_forever);
}

static void ble_scan() {
	BLEDevice::init(device_name.c_str());
	auto scan = BLEDevice::getScan();
  scan->setAdvertisedDeviceCallbacks(&advertisement_handler, true);
	scan->setInterval(1349);
  scan->setWindow(449); 
  scan->setActiveScan(false);
	scan->start(1);
	scan->stop();
	scan->clearResults();
}

static WiFiClient wifi_client;
static PubSubClient mqtt_client(wifi_client);

static std::string wifi_ssid;
static std::string wifi_password;

static void wifi_setup() {
	wifi_ssid = settings_read_string(SETTING_WIFI_SSID);
	wifi_password = settings_read_string(SETTING_WIFI_PASSWORD);
	WiFi.begin(wifi_ssid.c_str(), wifi_password.c_str());
}

static wl_status_t wifi_status;
static void log_wifi() {
	auto now = WiFi.status();
	if (now != wifi_status) {
		wifi_status = now;
		Serial.printf("WIFI: status changed: %d", wifi_status);
		Serial.printf(" (WL_IDLE_STATUS = 0, WL_NO_SSID_AVAIL = 1, WL_SCAN_COMPLETED = 2, WL_CONNECTED = 3, WL_CONNECT_FAILED = 4, WL_CONNECTION_LOST= 5, WL_DISCONNECTED = 6)\n\r");
	}
}

static char mqtt_server[128] = "";
static void setup_mqtt() {
	auto server = settings_read_string(SETTING_MQTT_SERVER);
	server.copy(mqtt_server, 127, 0);
	auto port = settings_read_int(SETTING_MQTT_PORT);
	Serial.printf("MQTT: setServer: %s:%d\n\r", mqtt_server, port);
	mqtt_client.setServer(mqtt_server, port);
	mqtt_client.setBufferSize(MQTT_BUFFER_SIZE);
}

static bool mqtt_status;
static void connect_mqtt() {
	if(!mqtt_client.connected()) {
		auto password = settings_read_string(SETTING_MQTT_PASSWORD);
		mqtt_client.connect(device_name.c_str(), device_name.c_str(), password.c_str());
	}
	auto now = mqtt_client.connected();
	if (now != mqtt_status) {
		mqtt_status = now;
		Serial.printf("MQTT: status changed: %d (DISCONNECTED = 0, CONNECTED = 1)\n\r", mqtt_status);
	}
}

static void publish(std::string topic, std::string payload) {
	if (payload.length() > MQTT_BUFFER_SIZE ) {
		Serial.printf("MQTT: Payload too long: size=%u, payload=%s\n\r", payload.size(), payload.c_str());
		return;
	}
	auto success = mqtt_client.publish(topic.c_str(), payload.c_str());
	if (!success) {
		Serial.printf("MQTT: Publish failed. topic=%s, payload=%s\n\r", topic.c_str(), payload.c_str());
	}
}

DynamicJsonDocument events_meta(64);
static void events_setup() {
	auto setting = settings_read_string(SETTING_MQTT_META);
	auto error = deserializeJson(events_meta, setting.c_str());
	if (error) {
		Serial.printf("EVENTS: Error parsing MQTT_META: %s, MQTT_META='%s'", error.c_str(), setting.c_str() );
	}
}

static void events_loop() {
	std::multimap<std::string, int> events;
	scan_results.swap(events);

	if (!mqtt_client.connected())
	{
		return;
	}

	DynamicJsonDocument doc(MQTT_BUFFER_SIZE);

	doc["s"] = device_name.c_str();
	doc["m"] = events_meta;
	for (auto p : events) {
		doc["e"][p.first]["r"].add(p.second);
	}

	std::string json_text;
	serializeJson(doc, json_text);
	auto topic = "station/" + device_name + "/e";
	publish(topic.c_str(), json_text);
}

void setup() {
  Serial.begin(115200);
	Serial.printf("SETUP: Station booting.\n\r");
	settings_setup();
	wifi_setup();
	setup_mqtt();
	events_setup();
	Serial.printf("SETUP: Station ready.\n\r");
}

void loop() {
	log_wifi();
	connect_mqtt();
	ble_scan();
	events_loop();
	settings_loop();
}
