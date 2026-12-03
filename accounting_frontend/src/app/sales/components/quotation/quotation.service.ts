import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

export interface QuotationItem {
  itemId: number;
  variantId?: number | null;
  multiplier?: number;
  quantity: number;
  rate: number;
  tax: number;
  amount: number;
}

export interface CreateQuotation {
  customerId: number | null;
  branchId: number | null;
  quotationDate: string;
  subTotal: number;
  taxAmount: number;
  grandTotal: number;
  remarks?: string;
  items: QuotationItem[];
}

export interface UpdateQuotation {
  quotationId: number;
  customerId: number | null;
  quotationDate: string;
  subTotal: number;
  taxAmount: number;
  grandTotal: number;
  remarks?: string;
  items: QuotationItem[];
}

@Injectable({ providedIn: 'root' })
export class QuotationService {
  constructor(private http: HttpClient) {}

  createQuotation(dto: CreateQuotation): Observable<{ quotationId: number }> {
    return this.http.post<{ quotationId: number }>(`${API_BASE_URL}/Quotation/add`, dto);
  }

  updateQuotation(dto: UpdateQuotation): Observable<any> {
    return this.http.put<any>(`${API_BASE_URL}/Quotation/update`, dto);
  }

  getQuotation(id: number): Observable<any> {
    return this.http.get<any>(`${API_BASE_URL}/Quotation/${id}`);
  }

  getQuotations(): Observable<any[]> {
    return this.http.get<any[]>(`${API_BASE_URL}/Quotation`);
  }

  deleteQuotation(id: number): Observable<any> {
    return this.http.delete<any>(`${API_BASE_URL}/Quotation/${id}`);
  }
}
