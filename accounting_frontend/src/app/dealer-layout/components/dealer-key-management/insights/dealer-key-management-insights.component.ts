import { ChangeDetectorRef, Component, ElementRef, OnDestroy, OnInit, ViewChild } from '@angular/core';
import { Location } from '@angular/common';
import { Chart, ChartOptions, TooltipItem, registerables } from 'chart.js';
import { KeyManagementService, KeyLedgerEntry } from '../../../services/key-management.service';
import { AuthService } from '../../../../auth/services/auth.service';

Chart.register(...registerables);

interface PeriodOption {
  label: string;
  value: string;
}

interface BreakdownRow {
  month: string;
  purchased: number;
  used: number;
  closingBalance: number;
  cashActivations: number;
}

interface MonthBucket {
  key: string;          // 'YYYY-MM'
  label: string;        // 'Jan'
  monthLabel: string;   // 'Jan 2026'
  purchased: number;
  consumed: number;
  revenue: number;
  balance: number;
  cashActivations: number;
}

@Component({
  selector: 'app-dealer-key-management-insights',
  standalone: false,
  templateUrl: './dealer-key-management-insights.component.html',
  styleUrls: ['./dealer-key-management-insights.component.scss']
})
export class DealerKeyManagementInsightsComponent implements OnInit, OnDestroy {
  @ViewChild('purchasedVsConsumedChart') purchasedVsConsumedChart?: ElementRef<HTMLCanvasElement>;
  @ViewChild('revenueTrendChart') revenueTrendChart?: ElementRef<HTMLCanvasElement>;
  @ViewChild('balanceMovementChart') balanceMovementChart?: ElementRef<HTMLCanvasElement>;

  selectedPeriod = '6m';
  periodOptions: PeriodOption[] = [
    { label: 'Last 3 months', value: '3m' },
    { label: 'Last 6 months', value: '6m' },
    { label: 'Last 12 months', value: '12m' },
    { label: 'This Year', value: 'ytd' }
  ];

  breakdownRows: BreakdownRow[] = [];
  isLoading = true;

  private charts: Chart<any, any, any>[] = [];
  private allBuckets: MonthBucket[] = [];
  private dealerId: number | null = null;

  constructor(
    private location: Location,
    private cdr: ChangeDetectorRef,
    private keyMgmtService: KeyManagementService,
    private authService: AuthService
  ) {}

  ngOnInit(): void {
    this.dealerId = this.authService.getDealerId();
    if (this.dealerId) {
      this.loadLedgerData(this.dealerId);
    } else {
      this.isLoading = false;
    }
  }

  ngOnDestroy(): void {
    this.destroyCharts();
  }

  goBack(): void {
    this.location.back();
  }

  onPeriodChange(): void {
    this.destroyCharts();
    this.buildBreakdownTable();
    this.buildCharts();
  }

  /* ── Load ledger data from API ── */
  private loadLedgerData(dealerId: number): void {
    this.isLoading = true;
    this.keyMgmtService.getDealerLedger(dealerId).subscribe({
      next: (entries) => {
        this.allBuckets = this.groupByMonth(entries);
        this.isLoading = false;
        this.cdr.detectChanges(); // Force DOM render so ViewChild refs resolve
        this.buildBreakdownTable();
        this.buildCharts();
      },
      error: () => {
        this.isLoading = false;
      }
    });
  }

  /* ── Group ledger entries into monthly buckets ── */
  private groupByMonth(entries: KeyLedgerEntry[]): MonthBucket[] {
    const shortMonths = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun',
                         'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

    const map = new Map<string, MonthBucket>();

    for (const e of entries) {
      const dt = new Date(e.dateTime);
      const y = dt.getFullYear();
      const m = dt.getMonth(); // 0-based
      const key = `${y}-${String(m + 1).padStart(2, '0')}`;

      if (!map.has(key)) {
        map.set(key, {
          key,
          label: shortMonths[m],
          monthLabel: `${shortMonths[m]} ${y}`,
          purchased: 0,
          consumed: 0,
          revenue: 0,
          balance: 0,
          cashActivations: 0
        });
      }

      const bucket = map.get(key)!;

      if (e.type === 'topup') {
        bucket.purchased += Math.abs(e.keysDelta);
      } else if (e.type === 'deducted') {
        bucket.consumed += Math.abs(e.keysDelta);
        bucket.revenue += Math.abs(e.amount);
        bucket.cashActivations += 1;
      }

      // Use the latest balanceAfter for this month
      bucket.balance = e.balanceAfter;
    }

    // Sort by key (chronological)
    return Array.from(map.values()).sort((a, b) => a.key.localeCompare(b.key));
  }

