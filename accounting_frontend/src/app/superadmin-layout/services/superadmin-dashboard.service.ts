import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

export interface GrowthPoint {
  label: string;
  count: number;
}

export interface TopDistributor {
  id: number;
  companyName: string;
  dealerCount: number;
  customerCount: number;
}

export interface SuperAdminStats {
  totalDistributors: number;
  totalDealers: number;
  totalCustomers: number;
  activeSubscriptions: number;
  trialSubscriptions: number;
  expiredSubscriptions: number;
  distributorGrowth: GrowthPoint[];
  dealerGrowth: GrowthPoint[];
  topDistributors: TopDistributor[];
}

@Injectable({
  providedIn: 'root'
})
export class SuperadminDashboardService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = `${API_BASE_URL}/SuperAdminDashboard`;

  getStats(): Observable<SuperAdminStats> {
    return this.http.get<SuperAdminStats>(`${this.apiUrl}/stats`);
  }
}
