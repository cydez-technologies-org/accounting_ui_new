import { AfterViewInit, Component, ElementRef, OnDestroy, OnInit, ViewChild } from '@angular/core';
import { Chart, ChartOptions, TooltipItem, registerables } from 'chart.js';
import { KeyManagementService, DealerKeySummary, KeyLedgerEntry, AvailableDealerKey } from '../../../services/key-management.service';
import { AuthService } from '../../../../auth/services/auth.service';

Chart.register(...registerables);

type StatAccent = 'mint' | 'lavender' | 'blue' | 'violet' | 'amber';

interface QuickAction {
  label: string;
  icon: string;
  variant: 'primary' | 'ghost';
}

interface StatCard {
  label: string;
  helper: string;
  value: string;
  icon: string;
  accent: StatAccent;
}

interface ActivityRow {
  reference: string;
  entity: string;
  type: 'activation' | 'topup' | 'consumption';
  date: string;
  amount: string;
  keys: string;
}

interface LineChartOverrides {
  max?: number;
  stepSize?: number;
  yFormatter?: (value: string | number) => string;
}

@Component({
  selector: 'app-dealer-key-management-overview',
  standalone: false,
  templateUrl: './dealer-key-management-overview.component.html',
  styleUrls: ['./dealer-key-management-overview.component.scss']
})
export class DealerKeyManagementOverviewComponent implements AfterViewInit, OnDestroy, OnInit {
  @ViewChild('usageChart') usageChart?: ElementRef<HTMLCanvasElement>;
  @ViewChild('activationChart') activationChart?: ElementRef<HTMLCanvasElement>;
  @ViewChild('balanceHistoryChart') balanceHistoryChart?: ElementRef<HTMLCanvasElement>;

  searchTerm = '';
  isLoadingBalance = false;
  isLoadingActivity = false;
  balanceData: DealerKeySummary | null = null;
  private dealerId: number | null = null;

  // Available keys popup
  showKeysPopup = false;
  isLoadingKeys = false;
  availableKeys: AvailableDealerKey[] = [];
  keysSearchTerm = '';
  quickActions: QuickAction[] = [];

  spotlightActions: QuickAction[] = [];

  statCards: StatCard[] = [
    { label: 'Keys Purchased', helper: '(Lifetime \u20b9)', value: '\u20b9280', icon: 'bi-hash', accent: 'mint' },
    { label: 'Keys Consumed', helper: '(Lifetime \u20b9)', value: '\u20b9165', icon: 'bi-key', accent: 'lavender' },
    { label: 'Cash Activations', helper: '(MTD \u20b9)', value: '\u20b912,500', icon: 'bi-currency-rupee', accent: 'blue' },
    { label: 'Total Cash', helper: 'Customers', value: '42', icon: 'bi-people', accent: 'violet' },
    { label: 'Pending Top-up', helper: 'Requests', value: '1', icon: 'bi-clock-history', accent: 'amber' }
  ];

  activityRowData: ActivityRow[] = [];

  get filteredActivityData(): ActivityRow[] {
    const term = this.searchTerm.trim().toLowerCase();
    if (!term) return this.activityRowData;
    return this.activityRowData.filter(r =>
      r.reference.toLowerCase().includes(term) ||
      r.entity.toLowerCase().includes(term) ||
      r.type.toLowerCase().includes(term) ||
      r.date.toLowerCase().includes(term) ||
      r.amount.toLowerCase().includes(term) ||
      r.keys.toLowerCase().includes(term)
    );
  }

  private charts: Chart<any, any, any>[] = [];

  constructor(
    private keyManagementService: KeyManagementService,
    private authService: AuthService
  ) {
    this.dealerId = this.authService.getDealerId();
  }

  ngOnInit(): void {
    this.loadDealerBalance();
    this.loadRecentActivity();
  }

  ngAfterViewInit(): void {
    setTimeout(() => this.initializeCharts());
  }

  ngOnDestroy(): void {
    this.charts.forEach(chart => chart.destroy());
  }

  private loadDealerBalance(): void {
    const id = this.dealerId ?? 1;
    this.isLoadingBalance = true;
    this.keyManagementService.getDealerBalance(id).subscribe({
      next: (data) => {
        this.balanceData = data;
        this.isLoadingBalance = false;
        this.updateStatCards(data);
      },
      error: () => {
        this.isLoadingBalance = false;
      }
    });
  }

