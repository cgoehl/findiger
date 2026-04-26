<script context="module" lang="ts">
	export interface IMqttMessage {
		topic: string;
		payload: object;
	}
</script>

<script lang="ts">
	import { browser } from '$app/environment';
	import * as mqtt from 'mqtt';

	export let onMessage = (_: IMqttMessage) => {};

	if (browser) {
		const client = mqtt.connect(location.origin.replace(/^http/, 'ws') + '/api/mqtt');
		client.on('connect', function () {
			client.subscribe('tracking/floorplan', function (err) {
				err && console.error(err);
			});
		});

		client.on('message', function (topic, message) {
			console.debug(topic, message.toString());
			onMessage({ topic, payload: <object>JSON.parse(message.toString()) });
		});
	}
</script>
