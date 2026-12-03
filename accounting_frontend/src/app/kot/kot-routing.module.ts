import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { KotTablesComponent } from './components/kot-tables/kot-tables.component';
import { KotOrderComponent } from './components/kot-order/kot-order.component';
import { KotWaitersComponent } from './components/kot-waiters/kot-waiters.component';
import { KotPrintComponent } from './components/kot-print/kot-print.component';
import { KotGenerateBillComponent } from './components/kot-generate-bill/kot-generate-bill.component';
import { KotInvoicesComponent } from './components/kot-invoices/kot-invoices.component';
import { KotMasterTablesComponent } from './components/kot-master-tables/kot-master-tables.component';
import { KotBulkPriceUpdaterComponent } from './components/kot-bulk-price-updater/kot-bulk-price-updater.component';

const routes: Routes = [
  { path: 'tables', component: KotTablesComponent },
  { path: 'master-tables', component: KotMasterTablesComponent },
  { path: 'bulk-price-updater', component: KotBulkPriceUpdaterComponent },
  { path: 'order', component: KotOrderComponent },
  { path: 'waiters', component: KotWaitersComponent },
  { path: 'print', component: KotPrintComponent },
  { path: 'generate-bill', component: KotGenerateBillComponent },
  { path: 'invoices', component: KotInvoicesComponent },
  { path: '', redirectTo: 'tables', pathMatch: 'full' }
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class KotRoutingModule { }
