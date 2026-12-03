import { Component } from '@angular/core';
import { ColDef, ValueFormatterParams } from 'ag-grid-community';

type ReportCard = {
  title: string;
  description: string;
  icon: string;
  tone: 'blue' | 'green' | 'aqua' | 'amber' | 'teal' | 'rose';
};

type PreviewRow = {
  executive: string;
  totalCustomers: number;
  active: number;
  salesMtd: number;
  lastMonth: number;
  conversions: number;
  renewals: number;
};

@Component({
  selector: 'app-dealer-reports',
  standalone: false,
  templateUrl: './dealer-reports.component.html',
  styleUrls: ['./dealer-reports.component.scss']
})
export class DealerReportsComponent {
  defaultColDef: ColDef = {
    flex: 1,
    minWidth: 120,
    resizable: true,
    sortable: true,
    filter: true,
    editable: true,
  };

  currencyFormatter(params: ValueFormatterParams<number>) {
    if (params.value == null) return '';
    return `Rs ${Number(params.value).toLocaleString('en-IN')}`;
  }

  numberParser(params: any) {
    if (typeof params.newValue === 'number') return params.newValue;
    const cleaned = String(params.newValue ?? '').replace(/[^0-9.-]/g, '');
    const parsed = parseFloat(cleaned);
    return isNaN(parsed) ? params.oldValue : parsed;
  }

  previewColumnDefs: ColDef[] = [
    { headerName: 'Executive', field: 'executive', minWidth: 180, editable: false },
    { headerName: 'Total Customers', field: 'totalCustomers', maxWidth: 160 },
    { headerName: 'Active', field: 'active', maxWidth: 120 },
    { headerName: 'Sales MTD', field: 'salesMtd', valueFormatter: this.currencyFormatter, valueParser: this.numberParser },
    { headerName: 'Last Month', field: 'lastMonth', valueFormatter: this.currencyFormatter, valueParser: this.numberParser },
    { headerName: 'Conversions', field: 'conversions', maxWidth: 140 },
    { headerName: 'Renewals', field: 'renewals', maxWidth: 140 },
  ];

  reportCards: ReportCard[] = [
    { title: 'Sales Report', description: 'Revenue by date, executive, plan, and region', icon: 'bi-currency-rupee', tone: 'blue' },
    { title: 'Subscription Report', description: 'Expiring, expired, renewed, and churned subscriptions', icon: 'bi-graph-up-arrow', tone: 'green' },
    { title: 'Executive Performance', description: 'Leaderboard, assignments, conversions, renewals', icon: 'bi-people', tone: 'aqua' },
    { title: 'Customer Growth', description: 'New customers over time, activation rates', icon: 'bi-bar-chart', tone: 'amber' },
    { title: 'Revenue Breakdown', description: 'Plan-wise and customer-wise revenue analysis', icon: 'bi-clipboard-data', tone: 'teal' },
    { title: 'Activity & Audit', description: 'Key events, logins, changes, reminders sent', icon: 'bi-shield-check', tone: 'rose' }
  ];

  previewRows: PreviewRow[] = [
    { executive: 'Priya Singh', totalCustomers: 2, active: 2, salesMtd: 107000, lastMonth: 95000, conversions: 15, renewals: 18 },
    { executive: 'Neha Reddy', totalCustomers: 2, active: 2, salesMtd: 36500, lastMonth: 41000, conversions: 10, renewals: 9 },
    { executive: 'Amit Verma', totalCustomers: 3, active: 1, salesMtd: 0, lastMonth: 15000, conversions: 3, renewals: 3 },
    { executive: 'Rajesh Kumar', totalCustomers: 3, active: 1, salesMtd: 18500, lastMonth: 32000, conversions: 8, renewals: 6 }
  ];
}
