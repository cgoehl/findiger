<script>
	import { userStore } from '../hooks/auth';
	import LoginComponent from '../components/LoginComponent.svelte';
	import TrackingMap from './TrackingMap.svelte';
</script>

{#if $userStore != null}
	<TrackingMap />
{:else}
	<LoginComponent />
{/if}
