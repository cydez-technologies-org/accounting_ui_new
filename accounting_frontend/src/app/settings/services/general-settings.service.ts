import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface GeneralSettingsDto {
  branchId: number;
  branchName: string;
  regionalLanguage: string;
  switchToRegionalLanguage: boolean;
  negativeStockEntry: boolean;
  showCashReceived: boolean;
  showCashBalance: boolean;
  receiptPreview: boolean;
  printPreviewScreen: boolean;
  showVariantType: boolean;
  enableTakeawayUpdate: boolean;
  shopOpeningTime: string | null;
}

export interface CreateUpdateGeneralSettingsDto {
  branchId: number;
  switchToRegionalLanguage: boolean;
  negativeStockEntry: boolean;
  showCashReceived: boolean;
  showCashBalance: boolean;
  receiptPreview: boolean;
  printPreviewScreen: boolean;
  showVariantType: boolean;
  enableTakeawayUpdate: boolean;
  shopOpeningTime: string | null;
}

@Injectable({ providedIn: 'root' })
export class GeneralSettingsService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_BASE_URL}/GeneralSettings`;

  getAll(): Observable<GeneralSettingsDto[]> {
    return this.http.get<GeneralSettingsDto[]>(this.url);
  }

  save(settings: CreateUpdateGeneralSettingsDto[]): Observable<GeneralSettingsDto[]> {
    return this.http.post<GeneralSettingsDto[]>(this.url, settings);
  }
}
