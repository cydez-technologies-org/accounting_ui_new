import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

const API_URL = `${API_BASE_URL}/KeyManagement`;

export interface DealerKeySummary {
  dealerId: number;
  dealerCompanyName: string;
  keyId: string;
  totalKeysPurchased: number;
  totalKeysUsed: number;
  availableKeys: number;
  totalAmountPaid: number;
  totalTransactions: number;
}

export interface KeyTransaction {
  id: number;
  transactionId: string;
  dealerId: number;
  dealerCompanyName: string;
  distributorId: number;
  distributorCompanyName: string;
  amountPaid: number;
  keyPrice: number;
  keysPurchased: number;
  notes: string | null;
  transactionDate: string;
  createdAt: string;
  updatedAt: string | null;
}

export interface KeyLedgerEntry {
  id: number;
  type: 'topup' | 'deducted';
  dateTime: string;
  customer: string;
  activationId: string;
  amount: number;
  keysDelta: number;
  balanceAfter: number;
  status: string;
  notes: string;
  keyCodes: string[];
}

export interface AvailableDealerKey {
  id: number;
  keyCode: string;
  planId: number | null;
  planName: string | null;
  createdAt: string;
}

@Injectable({ providedIn: 'root' })
export class KeyManagementService {
  private readonly http = inject(HttpClient);

  getDealerBalance(dealerId: number): Observable<DealerKeySummary> {
    return this.http.get<DealerKeySummary>(`${API_URL}/dealer/${dealerId}/balance`);
  }

  getDealerSummary(dealerId: number): Observable<DealerKeySummary> {
    return this.http.get<DealerKeySummary>(`${API_URL}/dealer/${dealerId}/summary`);
  }

  getDealerTransactions(dealerId: number): Observable<KeyTransaction[]> {
    return this.http.get<KeyTransaction[]>(`${API_URL}/dealer/${dealerId}`);
  }

  getDealerLedger(dealerId: number): Observable<KeyLedgerEntry[]> {
    return this.http.get<KeyLedgerEntry[]>(`${API_URL}/dealer/${dealerId}/ledger`);
  }

  getAvailableKeys(dealerId: number): Observable<AvailableDealerKey[]> {
    return this.http.get<AvailableDealerKey[]>(`${API_URL}/dealer/${dealerId}/available-keys`);
  }
}
