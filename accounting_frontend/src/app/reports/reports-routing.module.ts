import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { SalesReportComponent } from './components/sales-report/sales-report.component';
import { PurchaseReportsComponent } from './components/purchase-reports/purchase-reports.component';
import { CounterReportsComponent } from './components/counter-reports/counter-reports.component';
import { StockReportsComponent } from './components/stock-reports/stock-reports.component';
import { AnalysisReportsComponent } from './components/analysis-reports/analysis-reports.component';
import { TaxReportsComponent } from './components/tax-reports/tax-reports.component';
import { DayEndReportComponent } from './components/day-end-report/day-end-report.component';
import { CustomerOutstandingReportComponent } from './components/customer-outstanding-report/customer-outstanding-report.component';
import { AccountsReportComponent } from './components/accounts-report/accounts-report.component';

const routes: Routes = [{ path: 'sales-report', component: SalesReportComponent },
{ path: 'purchase-reports', component: PurchaseReportsComponent },
{ path: 'counter-reports', component: CounterReportsComponent },
{ path: 'stock-reports', component: StockReportsComponent },
{ path: 'analysis-reports', component: AnalysisReportsComponent },
{ path: 'tax-reports', component: TaxReportsComponent },
{ path: 'day-end-report', component: DayEndReportComponent },
{ path: 'customer-outstanding-report', component: CustomerOutstandingReportComponent },
{ path: 'accounts-report', component: AccountsReportComponent }];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class ReportsRoutingModule { }
