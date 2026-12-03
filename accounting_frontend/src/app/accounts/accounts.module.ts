import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { AgGridAngular } from 'ag-grid-angular';
import { PaymentVoucherComponent } from './components/payment-voucher/payment-voucher.component';
import { AccountsRoutingModule } from './accounts-routing.module';
import { ReceiptVoucherComponent } from './components/receipt-voucher/receipt-voucher.component';
import { VoucherHistoryComponent } from './components/voucher-history/voucher-history.component';



@NgModule({
  declarations: [
    PaymentVoucherComponent,
    ReceiptVoucherComponent,
    VoucherHistoryComponent
  ],
  imports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    AccountsRoutingModule,
    AgGridAngular
  ]
})
export class AccountsModule { }
