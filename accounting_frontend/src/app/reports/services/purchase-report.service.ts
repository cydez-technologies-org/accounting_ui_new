import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../../shared/constants/api.constants';

// ============== Day Book DTOs ==============
export interface PurchaseDayBookItemDto {
  invoiceDate: string;
  invoiceType: string;
  invoiceNo: string;
  refNo: string;
  mop: string;
  party: string;
  gstin: string;
  taxType: string;
  contactNo: string;
  remarks: string;
  emailId: string;
  address: string;
  grossAmount: number;
  discount: number;
  taxableAmount: number;
  exempted: number;
  taxAmount: number;
  roundOff: number;
  cashDiscount: number;
  cashAmount: number;
  cardAmount: number;
  creditAmount: number;
  billAmount: number;
}

export interface PurchaseDayBookSummaryDto {
  totalGrossAmount: number;
  totalDiscount: number;
  totalTaxableAmount: number;
  totalExempted: number;
  totalTaxAmount: number;
  totalRoundOff: number;
  totalCashDiscount: number;
  totalCashAmount: number;
  totalCardAmount: number;
  totalCreditAmount: number;
  totalBillAmount: number;
  totalRecords: number;
}

export interface PurchaseDayBookResponse {
  items: PurchaseDayBookItemDto[];
  summary: PurchaseDayBookSummaryDto;
}

export interface PurchaseDayBookParams {
  vendorId?: number;
  branchId?: number;
  fromDate: string;
  toDate: string;
}

// ============== Item Details DTOs ==============
export interface PurchaseItemDetailsItemDto {
  invDate: string;
  invNo: string;
  vendorCode: string;
  vendorName: string;
  itemCode: string;
  itemName: string;
  price: number;
  quantity: number;
  totalAmount: number;
}

export interface PurchaseItemDetailsSummaryDto {
  totalQuantity: number;
  totalAmount: number;
  totalRecords: number;
}

export interface PurchaseItemDetailsResponse {
  items: PurchaseItemDetailsItemDto[];
  summary: PurchaseItemDetailsSummaryDto;
}

export interface PurchaseItemDetailsParams {
  branchId?: number;
  itemId?: number;
  variantId?: number;
  vendorId?: number;
  fromDate: string;
  toDate: string;
}

// ============== Category Details DTOs ==============
export interface PurchaseCategoryDetailsItemDto {
  itemCode: string;
  itemName: string;
  category: string;
  manufacturer: string;
  price: number;
  quantity: number;
  totalAmount: number;
}

export interface PurchaseCategoryDetailsSummaryDto {
  totalQuantity: number;
  totalAmount: number;
  totalRecords: number;
}

export interface PurchaseCategoryDetailsResponse {
  items: PurchaseCategoryDetailsItemDto[];
  summary: PurchaseCategoryDetailsSummaryDto;
}

export interface PurchaseCategoryDetailsParams {
  branchId?: number;
  categoryId?: number;
  fromDate: string;
  toDate: string;
}

// ============== Manufacturer Details DTOs ==============
export interface PurchaseManufacturerDetailsItemDto {
  itemCode: string;
  itemName: string;
  category: string;
  manufacturer: string;
  price: number;
  quantity: number;
  totalAmount: number;
}

export interface PurchaseManufacturerDetailsSummaryDto {
  totalQuantity: number;
  totalAmount: number;
  totalRecords: number;
}

export interface PurchaseManufacturerDetailsResponse {
  items: PurchaseManufacturerDetailsItemDto[];
  summary: PurchaseManufacturerDetailsSummaryDto;
}

export interface PurchaseManufacturerDetailsParams {
  branchId?: number;
  manufacturerId?: number;
  fromDate: string;
  toDate: string;
}

