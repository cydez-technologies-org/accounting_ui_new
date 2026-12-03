import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { SalesComponent } from './sales.component';
import { PosSalesComponent } from './components/pos-sales/pos-sales.component';
import { SalesReturnComponent } from './components/sales-return/sales-return.component';
import { SalesReturnListComponent } from './components/sales-return/sales-return-list/sales-return-list.component';
import { QuotationComponent } from './components/quotation/quotation.component';
import { QuotationListComponent } from './components/quotation/quotation-list/quotation-list.component';
import { QuotationSummaryComponent } from './components/quotation/quotation-summary/quotation-summary.component';
import { HeldCartComponent } from './components/held-cart/held-cart.component';
import { InvoiceListComponent } from './components/invoice-list/invoice-list.component';

const routes: Routes = [{ path: '', component: SalesComponent },
  { path: 'pos-sales', component: PosSalesComponent },
  { path: 'sales-return', component: SalesReturnListComponent },
  { path: 'sales-return/add', component: SalesReturnComponent },
  { path: 'quotation', component: QuotationListComponent },
  { path: 'quotation/add', component: QuotationComponent },
  { path: 'quotation/view/:id', component: QuotationSummaryComponent },
  { path: 'held-cart', component: HeldCartComponent },
  { path: 'invoices', component: InvoiceListComponent },
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class SalesRoutingModule { }
