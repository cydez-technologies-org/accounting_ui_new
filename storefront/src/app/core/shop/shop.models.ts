/**
 * Response of `GET /api/OnlineStore/public/resolve?host=<host>` (backend: `ResolvedShopDto`, 404 when no shop).
 *
 * `branch` is set when the host belongs to one branch (`kumarbakery-thrissur.interface360.in`);
 * it is null for the store's own host (`kumarbakery.interface360.in`), which shows the branch picker.
 */
export interface ResolvedShop {
  storeId: number;
  storeName: string;
  logoUrl: string | null;
  description: string | null;
  bannerImageUrl: string | null;
  contactPhone: string | null;
  branch: ShopBranch | null;
  /** Online-enabled branches of the store, for the branch picker. */
  branches: ShopBranch[];
}

export interface ShopBranch {
  branchId: number;
  branchName: string;
  city: string | null;
  /** Full subdomain of the branch site, e.g. `kumarbakery-thrissur`. */
  subdomain: string;
}

export type ShopContextState =
  | { status: 'loading' }
  | { status: 'ready'; shop: ResolvedShop }
  /** No store or branch is registered for this host, or its online store is switched off. */
  | { status: 'not-found'; host: string }
  /** The backend could not be reached or returned an unexpected error. */
  | { status: 'error'; host: string };
