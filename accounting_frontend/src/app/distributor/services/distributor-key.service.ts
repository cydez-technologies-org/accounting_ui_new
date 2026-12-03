import { Injectable } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface DistributorKeyLedgerEntry {
  id: number;
  keyLedgerId: string;
  dateTime: string;
  type: string;        // "Issued" | "Consumed" | "Adjustment"
  dealerName: string;
  dealerId: number;
  customerName: string;
  customerBusiness: string;
  keysIssued: number;
  keyCodes: string[];
}

export interface DealerListItem {
  id: number;
  dealerId: string;
  dealerCompanyName: string;
}

export interface KeyTransaction {
  id: number;
  transactionId: string;
  dealerId: number;
  dealerCompanyName: string;
  distributorId: number;
  distributorCompanyName: string;
  amountPaid: number;
  keysPurchased: number;
  keyType: string;
  notes: string;
  transactionDate: string;
  createdAt: string;
  keyCodes: string[];
}

export interface CreateKeyTransaction {
  dealerId: number;
  distributorId: number;
  amountPaid: number;
  numberOfKeys: number;
  keyType: string; // 'Commercial' or 'Promotional'
  notes?: string;
}

@Injectable({
  providedIn: 'root'
})
export class DistributorKeyService {

  constructor(private http: HttpClient) {}

  private getHeaders(): HttpHeaders {
    const token = localStorage.getItem('billing.auth.token') ||
                  sessionStorage.getItem('billing.auth.token') ||
                  localStorage.getItem('token');
    let headers = new HttpHeaders({ 'Content-Type': 'application/json' });
    if (token && token !== 'null' && token !== 'undefined' && token.trim() !== '') {
      headers = headers.set('Authorization', `Bearer ${token}`);
    }
    return headers;
  }

  getDealersByDistributor(distributorId: number): Observable<DealerListItem[]> {
    return this.http.get<DealerListItem[]>(
      `${API_BASE_URL}/Dealer/distributor/${distributorId}`,
      { headers: this.getHeaders() }
    );
  }

  getDistributorLedger(distributorId: number): Observable<DistributorKeyLedgerEntry[]> {
    return this.http.get<DistributorKeyLedgerEntry[]>(
      `${API_BASE_URL}/KeyManagement/distributor/${distributorId}/ledger`
    );
  }

  getDistributorTransactions(distributorId: number): Observable<KeyTransaction[]> {
    return this.http.get<KeyTransaction[]>(
      `${API_BASE_URL}/KeyManagement/distributor/${distributorId}`,
      { headers: this.getHeaders() }
    );
  }

  issueKeys(dto: CreateKeyTransaction): Observable<KeyTransaction> {
    return this.http.post<KeyTransaction>(`${API_BASE_URL}/KeyManagement/buy`, dto);
  }

  getDealerTransactions(dealerId: number): Observable<KeyTransaction[]> {
    return this.http.get<KeyTransaction[]>(
      `${API_BASE_URL}/KeyManagement/dealer/${dealerId}`,
      { headers: this.getHeaders() }
    );
  }

  updateTransaction(transactionId: number, dto: { amountPaid: number; notes?: string }): Observable<KeyTransaction> {
    return this.http.put<KeyTransaction>(
      `${API_BASE_URL}/KeyManagement/${transactionId}`, dto
    );
  }

  getConsumptionTracking(distributorId: number): Observable<ConsumptionTrackingResponse> {
    return this.http.get<ConsumptionTrackingResponse>(
      `${API_BASE_URL}/KeyManagement/distributor/${distributorId}/consumption`,
      { headers: this.getHeaders() }
    );
  }
}

export interface ConsumptionSummary {
  totalKeysIssued: number;
  commercialIssued: number;
  promotionalIssued: number;
  totalConsumed: number;
  commercialConsumed: number;
  promotionalConsumed: number;
  totalAvailable: number;
  totalBillableAmount: number;
}

export interface DealerConsumptionBreakdown {
  dealerId: number;
  dealerName: string;
  totalIssued: number;
  commercialIssued: number;
  promotionalIssued: number;
  totalConsumed: number;
  commercialConsumed: number;
  promotionalConsumed: number;
  available: number;
  billableAmount: number;
}

export interface CustomerConsumptionItem {
  assignmentId: number;
  dealerId: number;
  dealerName: string;
  customerName: string;
  keyCode: string;
  keyType: string;
  status: string;
  totalCost: number;
  isBillable: boolean;
  activatedAt: string;
  subscriptionEndDate: string;
}

export interface ConsumptionTrackingResponse {
  summary: ConsumptionSummary;
  dealerBreakdown: DealerConsumptionBreakdown[];
  customerConsumption: CustomerConsumptionItem[];
}
