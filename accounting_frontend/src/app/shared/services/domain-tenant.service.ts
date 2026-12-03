import { Injectable } from '@angular/core';

/**
 * Reads the current browser hostname to determine the tenant context.
 *
 * Use this service in components/guards to:
 *  - Show/hide super-admin-only UI sections
 *  - Display the distributor's branding if needed
 *
 * The actual data isolation is enforced on the backend via DistributorDomainMiddleware;
 * this service is only for frontend UI decisions.
 */
@Injectable({ providedIn: 'root' })
export class DomainTenantService {
  readonly hostname: string = globalThis.location.hostname;

  /** True when running on the configured super-admin domain (or localhost for dev). */
  readonly isSuperAdminDomain: boolean =
    this.hostname === 'admin.billex.local' ||
    this.hostname === 'admin.yourdomain.com' ||
    this.hostname === 'localhost' ||
    this.hostname === '127.0.0.1';
}
