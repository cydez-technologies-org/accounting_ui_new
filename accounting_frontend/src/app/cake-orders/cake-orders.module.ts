import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { CakeOrdersRoutingModule } from './cake-orders-routing.module';
import { CakeOrderListComponent } from './components/cake-order-list/cake-order-list.component';
import { CakeOrderFormComponent } from './components/cake-order-form/cake-order-form.component';
import { CakeDeliveryComponent } from './components/cake-delivery/cake-delivery.component';
import { CakeMasterComponent } from './components/cake-master/cake-master.component';

@NgModule({
  declarations: [
    CakeOrderListComponent,
    CakeOrderFormComponent,
    CakeDeliveryComponent,
    CakeMasterComponent
  ],
  imports: [
    CommonModule,
    FormsModule,
    CakeOrdersRoutingModule
  ]
})
export class CakeOrdersModule {}