  /* ── Filter buckets by the selected period ── */
  private getFilteredBuckets(): MonthBucket[] {
    if (this.allBuckets.length === 0) return [];

    const now = new Date();
    let cutoff: Date;

    switch (this.selectedPeriod) {
      case '3m':
        cutoff = new Date(now.getFullYear(), now.getMonth() - 2, 1);
        break;
      case '6m':
        cutoff = new Date(now.getFullYear(), now.getMonth() - 5, 1);
        break;
      case '12m':
        cutoff = new Date(now.getFullYear(), now.getMonth() - 11, 1);
        break;
      case 'ytd':
        cutoff = new Date(now.getFullYear(), 0, 1);
        break;
      default:
        cutoff = new Date(now.getFullYear(), now.getMonth() - 5, 1);
    }

    const cutoffKey = `${cutoff.getFullYear()}-${String(cutoff.getMonth() + 1).padStart(2, '0')}`;
    return this.allBuckets.filter(b => b.key >= cutoffKey);
  }

  /* ── Chart builders ── */
  private buildCharts(): void {
    this.createPurchasedVsConsumedChart();
    this.createRevenueTrendChart();
    this.createBalanceMovementChart();
  }

  private destroyCharts(): void {
    this.charts.forEach(c => c.destroy());
    this.charts = [];
  }

  private getData() {
    const buckets = this.getFilteredBuckets();
    return {
      labels: buckets.map(b => b.label),
      monthLabels: buckets.map(b => b.monthLabel),
      purchased: buckets.map(b => b.purchased),
      consumed: buckets.map(b => b.consumed),
      revenue: buckets.map(b => b.revenue),
      balance: buckets.map(b => b.balance),
      cashActivations: buckets.map(b => b.cashActivations)
    };
  }

  /* ── Bar Chart: Purchased vs Consumed ── */
  private createPurchasedVsConsumedChart(): void {
    const ctx = this.purchasedVsConsumedChart?.nativeElement.getContext('2d');
    if (!ctx) return;

    const d = this.getData();

    const chart = new Chart(ctx, {
      type: 'bar',
      data: {
        labels: d.labels,
        datasets: [
          {
            label: 'Keys Purchased',
            data: d.purchased,
            backgroundColor: '#4ade80',
            hoverBackgroundColor: '#22c55e',
            borderRadius: 4,
            barPercentage: 0.55,
            categoryPercentage: 0.6
          },
          {
            label: 'Keys Consumed',
            data: d.consumed,
            backgroundColor: '#f87171',
            hoverBackgroundColor: '#ef4444',
            borderRadius: 4,
            barPercentage: 0.55,
            categoryPercentage: 0.6
          }
        ]
      },
      options: this.getBarOptions()
    });

    this.charts.push(chart);
  }

  /* ── Line Chart: Revenue Trend ── */
  private createRevenueTrendChart(): void {
    const ctx = this.revenueTrendChart?.nativeElement.getContext('2d');
    if (!ctx) return;

    const d = this.getData();

    const gradient = ctx.createLinearGradient(0, 0, 0, 260);
    gradient.addColorStop(0, 'rgba(96, 165, 250, 0.25)');
    gradient.addColorStop(1, 'rgba(96, 165, 250, 0.02)');

    const chart = new Chart(ctx, {
      type: 'line',
      data: {
        labels: d.labels,
        datasets: [
          {
            label: 'Revenue',
            data: d.revenue,
            borderColor: '#3b82f6',
            backgroundColor: gradient,
            fill: true,
            tension: 0.4,
            borderWidth: 2.5,
            pointRadius: 0,
            pointHitRadius: 18
          }
        ]
      },
      options: this.getLineOptions()
    });

    this.charts.push(chart);
  }

