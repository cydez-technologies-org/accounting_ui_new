import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';

import { InventoryRoutingModule } from './inventory-routing.module';
import { InventoryComponent } from './inventory.component';
import { SharedModule } from '../shared/shared.module';
import { DeliveryNoteComponent } from './components/delivery-note/delivery-note.component';
import { ReceiptNoteComponent } from './components/receipt-note/receipt-note.component';
import { OpeningStockComponent } from './components/opening-stock/opening-stock.component';
import { StockAdjustmentComponent } from './components/stock-adjustment/stock-adjustment.component';
import { StockTransferComponent } from './components/stock-transfer/stock-transfer.component';


@NgModule({
  declarations: [
    InventoryComponent,
    DeliveryNoteComponent,
    ReceiptNoteComponent,
    OpeningStockComponent,
    StockAdjustmentComponent,
    StockTransferComponent
  ],
  imports: [
    CommonModule,
    InventoryRoutingModule,
    SharedModule
  ]
})
export class InventoryModule { }
