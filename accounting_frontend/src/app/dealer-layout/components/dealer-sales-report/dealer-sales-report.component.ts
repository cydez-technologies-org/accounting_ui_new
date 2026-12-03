import { Component, OnInit } from '@angular/core';
import { forkJoin } from 'rxjs';
import {
  DealerSalesReportService,
  DealerSalesKpi,
  DealerSalesRevenue,
  MonthOnMonthItem,
  DealerDailyBreakdown,
  DailySalesItem,
  CustomerSalesRow,
  ExecutiveOption,
  ExecutiveSalesRow
} from '../../services/dealer-sales-report.service';

type KpiCard = {
  title: string;
  value: string;
  change: string;
  trend: 'up' | 'down';
  icon: string;
};

type RevenueBar = {
  label: string;
  value: string;
  height: string;
};

type MonthStat = {
  month: string;
  amount: string;
  change: string;
  trend: 'up' | 'down';
};

type DailyRow = {
  date: string;
  sales: string;
  rawSales: number;
  change: string;
  trend: 'up' | 'down';
};

type ChartPoint = {
  label: string;
  value: number;
};

@Component({
  selector: 'app-dealer-sales-report',
  standalone: false,
  templateUrl: './dealer-sales-report.component.html',
  styleUrls: ['./dealer-sales-report.component.scss']
})
export class DealerSalesReportComponent implements OnInit {
  kpiCards: KpiCard[] = [];
  revenueBars: RevenueBar[] = [];
  monthStats: MonthStat[] = [];

  // Daily breakdown
  dailyRows: DailyRow[] = [];
  dailyChartPoints: ChartPoint[] = [];
  dailyMonthLabel = '';
  dailyTotal = '';
  isDailyLoading = false;

  // Customer sales
  customerMonthColumns: string[] = [];
  customerRows: { name: string; location: string; execName: string; monthValues: string[]; total: string }[] = [];
  customerMonthTotals: string[] = [];
  customerGrandTotal = '';
  customerExecutives: ExecutiveOption[] = [];
  selectedExecutiveId: number | null = null;
  isCustomerSalesLoading = false;

  // Executive sales
  execMonthColumns: string[] = [];
  execRows: { name: string; city: string; customerCount: number; monthValues: string[]; total: string }[] = [];
  execMonthTotals: string[] = [];
  execGrandTotal = '';
  isExecSalesLoading = false;

  isLoading = true;
  hasError = false;
  dealerName = '';
  fyLabel = '';
  activeTab = 0;

  readonly tabs = ['Dealer Overview', 'Daily Breakdown', 'Customer Sales', 'Executive Sales'];

  private readonly currencyFmt = new Intl.NumberFormat('en-IN', {
    style: 'currency',
    currency: 'INR',
    maximumFractionDigits: 0
  });

  constructor(private salesReportService: DealerSalesReportService) {}

  ngOnInit(): void {
    this.loadData();
  }

  selectTab(index: number): void {
    this.activeTab = index;
    if (index === 1 && this.dailyRows.length === 0) {
      this.loadDailyBreakdown();
    }
    if (index === 2 && this.customerRows.length === 0) {
      this.loadCustomerSales();
    }
    if (index === 3 && this.execRows.length === 0) {
      this.loadExecutiveSales();
    }
  }

  onExecutiveFilterChange(executiveId: number | null): void {
    this.selectedExecutiveId = executiveId;
    this.loadCustomerSales(executiveId ?? undefined);
  }

  private loadCustomerSales(executiveId?: number): void {
    this.isCustomerSalesLoading = true;
    this.salesReportService.getCustomerSales(executiveId).subscribe({
      next: (data) => {
        this.customerMonthColumns = data.monthColumns;
        this.customerExecutives = data.executives;
        this.customerGrandTotal = this.currencyFmt.format(data.grandTotal);
        this.customerMonthTotals = data.monthTotals.map(v => this.currencyFmt.format(v));
        this.customerRows = data.customers.map(c => ({
          name: c.customerName,
          location: c.location,
          execName: c.executiveName,
          monthValues: c.monthlySales.map(v => v != null ? this.currencyFmt.format(v) : '—'),
          total: this.currencyFmt.format(c.total)
        }));
        this.isCustomerSalesLoading = false;
      },
      error: () => {
        this.customerRows = [];
        this.customerMonthColumns = [];
        this.customerMonthTotals = [];
        this.customerGrandTotal = '₹0';
        this.isCustomerSalesLoading = false;
      }
    });
  }

