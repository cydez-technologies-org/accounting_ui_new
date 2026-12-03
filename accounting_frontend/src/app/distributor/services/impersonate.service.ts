import { Injectable } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface DealerTiles {
  totalCustomers: number;
  activeCustomers: number;
  trialCustomers: number;
  expiringSoon: number;
  salesMTD: number;
}

export interface DistributorSubscriptionsResponse {
  activeSubscriptions: number;
  activeTrials: number;
  pastDue: number;
  monthlyRevenue: number;
  subscriptions: DistributorSubscriptionItem[];
}

export interface DistributorSubscriptionItem {
  assignmentId: number;
  dealerId: number;
  dealerName: string;
  userId: string;
  customerName: string;
  storeName: string | null;
  planId: number | null;
  planName: string | null;
  planDurationDays: number | null;
  status: string;
  totalCost: number;
  paymentMode: string | null;
  trialStartDate: string;
  trialEndDate: string;
  activatedAt: string | null;
  subscriptionEndDate: string | null;
  activationKeyCode: string | null;
  createdAt: string;
  demoDaysRemaining: number | null;
  billing: string;
  period: string;
  totalLicenses: number;
  activeLicenses: number;
}

@Injectable({
  providedIn: 'root'
})
export class ImpersonateService {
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

  getDealerTiles(dealerId: number): Observable<DealerTiles> {
    return this.http.get<DealerTiles>(
      `${API_BASE_URL}/dealerdashboard/tiles?dealerId=${dealerId}`,
      { headers: this.getHeaders() }
    );
  }

  getDealerGraph(dealerId: number, period = 'daily', days = 30): Observable<any> {
    return this.http.get<any>(
      `${API_BASE_URL}/dealerdashboard/graph?dealerId=${dealerId}&period=${period}&days=${days}`,
      { headers: this.getHeaders() }
    );
  }

  getDealerExecutives(dealerId: number): Observable<any> {
    return this.http.get<any>(
      `${API_BASE_URL}/dealerdashboard/executives?dealerId=${dealerId}`,
      { headers: this.getHeaders() }
    );
  }

  getDealerActivity(dealerId: number, count = 10): Observable<any> {
    return this.http.get<any>(
      `${API_BASE_URL}/dealerdashboard/activity?dealerId=${dealerId}&count=${count}`,
      { headers: this.getHeaders() }
    );
  }

  getDealerCustomers(dealerId: number): Observable<any[]> {
    return this.http.get<any[]>(
      `${API_BASE_URL}/DealerUserAssignment/dealer-users?dealerId=${dealerId}`,
      { headers: this.getHeaders() }
    );
  }

  getDistributorSubscriptions(): Observable<DistributorSubscriptionsResponse> {
    return this.http.get<DistributorSubscriptionsResponse>(
      `${API_BASE_URL}/DealerUserAssignment/distributor-subscriptions`,
      { headers: this.getHeaders() }
    );
  }

  updateTrialDays(assignmentId: number, trialDays: number): Observable<any> {
    return this.http.patch(
      `${API_BASE_URL}/DealerUserAssignment/${assignmentId}/trial-days`,
      { trialDays },
      { headers: this.getHeaders() }
    );
  }

  updateSubscriptionTrial(userId: string, trialDays: number): Observable<any> {
    return this.http.patch(
      `${API_BASE_URL}/DealerUserAssignment/subscription-trial/${userId}`,
      { trialDays },
      { headers: this.getHeaders() }
    );
  }
}
