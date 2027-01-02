/** `GET/POST/PUT /api/BuyerAddress`: a saved delivery address of the signed-in shopper. */
export interface BuyerAddress {
  id: number;
  receiverName: string;
  receiverPhone: string;
  houseFlatFloor: string;
  buildingStreet: string | null;
  areaLocality: string;
  city: string | null;
  state: string | null;
  pincode: string | null;
  latitude: number | null;
  longitude: number | null;
  /** "Home", "Work" or "Other". */
  saveAs: string;
  deliveryInstructions: string | null;
  isDefault: boolean;
}

export type BuyerAddressInput = Omit<BuyerAddress, 'id'>;

/** `GET /api/OnlineStore/public/delivery-options/{branchId}`. */
export interface DeliveryOptions {
  /** Cheapest covering rule per method (local delivery first, then courier). */
  delivery: DeliveryOption[];
  /** Set when the branch allows store pickup. */
  pickup: PickupOption | null;
  /** No rule matched, but a radius rule might once the address has a location. */
  needsLocation: boolean;
  hasDeliveryRules: boolean;
}

export interface DeliveryOption {
  ruleId: number;
  deliveryMethod: 'LocalDelivery' | 'Courier' | string;
  areaName: string;
  deliveryCharge: number;
  handlingFee: number;
  deliveryTimeText: string | null;
  minimumOrderAmount: number;
  meetsMinimum: boolean;
}

export interface PickupOption {
  branchName: string | null;
  address: string;
  readyText: string | null;
}

/** What the shopper chose on the delivery step, kept for the review step (per branch, this tab only). */
export type CheckoutChoice =
  | { mode: 'delivery'; addressId: number; ruleId: number; method: string; fee: number; timeText: string | null }
  | { mode: 'pickup' };

export const INDIAN_STATES = [
  'Andhra Pradesh', 'Arunachal Pradesh', 'Assam', 'Bihar', 'Chhattisgarh', 'Goa', 'Gujarat',
  'Haryana', 'Himachal Pradesh', 'Jharkhand', 'Karnataka', 'Kerala', 'Madhya Pradesh',
  'Maharashtra', 'Manipur', 'Meghalaya', 'Mizoram', 'Nagaland', 'Odisha', 'Punjab',
  'Rajasthan', 'Sikkim', 'Tamil Nadu', 'Telangana', 'Tripura', 'Uttar Pradesh',
  'Uttarakhand', 'West Bengal',
  'Andaman and Nicobar Islands', 'Chandigarh', 'Dadra and Nagar Haveli and Daman and Diu',
  'Delhi', 'Jammu and Kashmir', 'Ladakh', 'Lakshadweep', 'Puducherry',
];

/** `POST /api/StorefrontCheckout/quote`: the order as the server would price it now. */
export interface CheckoutQuote {
  lines: QuoteLine[];
  itemCount: number;
  mrpTotal: number;
  subTotal: number;
  savings: number;
  /** GST added on top of tax-exclusive prices (part of the total). */
  taxAmount: number;
  /** GST already inside tax-inclusive prices. */
  taxIncludedAmount: number;
  deliveryFee: number;
  handlingFee: number;
  totalAmount: number;
  fulfilment: 'Delivery' | 'Pickup';
  deliveryAreaId: number | null;
  deliveryMethod: string | null;
  deliveryTimeText: string | null;
  address: BuyerAddress | null;
  pickup: PickupOption | null;
  minimumOrderAmount: number;
  acceptCOD: boolean;
  acceptOnlinePayment: boolean;
  problems: string[];
  isValid: boolean;
}

export interface QuoteLine {
  catalogItemId: number;
  variantId: number | null;
  name: string;
  variantLabel: string | null;
  unitLabel: string | null;
  imageUrl: string | null;
  unitPrice: number;
  mrp: number | null;
  quantity: number;
  lineTotal: number;
  taxPercent: number;
  taxInclusive: boolean;
  stock: number;
  problem: string | null;
  /**
   * Null when the line can be ordered. Unavailable / ChooseOption / NoPrice: price and stock aren't known.
   * OutOfStock / LowStock / TooMany: price and stock are current.
   */
  problemCode: 'Unavailable' | 'ChooseOption' | 'NoPrice' | 'OutOfStock' | 'LowStock' | 'TooMany' | null;
}

export interface QuoteRequest {
  branchId: number;
  fulfilment: 'Delivery' | 'Pickup';
  addressId: number | null;
  deliveryAreaId: number | null;
  lines: { catalogItemId: number; variantId: number | null; quantity: number }[];
}

/** `POST /api/StorefrontCheckout/pay`: the quote request plus what the shopper saw and wrote. */
export interface PayRequest extends QuoteRequest {
  expectedTotal: number;
  note: string | null;
}

/** What Razorpay's payment window needs. */
export interface PayStart {
  reference: string;
  /** This same order was just paid already: show it, don't pay again. */
  alreadyPaid: boolean;
  keyId: string;
  razorpayOrderId: string;
  amountPaise: number;
  currency: string;
  shopName: string;
  customerName: string | null;
  customerPhone: string | null;
}

/** `GET /api/StorefrontCheckout/pay/{reference}`. */
export interface PayStatus {
  reference: string;
  status: 'Created' | 'Paid' | 'Expired';
  amount: number;
  razorpayPaymentId: string | null;
  order: PlacedOrder | null;
}

export interface PlacedOrder {
  id: number;
  orderNumber: string;
  status: 'Pending' | 'Confirmed' | 'Processing' | 'OutForDelivery' | 'Delivered' | 'Cancelled';
  deliveryFee: number;
  handlingFee: number;
  taxAmount: number;
  totalAmount: number;
  fulfilment: 'Delivery' | 'Pickup';
  deliveryTimeText: string | null;
  receiverName: string;
  deliveryAddress: string;
  placedAt: string;
  items: { itemName: string; variantLabel: string | null; quantity: number; lineTotal: number }[];
}
