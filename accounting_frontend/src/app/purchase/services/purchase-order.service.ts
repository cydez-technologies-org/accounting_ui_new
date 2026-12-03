import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface PurchaseOrderItemDto {
  purchaseOrderItemId: number;
  itemId: number;
  itemName: string;
  itemImageUrl?: string | null;
  itemCode: string;
  quantity: number;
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
  taxType?: string;
  lineTotal: number;
  saleTaxInclusive: boolean;
  purchaseTaxInclusive: boolean;
  variantId?: number | null;
  multiplier?: number;
  variantName?: string | null;
}

export interface PurchaseOrderHeaderDto {
  purchaseOrderId: number;
  branchId: number;
  branchName: string;
  vendorId: number;
  vendorName: string;
  orderNumber: string;
  orderDate: string;
  subTotal: number;
  taxAmount: number;
  sgstAmount: number;
  cgstAmount: number;
  igstAmount: number;
  taxType?: string;
  discountAmount: number;
  grandTotal: number;
  paymentType?: string;
  remarks?: string | null;
  createdDate: string;
  convertedToPurchaseId?: number | null;
  isConverted: boolean;
  purchaseOrderItems: PurchaseOrderItemDto[];
}

export interface PaginatedPurchaseOrderResponse {
  data: PurchaseOrderHeaderDto[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

// Alias for list component (mapped from PurchaseOrderHeaderDto)
export interface PurchaseOrderListItem {
  purchaseOrderId: number;
  orderNo: string;
  orderDate: string;
  vendorId: number;
  vendorName: string;
  branchId?: number;
  branchName?: string;
  itemCount: number;
  subTotal: number;
  taxAmount: number;
  grandTotal: number;
  status?: string;
}

export interface CreatePurchaseOrderItemDto {
  itemId: number;
  quantity: number;
  rate: number;
  saleRate?: number;
  mrp?: number;
  discountPercent?: number;
  saleTaxInclusive?: boolean;
  purchaseTaxInclusive?: boolean;
  variantId?: number | null;
  multiplier?: number;
  variantName?: string | null;
}

export interface CreatePurchaseOrderDto {
  branchId: number;
  vendorId: number;
  orderDate: string;
  subTotal?: number;
  taxAmount?: number;
  discountAmount?: number;
  grandTotal?: number;
  paymentType?: string;
  taxType?: string;
  remarks?: string | null;
  purchaseOrderItems: CreatePurchaseOrderItemDto[];
}

@Injectable({
  providedIn: 'root'
})
export class PurchaseOrderService {
  private readonly resourceUrl = `${API_BASE_URL}/PurchaseOrder`;

  constructor(private readonly http: HttpClient) { }

  // Get paginated purchase orders
  getPurchaseOrdersPaginated(page: number = 1, pageSize: number = 20): Observable<PaginatedPurchaseOrderResponse> {
    const params = new HttpParams()
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());
    return this.http.get<PaginatedPurchaseOrderResponse>(this.resourceUrl, { params });
  }

  // Search purchase orders
  searchPurchaseOrders(search: string, page: number = 1, pageSize: number = 20): Observable<PaginatedPurchaseOrderResponse> {
    const params = new HttpParams()
      .set('search', search)
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());
    return this.http.get<PaginatedPurchaseOrderResponse>(`${this.resourceUrl}/search`, { params });
  }

  // Get all purchase orders
  getPurchaseOrders(): Observable<PurchaseOrderHeaderDto[]> {
    return this.http.get<PurchaseOrderHeaderDto[]>(this.resourceUrl);
  }

  // Get purchase order by ID
  getPurchaseOrder(id: number): Observable<PurchaseOrderHeaderDto> {
    return this.http.get<PurchaseOrderHeaderDto>(`${this.resourceUrl}/${id}`);
  }

  // Create purchase order
  createPurchaseOrder(payload: CreatePurchaseOrderDto): Observable<PurchaseOrderHeaderDto> {
    return this.http.post<PurchaseOrderHeaderDto>(this.resourceUrl, payload);
  }

  // Update purchase order
  updatePurchaseOrder(id: number, payload: CreatePurchaseOrderDto): Observable<PurchaseOrderHeaderDto> {
    return this.http.put<PurchaseOrderHeaderDto>(`${this.resourceUrl}/${id}`, payload);
  }

  // Delete purchase order
  deletePurchaseOrder(id: number): Observable<void> {
    return this.http.delete<void>(`${this.resourceUrl}/${id}`);
  }

  // Convert purchase order to purchase
  convertToPurchase(id: number, dto: CreatePurchaseOrderDto): Observable<any> {
    return this.http.post<any>(`${this.resourceUrl}/${id}/convert-to-purchase`, dto);
  }

  // Filter purchase orders
  filterPurchaseOrders(
    page: number = 1,
    pageSize: number = 20,
    vendorId?: number | null,
    branchId?: number | null,
    orderNumber?: string | null,
    orderDate?: string | null
  ): Observable<PaginatedPurchaseOrderResponse> {
    let params = new HttpParams()
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());

    if (vendorId) {
      params = params.set('vendorId', vendorId.toString());
    }
    if (branchId) {
      params = params.set('branchId', branchId.toString());
    }
    if (orderNumber?.trim()) {
      params = params.set('orderNumber', orderNumber.trim());
    }
    if (orderDate) {
      params = params.set('orderDate', orderDate);
    }

    return this.http.get<PaginatedPurchaseOrderResponse>(`${this.resourceUrl}/filter`, { params });
  }
}
