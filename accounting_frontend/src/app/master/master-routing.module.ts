import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { MasterComponent } from './master.component';
import { CategoryComponent } from './components/category/category.component';
import { CustomersComponent } from './components/customers/customers.component';
import { VendorsComponent } from './components/vendors/vendors.component';
import { ItemsComponent } from './items/items.component';
import { AddItemComponent } from './items/add-item/add-item.component';
import { MovementHistoryComponent } from './items/movement-history/movement-history.component';
import { LedgerComponent } from './components/ledger/ledger.component';
import { LedgerDetailsComponent } from './components/ledger/ledger-details/ledger-details.component';
import { SalesmanComponent } from './components/salesman/salesman.component';
import { ManufactureComponent } from './components/manufacture/manufacture.component';
import { AreaComponent } from './components/area/area.component';
import { PriceUpdaterComponent } from './components/price-updater/price-updater.component';

const routes: Routes = [{ path: '', component: MasterComponent },
{ path: 'category', component: CategoryComponent },
{ path: 'customers', component: CustomersComponent },
{ path: 'vendors', component: VendorsComponent },
{ path: 'items', component: ItemsComponent },
{ path: 'items/add', component: AddItemComponent },
{ path: 'items/edit/:id', component: AddItemComponent },
{ path: 'items/movement-history/:id', component: MovementHistoryComponent },
{ path: 'ledger', component: LedgerComponent },
{ path: 'ledger/:id', component: LedgerDetailsComponent },
{ path: 'salesman', component: SalesmanComponent },
{ path: 'manufacture', component: ManufactureComponent },
{ path: 'area', component: AreaComponent },
{ path: 'price-updater', component: PriceUpdaterComponent }
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class MasterRoutingModule { }
