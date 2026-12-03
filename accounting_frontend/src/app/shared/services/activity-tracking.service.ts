import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { API_BASE_URL } from '../constants/api.constants';

@Injectable({ providedIn: 'root' })
export class ActivityTrackingService {
  constructor(private http: HttpClient) {}

  private track(action: string, description: string, entityType?: string, entityId?: string): void {
    this.http.post(`${API_BASE_URL}/ActivityLog/track`, {
      action, description, entityType, entityId
    }).subscribe({ error: () => {} }); // Fire and forget
  }

  // ── Print Actions ──
  logPrintReceipt(billNo: string, amount: number, invoiceType: string = 'Sales'): void {
    this.track('PrintReceipt', `Printed ${invoiceType} receipt #${billNo} (₹${amount})`, invoiceType, billNo);
  }

  logPrintInvoice(billNo: string, amount: number): void {
    this.track('PrintInvoice', `Printed invoice #${billNo} (₹${amount})`, 'Invoice', billNo);
  }

  logPrintKot(kotNo: string): void {
    this.track('PrintKOT', `Printed KOT #${kotNo}`, 'KOT', kotNo);
  }

  // ── Discount Actions ──
  logDiscountApplied(billNo: string, discountPercent: number, discountAmount: number, totalBefore: number): void {
    this.track('ApplyDiscount',
      `Applied ${discountPercent}% discount (₹${discountAmount}) on bill #${billNo}. Total before: ₹${totalBefore}`,
      'Sale', billNo);
  }

  // ── Price Override ──
  logPriceOverride(itemName: string, originalRate: number, newRate: number): void {
    this.track('PriceOverride',
      `Changed price of "${itemName}" from ₹${originalRate} to ₹${newRate}`,
      'Item', itemName);
  }

  // ── Delete Actions ──
  logDeleteInvoice(billNo: string, amount: number): void {
    this.track('DeleteInvoice', `Deleted invoice #${billNo} (₹${amount})`, 'Invoice', billNo);
  }

  logDeletePurchase(purchaseNo: string, amount: number): void {
    this.track('DeletePurchase', `Deleted purchase #${purchaseNo} (₹${amount})`, 'Purchase', purchaseNo);
  }

  // ── KOT Cancel ──
  logCancelKotItem(kotNo: string, itemName: string, reason: string): void {
    this.track('CancelKOTItem', `Cancelled item "${itemName}" from KOT #${kotNo}. Reason: ${reason}`, 'KOT', kotNo);
  }

  logCancelKot(kotNo: string, reason: string): void {
    this.track('CancelKOT', `Cancelled full KOT #${kotNo}. Reason: ${reason}`, 'KOT', kotNo);
  }

  // ── Sales Return ──
  logSalesReturn(invoiceNo: string, returnAmount: number): void {
    this.track('SalesReturn', `Sales return on invoice #${invoiceNo} (₹${returnAmount})`, 'SalesReturn', invoiceNo);
  }

  // ── Cash Drawer ──
  logCashDrawerOpen(): void {
    this.track('CashDrawerOpen', 'Cash drawer opened manually', 'POS', '');
  }
}
