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
