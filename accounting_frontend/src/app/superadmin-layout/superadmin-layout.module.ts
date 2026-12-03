import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { SuperadminLayoutComponent } from './layout/superadmin-layout.component';
import { SuperadminSidebarComponent } from './components/superadmin-sidebar/superadmin-sidebar.component';
import { SuperadminDashboardComponent } from './components/superadmin-dashboard/superadmin-dashboard.component';
import { SuperadminAnalyticsComponent } from './components/superadmin-analytics/superadmin-analytics.component';
import { SuperadminCustomersComponent } from './components/superadmin-customers/superadmin-customers.component';
import { SuperadminIssuedKeysComponent } from './components/superadmin-issued-keys/superadmin-issued-keys.component';
import { SuperadminLayoutRoutingModule } from './superadmin-layout-routing.module';
import { SharedModule } from '../shared/shared.module';
import { HighchartsChartComponent, provideHighcharts } from 'highcharts-angular';

@NgModule({
  declarations: [
    SuperadminLayoutComponent,
    SuperadminSidebarComponent,
    SuperadminDashboardComponent,
    SuperadminAnalyticsComponent,
    SuperadminCustomersComponent,
    SuperadminIssuedKeysComponent
  ],
  imports: [
    CommonModule,
    RouterModule,
    FormsModule,
    SuperadminLayoutRoutingModule,
    SharedModule,
    HighchartsChartComponent
  ],
  providers: [
    provideHighcharts()
  ]
})
export class SuperadminLayoutModule {}
