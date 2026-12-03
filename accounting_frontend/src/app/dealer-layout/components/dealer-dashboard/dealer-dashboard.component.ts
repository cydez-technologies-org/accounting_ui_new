import { Component, OnInit, inject } from '@angular/core';
import {
  DealerDashboardService,
  DealerDashboardTiles,
  DealerDashboardGraph,
  SubscriptionStatusBreakdown,
  ExecutivePerformanceRow,
  TopExecutive,
  ActivityItem
} from '../../services/dealer-dashboard.service';
import { AuthService } from '../../../auth/services/auth.service';
import type Highcharts from 'highcharts';

@Component({
  selector: 'app-dealer-dashboard',
  standalone: false,
  templateUrl: './dealer-dashboard.component.html',
  styleUrls: ['./dealer-dashboard.component.scss']
})
export class DealerDashboardComponent implements OnInit {
  private readonly dashboardService = inject(DealerDashboardService);
  private readonly authService = inject(AuthService);

  // ── Tiles ──
  tiles: DealerDashboardTiles = {
    totalCustomers: 0,
    activeCustomers: 0,
    trialCustomers: 0,
    expiringSoon: 0,
    salesMtd: 0,
    newThisMonth: 0,
    salesMtdChangePercent: 0
  };
  isLoadingTiles = true;

  // ── Graph ──
  isLoadingGraph = true;
  selectedPeriod: 'daily' | 'monthly' = 'daily';
  selectedDays = 30;

  salesChartOptions: Highcharts.Options = {};
  donutChartOptions: Highcharts.Options = {};
  updateSalesChart = false;
  updateDonutChart = false;

  subscriptionBreakdown: SubscriptionStatusBreakdown = {
    active: 0, trial: 0, expired: 0, suspended: 0, pending: 0
  };

  // ── Executive table ──
  isLoadingExecutives = true;

  private avatarColors: { bg: string; color: string }[] = [
    { bg: '#dbeafe', color: '#2563eb' },
    { bg: '#ede9fe', color: '#7c3aed' },
    { bg: '#ccfbf1', color: '#0d9488' },
    { bg: '#fce7f3', color: '#db2777' },
    { bg: '#e0e7ff', color: '#4f46e5' },
    { bg: '#fef3c7', color: '#d97706' },
    { bg: '#fee2e2', color: '#dc2626' },
    { bg: '#cffafe', color: '#0891b2' },
  ];

  getAvatarBg(initials: string): string {
    return this.avatarColors[this.hashInitials(initials)].bg;
  }

  getAvatarColor(initials: string): string {
    return this.avatarColors[this.hashInitials(initials)].color;
  }

  private hashInitials(initials: string): number {
    let hash = 0;
    for (let i = 0; i < (initials || '').length; i++) {
      hash = initials.charCodeAt(i) + ((hash << 5) - hash);
    }
    return Math.abs(hash) % this.avatarColors.length;
  }

  formatCurrencyValue(value: number | null | undefined): string {
    if (value == null) return '';
    return `\u20B9${Number(value).toLocaleString('en-IN')}`;
  }

  execRowData: ExecutivePerformanceRow[] = [];
  topExecutive: TopExecutive | null = null;

  // ── Recent Activity ──
  isLoadingActivity = true;
  activities: ActivityItem[] = [];

  ngOnInit(): void {
    this.loadTiles();
    this.loadGraph();
    this.loadExecutives();
    this.loadRecentActivity();
  }

  loadTiles(): void {
    this.isLoadingTiles = true;
    this.dashboardService.getTiles().subscribe({
      next: (data) => {
        this.tiles = data;
        this.isLoadingTiles = false;
      },
      error: () => {
        this.isLoadingTiles = false;
      }
    });
  }

  loadGraph(): void {
    this.isLoadingGraph = true;
    this.dashboardService.getGraphData(this.selectedPeriod, this.selectedDays).subscribe({
      next: (data) => {
        this.subscriptionBreakdown = data.subscriptionStatus;
        this.buildSalesChart(data);
        this.buildDonutChart(data.subscriptionStatus);
        this.isLoadingGraph = false;
      },
      error: () => {
        this.isLoadingGraph = false;
      }
    });
  }

  onPeriodChange(period: 'daily' | 'monthly'): void {
    this.selectedPeriod = period;
    this.loadGraph();
  }

