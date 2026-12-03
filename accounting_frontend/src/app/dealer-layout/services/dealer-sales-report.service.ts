import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../../shared/constants/api.constants';

const API_URL = `${API_BASE_URL}/DealerSalesReport`;

/* ── KPI response ── */
export interface DealerSalesKpi {
  dealerCompanyName: string;
  todaySales: number;
  todayChangePercent: number;
  thisMonthSales: number;
  thisMonthLabel: string;
  thisMonthChangePercent: number;
  lastMonthSales: number;
  lastMonthLabel: string;
  thisYearSales: number;
  thisYearLabel: string;
  thisYearChangePercent: number;
  avgDailySales: number;
}

/* ── Revenue response ── */
export interface MonthlyRevenuePoint {
  label: string;
  revenue: number;
  invoiceCount: number;
}

export interface MonthOnMonthItem {
  month: string;
  amount: number;
  changePercent: number;
  trend: 'up' | 'down';
}

export interface DealerSalesRevenue {
  monthlyRevenue: MonthlyRevenuePoint[];
  monthOnMonth: MonthOnMonthItem[];
}

/* ── Daily breakdown response ── */
export interface DailySalesItem {
  dateLabel: string;
  date: string;
  sales: number;
  changePercent: number;
  trend: 'up' | 'down';
}

export interface DealerDailyBreakdown {
  monthLabel: string;
  monthTotal: number;
  days: DailySalesItem[];
}

/* ── Customer sales response ── */
export interface CustomerSalesRow {
  customerId: number;
  customerName: string;
  location: string;
  executiveName: string;
  monthlySales: (number | null)[];
  total: number;
}

export interface ExecutiveOption {
  id: number;
  name: string;
}

export interface DealerCustomerSales {
  monthColumns: string[];
  customers: CustomerSalesRow[];
  monthTotals: number[];
  grandTotal: number;
  executives: ExecutiveOption[];
}

/* ── Executive sales response ── */
export interface ExecutiveSalesRow {
  executiveId: number;
  executiveName: string;
  city: string;
  customerCount: number;
  monthlySales: (number | null)[];
  total: number;
}

export interface DealerExecutiveSales {
  monthColumns: string[];
  executives: ExecutiveSalesRow[];
  monthTotals: number[];
  grandTotal: number;
}

@Injectable({ providedIn: 'root' })
export class DealerSalesReportService {
  private readonly http = inject(HttpClient);

  /** GET api/DealerSalesReport/kpi */
  getKpi(): Observable<DealerSalesKpi> {
    return this.http.get<DealerSalesKpi>(`${API_URL}/kpi`);
  }

  /** GET api/DealerSalesReport/revenue */
  getRevenue(): Observable<DealerSalesRevenue> {
    return this.http.get<DealerSalesRevenue>(`${API_URL}/revenue`);
  }

  /** GET api/DealerSalesReport/daily-breakdown?year=&month= */
  getDailyBreakdown(year?: number, month?: number): Observable<DealerDailyBreakdown> {
    const params: Record<string, string> = {};
    if (year != null) params['year'] = year.toString();
    if (month != null) params['month'] = month.toString();
    return this.http.get<DealerDailyBreakdown>(`${API_URL}/daily-breakdown`, { params });
  }

  /** GET api/DealerSalesReport/customer-sales?executiveId= */
  getCustomerSales(executiveId?: number): Observable<DealerCustomerSales> {
    const params: Record<string, string> = {};
    if (executiveId != null) params['executiveId'] = executiveId.toString();
    return this.http.get<DealerCustomerSales>(`${API_URL}/customer-sales`, { params });
  }

  /** GET api/DealerSalesReport/executive-sales */
  getExecutiveSales(): Observable<DealerExecutiveSales> {
    return this.http.get<DealerExecutiveSales>(`${API_URL}/executive-sales`);
  }
}