  private updateStatCards(data: DealerKeySummary): void {
    this.statCards = [
      { label: 'Keys Purchased', helper: 'Lifetime', value: String(data.totalKeysPurchased), icon: 'bi-hash', accent: 'mint' },
      { label: 'Keys Consumed', helper: 'Lifetime', value: String(data.totalKeysUsed), icon: 'bi-link-45deg', accent: 'lavender' },
      { label: 'Available Keys', helper: 'Balance', value: String(data.availableKeys), icon: 'bi-currency-rupee', accent: 'blue' },
      { label: 'Total Amount Paid', helper: '₹', value: `₹${data.totalAmountPaid.toLocaleString('en-IN')}`, icon: 'bi-people', accent: 'violet' },
      { label: 'Total Transactions', helper: 'Count', value: String(data.totalTransactions), icon: 'bi-clock-history', accent: 'amber' }
    ];
  }

  private initializeCharts(): void {
    this.createUsageChart();
    this.createActivationChart();
    this.createBalanceHistoryChart();
  }

  private createUsageChart(): void {
    const ctx = this.usageChart?.nativeElement.getContext('2d');
    if (!ctx) {
      return;
    }

    const purchaseGradient = ctx.createLinearGradient(0, 0, 0, 260);
    purchaseGradient.addColorStop(0, 'rgba(34, 197, 94, 0.35)');
    purchaseGradient.addColorStop(1, 'rgba(34, 197, 94, 0.05)');

    const consumptionGradient = ctx.createLinearGradient(0, 0, 0, 260);
    consumptionGradient.addColorStop(0, 'rgba(239, 68, 68, 0.25)');
    consumptionGradient.addColorStop(1, 'rgba(239, 68, 68, 0.04)');

    const chart = new Chart(ctx, {
      type: 'line',
      data: {
        labels: ['Oct', 'Nov', 'Dec', 'Jan', 'Feb'],
        datasets: [
          {
            label: 'Keys Purchased',
            data: [38, 60, 0, 78, 100],
            borderColor: '#16a34a',
            backgroundColor: purchaseGradient,
            tension: 0.4,
            fill: true,
            borderWidth: 3,
            pointRadius: 0,
            pointHitRadius: 18
          },
          {
            label: 'Keys Consumed',
            data: [32, 45, 38, 40, 12],
            borderColor: '#dc2626',
            backgroundColor: consumptionGradient,
            tension: 0.35,
            fill: true,
            borderWidth: 2,
            pointRadius: 0,
            pointHitRadius: 18
          }
        ]
      },
      options: this.getLineOptions('keys', { max: 100, stepSize: 25 })
    });

    this.charts.push(chart);
  }

  private createActivationChart(): void {
    const ctx = this.activationChart?.nativeElement.getContext('2d');
    if (!ctx) {
      return;
    }

    const chart = new Chart(ctx, {
      type: 'bar',
      data: {
        labels: ['Oct', 'Nov', 'Dec', 'Jan', 'Feb'],
        datasets: [
          {
            label: 'Cash Activation Value',
            data: [45000, 62000, 51000, 78000, 32000],
            backgroundColor: '#2563eb',
            hoverBackgroundColor: '#1d4ed8',
            borderRadius: 18,
            barPercentage: 0.45,
            borderSkipped: false
          }
        ]
      },
      options: this.getBarOptions()
    });

    this.charts.push(chart);
  }

  private createBalanceHistoryChart(): void {
    const ctx = this.balanceHistoryChart?.nativeElement.getContext('2d');
    if (!ctx) {
      return;
    }

    const chart = new Chart(ctx, {
      type: 'line',
      data: {
        labels: ['Oct', 'Nov', 'Dec', 'Jan', 'Feb'],
        datasets: [
          {
            label: 'Balance History',
            data: [48, 62, 45, 88, 185],
            borderColor: '#2563eb',
            backgroundColor: 'rgba(37, 99, 235, 0.15)',
            fill: true,
            pointRadius: 4,
            pointBackgroundColor: '#fff',
            pointBorderColor: '#2563eb',
            tension: 0.4,
            borderWidth: 3
          }
        ]
      },
      options: this.getLineOptions('₹', {
        yFormatter: value => `₹${value}k`,
        stepSize: 50,
        max: 200
      })
    });

    this.charts.push(chart);
  }

