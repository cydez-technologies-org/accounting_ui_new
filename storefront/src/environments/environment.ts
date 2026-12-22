export const environment = {
  production: true,

  /** Base domain that shop subdomains live under, e.g. `kumarbakery-thrissur.interface360.in`. */
  baseDomain: 'interface360.in',

  /**
   * Host to resolve when the site is opened on localhost. Production never uses it:
   * there the real hostname always decides which shop is shown.
   */
  devHost: null as string | null,
};
