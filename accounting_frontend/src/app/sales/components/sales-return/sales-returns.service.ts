import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

@Injectable({ providedIn: 'root' })
export class SalesReturnsService {
  constructor(private http: HttpClient) {}

  getSalesReturns(): Observable<any[]> {
    return this.http.get<any[]>(`${API_BASE_URL}/SalesReturn`);
  }

  addSalesReturn(item: any): Observable<any> {
    return this.http.post<any>(`${API_BASE_URL}/SalesReturn`, item);
  }

  getitembyinvoice(billNo: string): Observable<any> {
    return this.http.get<any>(`${API_BASE_URL}/Pos/sale/${encodeURIComponent(billNo)}`);
  }
}
