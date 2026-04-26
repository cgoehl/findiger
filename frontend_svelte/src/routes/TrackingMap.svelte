<script lang="ts" context="module">
	export interface IBeaconId {
		Id: string;
	}

	export interface ITrackedBeacon {
		Beacon: IBeaconId;
		Coordinate: {
			X: number;
			Y: number;
		};
	}

	export interface IFloorplanDto {
		TimeStamp: string;
		LostEmitters: IBeaconId[];
		TrackedEmitters: ITrackedBeacon[];
	}
</script>

<script lang="ts">
	import VectorSource from 'ol/source/Vector';
	import Map from './Map.svelte';
	import MqttConnection, { type IMqttMessage } from './MqttConnection.svelte';
	import Feature from 'ol/Feature';
	import { Point } from 'ol/geom';
	import Page from './+page.svelte';

	const featureSource = new VectorSource();

	const onMessage = (message: IMqttMessage) => {

		const removeById = (id: string) => {
			const f = featureSource.getFeatureById(id);
			f && featureSource.removeFeature(f);
		};

		console.trace(message);

		const payload = <IFloorplanDto>message.payload;
		payload.TrackedEmitters.forEach((tracked) => {
			const f = new Feature({
				geometry: new Point([tracked.Coordinate.X, tracked.Coordinate.Y]),
				name: tracked.Beacon.Id
			});
			f.setId(tracked.Beacon.Id);
			removeById(tracked.Beacon.Id);
			featureSource.addFeature(f);
		});
		payload.LostEmitters.forEach((lost) => {
			removeById(lost.Id);
		});

		const points = featureSource
			.getFeatures()
			.flatMap((f) => (f.getGeometry() as Point).getFlatCoordinates());
		console.debug(points);
	};
</script>

<div>
	<Map center={[1215596, 6428273]} zoom={19} rotation={1.58 * Math.PI} {featureSource} />
	<MqttConnection {onMessage} />
</div>
