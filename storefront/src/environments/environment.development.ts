export const environment = {
  production: false,

  /** Base domain that shop subdomains live under, e.g. `kumarbakery-thrissur.interface360.in`. */
  baseDomain: 'interface360.in',

  /**
   * Host to resolve when the site is opened on localhost.
   * The default is a test branch on the DEV server (`npm run start:dev-api`).
   * Override per visit with `?host=<subdomain or full host>`, e.g. `http://localhost:4200/?host=kumarbakery-thrissur`.
   */
  devHost: 'retail-market-kottakkal.interface360.in' as string | null,
};
