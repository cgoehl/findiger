
interface RequestOptions {
	method: null | 'GET' | 'PUT' | 'POST' | 'DELETE',
	body: null | object,
};

type HttpMethod = 'GET' | 'PUT' | 'POST' | 'DELETE';

async function request<T>(body: null | object, method: HttpMethod, path: string): Promise<T> {
	const response = (method === 'GET')
		? await fetch(path, {
			method,
			headers: {
				'Accept': 'application/json',
			}
		})
		: await fetch(path, {
			method,
			headers: {
				'Content-Type': 'application/json',
			},
			body: JSON.stringify(body),
		})

	if (response.ok) {
		return await response.json();
	} else {
		throw new Error(response.statusText);
	}
}

export const getRequest = async<T>(path: string): Promise<T> => await request(null, 'GET', path);
export const postRequest = async<T>(path: string, body: object): Promise<T> => await request(body, 'POST', path);
