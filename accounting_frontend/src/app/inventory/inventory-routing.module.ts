import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { InventoryComponent } from './inventory.component';
import { DeliveryNoteComponent } from './components/delivery-note/delivery-note.component';
import { ReceiptNoteComponent } from './components/receipt-note/receipt-note.component';
import { OpeningStockComponent } from './components/opening-stock/opening-stock.component';
import { StockAdjustmentComponent } from './components/stock-adjustment/stock-adjustment.component';
import { StockTransferComponent } from './components/stock-transfer/stock-transfer.component';

const routes: Routes = [{ path: '', component: InventoryComponent },
  { path: 'delivery-note', component: DeliveryNoteComponent },
  { path: 'receipt-note', component: ReceiptNoteComponent },
  { path: 'opening-stock', component: OpeningStockComponent },
  { path: 'stock-adjustment', component: StockAdjustmentComponent },
  { path: 'stock-transfer', component: StockTransferComponent }
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class InventoryRoutingModule { }
