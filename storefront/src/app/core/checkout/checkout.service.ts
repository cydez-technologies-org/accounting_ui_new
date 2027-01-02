import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, PLATFORM_ID, inject } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { Observable } from 'rxjs';
import { BuyerAddress, BuyerAddressInput, CheckoutChoice, CheckoutQuote, DeliveryOptions, PayRequest, PayStart, PayStatus, QuoteRequest } from './checkout.models';

/** Checkout calls: the shopper's saved addresses, a branch's delivery options, and the choice made on the delivery step. */
@Injectable({ providedIn: 'root' })
export class CheckoutService {
  private readonly http = inject(HttpClient);
  private readonly browser = isPlatformBrowser(inject(PLATFORM_ID));

  addresses(): Observable<BuyerAddress[]> {
    return this.http.get<BuyerAddress[]>('/api/BuyerAddress');
  }

  createAddress(a: BuyerAddressInput): Observable<BuyerAddress> {
    return this.http.post<BuyerAddress>('/api/BuyerAddress', a);
  }

  updateAddress(id: number, a: BuyerAddressInput): Observable<unknown> {
    return this.http.put(`/api/BuyerAddress/${id}`, a);
  }

  deleteAddress(id: number): Observable<unknown> {
    return this.http.delete(`/api/BuyerAddress/${id}`);
  }

  deliveryOptions(branchId: number, q: { state?: string | null; lat?: number | null; lng?: number | null; subtotal?: number }): Observable<DeliveryOptions> {
    let params = new HttpParams();
    if (q.state) params = params.set('state', q.state);
    if (q.lat != null && q.lng != null) params = params.set('lat', q.lat).set('lng', q.lng);
    if (q.subtotal != null) params = params.set('subtotal', q.subtotal);
    return this.http.get<DeliveryOptions>(`/api/OnlineStore/public/delivery-options/${branchId}`, { params });
  }

  /** Prices the browser cart on the server: lines, GST, delivery charge, total and anything blocking the order. */
  quote(req: QuoteRequest): Observable<CheckoutQuote> {
    return this.http.post<CheckoutQuote>('/api/StorefrontCheckout/quote', req);
  }

  /** Starts the online payment for the order. 409 with a new `quote` when something changed; nothing is charged then. */
  pay(req: PayRequest): Observable<PayStart> {
    return this.http.post<PayStart>('/api/StorefrontCheckout/pay', req);
  }

  /** Where a payment stands; the server asks Razorpay while it isn't confirmed. */
  payStatus(reference: string): Observable<PayStatus> {
    return this.http.get<PayStatus>(`/api/StorefrontCheckout/pay/${encodeURIComponent(reference)}`);
  }

  /** The payment started from this browser's cart, kept until it is confirmed (UPI apps can reload the page). */
  pendingPayment(branchId: number): string | null {
    if (!this.browser) return null;
    try {
      return localStorage.getItem(`i360-pay-${branchId}`);
    } catch {
      return null;
    }
  }

  savePendingPayment(branchId: number, reference: string): void {
    if (!this.browser) return;
    try {
      localStorage.setItem(`i360-pay-${branchId}`, reference);
    } catch {
      /* storage blocked */
    }
  }

  /** The order exists: forget its payment and note. */
  orderPlaced(branchId: number): void {
    if (!this.browser) return;
    try {
      localStorage.removeItem(`i360-pay-${branchId}`);
      sessionStorage.removeItem(`i360-note-${branchId}`);
    } catch {
      /* storage blocked */
    }
  }

  /** The shopper's note for the shop, kept for this tab until the order is placed. */
  note(branchId: number): string {
    if (!this.browser) return '';
    try {
      return sessionStorage.getItem(`i360-note-${branchId}`) ?? '';
    } catch {
      return '';
    }
  }

  saveNote(branchId: number, note: string): void {
    if (!this.browser) return;
    try {
      sessionStorage.setItem(`i360-note-${branchId}`, note);
    } catch {
      /* storage blocked */
    }
  }

  saveChoice(branchId: number, choice: CheckoutChoice): void {
    if (!this.browser) return;
    try {
      sessionStorage.setItem(`i360-checkout-${branchId}`, JSON.stringify(choice));
    } catch {
      /* storage blocked */
    }
  }

  choice(branchId: number): CheckoutChoice | null {
    if (!this.browser) return null;
    try {
      return JSON.parse(sessionStorage.getItem(`i360-checkout-${branchId}`) ?? 'null');
    } catch {
      return null;
    }
  }
}
