import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { SuperadminLayoutComponent } from './layout/superadmin-layout.component';
import { SuperadminDashboardComponent } from './components/superadmin-dashboard/superadmin-dashboard.component';
import { SuperadminAnalyticsComponent } from './components/superadmin-analytics/superadmin-analytics.component';
import { SuperadminCustomersComponent } from './components/superadmin-customers/superadmin-customers.component';
import { SuperadminIssuedKeysComponent } from './components/superadmin-issued-keys/superadmin-issued-keys.component';

const routes: Routes = [
  {
    path: '',
    component: SuperadminLayoutComponent,
    children: [
      {
        path: '',
        redirectTo: 'dashboard',
        pathMatch: 'full'
      },
      {
        path: 'dashboard',
        component: SuperadminDashboardComponent
      },
      {
        path: 'distributors',
        loadChildren: () => import('../distributor/distributor-list.module').then(m => m.DistributorListModule)
      },
      {
        path: 'version-control',
        loadChildren: () => import('../distributor/version-list.module').then(m => m.VersionListModule)
      },
      {
        path: 'analytics',
        component: SuperadminAnalyticsComponent
      },
      {
        path: 'customers',
        component: SuperadminCustomersComponent
      },
      {
        path: 'issued-keys',
        component: SuperadminIssuedKeysComponent
      }
    ]
  }
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class SuperadminLayoutRoutingModule {}
