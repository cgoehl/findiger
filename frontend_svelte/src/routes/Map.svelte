<script lang="ts">
	import Map from 'ol/Map';
	import View from 'ol/View';
	import { OSM, Vector as VectorSource } from 'ol/source.js';
	import { Tile as TileLayer, Vector as VectorLayer } from 'ol/layer.js';
	import Draw from 'ol/interaction/Draw.js';
	import type { Point } from 'ol/geom';
	import {transform } from 'ol/proj.js';

	//props
	export let zoom = 1;
	export let center = [0, 0];
	export let rotation = 0;

	export let featureSource = new VectorSource({ wrapX: false });

	let viewDiv = 'openlayersmap';
	let map: Map | null = null;
	let drawIndex = 0;

	const setupMap = (_: any, _id: string) => {
		const vectorSource = new VectorSource({ wrapX: false });

		const vectorLayer = new VectorLayer({
			source: vectorSource
		});

		map = new Map({
			target: _id,
			layers: [
				new TileLayer({
					source: new OSM()
				}),
				vectorLayer,
				new VectorLayer({ source: featureSource })
			],
			view: new View({
				center: center,
				rotation,
				zoom
			})
		});

		const draw = new Draw({
			source: vectorSource,
			type: 'Point'
		});
		draw.on('drawend', (e) => {
			const point = (e.feature.getGeometry() as Point).getFlatCoordinates();
			const idx = drawIndex++;
			console.log(`${idx} [${Math.round(point[0])},${Math.round(point[1])}]`);
		});
		map?.addInteraction(draw);

		return {
			destroy() {
				if (map) {
					map.setTarget(undefined);
					map = null;
				}
			}
		};
	};
</script>

<div id={viewDiv} class="map" use:setupMap={viewDiv} />

<style>
	.map {
		width: 100%;
		height: 800px;
	}
</style>