  /* ── Line Chart: Balance Movement ── */
  private createBalanceMovementChart(): void {
    const ctx = this.balanceMovementChart?.nativeElement.getContext('2d');
    if (!ctx) return;

    const d = this.getData();

    const chart = new Chart(ctx, {
      type: 'line',
      data: {
        labels: d.labels,
        datasets: [
          {
            label: 'Balance',
            data: d.balance,
            borderColor: '#7c3aed',
            backgroundColor: 'transparent',
            tension: 0.35,
            borderWidth: 2.5,
            pointRadius: 5,
            pointBackgroundColor: '#7c3aed',
            pointBorderColor: '#fff',
            pointBorderWidth: 2,
            pointHitRadius: 18
          }
        ]
      },
      options: this.getBalanceLineOptions()
    });

    this.charts.push(chart);
  }

  /* ── Build breakdown table rows ── */
  private buildBreakdownTable(): void {
    const d = this.getData();
    this.breakdownRows = d.monthLabels.map((month, i) => ({
      month,
      purchased: d.purchased[i],
      used: d.consumed[i],
      closingBalance: d.balance[i],
      cashActivations: d.cashActivations[i]
    }));
  }

  /* ── Chart options ── */
  private getBarOptions(): ChartOptions<'bar'> {
    return {
      responsive: true,
      maintainAspectRatio: false,
      interaction: { intersect: false, mode: 'index' },
      plugins: {
        legend: { display: false },
        tooltip: {
          backgroundColor: '#0f172a',
          titleFont: { size: 12 },
          bodyFont: { size: 12 },
          padding: 10,
          cornerRadius: 6,
          callbacks: {
            label: (ctx: TooltipItem<'bar'>) =>
              `${ctx.dataset.label}: ${ctx.formattedValue} keys`
          }
        }
      },
      scales: {
        x: {
          grid: { display: false },
          border: { display: false },
          ticks: { color: '#94a3b8', font: { size: 12 } }
        },
        y: {
          beginAtZero: true,
          grid: { color: 'rgba(148, 163, 184, 0.18)' },
          border: { display: false },
          ticks: {
            color: '#94a3b8',
            font: { size: 12 },
            stepSize: 25
          }
        }
      }
    };
  }

  private getLineOptions(): ChartOptions<'line'> {
    return {
      responsive: true,
      maintainAspectRatio: false,
      interaction: { intersect: false, mode: 'index' },
      plugins: {
        legend: { display: false },
        tooltip: {
          backgroundColor: '#0f172a',
          titleFont: { size: 12 },
          bodyFont: { size: 12 },
          padding: 10,
          cornerRadius: 6,
          callbacks: {
            label: (ctx: TooltipItem<'line'>) =>
              `₹${Number(ctx.raw).toLocaleString('en-IN')}`
          }
        }
      },
      scales: {
        x: {
          grid: { display: false },
          border: { display: false },
          ticks: { color: '#94a3b8', font: { size: 12 } }
        },
        y: {
          beginAtZero: true,
          grid: { color: 'rgba(148, 163, 184, 0.18)' },
          border: { display: false },
          ticks: {
            color: '#94a3b8',
            font: { size: 12 },
            stepSize: 20000,
            callback: (value: string | number) =>
              `${Number(value) / 1000}k` === '0k' ? '0' : `${Number(value).toLocaleString('en-IN')}`
          }
        }
      }
    };
  }

  private getBalanceLineOptions(): ChartOptions<'line'> {
    return {
      responsive: true,
      maintainAspectRatio: false,
      interaction: { intersect: false, mode: 'index' },
      plugins: {
        legend: { display: false },
        tooltip: {
          backgroundColor: '#fff',
          titleColor: '#0f172a',
          bodyColor: '#7c3aed',
          borderColor: '#e2e8f0',
          borderWidth: 1,
          titleFont: { size: 13, weight: 'bold' },
          bodyFont: { size: 13 },
          padding: 12,
          cornerRadius: 6,
          displayColors: false,
          callbacks: {
            label: (ctx: TooltipItem<'line'>) =>
              `Balance : ${ctx.formattedValue}`
          }
        }
      },
      scales: {
        x: {
          grid: { color: 'rgba(148, 163, 184, 0.15)' },
          border: { display: false },
          ticks: { color: '#94a3b8', font: { size: 12 } }
        },
        y: {
          beginAtZero: true,
          suggestedMax: 200,
          grid: { color: 'rgba(148, 163, 184, 0.15)' },
          border: { display: false },
          ticks: {
            color: '#94a3b8',
            font: { size: 12 },
            stepSize: 50
          }
        }
      }
    };
  }
}
