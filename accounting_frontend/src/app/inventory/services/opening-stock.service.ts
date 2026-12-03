import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface OpeningStockDto {
  itemId: number;
  itemName: string;
  quantity: number;
  cost: number;
  isLocked: boolean;
}

export interface SaveOpeningStockRequest {
  items: OpeningStockDto[];
  openingDate: string;
}

@Injectable({ providedIn: 'root' })
export class OpeningStockService {
  private baseUrl = `${API_BASE_URL}/opening-stock`;

  constructor(private http: HttpClient) {}

  getOpeningStockList(): Observable<OpeningStockDto[]> {
    return this.http.get<OpeningStockDto[]>(`${this.baseUrl}/list`);
  }

  importOpeningStock(file: File): Observable<any> {
    const formData = new FormData();
    formData.append('file', file);
    return this.http.post(`${this.baseUrl}/import`, formData);
  }

  saveOpeningStock(request: SaveOpeningStockRequest): Observable<any> {
    return this.http.post(`${this.baseUrl}/save`, request);
  }

  getOpeningStockStatus(): Observable<boolean> {
    return this.http.get<boolean>(`${this.baseUrl}/status`);
  }

  adjustOpeningStock(request: SaveOpeningStockRequest): Observable<any> {
    return this.http.post(`${this.baseUrl}/adjust`, request);
  }
}
