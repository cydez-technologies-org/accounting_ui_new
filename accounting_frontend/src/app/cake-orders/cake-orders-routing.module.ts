import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { CakeOrderListComponent } from './components/cake-order-list/cake-order-list.component';
import { CakeOrderFormComponent } from './components/cake-order-form/cake-order-form.component';
import { CakeDeliveryComponent } from './components/cake-delivery/cake-delivery.component';
import { CakeMasterComponent } from './components/cake-master/cake-master.component';

const routes: Routes = [
  { path: '', component: CakeOrderListComponent },
  { path: 'new', component: CakeOrderFormComponent },
  { path: 'delivery/:id', component: CakeDeliveryComponent },
  { path: 'catalog', component: CakeMasterComponent }
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class CakeOrdersRoutingModule {}
