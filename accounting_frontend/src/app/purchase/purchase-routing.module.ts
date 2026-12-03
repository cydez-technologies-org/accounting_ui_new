import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { PurchaseComponent } from './purchase.component';
import { PurchaseEntryComponent } from './components/purchase-entry/purchase-entry.component';
import { PurchaseListComponent } from './components/purchase-entry/purchase-list/purchase-list.component';
import { PurchaseSummaryComponent } from './components/purchase-summary/purchase-summary.component';
import { PurchaseReturnComponent } from './components/purchase-return/purchase-return.component';
import { PurchaseReturnListComponent } from './components/purchase-return/purchase-return-list/purchase-return-list.component';
import { PurchaseOrderComponent } from './components/purchase-order/purchase-order.component';
import { PurchaseOrderListComponent } from './components/purchase-order/purchase-order-list/purchase-order-list.component';
import { PurchaseOrderSummaryComponent } from './components/purchase-order-summary/purchase-order-summary.component';
import { PurchaseReturnSummaryComponent } from './components/purchase-return-summary/purchase-return-summary.component';

const routes: Routes = [{ path: '', component: PurchaseComponent },
{ path: 'purchase-entry', component: PurchaseListComponent },
{ path: 'purchase-entry/add', component: PurchaseEntryComponent },
{ path: 'purchase-entry/view/:id', component: PurchaseSummaryComponent },
{ path: 'purchase-return', component: PurchaseReturnListComponent },
{ path: 'purchase-return/add', component: PurchaseReturnComponent },
{ path: 'purchase-return/view/:id', component: PurchaseReturnSummaryComponent },
{ path: 'purchase-order', component: PurchaseOrderListComponent },
{ path: 'purchase-order/add', component: PurchaseOrderComponent },
{ path: 'purchase-order/edit/:id', component: PurchaseOrderComponent },
{ path: 'purchase-order/view/:id', component: PurchaseOrderSummaryComponent },
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class PurchaseRoutingModule { }
