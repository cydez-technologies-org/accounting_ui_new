import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

// ── Response wrappers ──────────────────────────────────────────────

export interface ReceiptTemplateListResponse {
  success: boolean;
  data: ReceiptTemplateDto[];
}

export interface ReceiptSettingsResponse {
  success: boolean;
  data: ReceiptSettingsDto;
  message: string | null;
}

// ── Template (read-only, from GET /receipt-templates) ──────────────

export interface ReceiptTemplateDto {
  id: string;
  name: string;
  description: string;
  paperSize: string;
  isPremium: boolean;
  isApplied: boolean;
  defaultSettings: ReceiptDefaultSettings;
}

// ── Current settings (from GET /receipt-settings) ──────────────────

export interface ReceiptSettingsDto {
  id: number;
  templateId: string;
  templateName: string;
  description: string;
  paperSize: string;
  isPremium: boolean;
  defaultSettings: ReceiptDefaultSettings;
}

// ── Nested settings objects ────────────────────────────────────────

export interface ReceiptDefaultSettings {
  showLogo: boolean;
  showQrCode: boolean;
  showBarcode: boolean;
  showMrp: boolean;
  showSavings: boolean;
  showTaxBreakdown: boolean;
  showAmountInWords: boolean;
  showCashReceived: boolean;
  showBalanceGiven: boolean;
  header: ReceiptHeaderSettings;
  footer: ReceiptFooterSettings;
  itemColumns: ReceiptItemColumnSettings;
}

export interface ReceiptHeaderSettings {
  showStoreName: boolean;
  showStoreAddress: boolean;
  showStorePhone: boolean;
  showGstNumber: boolean;
  showCustomerName: boolean;
}

export interface ReceiptFooterSettings {
  showThankYouMessage: boolean;
  thankYouMessage: string | null;
  showReturnPolicy: boolean;
  returnPolicyText: string | null;
  customMessage: string | null;
}

export interface ReceiptItemColumnSettings {
  showHsn: boolean;
  showMrp: boolean;
  showRate: boolean;
  showTotal: boolean;
}

// ── Update DTO (partial, for PUT /receipt-settings) ────────────────

export interface UpdateReceiptSettingsDto {
  templateId?: string;
  paperSize?: string;
  defaultSettings?: Partial<{
    showLogo: boolean;
    showQrCode: boolean;
    showBarcode: boolean;
    showMrp: boolean;
    showSavings: boolean;
    showTaxBreakdown: boolean;
    showAmountInWords: boolean;
    showCashReceived: boolean;
    showBalanceGiven: boolean;
    header: Partial<ReceiptHeaderSettings>;
    footer: Partial<ReceiptFooterSettings>;
    itemColumns: Partial<ReceiptItemColumnSettings>;
  }>;
}

// ── Service ────────────────────────────────────────────────────────

@Injectable({ providedIn: 'root' })
export class ReceiptTemplateService {
  private readonly baseUrl = API_BASE_URL;

  constructor(private http: HttpClient) {}

  /** GET /api/receipt-templates — all templates with applied flag */
  getTemplates(): Observable<ReceiptTemplateListResponse> {
    return this.http.get<ReceiptTemplateListResponse>(`${this.baseUrl}/receipt-templates`);
  }

  /** GET /api/receipt-settings — current tenant's saved settings */
  getSettings(): Observable<ReceiptSettingsResponse> {
    return this.http.get<ReceiptSettingsResponse>(`${this.baseUrl}/receipt-settings`);
  }

  /** PUT /api/receipt-settings — partial update of receipt settings */
  updateSettings(dto: UpdateReceiptSettingsDto): Observable<ReceiptSettingsResponse> {
    return this.http.put<ReceiptSettingsResponse>(`${this.baseUrl}/receipt-settings`, dto);
  }
}
