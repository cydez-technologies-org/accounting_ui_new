import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

const API_URL = `${API_BASE_URL}/DealerDashboard`;

export interface DealerDashboardTiles {
  totalCustomers: number;
  activeCustomers: number;
  trialCustomers: number;
  expiringSoon: number;
  salesMtd: number;
  newThisMonth: number;
  salesMtdChangePercent: number;
}

export interface SalesTrendPoint {
  date: string;
  sales: number;
}

export interface SubscriptionStatusBreakdown {
  active: number;
  trial: number;
  expired: number;
  suspended: number;
  pending: number;
}

export interface DealerDashboardGraph {
  salesTrend: SalesTrendPoint[];
  subscriptionStatus: SubscriptionStatusBreakdown;
}

export interface ExecutivePerformanceRow {
  executiveId: number;
  name: string;
  initials: string;
  city: string | null;
  customers: number;
  active: number;
  salesMtd: number;
  conversions: number;
}

export interface TopExecutive {
  name: string;
  salesMtd: number;
}

export interface ExecutivePerformance {
  executives: ExecutivePerformanceRow[];
  topExecutive: TopExecutive | null;
}

export interface ActivityItem {
  type: string;
  message: string;
  timestamp: string;
  executiveName: string | null;
}

export interface RecentActivity {
  activities: ActivityItem[];
}

@Injectable({ providedIn: 'root' })
export class DealerDashboardService {
  private readonly http = inject(HttpClient);

  getTiles(): Observable<DealerDashboardTiles> {
    return this.http.get<DealerDashboardTiles>(`${API_URL}/tiles`);
  }

  getGraphData(period: string = 'daily', days: number = 30): Observable<DealerDashboardGraph> {
    return this.http.get<DealerDashboardGraph>(`${API_URL}/graph`, {
      params: { period, days: days.toString() }
    });
  }

  getExecutivePerformance(): Observable<ExecutivePerformance> {
    return this.http.get<ExecutivePerformance>(`${API_URL}/executives`);
  }

  getRecentActivity(count: number = 10): Observable<RecentActivity> {
    return this.http.get<RecentActivity>(`${API_URL}/activity`, {
      params: { count: count.toString() }
    });
  }
}
