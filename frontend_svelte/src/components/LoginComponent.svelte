<script lang="ts">
	import { fetchLogin } from '../hooks/auth';
	import { userStore } from '../hooks/auth';

	let username = '';
	let password = '';
	let error = '';

	async function login() {
		try {
			$userStore = await fetchLogin({ username, password });
			console.log($userStore);
		} catch (e) {
			error = (<Error>e).message;
			console.log(e);
		}
	}
</script>

<form on:submit|preventDefault={login} class="flex mx-auto co-6">
	<div class="mb-3">
		<label for="username" class="form-label">Username</label>
		<input type="text" class="form-control" id="username" bind:value={username} />
	</div>

	<div class="mb-3">
		<label for="password" class="form-label">Password</label>
		<input type="password" class="form-control" id="password" bind:value={password} />
	</div>

	<button type="submit" class="btn btn-primary">Submit</button>
	<div id="error_message" class="text-danger">
		<small>{error} </small>
	</div>
</form>