  private getLineOptions(suffix: string, overrides: LineChartOverrides = {}): ChartOptions<'line'> {
    const { max, stepSize, yFormatter } = overrides;

    return {
      responsive: true,
      maintainAspectRatio: false,
      interaction: {
        intersect: false,
        mode: 'index'
      },
      plugins: {
        legend: { display: false },
        tooltip: {
          backgroundColor: '#0f172a',
          callbacks: {
            label: (context: TooltipItem<'line'>) => `${context.dataset.label}: ${context.formattedValue} ${suffix}`
          }
        }
      },
      scales: {
        x: {
          grid: { display: false },
          border: { display: false },
          ticks: {
            color: '#94a3b8',
            font: { size: 12 }
          }
        },
        y: {
          beginAtZero: true,
          suggestedMax: max,
          grid: {
            color: 'rgba(148, 163, 184, 0.25)'
          },
          border: { display: false },
          ticks: {
            color: '#94a3b8',
            stepSize,
            callback: (value: string | number) => (yFormatter ? yFormatter(value) : `${value}`)
          }
        }
      }
    };
  }

  private getBarOptions(): ChartOptions<'bar'> {
    return {
      responsive: true,
      maintainAspectRatio: false,
      interaction: {
        intersect: false,
        mode: 'index'
      },
      plugins: {
        legend: { display: false },
        tooltip: {
          backgroundColor: '#0f172a',
          callbacks: {
            label: (context: TooltipItem<'bar'>) => `₹${context.formattedValue}`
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
          ticks: {
            color: '#94a3b8',
            callback: (value: string | number) => `₹${Number(value).toLocaleString('en-IN')}`
          },
          grid: {
            color: 'rgba(148, 163, 184, 0.2)'
          },
          border: { display: false }
        }
      }
    };
  }

  formatType(value: ActivityRow['type']): string {
    switch (value) {
      case 'activation':
        return 'Activation';
      case 'topup':
        return 'Top-up';
      default:
        return 'Consumption';
    }
  }

  private loadRecentActivity(): void {
    const id = this.dealerId ?? 1;
    this.isLoadingActivity = true;
    this.keyManagementService.getDealerLedger(id).subscribe({
      next: (entries: KeyLedgerEntry[]) => {
        this.activityRowData = entries
          .sort((a, b) => new Date(b.dateTime).getTime() - new Date(a.dateTime).getTime())
          .slice(0, 20)
          .map(e => this.mapLedgerToActivity(e));
        this.isLoadingActivity = false;
      },
      error: () => {
        this.isLoadingActivity = false;
      }
    });
  }

  openKeysPopup(): void {
    this.showKeysPopup = true;
    this.keysSearchTerm = '';
    if (this.availableKeys.length === 0) {
      this.loadAvailableKeys();
    }
  }

  closeKeysPopup(): void {
    this.showKeysPopup = false;
  }

  private loadAvailableKeys(): void {
    const id = this.dealerId ?? 1;
    this.isLoadingKeys = true;
    this.keyManagementService.getAvailableKeys(id).subscribe({
      next: (keys) => {
        this.availableKeys = keys;
        this.isLoadingKeys = false;
      },
      error: () => {
        this.availableKeys = [];
        this.isLoadingKeys = false;
      }
    });
  }

  get filteredAvailableKeys(): AvailableDealerKey[] {
    const term = this.keysSearchTerm.trim().toLowerCase();
    if (!term) return this.availableKeys;
    return this.availableKeys.filter(k =>
      k.keyCode.toLowerCase().includes(term) ||
      k.planName?.toLowerCase().includes(term)
    );
  }

  private mapLedgerToActivity(entry: KeyLedgerEntry): ActivityRow {
    const type: ActivityRow['type'] = entry.type === 'topup' ? 'topup'
      : entry.type === 'deducted' ? 'activation' : 'consumption';

    const sign = entry.type === 'topup' ? '+' : '';
    const amount = `${sign}₹${Math.abs(entry.amount).toLocaleString('en-IN')}`;

    const keyAbs = Math.abs(entry.keysDelta);
    const keySign = entry.keysDelta >= 0 ? '+' : '-';
    const keys = `${keySign}${keyAbs} key${keyAbs !== 1 ? 's' : ''}`;

    const date = new Date(entry.dateTime).toLocaleDateString('en-CA');

    return {
      reference: entry.activationId || `TXN-${entry.id}`,
      entity: entry.customer || entry.notes || '—',
      type,
      date,
      amount,
      keys
    };
  }
}
