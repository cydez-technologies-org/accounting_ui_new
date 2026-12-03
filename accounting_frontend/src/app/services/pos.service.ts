import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';
import { API_BASE_URL } from '../shared/constants/api.constants';

export interface PosItem {
  id: number;
  name: string;
  barcode: string;
  price: number;
  stock: number;
  icon?: string; // Optional icon property
}

export interface PosCustomer {
  id: number;
  name: string;
}

export interface SaleItem {
  itemId: number;
  quantity: number;
  rate: number;
  amount: number;
}

export interface PaymentDetail {
  paymentMethod: string;
  amount: number;
}

export interface Sale {
  customerId?: number | null;
  items: SaleItem[];
  paymentMethod: string;
  paymentDetails?: PaymentDetail[];
  subtotal: number;
  tax: number;
  total: number;
  billNo?: string;
  billDate?: string;
  quotationId?: number | null;
}

export interface SaleResult {
  success: boolean;
  message: string;
  saleId: number;
  billNo?: string;
}

export interface HeldCartItem {
  id: number;
  itemId: number;
  itemName: string;
  itemCode: string;
  variantId: number | null;
  variantName: string | null;
  quantity: number;
  rate: number;
  discountPercent: number;
  tax: number;
  amount: number;
  gstType: string;
  multiplier: number;
  currentStock: number;
  isAvailable: boolean;
}

export interface HeldCart {
  id: number;
  customerId: number | null;
  customerName: string | null;
  customerPhone: string | null;
  branchId: number;
  branchName: string;
  reference: string | null;
  notes: string;
  paymentMethod: string;
  heldByUserId: string;
  heldByUserName: string;
  createdAt: string;
  expiresAt: string;
  totalAmount: number;
  itemCount: number;
  items: HeldCartItem[];
}

@Injectable({ providedIn: 'root' })
export class PosService {
  constructor(private http: HttpClient) {}


  getItems(): Observable<PosItem[]> {
    // Map backend CategoryItemDto to PosItem via /api/Pos/items/all
    return this.http.get<any>(`${API_BASE_URL}/Pos/items/all?page=1&pageSize=100`).pipe(
      map((res: any) => {
        const items = res.data || [];
        return items.map((item: any) => ({
          id: item.id,
          name: item.itemName, // backend: ItemName
          barcode: item.barcode,
          price: item.salesRate, // backend: SalesRate
          stock: item.stock,
          icon: 'bi-box' // Example: Bootstrap icon class
        }));
      })
    );
  }

  getItemByBarcode(barcode: string): Observable<PosItem> {
    return this.http.get<PosItem>(`${API_BASE_URL}/pos/items/barcode/${barcode}`);
  }

  getCustomers(): Observable<PosCustomer[]> {
    return this.http.get<PosCustomer[]>(`${API_BASE_URL}/customer`);
  }

  processSale(sale: Sale): Observable<SaleResult> {
    return this.http.post<SaleResult>(`${API_BASE_URL}/pos/sale`, sale);
  }

  getHeldCarts(branchId: number, fromDate: string, toDate: string): Observable<HeldCart[]> {
    const params = new HttpParams()
      .set('branchId', branchId.toString())
      .set('fromDate', fromDate)
      .set('toDate', toDate);
    return this.http.get<HeldCart[]>(`${API_BASE_URL}/pos/held`, { params });
  }

  deleteHeldCart(id: number): Observable<any> {
    return this.http.delete(`${API_BASE_URL}/pos/held/${id}`);
  }

  getHeldCartById(id: number): Observable<any> {
    return this.http.get(`${API_BASE_URL}/pos/held/${id}`);
  }

  restoreHeldCart(id: number): Observable<any> {
    return this.http.post(`${API_BASE_URL}/pos/held/${id}/restore`, {});
  }

  searchItems(search: string, page: number = 1, pageSize: number = 30, branchId?: number): Observable<any> {
    let params = new HttpParams()
      .set('search', search)
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());
    if (branchId) {
      params = params.set('branchId', branchId.toString());
    }
    return this.http.get<any>(`${API_BASE_URL}/Pos/items/search`, { params });
  }

  getItemsByCategory(categoryId: number, page: number = 1, pageSize: number = 30, search?: string, branchId?: number): Observable<any> {
    let params = new HttpParams()
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());
    if (search) {
      params = params.set('search', search);
    }
    if (branchId) {
      params = params.set('branchId', branchId.toString());
    }
    return this.http.get<any>(`${API_BASE_URL}/Pos/categories/${categoryId}/items`, { params });
  }

  // --- Methods merged from PosSalesService ---

  getItemsPaginated(page: number = 1, pageSize: number = 10): Observable<any> {
    return this.http.get(`${API_BASE_URL}/Pos/items/all?page=${page}&pageSize=${pageSize}`);
  }

  getPosCustomers(): Observable<any> {
    return this.http.get(`${API_BASE_URL}/Pos/customers`);
  }

  getBranches(): Observable<any> {
    return this.http.get(`${API_BASE_URL}/branch`);
  }

  getCategories(branchId?: number): Observable<any> {
    let params = new HttpParams();
    if (branchId) {
      params = params.set('branchId', branchId.toString());
    }
    return this.http.get(`${API_BASE_URL}/Pos/categories`, { params });
  }

  getSaleByBillNo(billNo: string): Observable<any> {
    return this.http.get(`${API_BASE_URL}/Pos/sale/${billNo}`);
  }

  regenerateInvoicePdf(billNo: string): Observable<{ success: boolean; message: string; pdfUrl: string }> {
    return this.http.post<{ success: boolean; message: string; pdfUrl: string }>(`${API_BASE_URL}/Invoice/regenerate/${billNo}`, {});
  }

  updateSale(saleId: number, data: any): Observable<any> {
    return this.http.put(`${API_BASE_URL}/Pos/sale/${saleId}`, data);
  }

  holdCart(data: any): Observable<any> {
    return this.http.post(`${API_BASE_URL}/Pos/hold`, data);
  }

  updateHeldCart(id: number, data: any): Observable<any> {
    return this.http.put(`${API_BASE_URL}/pos/held/${id}`, data);
  }
}
