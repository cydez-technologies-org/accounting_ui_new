import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { LayoutComponent } from './layout.component';
import { DashboardComponent } from '../components/dashboard/dashboard.component';

const routes: Routes = [
    {
        path: '',
        component: LayoutComponent,
        children: [
            {
                path: '',
                redirectTo: 'dashboard',
                pathMatch: 'full'
            },
            {
                path: 'dashboard',
                component: DashboardComponent
            },
            {
                path: 'distributors',
                loadChildren: () => import('../../distributor/distributor-list.module').then(m => m.DistributorListModule)
            },
            {
                path: 'version-control',
                loadChildren: () => import('../../distributor/version-list.module').then(m => m.VersionListModule)
            },
            {
                path: 'master',
                loadChildren: () => import('../../master/master.module').then(m => m.MasterModule)
            },
            {
                path: 'accounts',
                loadChildren: () => import('../../accounts/accounts.module').then(m => m.AccountsModule)
            },
            {
                path: 'reports',
                loadChildren: () => import('../../reports/reports.module').then(m => m.ReportsModule)
            },
            {
                path: 'users',
                loadChildren: () => import('../../users/users.module').then(m => m.UsersModule)
            },
            {
                path: 'purchase',
                loadChildren: () => import('../../purchase/purchase.module').then(m => m.PurchaseModule)
            },
            {
                path: 'sales',
                loadChildren: () => import('../../sales/sales.module').then(m => m.SalesModule)
            },
            {
                path: 'inventory',
                loadChildren: () => import('../../inventory/inventory.module').then(m => m.InventoryModule)
            },
             {
                path: 'settings',
                loadChildren: () => import('../../settings/settings.module').then(m => m.SettingsModule)
            },
            {
                path: 'profile',
                loadChildren: () => import('../../profile/profile.module').then(m => m.ProfileModule)
            },
            {
                path: 'kot',
                loadChildren: () => import('../../kot/kot.module').then(m => m.KotModule)
            },
            {
                path: 'cake-orders',
                loadChildren: () => import('../../cake-orders/cake-orders.module').then(m => m.CakeOrdersModule)
            }
        ]
    }
];


@NgModule({
    imports: [RouterModule.forChild(routes)],
    exports: [RouterModule]
})
export class LayoutRoutingModule { }
