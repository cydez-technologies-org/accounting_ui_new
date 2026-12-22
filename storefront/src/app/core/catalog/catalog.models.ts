/** `GET /api/OnlineCatalog/public/categories/{branchId}` */
export interface PublicCategory {
  categoryId: number;
  categoryName: string;
  itemCount: number;
}

/** One item in the public lists (`public/items/{branchId}` groups, `public/items/{branchId}/search`). */
export interface CatalogItem {
  id: number;
  name: string;
  shortDescription: string | null;
  price: number;
  mrp: number | null;
  unitLabel: string | null;
  imageUrl: string | null;
  hasVariants: boolean;
  discountPercent: number | null;
  stock: number;
  /** GST %. Missing from older API versions. */
  taxPercent?: number;
  /** True when price already includes GST. */
  taxInclusive?: boolean;
  /** Set by the search endpoint, and by `CatalogService.items` from the group it came from. */
  categoryId?: number;
  categoryName?: string;
}

export interface CatalogGroup {
  categoryId: number;
  categoryName: string;
  items: CatalogItem[];
}

export interface Paged<T> {
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
  data: T;
}

/** `GET /api/OnlineCatalog/public/item/{id}` */
export interface CatalogItemDetail {
  id: number;
  name: string;
  shortDescription: string | null;
  description: string | null;
  price: number;
  mrp: number | null;
  unitLabel: string | null;
  discountPercent: number | null;
  stock: number;
  /** GST %. Missing from older API versions. */
  taxPercent?: number;
  /** True when price already includes GST. */
  taxInclusive?: boolean;
  images: { id: number; imageUrl: string; displayOrder: number }[];
  highlights: { id: number; key: string; value: string; displayOrder: number }[];
  variants: CatalogVariant[];
}

export interface CatalogVariant {
  id: number;
  name: string;
  price: number;
  mrp: number | null;
  unitLabel: string | null;
  discountPercent: number | null;
  isAvailable: boolean;
  stock: number;
  /** GST %. Missing from older API versions. */
  taxPercent?: number;
  /** True when price already includes GST. */
  taxInclusive?: boolean;
}

/** One entry of `GET /api/OnlineStore/public/stores`: a branch's online-store settings. */
export interface BranchStoreInfo {
  storeId: number;
  branchId: number;
  storeName: string;
  branchName: string;
  address: string | null;
  city: string | null;
  state: string | null;
  minimumOrderAmount: number;
  acceptCOD: boolean;
  acceptOnlinePayment: boolean;
  /** "HH:mm:ss" */
  storeOpenTime: string | null;
  storeCloseTime: string | null;
  estimatedDeliveryMinutes: number | null;
}

/** `GET /api/OnlineStore/public/delivery-areas/{branchId}`: one delivery rule. */
export interface DeliveryRule {
  id: number;
  areaName: string;
  deliveryCharge: number;
  estimatedDeliveryMinutes: number | null;
  minimumOrderAmount: number;
  coverageType: 'Radius' | 'State' | 'AllIndia' | string;
  states: string[];
  deliveryMethod: 'LocalDelivery' | 'Courier' | string;
  deliveryTimeText: string | null;
}
