import { HttpInterceptorFn } from '@angular/common/http';
import { InjectionToken, inject } from '@angular/core';

/**
 * Origin prepended to `/api` and `/uploads` requests.
 *
 * - Browser: empty. Requests stay relative and go to the shop's own host, where the
 *   reverse proxy (or `proxy.conf.json` in development) forwards them to the backend.
 * - Server (SSR): the backend's internal address, provided in `app.config.server.ts`.
 */
export const API_BASE_URL = new InjectionToken<string>('API_BASE_URL', {
  providedIn: 'root',
  factory: () => '',
});

const PROXIED_PREFIXES = ['/api/', '/uploads/'];

export const apiBaseUrlInterceptor: HttpInterceptorFn = (req, next) => {
  const base = inject(API_BASE_URL);
  if (!base || !PROXIED_PREFIXES.some((prefix) => req.url.startsWith(prefix))) {
    return next(req);
  }
  return next(req.clone({ url: base.replace(/\/+$/, '') + req.url }));
};
