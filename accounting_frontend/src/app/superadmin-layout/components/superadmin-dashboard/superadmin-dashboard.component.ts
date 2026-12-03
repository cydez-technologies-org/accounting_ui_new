import { Component, OnInit, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import {
  SuperadminDashboardService,
  SuperAdminStats,
  TopDistributor
} from '../../services/superadmin-dashboard.service';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import type Highcharts from 'highcharts';

@Component({
  selector: 'app-superadmin-dashboard',
  standalone: false,
  templateUrl: './superadmin-dashboard.component.html',
  styleUrls: ['./superadmin-dashboard.component.scss']
})
export class SuperadminDashboardComponent implements OnInit {
  private readonly dashboardService = inject(SuperadminDashboardService);
  private readonly http = inject(HttpClient);

  loading = true;
  stats: SuperAdminStats = {
    totalDistributors: 0,
    totalDealers: 0,
    totalCustomers: 0,
    activeSubscriptions: 0,
    trialSubscriptions: 0,
    expiredSubscriptions: 0,
    distributorGrowth: [],
    dealerGrowth: [],
    topDistributors: []
  };

  // ── Detail Panel ──────────────────────────────────────────────────
  panelOpen = false;
  panelType: 'dealers' | 'customers' = 'dealers';
  panelDistributor: TopDistributor | null = null;
  panelData: any[] = [];
  panelLoading = false;
  panelError = '';

  growthChartOptions: Highcharts.Options = {};
  subscriptionChartOptions: Highcharts.Options = {};
  updateGrowthChart = false;
  updateSubscriptionChart = false;

  private avatarColors = [
    '#3b82f6', '#8b5cf6', '#06b6d4', '#10b981', '#f59e0b',
    '#ef4444', '#ec4899', '#6366f1', '#14b8a6', '#f97316'
  ];

  ngOnInit(): void {
    this.loadStats();
  }

  loadStats(): void {
    this.loading = true;
    this.dashboardService.getStats().subscribe({
      next: (data) => {
        this.stats = data;
        this.buildGrowthChart();
        this.buildSubscriptionChart();
        this.loading = false;
      },
      error: () => {
        this.loading = false;
      }
    });
  }

  getAvatarColor(index: number): string {
    return this.avatarColors[index % this.avatarColors.length];
  }

  private getAuthHeaders(): HttpHeaders {
    const token = localStorage.getItem('billing.auth.token') ||
                  sessionStorage.getItem('billing.auth.token') ||
                  localStorage.getItem('token');
    let headers = new HttpHeaders({ 'Content-Type': 'application/json' });
    if (token && token !== 'null' && token !== 'undefined' && token.trim() !== '') {
      headers = headers.set('Authorization', `Bearer ${token}`);
    }
    return headers;
  }

  openDealersPanel(dist: TopDistributor): void {
    if (dist.dealerCount === 0) return;
    this.panelType = 'dealers';
    this.panelDistributor = dist;
    this.panelData = [];
    this.panelError = '';
    this.panelLoading = true;
    this.panelOpen = true;
    this.http.get<any[]>(
      `${API_BASE_URL}/Dealer/distributor/${dist.id}`,
      { headers: this.getAuthHeaders() }
    ).subscribe({
      next: (data) => { this.panelData = data; this.panelLoading = false; },
      error: () => { this.panelError = 'Failed to load dealers.'; this.panelLoading = false; }
    });
  }

  openCustomersPanel(dist: TopDistributor): void {
    if (dist.customerCount === 0) return;
    this.panelType = 'customers';
    this.panelDistributor = dist;
    this.panelData = [];
    this.panelError = '';
    this.panelLoading = true;
    this.panelOpen = true;
    this.http.get<any[]>(
      `${API_BASE_URL}/DealerUserAssignment/distributor-customers?distributorId=${dist.id}`,
      { headers: this.getAuthHeaders() }
    ).subscribe({
      next: (data) => {
        // Deduplicate by userId
        const seen = new Set<string>();
        this.panelData = data.filter(c => {
          if (seen.has(c.userId)) return false;
          seen.add(c.userId);
          return true;
        });
        this.panelLoading = false;
      },
      error: () => { this.panelError = 'Failed to load customers.'; this.panelLoading = false; }
    });
  }

  closePanel(): void {
    this.panelOpen = false;
    this.panelData = [];
    this.panelDistributor = null;
  }

  getStatusClass(status: string): string {
    switch ((status || '').toLowerCase()) {
      case 'active': return 'status-active';
      case 'trial':  return 'status-trial';
      case 'expired':return 'status-expired';
      default:       return 'status-inactive';
    }
  }

  private buildGrowthChart(): void {
    const distLabels = this.stats.distributorGrowth.map(g => {
      const [y, m] = g.label.split('-');
      const d = new Date(+y, +m - 1);
      return d.toLocaleDateString('en-US', { month: 'short', year: '2-digit' });
    });
    const dealerLabels = this.stats.dealerGrowth.map(g => {
      const [y, m] = g.label.split('-');
      const d = new Date(+y, +m - 1);
      return d.toLocaleDateString('en-US', { month: 'short', year: '2-digit' });
    });

    // Merge labels
    const allLabels = [...new Set([...distLabels, ...dealerLabels])];

    const distData = this.stats.distributorGrowth.map(g => g.count);
    const dealerData = this.stats.dealerGrowth.map(g => g.count);

    this.growthChartOptions = {
      chart: {
        type: 'column',
        height: 300,
        backgroundColor: 'transparent',
        style: { fontFamily: 'Inter, Segoe UI, sans-serif' }
      },
      title: { text: undefined },
      credits: { enabled: false },
      xAxis: {
        categories: allLabels.length > 0 ? allLabels : dealerLabels,
        labels: { style: { color: '#94a3b8', fontSize: '12px' } },
        lineColor: '#e5e7eb',
        tickColor: 'transparent'
      },
      yAxis: {
        title: { text: undefined },
        labels: { style: { color: '#94a3b8', fontSize: '12px' } },
        gridLineColor: '#f1f5f9',
        allowDecimals: false
      },
      legend: {
        align: 'right',
        verticalAlign: 'top',
        itemStyle: { color: '#64748b', fontWeight: '500', fontSize: '12px' }
      },
      plotOptions: {
        column: {
          borderRadius: 4,
          borderWidth: 0,
          groupPadding: 0.15
        }
      },
      series: [
        {
          type: 'column',
          name: 'Distributors',
          data: distData,
          color: '#3b82f6'
        },
        {
          type: 'column',
          name: 'Dealers',
          data: dealerData,
          color: '#10b981'
        }
      ]
    };
    this.updateGrowthChart = true;
  }

  private buildSubscriptionChart(): void {
    const { activeSubscriptions, trialSubscriptions, expiredSubscriptions } = this.stats;

    this.subscriptionChartOptions = {
      chart: {
        type: 'pie',
        height: 280,
        backgroundColor: 'transparent',
        style: { fontFamily: 'Inter, Segoe UI, sans-serif' }
      },
      title: { text: undefined },
      credits: { enabled: false },
      tooltip: {
        pointFormat: '<b>{point.y}</b> ({point.percentage:.0f}%)'
      },
      plotOptions: {
        pie: {
          innerSize: '60%',
          borderWidth: 0,
          dataLabels: { enabled: false },
          showInLegend: true
        }
      },
      legend: {
        align: 'center',
        verticalAlign: 'bottom',
        itemStyle: { color: '#64748b', fontWeight: '500', fontSize: '12px' }
      },
      series: [{
        type: 'pie',
        name: 'Subscriptions',
        data: [
          { name: 'Active', y: activeSubscriptions, color: '#22c55e' },
          { name: 'Trial', y: trialSubscriptions, color: '#38bdf8' },
          { name: 'Expired', y: expiredSubscriptions, color: '#f97316' }
        ].filter(d => d.y > 0)
      }]
    };
    this.updateSubscriptionChart = true;
  }
}
