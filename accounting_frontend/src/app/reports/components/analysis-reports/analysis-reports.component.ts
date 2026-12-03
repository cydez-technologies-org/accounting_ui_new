import { Component, OnInit } from '@angular/core';
import {
  ReportsService,
  DayWiseAnalysisResponse,
  MonthlyPerformanceDto,
  GraphPointDto
} from '../../services/reports.service';
import { ExportService } from '../../../shared/services/export.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';

// Highcharts types only needed for chart options typing
import type * as Highcharts from 'highcharts';

// Colors used for monthly performance donut slices
const MONTH_COLORS = ['#2563EB', '#28C76F', '#FFB547', '#FF6B6B', '#00CFE8'];

@Component({
  selector: 'app-analysis-reports',
  standalone: false,
  templateUrl: './analysis-reports.component.html',
  styleUrl: './analysis-reports.component.scss'
})
export class AnalysisReportsComponent implements OnInit {

  // Selected date bound to the date picker (defaults to today)
  selectedDate: string = this.formatDate(new Date());

  // API response data
  analysisData: DayWiseAnalysisResponse | null = null;

  // Loading & error state
  isLoading = false;
  errorMessage = '';

  // Sparkline chart options for Total Sales & Profit Margin cards
  salesSparkOptions: Highcharts.Options = {};
  profitSparkOptions: Highcharts.Options = {};

  // Donut chart options for Monthly Performance
  monthlyDonutOptions: Highcharts.Options = {};

  // Colors assigned to each month (for legend dots)
  monthColors: string[] = [];

  constructor(
    private readonly reportsService: ReportsService,
    private readonly exportService: ExportService,
    private readonly toast: ToastService
  ) {}

  ngOnInit(): void {
    this.loadAnalysis();
  }

  /** Fetch analysis data for the selected date */
  loadAnalysis(): void {
    this.isLoading = true;
    this.errorMessage = '';

    this.reportsService.getAnalysisReport(this.selectedDate).subscribe({
      next: (data) => {
        this.analysisData = data;

        // Build sparkline area charts from 7-day graph data
        this.salesSparkOptions = this.buildSparklineOptions(data.totalSales.graphData, '#7C6BF5');
        this.profitSparkOptions = this.buildSparklineOptions(data.profitMargin.graphData, '#7C6BF5');

        // Build donut chart from monthly performance data
        this.buildMonthlyDonut(data.monthlyPerformance);

        this.isLoading = false;
      },
      error: (err) => {
        console.error('Failed to load analysis report', err);
        const status = (err as { status?: number })?.status;
        this.errorMessage = status && status >= 500
          ? 'No analysis data available for the selected date. Please try a different date.'
          : getApiErrorMessage(err, 'Failed to load analysis data. Please try again.');
        this.toast.error(this.errorMessage);
        this.isLoading = false;
      }
    });
  }

  /** Called when user picks a new date */
  onDateChange(): void {
    this.loadAnalysis();
  }

  // ─── Helper Methods ───────────────────────────────────────────

  /** Build a sparkline area chart config from graph data points */
  buildSparklineOptions(points: GraphPointDto[], color: string): Highcharts.Options {
    return {
      chart: {
        type: 'area',
        height: 130,
        margin: [10, 0, 10, 0],
        backgroundColor: 'transparent'
      },
      title: { text: undefined },
      credits: { enabled: false },
      legend: { enabled: false },
      xAxis: {
        categories: points.map(p => p.dayName),
        visible: false
      },
      yAxis: { visible: false },
      tooltip: {
        headerFormat: '<b>{point.x}</b><br/>',
        pointFormat: '₹{point.y:,.0f}',
        style: { fontSize: '11px' }
      },
      plotOptions: {
        area: {
          marker: { enabled: false, radius: 3, symbol: 'circle' },
          lineWidth: 2.5,
          fillOpacity: 0.12,
          color: color,
          states: { hover: { lineWidth: 2.5 } }
        }
      },
      series: [{
        type: 'area',
        data: points.map(p => p.value)
      }]
    };
  }

  /** Build a donut/pie chart config from monthly performance data */
  buildMonthlyDonut(months: MonthlyPerformanceDto[]): void {
    // Assign a color to each month
    this.monthColors = months.map((_, i) => MONTH_COLORS[i % MONTH_COLORS.length]);

    this.monthlyDonutOptions = {
      chart: {
        type: 'pie',
        height: 200,
        width: 200,
        backgroundColor: 'transparent'
      },
      title: { text: undefined },
      credits: { enabled: false },
      tooltip: {
        pointFormat: '₹{point.y:,.0f}',
        style: { fontSize: '11px' }
      },
      plotOptions: {
        pie: {
          innerSize: '65%',
          borderWidth: 0,
          dataLabels: { enabled: false }
        }
      },
      series: [{
        type: 'pie',
        data: months.map((m, i) => ({
          name: m.monthName,
          y: m.amount,
          color: this.monthColors[i]
        }))
      }]
    };
  }

  /** Format a number in Indian currency style (₹12,50,000.00) */
  formatCurrency(value: number): string {
    return '₹' + value.toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  }

  /** Format a Date object as 'YYYY-MM-DD' for the date picker */
  private formatDate(date: Date): string {
    const y = date.getFullYear();
    const m = String(date.getMonth() + 1).padStart(2, '0');
    const d = String(date.getDate()).padStart(2, '0');
    return `${y}-${m}-${d}`;
  }

  /** Export analysis data to Excel */
  exportToExcel(): void {
    if (!this.analysisData) {
      alert('No data to export');
      return;
    }

    // Combine all analysis data into a single exportable format
    const exportData: any[] = [];

    // Summary row
    exportData.push({
      'Section': 'Summary',
      'Metric': 'Total Sales',
      'Amount': this.exportService.formatCurrency(this.analysisData.totalSales.amount),
      'Details': this.analysisData.totalSales.comparisonText
    });
    exportData.push({
      'Section': 'Summary',
      'Metric': 'Profit Margin',
      'Amount': this.exportService.formatCurrency(this.analysisData.profitMargin.amount),
      'Details': this.analysisData.profitMargin.comparisonText
    });

    // 7-day sales trend
    this.analysisData.totalSales.graphData.forEach(point => {
      exportData.push({
        'Section': '7-Day Sales Trend',
        'Metric': point.dayName,
        'Amount': this.exportService.formatCurrency(point.value),
        'Details': this.exportService.formatDate(point.date)
      });
    });

    // 7-day profit trend
    this.analysisData.profitMargin.graphData.forEach(point => {
      exportData.push({
        'Section': '7-Day Profit Trend',
        'Metric': point.dayName,
        'Amount': this.exportService.formatCurrency(point.value),
        'Details': this.exportService.formatDate(point.date)
      });
    });

    // Monthly performance
    this.analysisData.monthlyPerformance.forEach(month => {
      exportData.push({
        'Section': 'Monthly Performance',
        'Metric': month.monthName,
        'Amount': this.exportService.formatCurrency(month.amount),
        'Details': `${month.month}/${month.year}`
      });
    });

    this.exportService.exportToExcel(exportData, {
      fileName: `Analysis_Report_${this.selectedDate}`,
      sheetName: 'Analysis Report'
    });
  }
}
