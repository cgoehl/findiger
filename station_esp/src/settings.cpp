#include "settings.h"
#include <Preferences.h>
#include <CommandParser.h>

typedef CommandParser<> Parser;
static Parser parser;
static Preferences prefs;



std::string settings_read_string(const char* key) {
	prefs.begin("station");
	auto value = prefs.getString(key, "");
	prefs.end();
	return value.c_str();
}

void settings_write_string(const char* key, std::string value) {
	prefs.begin("station");
	if (prefs.putString(key, value.c_str()) == 0) {
		Serial.printf("SETTINGS: Write failed: %s=%s\n\r", key, value.c_str());
	} else {
		Serial.printf("SETTINGS: Written: %s=%s\n\r", key, value.c_str());
	}
	prefs.end();
}

static bool seed_needed(const char* key) {
	prefs.begin("station");
	auto needed = !prefs.isKey(key);
	prefs.end();
	return needed;
}

static void seed_string(const char* key, std::string default_value) {
	if (seed_needed(key)) {
		settings_write_string(key, default_value);
		Serial.printf("SETTINGS: Seed %s=%s\n\r", key, default_value.c_str());
	}
}

int settings_read_int(const char* key) {
	prefs.begin("station");
	auto value = prefs.getInt(key, INT_MIN);
	prefs.end();
	return value;
}

void settings_write_int(const char* key, int value) {
	prefs.begin("station");
	if (prefs.putInt(key, value) == 0) {
		Serial.printf("SETTINGS: Write failed: %s=%d\n\r", key, value);
	} else {
		Serial.printf("SETTINGS: Written: %s=%d\n\r", key, value);
	}
	prefs.end();
}

static void seed_int(const char* key, int default_value) {
	if (seed_needed(key)) {
		settings_write_int(key, default_value);
		Serial.printf("SETTINGS: Seed %s=%d\n\r", key, default_value);
	}
}



static void settings_write_command(Parser::Argument *args, char *response) {
  Serial.print("string: "); Serial.println(args[0].asString);
  Serial.print("double: "); Serial.println(args[1].asDouble);
  Serial.print("int64: "); Serial.println(args[2].asInt64);
  Serial.print("uint64: "); Serial.println(args[3].asUInt64);
  strlcpy(response, "success", Parser::MAX_RESPONSE_SIZE);
}

static void settings_read_command(Parser::Argument *args, char *response) {
	auto key = args[0].asString;
	if (std::string(key) == SETTING_MQTT_PORT) {
		auto number = settings_read_int(key);
		snprintf(response, Parser::MAX_RESPONSE_SIZE, "%d", number);
	} else {
		auto string = settings_read_string(key);
		snprintf(response, Parser::MAX_RESPONSE_SIZE, "%s", string.c_str());
	}
}

static void settings_write_string_command(Parser::Argument *args, char *response) {
	auto key = args[0].asString;
	auto value = args[1].asString;
	if (std::string(key) == SETTING_MQTT_PORT) {
		snprintf(response, Parser::MAX_RESPONSE_SIZE, "TypeError: Use write_int");
	}
	settings_write_string(key, value);
}

static void settings_write_int_command(Parser::Argument *args, char *response) {
	auto key = args[0].asString;
	auto value = args[1].asInt64;
	if (std::string(key) != SETTING_MQTT_PORT) {
		snprintf(response, Parser::MAX_RESPONSE_SIZE, "TypeError: Use write");
	}
	settings_write_int(key, value);
}

static void settings_reboot_command(Parser::Argument *args, char *response) {
	Serial.printf("ESP: Rebooting...\n\r");
	ESP.restart();
}

static void settings_factory_reset_command(Parser::Argument *args, char *response) {
	prefs.begin("station");
	prefs.clear();
	prefs.end();
	Serial.printf("SETTINGS: Reset.\n\r");
}

std::string settings_command(std::string command_line) {
	char response[Parser::MAX_RESPONSE_SIZE];
	parser.processCommand(command_line.c_str(), response);
	return response;
}

static char serial_line[128] = "";
static char serial_index=0;
void settings_loop() {
	while(Serial.available()) {
		char c = Serial.read();
		Serial.print(c);
		bool is_eol = c == '\n' || c == '\r';
		if (is_eol) {
			serial_line[serial_index] = '\0';
			if (strlen(serial_line) > 0) {
				Serial.printf("SERIAL_COMMAND: '%s'\n\r", serial_line);
				Serial.println(settings_command(serial_line).c_str());
			}
		} else {
			serial_line[serial_index] = c;
			serial_index++;
		}

		if(is_eol || serial_index > 126) {
			serial_index = 0;
		}
	}
}


void settings_setup() {
	seed_string(SETTING_WIFI_SSID, "WIFI_SSID");
	seed_string(SETTING_WIFI_PASSWORD, "WIFI_PASSWORD");
	seed_string(SETTING_MQTT_SERVER, "MQTT_SERVER");
	seed_string(SETTING_MQTT_PASSWORD, "MQTT_PASSWORD");
	seed_int(SETTING_MQTT_PORT, 1883);
	seed_string(SETTING_MQTT_META, "{}");

	parser.registerCommand("read", "s", &settings_read_command);
	parser.registerCommand("write", "ss", &settings_write_string_command);
	parser.registerCommand("write_int", "si", &settings_write_int_command);

	parser.registerCommand("reboot", "", &settings_reboot_command);
	parser.registerCommand("reset", "", &settings_factory_reset_command);
}
