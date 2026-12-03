import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

// ── DTOs matching backend PrinterDto ──

export interface PrinterCategoryDto {
  categoryId: number;
  categoryName: string;
}

export interface PrinterDto {
  id: number;
  name: string;
  address: string;
  connectionType: string;
  paperSize: string;
  autoCut: boolean;
  printDensity: number;
  branchId: number;
  isActive: boolean;
  isDefault: boolean;
  isKot: boolean;
  isPrintAll: boolean;
  isCash: boolean;
  assignedCategories: PrinterCategoryDto[];
}

export interface CreatePrinterDto {
  name: string;
  address: string;
  connectionType: string;
  paperSize: string;
  autoCut: boolean;
  printDensity: number;
  branchId: number;
  isDefault: boolean;
  isKot: boolean;
  isPrintAll: boolean;
  isCash: boolean;
  categoryIds: number[];
}

export interface UpdatePrinterDto {
  name: string;
  address: string;
  connectionType: string;
  paperSize: string;
  autoCut: boolean;
  printDensity: number;
  branchId: number;
  isDefault: boolean;
  isKot: boolean;
  isPrintAll: boolean;
  isCash: boolean;
  categoryIds: number[];
}

@Injectable({ providedIn: 'root' })
export class PrinterApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${API_BASE_URL}/kot/printer`;

  save(dto: CreatePrinterDto): Observable<PrinterDto> {
    return this.http.post<PrinterDto>(`${this.baseUrl}/save`, dto);
  }

  getByBranch(branchId: number): Observable<PrinterDto[]> {
    const params = new HttpParams().set('branchId', branchId);
    return this.http.get<PrinterDto[]>(`${this.baseUrl}/list`, { params });
  }

  getById(id: number): Observable<PrinterDto> {
    return this.http.get<PrinterDto>(`${this.baseUrl}/${id}`);
  }

  update(id: number, dto: UpdatePrinterDto): Observable<void> {
    return this.http.put<void>(`${this.baseUrl}/${id}`, dto);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`);
  }
}