  private loadExecutiveSales(): void {
    this.isExecSalesLoading = true;
    this.salesReportService.getExecutiveSales().subscribe({
      next: (data) => {
        this.execMonthColumns = data.monthColumns;
        this.execGrandTotal = this.currencyFmt.format(data.grandTotal);
        this.execMonthTotals = data.monthTotals.map(v => this.currencyFmt.format(v));
        this.execRows = data.executives.map(e => ({
          name: e.executiveName,
          city: e.city,
          customerCount: e.customerCount,
          monthValues: e.monthlySales.map(v => v != null ? this.currencyFmt.format(v) : '—'),
          total: this.currencyFmt.format(e.total)
        }));
        this.isExecSalesLoading = false;
      },
      error: () => {
        this.execRows = [];
        this.execMonthColumns = [];
        this.execMonthTotals = [];
        this.execGrandTotal = '₹0';
        this.isExecSalesLoading = false;
      }
    });
  }

  private loadDailyBreakdown(year?: number, month?: number): void {
    this.isDailyLoading = true;
    this.salesReportService.getDailyBreakdown(year, month).subscribe({
      next: (data) => {
        this.dailyMonthLabel = data.monthLabel;
        this.dailyTotal = this.currencyFmt.format(data.monthTotal);
        this.buildDailyRows(data.days);
        this.buildDailyChart(data.days);
        this.isDailyLoading = false;
      },
      error: () => {
        this.dailyRows = [];
        this.dailyChartPoints = [];
        this.dailyMonthLabel = '';
        this.dailyTotal = '₹0';
        this.isDailyLoading = false;
      }
    });
  }

  private buildDailyRows(days: DailySalesItem[]): void {
    this.dailyRows = days.map((d, i) => ({
      date: d.dateLabel,
      sales: this.currencyFmt.format(d.sales),
      rawSales: d.sales,
      change: i === 0 ? '' : `${d.changePercent >= 0 ? '+' : ''}${d.changePercent}%`,
      trend: d.trend
    }));
  }

  private buildDailyChart(days: DailySalesItem[]): void {
    this.dailyChartPoints = days.map(d => {
      const date = new Date(d.date);
      const dayNum = date.getDate();
      const monthShort = date.toLocaleString('en-US', { month: 'short' });
      return {
        label: `${monthShort} ${dayNum}`,
        value: d.sales
      };
    });
    this.computeChartPoints();
  }

  /** SVG polyline points for the line chart */
  dailyLinePoints = '';
  /** SVG polygon points for the filled area under the line */
  dailyAreaPoints = '';

  private computeChartPoints(): void {
    const pts = this.dailyChartPoints;
    if (!pts.length) {
      this.dailyLinePoints = '';
      this.dailyAreaPoints = '';
      return;
    }

    const maxVal = Math.max(...pts.map(p => p.value), 1);
    const svgW = 1000;
    const svgH = 300;
    const padding = 10;

    const coords = pts.map((p, i) => {
      const x = pts.length === 1 ? svgW / 2 : padding + (i / (pts.length - 1)) * (svgW - 2 * padding);
      const y = svgH - padding - ((p.value / maxVal) * (svgH - 2 * padding));
      return { x: Math.round(x * 10) / 10, y: Math.round(y * 10) / 10 };
    });

    this.dailyLinePoints = coords.map(c => `${c.x},${c.y}`).join(' ');
    // Area: line points + bottom-right + bottom-left to close the polygon
    this.dailyAreaPoints = this.dailyLinePoints + ` ${coords[coords.length - 1].x},${svgH} ${coords[0].x},${svgH}`;
  }

