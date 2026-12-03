import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

export interface InvoiceSummary {
  id: number;
  customerId: number;
  invoiceNumber: string;
  date: string;
  totalAmount: number;
}

export interface InvoiceFilter {
  customerId?: number | null;
  branchId?: number | null;
  fromDate?: string | null;
  toDate?: string | null;
}

@Injectable({ providedIn: 'root' })
export class InvoiceListService {
  constructor(private http: HttpClient) {}

  getInvoices(filter?: InvoiceFilter): Observable<InvoiceSummary[]> {
    let params = new HttpParams();
    if (filter?.customerId) {
      params = params.set('customerId', filter.customerId.toString());
    }
    if (filter?.branchId) {
      params = params.set('branchId', filter.branchId.toString());
    }
    if (filter?.fromDate) {
      params = params.set('fromDate', filter.fromDate);
    }
    if (filter?.toDate) {
      params = params.set('toDate', filter.toDate);
    }
    return this.http.get<InvoiceSummary[]>(`${API_BASE_URL}/Invoice`, { params });
  }

  deleteInvoice(id: number): Observable<any> {
    return this.http.delete(`${API_BASE_URL}/Pos/sale/${id}`);
  }
}
