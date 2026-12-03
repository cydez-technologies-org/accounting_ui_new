import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HighchartsChartComponent } from 'highcharts-angular';

import { ReportsRoutingModule } from './reports-routing.module';
import { SalesReportComponent } from './components/sales-report/sales-report.component';
import { PurchaseReportsComponent } from './components/purchase-reports/purchase-reports.component';
import { StockReportsComponent } from './components/stock-reports/stock-reports.component';
import { AnalysisReportsComponent } from './components/analysis-reports/analysis-reports.component';
import { CounterReportsComponent } from './components/counter-reports/counter-reports.component';
import { TaxReportsComponent } from './components/tax-reports/tax-reports.component';
import { TaxDetailRendererComponent } from './components/tax-reports/tax-detail-renderer.component';
import { DayEndReportComponent } from './components/day-end-report/day-end-report.component';
import { CustomerOutstandingReportComponent } from './components/customer-outstanding-report/customer-outstanding-report.component';
import { AccountsReportComponent } from './components/accounts-report/accounts-report.component';
import { AgGridAngular } from "ag-grid-angular";


@NgModule({
  declarations: [
    SalesReportComponent,
    PurchaseReportsComponent,
    StockReportsComponent,
    AnalysisReportsComponent,
    CounterReportsComponent,
    TaxReportsComponent,
    TaxDetailRendererComponent,
    DayEndReportComponent,
    CustomerOutstandingReportComponent,
    AccountsReportComponent
  ],
  imports: [
    CommonModule,
    FormsModule,
    ReportsRoutingModule,
    AgGridAngular,
    HighchartsChartComponent
  ]
})
export class ReportsModule { }
