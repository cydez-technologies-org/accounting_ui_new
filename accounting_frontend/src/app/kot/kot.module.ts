import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { MatDialogModule } from '@angular/material/dialog';
import { KotRoutingModule } from './kot-routing.module';
import { KotTablesComponent } from './components/kot-tables/kot-tables.component';
import { KotOrderComponent } from './components/kot-order/kot-order.component';
import { KotWaitersComponent } from './components/kot-waiters/kot-waiters.component';
import { KotPrintComponent } from './components/kot-print/kot-print.component';
import { KotGenerateBillComponent } from './components/kot-generate-bill/kot-generate-bill.component';
import { KotInvoicesComponent } from './components/kot-invoices/kot-invoices.component';
import { KotMasterTablesComponent } from './components/kot-master-tables/kot-master-tables.component';
import { KotBulkPriceUpdaterComponent } from './components/kot-bulk-price-updater/kot-bulk-price-updater.component';

@NgModule({
  declarations: [
    KotTablesComponent,
    KotOrderComponent,
    KotWaitersComponent,
    KotPrintComponent,
    KotGenerateBillComponent,
    KotInvoicesComponent,
    KotMasterTablesComponent,
    KotBulkPriceUpdaterComponent
  ],
  imports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    MatDialogModule,
    KotRoutingModule
  ]
})
export class KotModule { }
