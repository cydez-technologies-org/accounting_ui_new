import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { DealerLayoutComponent } from './layout/dealer-layout.component';
import { DealerDashboardComponent } from './components/dealer-dashboard/dealer-dashboard.component';
import { DealerCustomersComponent } from './components/dealer-customers/dealer-customers.component';
import { DealerExecutivesComponent } from './components/dealer-executives/dealer-executives.component';
import { DealerSalesReportComponent } from './components/dealer-sales-report/dealer-sales-report.component';
import { DealerReportsComponent } from './components/dealer-reports/dealer-reports.component';
import { DealerKeyManagementOverviewComponent } from './components/dealer-key-management/overview/dealer-key-management-overview.component';
import { DealerKeyManagementLedgerComponent } from './components/dealer-key-management/ledger/dealer-key-management-ledger.component';
import { DealerKeyManagementInsightsComponent } from './components/dealer-key-management/insights/dealer-key-management-insights.component';

const routes: Routes = [
  {
    path: '',
    component: DealerLayoutComponent,
    children: [
      {
        path: '',
        redirectTo: 'dashboard',
        pathMatch: 'full'
      },
      {
        path: 'dashboard',
        component: DealerDashboardComponent
      },
      {
        path: 'customers',
        component: DealerCustomersComponent
      },
      {
        path: 'executives',
        component: DealerExecutivesComponent
      },
      {
        path: 'key-management',
        children: [
          {
            path: '',
            redirectTo: 'overview',
            pathMatch: 'full'
          },
          {
            path: 'overview',
            component: DealerKeyManagementOverviewComponent
          },
          {
            path: 'ledger',
            component: DealerKeyManagementLedgerComponent
          },
          {
            path: 'insights',
            component: DealerKeyManagementInsightsComponent
          }
        ]
      },
      {
        path: 'sales-report',
        component: DealerSalesReportComponent
      },
      {
        path: 'reports',
        component: DealerReportsComponent
      }
    ]
  }
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class DealerLayoutRoutingModule { }
