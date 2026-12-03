import { Injectable } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface DistributorCustomer {
  assignmentId?: number;
  dealerId?: number;
  dealerName?: string;
  executiveId?: number;
  executiveName?: string;
  userId: string;
  customerCode?: string;
  fullName?: string;
  email?: string;
  phoneNumber?: string;
  storeName?: string;
  planId?: number;
  planName?: string;
  totalCost?: number;
  paymentMode?: string;
  subscriptionStatus?: string;
  trialStartDate?: string;
  trialEndDate?: string;
  activatedAt?: string;
  subscriptionEndDate?: string;
  activationKeyCode?: string;
  createdAt: string;
  
  // Referral tracking
  inviteCode?: string;
  referredByUserId?: string;
  referredByName?: string;
  referredByInviteCode?: string;
  referralType?: string; // 'Dealer' or 'Customer' or null
  source?: string; // 'Dealer Assignment', 'Dealer Referral', 'Customer Referral'
  isActive?: boolean;
}

@Injectable({
  providedIn: 'root'
})
export class DistributorCustomerService {
  private apiUrl = `${API_BASE_URL}/DealerUserAssignment`;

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

  getDistributorCustomers(distributorId: number): Observable<DistributorCustomer[]> {
    return this.http.get<DistributorCustomer[]>(
      `${this.apiUrl}/distributor-customers?distributorId=${distributorId}`,
      { headers: this.getHeaders() }
    );
  }

  toggleCustomerStatus(userId: string): Observable<{ message: string; isActive: boolean }> {
    return this.http.patch<{ message: string; isActive: boolean }>(
      `${this.apiUrl}/toggle-customer-status/${userId}`,
      {},
      { headers: this.getHeaders() }
    );
  }
}
