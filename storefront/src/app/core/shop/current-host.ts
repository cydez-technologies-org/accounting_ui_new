import { DOCUMENT } from '@angular/common';
import { inject } from '@angular/core';
import { environment } from '../../../environments/environment';

const LOCAL_HOSTS = new Set(['localhost', '127.0.0.1', '::1', '[::1]']);

/**
 * The host whose shop this page shows, lowercased and without port.
 *
 * Works in the browser and during SSR: on the server, Angular builds `document.location`
 * from the request URL, so the reverse proxy must pass the original `Host` header through.
 *
 * In development only (`environment.production === false`):
 * - `?host=kumarbakery-thrissur` or `?host=kumarbakery-thrissur.interface360.in` picks the shop;
 * - otherwise, on localhost, `environment.devHost` is used.
 */
export function currentHost(): string {
  const location = inject(DOCUMENT).location;
  const hostname = normalize(location.hostname);

  if (!environment.production) {
    const override = new URLSearchParams(location.search).get('host');
    if (override) {
      return withBaseDomain(normalize(override));
    }
    if (LOCAL_HOSTS.has(hostname) && environment.devHost) {
      return withBaseDomain(normalize(environment.devHost));
    }
  }

  return hostname;
}

function normalize(host: string): string {
  return host.trim().toLowerCase().replace(/\.$/, '');
}

/** `kumarbakery-thrissur` → `kumarbakery-thrissur.interface360.in`; full hosts are left as they are. */
function withBaseDomain(host: string): string {
  return host.includes('.') ? host : `${host}.${environment.baseDomain}`;
}
