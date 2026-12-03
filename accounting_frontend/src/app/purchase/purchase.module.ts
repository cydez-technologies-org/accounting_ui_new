import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';

import { PurchaseRoutingModule } from './purchase-routing.module';
import { PurchaseComponent } from './purchase.component';
import { SharedModule } from '../shared/shared.module';
import { PurchaseEntryComponent } from './components/purchase-entry/purchase-entry.component';
import { PurchaseListComponent } from './components/purchase-entry/purchase-list/purchase-list.component';
import { PurchaseReturnComponent } from './components/purchase-return/purchase-return.component';
import { PurchaseReturnListComponent } from './components/purchase-return/purchase-return-list/purchase-return-list.component';
import { PurchaseOrderComponent } from './components/purchase-order/purchase-order.component';
import { PurchaseOrderListComponent } from './components/purchase-order/purchase-order-list/purchase-order-list.component';
import { PurchaseSummaryComponent } from './components/purchase-summary/purchase-summary.component';
import { PurchaseOrderSummaryComponent } from './components/purchase-order-summary/purchase-order-summary.component';
import { PurchaseReturnSummaryComponent } from './components/purchase-return-summary/purchase-return-summary.component';


@NgModule({
  declarations: [
    PurchaseComponent,
    PurchaseEntryComponent,
    PurchaseListComponent,
    PurchaseReturnComponent,
    PurchaseReturnListComponent,
    PurchaseOrderComponent,
    PurchaseOrderListComponent,
    PurchaseSummaryComponent,
    PurchaseOrderSummaryComponent,
    PurchaseReturnSummaryComponent
  ],
  imports: [
    CommonModule,
    PurchaseRoutingModule,
    SharedModule
  ]
})
export class PurchaseModule { }
