import { Component, OnInit, ViewChild, ElementRef, AfterViewInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { AuthService } from '../../auth/services/auth.service';
import { DistributorDashboardService } from '../services/distributor-dashboard.service';
import { Chart, registerables } from 'chart.js';

interface DashboardCard {
  title: string;
  value: string | number;
  change: string;
  changeType: 'positive' | 'negative';
  icon: string;
  color: string;
}

interface QuickAction {
  title: string;
  description: string;
  icon: string;
  route: string;
  queryParams?: { [key: string]: string };
}

interface RecentAction {
  title: string;
  description: string;
  time: string;
  type: 'success' | 'warning' | 'info';
}

interface Alert {
  title: string;
  description: string;
  time: string;
  type: 'critical' | 'warning';
}

@Component({
  selector: 'app-distributor-dashboard',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './distributor-dashboard.component.html',
  styleUrls: ['./distributor-dashboard.component.scss']
})
export class DistributorDashboardComponent implements OnInit, AfterViewInit {

  @ViewChild('salesChart', { static: false }) salesChart!: ElementRef;
  @ViewChild('licenseChart', { static: false }) licenseChart!: ElementRef;

  private salesChartInstance: any;
  private licenseChartInstance: any;
  
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly dashboardService = inject(DistributorDashboardService);

  dashboardCards: DashboardCard[] = [];
  quickActions: QuickAction[] = [];
  recentActions: RecentAction[] = [];
  activeAlerts: Alert[] = [];
  currentUser: any;
  loading = true;
  salesChartData: any;
  licenseChartData: any;
  constructor() {
    Chart.register(...registerables);
  }

  ngOnInit(): void {
    this.currentUser = this.authService.currentUserEmail;
    this.initializeQuickActions();
    this.loadDashboardData();
  }

  ngAfterViewInit(): void {
    // Charts will be initialized after data loads
  }

  private initializeQuickActions(): void {
    this.quickActions = [
      {
        title: 'Add Dealer',
        description: 'Add a new dealer to your network',
        icon: 'fas fa-user-plus',
        route: '/distributor/dashboard/dealers',
        queryParams: { mode: 'add' }
      },
      {
        title: 'Manage Dealers',
        description: 'View and manage all dealers',
        icon: 'fas fa-users-cog',
        route: '/distributor/dashboard/dealers'
      },
      {
        title: 'Subscriptions',
        description: 'Manage dealer subscriptions',
        icon: 'fas fa-credit-card',
        route: '/subscriptions'
      },
      {
        title: 'View Reports',
        description: 'Check sales and performance',
        icon: 'fas fa-chart-bar',
        route: '/reports'
      }
    ];
  }

  private loadDashboardData(): void {
    this.loading = true;
    this.dashboardService.getDashboardStats().subscribe({
      next: (stats) => {
        // Update dashboard cards
        this.dashboardCards = [
          {
            title: 'Active Dealers',
            value: stats.activeDealers,
            change: `${stats.activeDealers} total`,
            changeType: 'positive',
            icon: 'fas fa-users',
            color: 'blue'
          },
          {
            title: 'Keys Issued',
            value: stats.totalKeys,
            change: `${stats.totalKeys} total keys`,
            changeType: 'positive',
            icon: 'fas fa-key',
            color: 'cyan'
          },
          {
            title: 'Active Subscriptions',
            value: stats.activeSubscriptions,
            change: `${stats.activeSubscriptions} active`,
            changeType: 'positive',
            icon: 'fas fa-credit-card',
            color: 'blue'
          },
          {
            title: 'Monthly Revenue',
            value: '₹' + Math.round(stats.monthlyRevenue).toLocaleString('en-IN'),
            change: 'This month',
            changeType: 'positive',
            icon: 'fas fa-rupee-sign',
            color: 'cyan'
          }
        ];

        // Update recent actions and alerts
        this.recentActions = stats.recentActions;
        this.activeAlerts = stats.activeAlerts;

        // Store chart data for initialization
        this.salesChartData = stats.salesData;
        this.licenseChartData = stats.licenseData;

        // Initialize charts after a brief delay to ensure DOM is ready
        setTimeout(() => this.initializeCharts(), 100);
        this.loading = false;
      },
      error: (error) => {
        console.error('Error loading dashboard:', error);
        this.loading = false;
      }
    });
  }

  private initializeCharts(): void {
    if (!this.salesChart || !this.licenseChart) return;

    // Sales Activity Chart
    this.salesChartInstance = new Chart(this.salesChart.nativeElement, {
      type: 'line',
      data: {
        labels: this.salesChartData?.labels || ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'],
        datasets: [
          {
            label: 'Keys Issued',
            data: this.salesChartData?.sales || [],
            borderColor: '#60A5FA',
            backgroundColor: 'rgba(96, 165, 250, 0.1)',
            fill: true,
            tension: 0.4
          },
          {
            label: 'Revenue (₹)',
            data: this.salesChartData?.revenue || [],
            borderColor: '#34D399',
            backgroundColor: 'rgba(52, 211, 153, 0.1)',
            fill: true,
            tension: 0.4
          }
        ]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          legend: {
            display: false
          }
        },
        scales: {
          x: {
            grid: {
              display: false
            }
          },
          y: {
            grid: {
              display: true,
              color: '#E5E7EB'
            }
          }
        }
      }
    });

    // Subscription Status Chart
    this.licenseChartInstance = new Chart(this.licenseChart.nativeElement, {
      type: 'bar',
      data: {
        labels: this.licenseChartData?.labels || ['Active', 'Trial', 'Expired', 'Pending'],
        datasets: [{
          data: this.licenseChartData?.data || [0, 0, 0, 0],
          backgroundColor: [
            '#10B981',
            '#3B82F6',
            '#EF4444',
            '#F59E0B'
          ]
        }]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          legend: {
            display: false
          }
        },
        scales: {
          x: {
            grid: {
              display: false
            }
          },
          y: {
            grid: {
              display: false
            },
            ticks: {
              display: false
            }
          }
        }
      }
    });
  }

  navigateToAction(action: QuickAction): void {
    if (action.queryParams) {
      this.router.navigate([action.route], { queryParams: action.queryParams });
    } else {
      this.router.navigate([action.route]);
    }
  }

  viewAllRecentActions(): void {
    console.log('View all recent actions');
  }

  viewAllAlerts(): void {
    console.log('View all alerts');
  }
}