  private loadData(): void {
    this.isLoading = true;
    this.hasError = false;

    forkJoin({
      kpi: this.salesReportService.getKpi(),
      revenue: this.salesReportService.getRevenue()
    }).subscribe({
      next: ({ kpi, revenue }) => {
        this.dealerName = kpi.dealerCompanyName || 'Dealer';
        this.fyLabel = kpi.thisYearLabel || '';
        this.buildKpiCards(kpi);
        this.buildRevenueBars(revenue);
        this.buildMonthStats(revenue.monthOnMonth);
        this.isLoading = false;
      },
      error: () => {
        this.buildFallbackKpiCards();
        this.isLoading = false;
        this.hasError = true;
      }
    });
  }

  private buildKpiCards(kpi: DealerSalesKpi): void {
    this.kpiCards = [
      {
        title: "Today's Sales",
        value: this.currencyFmt.format(kpi.todaySales),
        change: kpi.todayChangePercent !== 0 ? `${kpi.todayChangePercent > 0 ? '+' : ''}${kpi.todayChangePercent}%` : '',
        trend: kpi.todayChangePercent >= 0 ? 'up' : 'down',
        icon: 'bi-currency-rupee'
      },
      {
        title: `This Month (${kpi.thisMonthLabel})`,
        value: this.currencyFmt.format(kpi.thisMonthSales),
        change: kpi.thisMonthChangePercent !== 0 ? `${kpi.thisMonthChangePercent > 0 ? '+' : ''}${kpi.thisMonthChangePercent}%` : '',
        trend: kpi.thisMonthChangePercent >= 0 ? 'up' : 'down',
        icon: 'bi-calendar-event'
      },
      {
        title: `Last Month (${kpi.lastMonthLabel})`,
        value: this.currencyFmt.format(kpi.lastMonthSales),
        change: '',
        trend: 'up',
        icon: 'bi-calendar3'
      },
      {
        title: `This Year (${kpi.thisYearLabel})`,
        value: this.currencyFmt.format(kpi.thisYearSales),
        change: kpi.thisYearChangePercent !== 0 ? `${kpi.thisYearChangePercent > 0 ? '+' : ''}${kpi.thisYearChangePercent}%` : '',
        trend: kpi.thisYearChangePercent >= 0 ? 'up' : 'down',
        icon: 'bi-graph-up-arrow'
      },
      {
        title: 'Avg Daily Sales',
        value: this.currencyFmt.format(kpi.avgDailySales),
        change: '',
        trend: 'up',
        icon: 'bi-arrow-up-right'
      }
    ];
  }

  private buildFallbackKpiCards(): void {
    this.kpiCards = [
      { title: "Today's Sales", value: '₹0', change: '', trend: 'up', icon: 'bi-currency-rupee' },
      { title: 'This Month', value: '₹0', change: '', trend: 'up', icon: 'bi-calendar-event' },
      { title: 'Last Month', value: '₹0', change: '', trend: 'up', icon: 'bi-calendar3' },
      { title: 'This Year', value: '₹0', change: '', trend: 'up', icon: 'bi-graph-up-arrow' },
      { title: 'Avg Daily Sales', value: '₹0', change: '', trend: 'up', icon: 'bi-arrow-up-right' }
    ];
  }

  private buildRevenueBars(rev: DealerSalesRevenue): void {
    const maxRevenue = Math.max(...rev.monthlyRevenue.map(m => m.revenue), 1);

    this.revenueBars = rev.monthlyRevenue.map(m => {
      const heightPct = Math.max(Math.round((m.revenue / maxRevenue) * 100), 5);
      return {
        label: m.label,
        value: this.formatShort(m.revenue),
        height: `${heightPct}%`
      };
    });
  }

  private buildMonthStats(mom: MonthOnMonthItem[]): void {
    this.monthStats = mom.map(m => ({
      month: m.month,
      amount: this.currencyFmt.format(m.amount),
      change: `${m.changePercent >= 0 ? '+' : ''}${m.changePercent}%`,
      trend: m.trend
    }));
  }

  /** Format large numbers as ₹X.XL or ₹X.XK */
  private formatShort(value: number): string {
    if (value >= 100000) {
      return `₹${(value / 100000).toFixed(1)}L`;
    } else if (value >= 1000) {
      return `₹${(value / 1000).toFixed(1)}K`;
    }
    return `₹${value}`;
  }
}