// ============== Purchase Return Detail DTOs ==============
export interface PurchaseReturnDetailRowDto {
  invoiceDate: string;
  invoiceType: string;
  invoiceNo: string;
  purchaseInvoiceNo: string;
  mop: string;
  vendor: string;
  taxType: string;
  contactNo: string;
  address: string;
  grossAmount: number;
  discount: number;
  taxableAmount: number;
  cgstAmount: number;
  sgstAmount: number;
  igstAmount: number;
  roundOff: number;
  billAmount: number;
  productCode: string;
  productName: string;
  variantName: string | null;
  barcode: string;
  quantity: number;
  unit: string;
  price: number;
  gstPercent: number;
  amount: number;
  itemDiscount: number;
  taxable: number;
  tax: number;
  netAmount: number;
}

export interface PurchaseReturnDetailTotalDto {
  grossAmount: number;
  discount: number;
  taxableAmount: number;
  cgstAmount: number;
  sgstAmount: number;
  igstAmount: number;
  roundOff: number;
  billAmount: number;
  totalQuantity: number;
  totalAmount: number;
  totalTaxable: number;
  totalTax: number;
}

export interface PurchaseReturnDetailResponse {
  fromDate: string;
  toDate: string;
  branchId: number | null;
  rows: PurchaseReturnDetailRowDto[];
  total: PurchaseReturnDetailTotalDto;
}

@Injectable({
  providedIn: 'root'
})
export class PurchaseReportService {
  private readonly resourceUrl = `${API_BASE_URL}/Purchase`;

  constructor(private readonly http: HttpClient) { }

  /**
   * Get purchase day book report
   * @param params - Filter parameters including vendorId, branchId, fromDate, toDate
   */
  getDayBook(params: PurchaseDayBookParams): Observable<PurchaseDayBookResponse> {
    const httpParams = this.buildHttpParams(params);
    return this.http.get<PurchaseDayBookResponse>(`${this.resourceUrl}/day-book`, { params: httpParams });
  }

  /**
   * Get purchase item details report
   * @param params - Filter parameters including branchId, itemId, vendorId, fromDate, toDate
   */
  getItemDetails(params: PurchaseItemDetailsParams): Observable<PurchaseItemDetailsResponse> {
    const httpParams = this.buildHttpParams(params);
    return this.http.get<PurchaseItemDetailsResponse>(`${this.resourceUrl}/item-details`, { params: httpParams });
  }

  /**
   * Get purchase category details report
   * @param params - Filter parameters including branchId, categoryId, fromDate, toDate
   */
  getCategoryDetails(params: PurchaseCategoryDetailsParams): Observable<PurchaseCategoryDetailsResponse> {
    const httpParams = this.buildHttpParams(params);
    return this.http.get<PurchaseCategoryDetailsResponse>(`${this.resourceUrl}/category-details`, { params: httpParams });
  }

  /**
   * Get purchase manufacturer details report
   * @param params - Filter parameters including branchId, manufacturerId, fromDate, toDate
   */
  getManufacturerDetails(params: PurchaseManufacturerDetailsParams): Observable<PurchaseManufacturerDetailsResponse> {
    const httpParams = this.buildHttpParams(params);
    return this.http.get<PurchaseManufacturerDetailsResponse>(`${this.resourceUrl}/manufacturer-details`, { params: httpParams });
  }

  getPurchaseReturnDetail(fromDate: string, toDate: string, branchId?: number | null): Observable<PurchaseReturnDetailResponse> {
    const params: Record<string, any> = { fromDate, toDate };
    if (branchId) params['branchId'] = branchId;
    const httpParams = this.buildHttpParams(params);
    return this.http.get<PurchaseReturnDetailResponse>(`${API_BASE_URL}/Reports/PurchaseReturnDetail`, { params: httpParams });
  }

  /**
   * Helper method to build HttpParams from an object, filtering out null/undefined values
   */
  private buildHttpParams(params: Record<string, any>): HttpParams {
    let httpParams = new HttpParams();
    
    Object.keys(params).forEach(key => {
      const value = params[key];
      if (value !== null && value !== undefined) {
        httpParams = httpParams.set(key, value.toString());
      }
    });
    
    return httpParams;
  }
}
