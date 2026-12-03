import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

// Response DTOs
export interface PosTerminalDto {
  id: number;
  terminalName: string;
  isDefault: boolean;
}

export interface UpiAccountDto {
  id: number;
  upiId: string;
  accountName: string | null;
  isDefault: boolean;
}

export interface BranchPaymentSettingsDto {
  branchId: number;
  branchName: string;
  selectedPosTerminal: string | null;
  selectedUPI: string | null;
  posTerminals: PosTerminalDto[];
  upiAccounts: UpiAccountDto[];
}

// Request DTOs
export interface CreatePosTerminalDto {
  branchId: number;
  terminalName: string;
  isDefault?: boolean;
}

export interface CreateUpiAccountDto {
  branchId: number;
  upiId: string;
  accountName?: string;
  isDefault?: boolean;
}

export interface SetDefaultPosTerminalDto {
  branchId: number;
  posTerminalId: number;
}

export interface SetDefaultUpiAccountDto {
  branchId: number;
  upiAccountId: number;
}

// Payment Methods DTOs
export interface PaymentServicesDto {
  cash: boolean;
  card: boolean;
  upi: boolean;
  credit: boolean;
  split: boolean;
  selectedPosTerminal: string | null;
  selectedUPI: string | null;
  upiDeepLinkTemplate: string | null;
}

export interface UpdatePaymentServicesDto {
  cash: boolean;
  card: boolean;
  upi: boolean;
  credit: boolean;
  split: boolean;
}

export interface AllBranchesPaymentServicesResponse {
  storeDefaults: {
    cash: boolean;
    card: boolean;
    upi: boolean;
    credit: boolean;
    split: boolean;
  } | null;
  branches: BranchPaymentServiceInfo[];
}

export interface BranchPaymentServiceInfo {
  branchId: number;
  branchName: string;
  branchCode: string;
  hasOwnSettings: boolean;
  settings: {
    cash: boolean;
    card: boolean;
    upi: boolean;
    credit: boolean;
    split: boolean;
  };
  selectedPosTerminal: string | null;
  selectedUPI: string | null;
}

@Injectable({ providedIn: 'root' })
export class PaymentServicesService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_BASE_URL}/BranchPaymentSettings`;
  private readonly permissionUrl = `${API_BASE_URL}/Permission`;

  getAll(): Observable<BranchPaymentSettingsDto[]> {
    return this.http.get<BranchPaymentSettingsDto[]>(this.url);
  }

  // Payment Methods APIs
  getAllBranchesPaymentServices(): Observable<AllBranchesPaymentServicesResponse> {
    return this.http.get<AllBranchesPaymentServicesResponse>(`${this.permissionUrl}/payment-services/all-branches`);
  }

  getPaymentServices(branchId?: number): Observable<PaymentServicesDto> {
    const params = branchId ? `?branchId=${branchId}` : '';
    return this.http.get<PaymentServicesDto>(`${this.permissionUrl}/payment-services${params}`);
  }

  updatePaymentServices(dto: UpdatePaymentServicesDto, branchId?: number): Observable<any> {
    const params = branchId ? `?branchId=${branchId}` : '';
    return this.http.put(`${this.permissionUrl}/payment-services${params}`, dto);
  }

  addPosTerminal(dto: CreatePosTerminalDto): Observable<any> {
    return this.http.post(`${this.url}/pos-terminal`, dto);
  }

  addUpiAccount(dto: CreateUpiAccountDto): Observable<any> {
    return this.http.post(`${this.url}/upi-account`, dto);
  }

  setDefaultPosTerminal(dto: SetDefaultPosTerminalDto): Observable<any> {
    return this.http.put(`${this.url}/pos-terminal-set-default`, dto);
  }

  setDefaultUpiAccount(dto: SetDefaultUpiAccountDto): Observable<any> {
    return this.http.put(`${this.url}/upi-account-set-default`, dto);
  }

  deletePosTerminal(id: number): Observable<any> {
    return this.http.delete(`${this.url}/pos-terminal/${id}`);
  }

  deleteUpiAccount(id: number): Observable<any> {
    return this.http.delete(`${this.url}/upi-account/${id}`);
  }
}
