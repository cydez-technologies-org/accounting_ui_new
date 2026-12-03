import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { DealerLayoutComponent } from './layout/dealer-layout.component';
import { DealerNavbarComponent } from './components/dealer-navbar/dealer-navbar.component';
import { DealerSidebarComponent } from './components/dealer-sidebar/dealer-sidebar.component';
import { DealerDashboardComponent } from './components/dealer-dashboard/dealer-dashboard.component';
import { DealerCustomersComponent } from './components/dealer-customers/dealer-customers.component';
import { DealerExecutivesComponent } from './components/dealer-executives/dealer-executives.component';
import { ExecutiveFormComponent } from './components/executive-form/executive-form.component';
import { DealerSalesReportComponent } from './components/dealer-sales-report/dealer-sales-report.component';
import { DealerReportsComponent } from './components/dealer-reports/dealer-reports.component';
import { DealerKeyManagementOverviewComponent } from './components/dealer-key-management/overview/dealer-key-management-overview.component';
import { DealerKeyManagementLedgerComponent } from './components/dealer-key-management/ledger/dealer-key-management-ledger.component';
import { DealerKeyManagementInsightsComponent } from './components/dealer-key-management/insights/dealer-key-management-insights.component';
import { DealerLayoutRoutingModule } from './dealer-layout-routing.module';
import { SharedModule } from '../shared/shared.module';
import { HighchartsChartComponent, provideHighcharts } from 'highcharts-angular';

@NgModule({
  declarations: [
    DealerLayoutComponent,
    DealerNavbarComponent,
    DealerSidebarComponent,
    DealerDashboardComponent,
    DealerCustomersComponent,
    DealerExecutivesComponent,
    ExecutiveFormComponent,
    DealerSalesReportComponent,
    DealerReportsComponent,
    DealerKeyManagementOverviewComponent,
    DealerKeyManagementLedgerComponent,
    DealerKeyManagementInsightsComponent
  ],
  imports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    DealerLayoutRoutingModule,
    SharedModule,
    HighchartsChartComponent
  ],
  providers: [
    provideHighcharts()
  ]
})
export class DealerLayoutModule { }
