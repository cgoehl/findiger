#pragma once

#include <string>

void settings_setup();

std::string settings_read_string(const char* key);
void settings_write_string(const char* key, std::string value);

int settings_read_int(const char* key);
void settings_write_int(const char* key, int value);

std::string settings_command(std::string command_line);
void settings_loop();

#define SETTING_WIFI_SSID "WIFI_SSID"
#define SETTING_WIFI_PASSWORD "WIFI_PASSWORD"

#define SETTING_MQTT_SERVER "MQTT_SERVER"
#define SETTING_MQTT_PASSWORD "MQTT_PASSWORD"
#define SETTING_MQTT_PORT "MQTT_PORT"
#define SETTING_MQTT_META "MQTT_META"

