import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../shared/constants/api.constants';

export interface CakeOrderItem {
  itemId?: number;
  cakeMasterId?: number;
  cakeName: string;
  cakeFlavour?: string;
  weight: string;
  quantity: number;
  rate: number;
  customizationCharge?: number;
  amount: number;
  remarks?: string;
  cakeDesign?: string;
  customizationDetails?: string;
  imageUrl?: string;
}

export interface CreateCakeOrder {
  branchId?: number;
  customerId?: number;
  customerName: string;
  customerPhone?: string;
  deliveryDate: string;
  deliveryTime?: string;
  advanceAmount?: number;
  advancePaymentMethod?: string;
  remarks?: string;
  items: CakeOrderItem[];
}

export interface CakeOrder {
  id: number;
  orderNo: string;
  customerName: string;
  customerPhone: string;
  orderDate: string;
  deliveryDate: string;
  deliveryTime: string;
  totalAmount: number;
  advanceAmount: number;
  balanceAmount: number;
  advancePaymentMethod: string;
  remarks: string;
  status: string;
  salesHeaderId?: number;
  itemCount: number;
  items: CakeOrderItem[];
}

@Injectable({ providedIn: 'root' })
export class CakeOrderService {
  private baseUrl = `${API_BASE_URL}/cake-orders`;

  constructor(private http: HttpClient) {}

  create(order: CreateCakeOrder): Observable<any> {
    return this.http.post(this.baseUrl, order);
  }

  getAll(status?: string, fromDate?: string, toDate?: string, branchId?: number): Observable<CakeOrder[]> {
    let params = new HttpParams();
    if (status) params = params.set('status', status);
    if (fromDate) params = params.set('fromDate', fromDate);
    if (toDate) params = params.set('toDate', toDate);
    if (branchId) params = params.set('branchId', branchId.toString());
    return this.http.get<CakeOrder[]>(this.baseUrl, { params });
  }

  getById(id: number): Observable<CakeOrder> {
    return this.http.get<CakeOrder>(`${this.baseUrl}/${id}`);
  }

  getPending(deliveryDate?: string): Observable<CakeOrder[]> {
    let params = new HttpParams();
    if (deliveryDate) params = params.set('deliveryDate', deliveryDate);
    return this.http.get<CakeOrder[]>(`${this.baseUrl}/pending`, { params });
  }

  complete(id: number, balancePaymentMethod: string, extraItems?: any[]): Observable<any> {
    const payload: any = { balancePaymentMethod };
    if (extraItems && extraItems.length > 0) {
      payload.extraItems = extraItems;
    }
    return this.http.post(`${this.baseUrl}/${id}/complete`, payload);
  }

  cancel(id: number): Observable<any> {
    return this.http.post(`${this.baseUrl}/${id}/cancel`, {});
  }
}
