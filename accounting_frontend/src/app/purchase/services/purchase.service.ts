import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface PurchaseItemDto {
  purchaseItemId: number;
  itemId: number;
  itemName: string;
  itemImageUrl: string | null;
  itemCode: string;
  quantity: number;
  returnedQuantity: number;
  availableQuantity: number;
  rate: number;
  saleRate: number;
  mrp: number;
  cost: number;
  costInc: number;
  gross: number;
  discountPercent: number;
  discountAmount: number;
  taxPercent: number;
  taxAmount: number;
  sgstAmount: number;
  cgstAmount: number;
  igstAmount: number;
  taxType: string;
  lineTotal: number;
  batchNo: string;
  receivedDate: string;
  saleTaxInclusive: boolean;
  purchaseTaxInclusive: boolean;
  variantId: number | null;
  multiplier: number;
  variantName: string | null;
}

export interface PurchaseHeaderDto {
  purchaseId: number;
  branchId: number;
  branchName: string;
  vendorId: number;
  vendorName: string;
  invoiceNumber: string;
  invoiceDate: string;
  batchNo: string;
  subTotal: number;
  taxAmount: number;
  sgstAmount: number;
  cgstAmount: number;
  igstAmount: number;
  taxType: string;
  discountAmount: number;
  grandTotal: number;
  returnedQuantityTotal: number;
  returnSubTotal: number;
  returnTaxAmount: number;
  returnGrandTotal: number;
  finalSubTotal: number;
  finalTaxAmount: number;
  finalGrandTotal: number;
  paymentType: string;
  remarks?: string | null;
  createdDate: string;
  createdByUserName?: string | null;
  purchaseItems: PurchaseItemDto[];
}

export interface CreatePurchaseItemDto {
  itemId: number;
  quantity: number;
  rate: number;
  saleRate: number;
  mrp: number;
  discountPercent: number;
  saleTaxInclusive: boolean;
  purchaseTaxInclusive: boolean;
  variantId: number | null;
  multiplier: number;
  variantName: string | null;
  serialNumbers?: string[] | null;
}

export interface CreatePurchaseDto {
  branchId: number;
  vendorId: number;
  invoiceDate: string;
  subTotal: number;
  taxAmount: number;
  discountAmount: number;
  grandTotal: number;
  paymentType: string;
  taxType: string;
  remarks?: string | null;
  purchaseItems: CreatePurchaseItemDto[];
}

export type UpdatePurchaseDto = CreatePurchaseDto;

export interface PaginatedPurchaseResponse {
  data: PurchaseHeaderDto[];
  totalCount: number;
  page: number;
  pageSize: number;
}

@Injectable({
  providedIn: 'root'
})
export class PurchaseService {
  private readonly resourceUrl = `${API_BASE_URL}/purchase`;

  constructor(private readonly http: HttpClient) { }

  getPurchases(): Observable<PurchaseHeaderDto[]> {
    return this.http.get<PurchaseHeaderDto[]>(this.resourceUrl);
  }

  /**
   * Get purchases with pagination
   */
  getPurchasesPaginated(page: number = 1, pageSize: number = 20): Observable<PaginatedPurchaseResponse> {
    const params = new HttpParams()
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());
    return this.http.get<PaginatedPurchaseResponse>(this.resourceUrl, { params });
  }

  /**
   * Search purchases by invoice number or vendor name with pagination
   */
  searchPurchases(search: string, page: number = 1, pageSize: number = 20): Observable<PaginatedPurchaseResponse> {
    const params = new HttpParams()
      .set('search', search)
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());
    return this.http.get<PaginatedPurchaseResponse>(`${this.resourceUrl}/search`, { params });
  }

  /**
   * Filter purchases by vendorId, branchId, invoiceNumber, invoiceDate (all optional) with pagination
   */
  filterPurchases(
    page: number = 1,
    pageSize: number = 20,
    vendorId?: number | null,
    branchId?: number | null,
    invoiceNumber?: string | null,
    invoiceDate?: string | null
  ): Observable<PaginatedPurchaseResponse> {
    let params = new HttpParams()
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());

    if (vendorId) {
      params = params.set('vendorId', vendorId.toString());
    }
    if (branchId) {
      params = params.set('branchId', branchId.toString());
    }
    if (invoiceNumber?.trim()) {
      params = params.set('invoiceNumber', invoiceNumber.trim());
    }
    if (invoiceDate) {
      params = params.set('invoiceDate', invoiceDate);
    }

    return this.http.get<PaginatedPurchaseResponse>(`${this.resourceUrl}/filter`, { params });
  }

  getPurchase(id: number): Observable<PurchaseHeaderDto> {
    return this.http.get<PurchaseHeaderDto>(`${this.resourceUrl}/${id}`);
  }

  getPurchaseByInvoice(invoiceNumber: string): Observable<PurchaseHeaderDto> {
    return this.http.get<PurchaseHeaderDto>(`${this.resourceUrl}/invoice/${invoiceNumber}`);
  }

  getPurchasesByVendor(vendorId: number): Observable<PurchaseHeaderDto[]> {
    return this.http.get<PurchaseHeaderDto[]>(`${this.resourceUrl}/vendor/${vendorId}`);
  }

  getPurchasesByDateRange(startDate: string, endDate: string): Observable<PurchaseHeaderDto[]> {
    const params = new HttpParams()
      .set('startDate', startDate)
      .set('endDate', endDate);

    return this.http.get<PurchaseHeaderDto[]>(`${this.resourceUrl}/date-range`, { params });
  }

  createPurchase(payload: CreatePurchaseDto): Observable<PurchaseHeaderDto> {
    return this.http.post<PurchaseHeaderDto>(this.resourceUrl, payload);
  }

  updatePurchase(id: number, payload: UpdatePurchaseDto): Observable<void> {
    return this.http.put<void>(`${this.resourceUrl}/${id}`, payload);
  }

  sendPurchaseOrderEmail(id: number): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(`${this.resourceUrl}/${id}/send-email`, {});
  }

  deletePurchase(id: number): Observable<void> {
    return this.http.delete<void>(`${this.resourceUrl}/${id}`);
  }
}
