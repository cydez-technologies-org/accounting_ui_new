import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface ActiveSubscription {
  id: number;
  planName: string;
  planType: string; // 'Online' | 'Offline'
  status: string;
  startDate: string;
  endDate: string;
  remainingDays: number;
  deviceId: string | null;
}

export interface BranchSubscription {
  branchId: number;
  branchName: string;
  hasActiveSubscription: boolean;
  activeSubscription: ActiveSubscription;
  daysUntilExpiry: number;
}

export interface SubscriptionCheckResponse {
  branchSubscriptions: BranchSubscription[];
}

@Injectable({ providedIn: 'root' })
export class SubscriptionService {

  private readonly http = inject(HttpClient);

  checkSubscription(): Observable<SubscriptionCheckResponse> {
    return this.http.get<SubscriptionCheckResponse>(
      `${API_BASE_URL}/Subscription/check`
    );
  }

  getBranchSubscription(branchId: number) {
    return this.http.get<SubscriptionCheckResponse>(
      `${API_BASE_URL}/Subscription/status/branch/${branchId}`
    );
  }

}