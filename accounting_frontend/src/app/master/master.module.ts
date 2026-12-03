import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';

import { MasterRoutingModule } from './master-routing.module';
import { MasterComponent } from './master.component';
import { CustomersComponent } from './components/customers/customers.component';
import { VendorsComponent } from './components/vendors/vendors.component';
import { CategoryComponent } from './components/category/category.component';
import { SharedModule } from '../shared/shared.module';
import { ItemsComponent } from './items/items.component';
import { AddItemComponent } from './items/add-item/add-item.component';
import { MovementHistoryComponent } from './items/movement-history/movement-history.component';
import { LedgerComponent } from './components/ledger/ledger.component';
import { LedgerDetailsComponent } from './components/ledger/ledger-details/ledger-details.component';
import { SalesmanComponent } from './components/salesman/salesman.component';
import { ManufactureComponent } from './components/manufacture/manufacture.component';
import { AreaComponent } from './components/area/area.component';
import { PriceUpdaterComponent } from './components/price-updater/price-updater.component';


@NgModule({
  declarations: [
    MasterComponent,
    CustomersComponent,
    VendorsComponent,
    CategoryComponent,
    ItemsComponent,
    AddItemComponent,
    MovementHistoryComponent,
    LedgerComponent,
    LedgerDetailsComponent,
    SalesmanComponent,
    ManufactureComponent,
    AreaComponent,
    PriceUpdaterComponent
  ],
  imports: [
    CommonModule,
    MasterRoutingModule,
    SharedModule
  ]
})
export class MasterModule { }
