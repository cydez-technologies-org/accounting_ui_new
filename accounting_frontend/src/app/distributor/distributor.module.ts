import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ReactiveFormsModule, FormsModule } from '@angular/forms';
import { DistributorRoutingModule } from './distributor-routing.module';
import { ResetPasswordComponent } from './components/reset-password/reset-password.component';
import { DistributorDashboardComponent } from './distributor-dashboard/distributor-dashboard.component';
import { DistributorLayoutComponent } from './distributor-layout/distributor-layout.component';
import { DealerListComponent } from './components/dealer-list/dealer-list.component';
import { DistKeyOverviewComponent } from './components/key-management/overview/key-overview.component';
import { DistKeyLedgerComponent } from './components/key-management/key-ledger/key-ledger.component';
import { DistributorCustomerListComponent } from './components/distributor-customer-list/distributor-customer-list.component';
import { ImpersonateDealerComponent } from './components/impersonate-dealer/impersonate-dealer.component';
import { ImpersonateDealerDetailComponent } from './components/impersonate-dealer-detail/impersonate-dealer-detail.component';
import { DistributorSubscriptionsComponent } from './components/distributor-subscriptions/distributor-subscriptions.component';
import { ConsumptionTrackingComponent } from './components/key-management/consumption-tracking/consumption-tracking.component';
import { SharedModule } from '../shared/shared.module';

@NgModule({
  declarations: [
    ResetPasswordComponent
  ],
  imports: [
    CommonModule,
    ReactiveFormsModule,
    FormsModule,
    DistributorRoutingModule,
    SharedModule,
    DistributorDashboardComponent,
    DistributorLayoutComponent,
    DealerListComponent,
    DistributorCustomerListComponent,
    DistKeyOverviewComponent,
    DistKeyLedgerComponent,
    ImpersonateDealerComponent,
    ImpersonateDealerDetailComponent,
    DistributorSubscriptionsComponent,
    ConsumptionTrackingComponent
  ]
})
export class DistributorModule { }
