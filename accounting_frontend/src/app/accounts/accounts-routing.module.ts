import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { PaymentVoucherComponent } from './components/payment-voucher/payment-voucher.component';
import { ReceiptVoucherComponent } from './components/receipt-voucher/receipt-voucher.component';
import { VoucherHistoryComponent } from './components/voucher-history/voucher-history.component';

const routes: Routes = [{ path: 'payment-voucher', component: PaymentVoucherComponent },
    { path: 'receipt-voucher', component: ReceiptVoucherComponent },
    { path: 'voucher-history', component: VoucherHistoryComponent },

];

@NgModule({
    imports: [RouterModule.forChild(routes)],
    exports: [RouterModule]
})
export class AccountsRoutingModule { }