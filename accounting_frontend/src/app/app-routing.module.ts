import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';

const routes: Routes = [
  {
    path: 'auth',
    loadChildren: () =>
      import('./auth/auth.module').then(m => m.AuthModule)
  },
  {
    path: 'app',
    loadChildren: () =>
      import('./layout/layout.module').then(m => m.LayoutModule)
  },
  {
    path: 'distributor',
    loadChildren: () =>
      import('./distributor/distributor.module').then(m => m.DistributorModule)
  },
  {
    path: 'dealer',
    loadChildren: () =>
      import('./dealer-layout/dealer-layout.module').then(m => m.DealerLayoutModule)
  },
  {
    path: 'superadmin',
    loadChildren: () =>
      import('./superadmin-layout/superadmin-layout.module').then(m => m.SuperadminLayoutModule)
  },
  {
    path: '',
    redirectTo: 'auth/login',
    pathMatch: 'full'
  },
   {
    path: '',
    redirectTo: 'auth/register',
    pathMatch: 'full'
  },
 
  { path: 'master', loadChildren: () => import('./master/master.module').then(m => m.MasterModule) },
  { path: 'purchase', loadChildren: () => import('./purchase/purchase.module').then(m => m.PurchaseModule) },
  { path: 'sales', loadChildren: () => import('./sales/sales.module').then(m => m.SalesModule) },
  { path: 'inventory', loadChildren: () => import('./inventory/inventory.module').then(m => m.InventoryModule) },
  { path: 'shared', loadChildren: () => import('./shared/shared.module').then(m => m.SharedModule) },
  
];

@NgModule({
  imports: [RouterModule.forRoot(routes)],
  exports: [RouterModule]
})
export class AppRoutingModule { }
