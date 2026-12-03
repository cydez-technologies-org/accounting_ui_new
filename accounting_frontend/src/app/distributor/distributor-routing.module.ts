import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { ResetPasswordComponent } from './components/reset-password/reset-password.component';
import { DistributorDashboardComponent } from './distributor-dashboard/distributor-dashboard.component';
import { DistributorLayoutComponent } from './distributor-layout/distributor-layout.component';
import { DealerListComponent } from './components/dealer-list/dealer-list.component';
import { PlanPricingComponent } from './components/plan-pricing/plan-pricing.component';
import { DistKeyOverviewComponent } from './components/key-management/overview/key-overview.component';
import { DistKeyLedgerComponent } from './components/key-management/key-ledger/key-ledger.component';
import { DistributorCustomerListComponent } from './components/distributor-customer-list/distributor-customer-list.component';
import { ImpersonateDealerComponent } from './components/impersonate-dealer/impersonate-dealer.component';
import { ImpersonateDealerDetailComponent } from './components/impersonate-dealer-detail/impersonate-dealer-detail.component';
import { DistributorSubscriptionsComponent } from './components/distributor-subscriptions/distributor-subscriptions.component';
import { ConsumptionTrackingComponent } from './components/key-management/consumption-tracking/consumption-tracking.component';

const routes: Routes = [
  {
    path: 'dashboard',
    component: DistributorLayoutComponent,
    children: [
      {
        path: '',
        component: DistributorDashboardComponent
      },
      {
        path: 'dealers',
        component: DealerListComponent
      },
      {
        path: 'customers',
        component: DistributorCustomerListComponent
      },
      {
        path: 'plans',
        component: PlanPricingComponent
      },
      {
        path: 'reset-password',
        component: ResetPasswordComponent
      },
      {
        path: 'key-management',
        component: DistKeyOverviewComponent
      },
      {
        path: 'key-management/ledger',
        component: DistKeyLedgerComponent
      },
      {
        path: 'key-management/consumption',
        component: ConsumptionTrackingComponent
      },
      {
        path: 'impersonate',
        component: ImpersonateDealerComponent
      },
      {
        path: 'impersonate/:dealerId',
        component: ImpersonateDealerDetailComponent
      },
      {
        path: 'subscriptions',
        component: DistributorSubscriptionsComponent
      }
    ]
  },
  {
    path: '',
    redirectTo: 'dashboard',
    pathMatch: 'full'
  }
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class DistributorRoutingModule { }
