import { writable } from 'svelte/store';
import type { Writable } from 'svelte/store';
import { postRequest } from '../common/request';
import { browser } from '$app/environment';

let persistedUser = browser && localStorage.getItem('user')
export const userStore: Writable<null | AccountDto> = writable(persistedUser ? JSON.parse(persistedUser) : null);

if (browser) {
	userStore.subscribe(u => localStorage.user = JSON.stringify(u));
}

export interface LoginDto {
	username: string,
	password: string,
};

export interface AccountDto {
	expiration: string,
	token: string,
}

export const fetchLogin = async (body: LoginDto): Promise<AccountDto> => {
	return await postRequest<AccountDto>('/api/authenticate/login', body);
}