  loadExecutives(): void {
    this.isLoadingExecutives = true;
    this.dashboardService.getExecutivePerformance().subscribe({
      next: (data) => {
        this.execRowData = data.executives;
        this.topExecutive = data.topExecutive;
        this.isLoadingExecutives = false;
      },
      error: () => {
        this.isLoadingExecutives = false;
      }
    });
  }

  loadRecentActivity(): void {
    this.isLoadingActivity = true;
    this.dashboardService.getRecentActivity(10).subscribe({
      next: (data) => {
        this.activities = data.activities;
        this.isLoadingActivity = false;
      },
      error: () => {
        this.isLoadingActivity = false;
      }
    });
  }

  getActivityBulletClass(type: string): string {
    switch (type) {
      case 'subscription_activated': return 'bullet-green';
      case 'subscription_expired': return 'bullet-red';
      case 'new_customer': return 'bullet-blue';
      case 'trial_started': return 'bullet-teal';
      default: return 'bullet-gray';
    }
  }

  formatTimestamp(ts: string): string {
    const d = new Date(ts);
    const date = d.toLocaleDateString('en-CA'); // yyyy-mm-dd
    const time = d.toLocaleTimeString('en-US', { hour: '2-digit', minute: '2-digit', hour12: false });
    return `${date} ${time}`;
  }

  formatCurrency(value: number): string {
    if (value >= 100000) return `₹${(value / 100000).toFixed(1)}L`;
    if (value >= 1000) return `₹${(value / 1000).toFixed(0)}k`;
    return `₹${value.toLocaleString('en-IN')}`;
  }

  private buildSalesChart(data: DealerDashboardGraph): void {
    const categories = data.salesTrend.map(p => {
      if (this.selectedPeriod === 'monthly') return p.date;
      const d = new Date(p.date);
      return d.toLocaleDateString('en-US', { month: 'short', day: '2-digit' });
    });
    const salesValues = data.salesTrend.map(p => p.sales);

    this.salesChartOptions = {
      chart: {
        type: 'areaspline',
        height: 280,
        backgroundColor: 'transparent',
        style: { fontFamily: 'Inter, Segoe UI, sans-serif' }
      },
      title: { text: undefined },
      credits: { enabled: false },
      legend: { enabled: false },
      xAxis: {
        categories,
        tickInterval: Math.max(1, Math.floor(categories.length / 5)),
        labels: { style: { color: '#94a3b8', fontSize: '12px' } },
        lineColor: '#e5e7eb',
        tickColor: 'transparent'
      },
      yAxis: {
        title: { text: undefined },
        labels: {
          style: { color: '#94a3b8', fontSize: '12px' },
          formatter: function () { 
            const v = this.value as number;
            return v >= 1000 ? `₹${(v / 1000).toFixed(0)}k` : `₹${v}`; 
          }
        },
        gridLineColor: '#f1f5f9'
      },
      tooltip: {
        shared: true,
        useHTML: true,
        formatter: function () {
          const v = this.y ?? 0;
          return `<b>${this.x}</b><br/>Sales: ₹${v.toLocaleString('en-IN')}`;
        }
      },
      plotOptions: {
        areaspline: {
          fillColor: {
            linearGradient: { x1: 0, y1: 0, x2: 0, y2: 1 },
            stops: [[0, 'rgba(59,130,246,0.28)'], [1, 'rgba(59,130,246,0.04)']]
          },
          lineColor: '#3b82f6',
          lineWidth: 3,
          marker: { enabled: false, states: { hover: { enabled: true, radius: 5 } } }
        }
      },
      series: [{
        type: 'areaspline',
        name: 'Sales',
        data: salesValues
      }]
    };
    this.updateSalesChart = true;
  }

  private buildDonutChart(s: SubscriptionStatusBreakdown): void {
    this.donutChartOptions = {
      chart: {
        type: 'pie',
        height: 220,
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
          showInLegend: false
        }
      },
      series: [{
        type: 'pie',
        name: 'Subscriptions',
        data: [
          { name: 'Active', y: s.active, color: '#22c55e' },
          { name: 'Trial', y: s.trial, color: '#38bdf8' },
          { name: 'Expired', y: s.expired, color: '#f97316' },
          { name: 'Suspended', y: s.suspended, color: '#f59e0b' },
          { name: 'Pending', y: s.pending, color: '#94a3b8' }
        ].filter(d => d.y > 0)
      }]
    };
    this.updateDonutChart = true;
  }
}
