
import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';

import { SalesRoutingModule } from './sales-routing.module';
import { SalesComponent } from './sales.component';
import { SharedModule } from '../shared/shared.module';
import { PosSalesComponent } from './components/pos-sales/pos-sales.component';
import { SalesReturnComponent } from './components/sales-return/sales-return.component';
import { SalesReturnListComponent } from './components/sales-return/sales-return-list/sales-return-list.component';
import { QuotationComponent } from './components/quotation/quotation.component';
import { QuotationListComponent } from './components/quotation/quotation-list/quotation-list.component';
import { QuotationSummaryComponent } from './components/quotation/quotation-summary/quotation-summary.component';
import { InvoiceComponent } from './components/invoice/invoice.component';
import { HeldCartComponent } from './components/held-cart/held-cart.component';
import { InvoiceListComponent } from './components/invoice-list/invoice-list.component';


@NgModule({
  declarations: [
    SalesComponent,
    PosSalesComponent,
    SalesReturnComponent,
    SalesReturnListComponent,
    QuotationComponent,
    QuotationListComponent,
    QuotationSummaryComponent,
    InvoiceComponent,
    HeldCartComponent,
    InvoiceListComponent
  ],
  imports: [
    CommonModule,
    SalesRoutingModule,
    SharedModule
  ]
})
export class SalesModule { }
