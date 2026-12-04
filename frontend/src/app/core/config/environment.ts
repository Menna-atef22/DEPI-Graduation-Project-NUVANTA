/**
 * The API is always reached through a relative path: `ng serve` proxies `/api` to https://localhost:7197
 * (see proxy.conf.json) and a production host is expected to reverse-proxy `/api` to the backend.
 */
export const environment = {
  apiBaseUrl: '/api/v1',
};
