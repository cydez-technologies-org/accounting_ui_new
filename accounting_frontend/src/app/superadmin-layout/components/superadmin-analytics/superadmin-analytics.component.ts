import { Component, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import type Highcharts from 'highcharts';
import * as XLSX from 'xlsx';
import { saveAs } from 'file-saver';

interface AnalyticsHistory {
  date: string;
  activeCustomers: number;
  totalInvoices: number;
}

interface ActivationRecord {
  activatedAt: string | null;
  customerName: string | null;
  branchName: string | null;
  planName: string | null;
  planType: string | null;
  endDate: string | null;
  activationType: string;
}

interface ActiveCustomerDetail {
  fullName: string;
  phoneNumber: string;
  storeName: string;
  dealerName: string;
  distributorName: string;
  invoiceCount: number;
}

interface AnalyticsResponse {
  today: { activeCustomers: number; totalInvoices: number; date: string };
  history: AnalyticsHistory[];
  activations: ActivationRecord[];
}

@Component({
  selector: 'app-superadmin-analytics',
  standalone: false,
  templateUrl: './superadmin-analytics.component.html',
  styleUrls: ['./superadmin-analytics.component.scss']
})
export class SuperadminAnalyticsComponent implements OnInit {
  todayActiveCustomers = 0;
  todayTotalInvoices = 0;
  todayDate = '';
  historyData: AnalyticsHistory[] = [];
  activations: ActivationRecord[] = [];
  loading = true;
  errorMessage = '';

  dailyChartOptions: Highcharts.Options = {};
  totalChartOptions: Highcharts.Options = {};
  updateFlag = false;

  // Date filter
  selectedPreset = '30';
  customDateFrom = '';
  customDateTo = '';

  // Active customers popup
  customerPopup: { date: string; customers: ActiveCustomerDetail[] } | null = null;
  customerPopupLoading = false;

  constructor(private http: HttpClient) {}

  ngOnInit(): void {
    this.loadAnalytics();
  }

  applyPreset(preset: string): void {
    this.selectedPreset = preset;
    this.customDateFrom = '';
    this.customDateTo = '';
    this.loadAnalytics();
  }

  applyCustomRange(): void {
    if (!this.customDateFrom || !this.customDateTo) return;
    this.selectedPreset = 'custom';
    this.loadAnalytics();
  }

  loadAnalytics(): void {
    this.loading = true;
    this.errorMessage = '';

    let url: string;
    if (this.selectedPreset === 'custom' && this.customDateFrom && this.customDateTo) {
      url = `${API_BASE_URL}/SuperAdminDashboard/analytics?dateFrom=${this.customDateFrom}&dateTo=${this.customDateTo}`;
    } else {
      url = `${API_BASE_URL}/SuperAdminDashboard/analytics?days=${this.selectedPreset}`;
    }

    this.http.get<AnalyticsResponse>(url)
      .subscribe({
        next: (res) => {
          this.todayActiveCustomers = res.today.activeCustomers;
          this.todayTotalInvoices = res.today.totalInvoices;
          this.todayDate = res.today.date;
          // Ensure today is always in the history array for the chart,
          // even when there are 0 active customers and 0 invoices.
          const todayInHistory = res.history.some(h => h.date.startsWith(res.today.date.substring(0, 10)));
          const chartHistory: AnalyticsHistory[] = todayInHistory
            ? res.history
            : [...res.history, { date: res.today.date, activeCustomers: res.today.activeCustomers, totalInvoices: res.today.totalInvoices }];

          this.historyData = [...chartHistory].reverse(); // newest first for grid
          this.activations = res.activations ?? [];

          this.buildCharts(chartHistory);
          this.loading = false;
        },
        error: (err) => {
          this.errorMessage = err.status === 401 ? 'Unauthorized – please log in as SuperAdmin' : `Failed to load analytics (${err.status})`;
          console.error('Analytics API error:', err);
          this.loading = false;
        }
      });
  }

  buildCharts(history: AnalyticsHistory[]): void {
    const categories = history.map(h => this.formatDate(h.date));
    const customerData = history.map(h => h.activeCustomers);
    const invoiceData = history.map(h => h.totalInvoices);

    // Find today's index in categories so it is always shown on the x-axis
    const todayFormatted = this.formatDate(this.todayDate);
    const todayIndex = categories.indexOf(todayFormatted);

    const todayPlotLine: any[] = todayIndex >= 0 ? [{
      value: todayIndex,
      color: '#6366f1',
      dashStyle: 'ShortDash',
      width: 1.5,
      label: {
        text: 'Today',
        rotation: 0,
        align: 'right',
        x: -4,
        y: 16,
        style: { color: '#6366f1', fontSize: '10px', fontWeight: '600' }
      }
    }] : [];

    // tickPositioner ensures today's tick is never culled by Highcharts
    const todayTickPositioner: any = todayIndex >= 0 ? function(this: any) {
      const positions: number[] = this.tickPositions ? [...this.tickPositions] : [];
      if (!positions.includes(todayIndex)) {
        positions.push(todayIndex);
        positions.sort((a: number, b: number) => a - b);
      }
      return positions;
    } : undefined;

    // Cumulative totals
    let cumCustomers = 0;
    let cumInvoices = 0;
    const cumulativeCustomers = customerData.map(v => cumCustomers += v);
    const cumulativeInvoices = invoiceData.map(v => cumInvoices += v);

    const commonOptions: Highcharts.Options = {
      chart: { type: 'line', backgroundColor: 'transparent', height: 280 },
      title: { text: undefined },
      xAxis: {
        categories,
        labels: { style: { fontSize: '11px', color: '#64748b' }, rotation: -30 },
        crosshair: true,
        plotLines: todayPlotLine,
        ...(todayTickPositioner ? { tickPositioner: todayTickPositioner } : {})
      },
      yAxis: { title: { text: undefined }, gridLineColor: 'rgba(0,0,0,0.06)', min: 0 },
      legend: { enabled: true },
      credits: { enabled: false },
      tooltip: { shared: true },
      plotOptions: { line: { marker: { enabled: true, radius: 3 }, lineWidth: 2 } }
    };

    // Chart 1: Daily active customers & invoices
    this.dailyChartOptions = {
      ...commonOptions,
      series: [
        { type: 'line', name: 'Active Customers', data: customerData, color: '#6366f1' },
        { type: 'line', name: 'Invoices', data: invoiceData, color: '#10b981' }
      ]
    };

    // Chart 2: Cumulative total customers & invoices
    this.totalChartOptions = {
      ...commonOptions,
      series: [
        { type: 'line', name: 'Total Customers', data: cumulativeCustomers, color: '#6366f1' },
        { type: 'line', name: 'Total Invoices', data: cumulativeInvoices, color: '#10b981' }
      ]
    };

    this.updateFlag = true;
  }

  formatDate(dateStr: string): string {
    const d = new Date(dateStr);
    return d.toLocaleDateString('en-IN', { day: '2-digit', month: 'short' });
  }

  formatDisplayDate(dateStr: string): string {
    const d = new Date(dateStr);
    return d.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' });
  }

  openCustomerDetail(date: string, count: number): void {
    if (count === 0) return;
    this.customerPopup = { date, customers: [] };
    this.customerPopupLoading = true;
    this.http.get<{ date: string; customers: ActiveCustomerDetail[] }>(
      `${API_BASE_URL}/SuperAdminDashboard/active-customers?date=${date}`
    ).subscribe({
      next: (res) => {
        this.customerPopup = { date, customers: res.customers };
        this.customerPopupLoading = false;
      },
      error: () => { this.customerPopupLoading = false; }
    });
  }

  closeCustomerPopup(): void {
    this.customerPopup = null;
  }

  downloadActivationsExcel(): void {
    const rows = this.activations.map((a, i) => ({
      '#': i + 1,
      'Activated On': a.activatedAt ? this.formatDisplayDate(a.activatedAt) : '—',
      'Customer': a.customerName || '—',
      'Branch': a.branchName || '—',
      'Plan': a.planName || '—',
      'Plan Type': a.planType || '—',
      'Expires On': a.endDate ? this.formatDisplayDate(a.endDate) : '—',
      'Source': a.activationType
    }));

    const ws = XLSX.utils.json_to_sheet(rows);
    const wb = XLSX.utils.book_new();
    XLSX.utils.book_append_sheet(wb, ws, 'Activations');

    // Auto-width columns
    const colWidths = Object.keys(rows[0] || {}).map(key => ({
      wch: Math.max(key.length, ...rows.map(r => String((r as any)[key] ?? '').length)) + 2
    }));
    ws['!cols'] = colWidths;

    const excelBuffer = XLSX.write(wb, { bookType: 'xlsx', type: 'array' });
    const blob = new Blob([excelBuffer], { type: 'application/octet-stream' });
    const rangeLabel = this.selectedPreset === 'custom'
      ? `${this.customDateFrom}_to_${this.customDateTo}`
      : `last_${this.selectedPreset}_days`;
    saveAs(blob, `activations_${rangeLabel}.xlsx`);
  }
}
