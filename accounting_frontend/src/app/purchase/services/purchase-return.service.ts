import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';

import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface PaginatedPurchaseReturnResponse {
  data: PurchaseReturnDto[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface PurchaseReturnItemDto {
  purchaseReturnItemId: number;
  purchaseItemId: number;
  itemId: number;
  itemName: string;
  itemCode: string;
  quantity: number;
  rate: number;
  taxPercent: number;
  taxAmount: number;
  lineTotal: number;
  reason?: string | null;
}

export interface PurchaseReturnDto {
  purchaseReturnId: number;
  purchaseId: number;
  purchaseInvoiceNumber: string;
  purchaseInvoiceDate?: string;
  returnNumber: string;
  returnDate: string;
  vendorId: number;
  vendorName: string;
  vendorCode?: string;
  subTotal: number;
  taxAmount: number;
  grandTotal: number;
  netRefundAmount?: number;
  reason?: string | null;
  remarks?: string | null;
  paymentType?: string;
  taxType?: string;
  totalItemsReturned?: number;
  totalQuantityReturned?: number;
  createdDate: string;
  returnStatus?: string;
  purchaseReturnItems: PurchaseReturnItemDto[];
}

export interface CreatePurchaseReturnItemDto {
  itemId: number;
  quantity: number;
  reason?: string | null;
}

export interface CreatePurchaseReturnDto {
  branchId: number;
  purchaseId: number;
  returnDate: string;
  vendorId: number;
  subTotal: number;
  taxAmount: number;
  grandTotal: number;
  reason?: string | null;
  remarks?: string | null;
  paymentType: string;
  taxType: string;
  purchaseReturnItems: CreatePurchaseReturnItemDto[];
}

export type UpdatePurchaseReturnDto = CreatePurchaseReturnDto;

@Injectable({
  providedIn: 'root'
})
export class PurchaseReturnService {
  private readonly resourceUrl = `${API_BASE_URL}/PurchaseReturn`;

  constructor(private readonly http: HttpClient) {}

  getPurchaseReturns(): Observable<PurchaseReturnDto[]> {
    return this.http.get<{ data: PurchaseReturnDto[] }>(this.resourceUrl).pipe(
      map(response => response.data || [])
    );
  }

  getPurchaseReturn(id: number): Observable<PurchaseReturnDto> {
    return this.http.get<PurchaseReturnDto>(`${this.resourceUrl}/${id}`);
  }

  getByReturnNumber(returnNumber: string): Observable<PurchaseReturnDto> {
    return this.http.get<PurchaseReturnDto>(`${this.resourceUrl}/return-number/${encodeURIComponent(returnNumber)}`);
  }

  getByPurchase(purchaseId: number): Observable<PurchaseReturnDto[]> {
    return this.http.get<PurchaseReturnDto[]>(`${this.resourceUrl}/purchase/${purchaseId}`);
  }

  getByVendor(vendorId: number): Observable<PurchaseReturnDto[]> {
    return this.http.get<PurchaseReturnDto[]>(`${this.resourceUrl}/vendor/${vendorId}`);
  }

  getByDateRange(startDate: string, endDate: string): Observable<PurchaseReturnDto[]> {
    return this.http.get<PurchaseReturnDto[]>(`${this.resourceUrl}/date-range`, { params: { startDate, endDate } });
  }

  createPurchaseReturn(payload: CreatePurchaseReturnDto): Observable<PurchaseReturnDto> {
    return this.http.post<PurchaseReturnDto>(this.resourceUrl, payload);
  }

  updatePurchaseReturn(id: number, payload: UpdatePurchaseReturnDto): Observable<void> {
    return this.http.put<void>(`${this.resourceUrl}/${id}`, payload);
  }

  deletePurchaseReturn(id: number): Observable<void> {
    return this.http.delete<void>(`${this.resourceUrl}/${id}`);
  }

  // Paginated purchase returns
  getPurchaseReturnsPaginated(page: number = 1, pageSize: number = 20): Observable<PaginatedPurchaseReturnResponse> {
    const params = new HttpParams()
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());
    return this.http.get<PaginatedPurchaseReturnResponse>(this.resourceUrl, { params });
  }

  // Search purchase returns
  searchPurchaseReturns(search: string, page: number = 1, pageSize: number = 20): Observable<PaginatedPurchaseReturnResponse> {
    const params = new HttpParams()
      .set('search', search)
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());
    return this.http.get<PaginatedPurchaseReturnResponse>(`${this.resourceUrl}/search`, { params });
  }

  // Filter purchase returns
  filterPurchaseReturns(
    page: number = 1,
    pageSize: number = 20,
    vendorId?: number | null,
    branchId?: number | null,
    returnNumber?: string | null,
    returnDate?: string | null
  ): Observable<PaginatedPurchaseReturnResponse> {
    let params = new HttpParams()
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());

    if (vendorId) {
      params = params.set('vendorId', vendorId.toString());
    }
    if (branchId) {
      params = params.set('branchId', branchId.toString());
    }
    if (returnNumber?.trim()) {
      params = params.set('returnNumber', returnNumber.trim());
    }
    if (returnDate) {
      params = params.set('returnDate', returnDate);
    }

    return this.http.get<PaginatedPurchaseReturnResponse>(`${this.resourceUrl}/filter`, { params });
  }
}
