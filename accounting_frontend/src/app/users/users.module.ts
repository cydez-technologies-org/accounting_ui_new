import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';

import { UsersRoutingModule } from './users-routing.module';
import { AdministratorComponent } from './components/administrator/administrator.component';
import { ManagerComponent } from './components/manager/manager.component';
import { StaffComponent } from './components/staff/staff.component';
import { WaiterComponent } from './components/waiter/waiter.component';
import { AgGridAngular } from "ag-grid-angular";
import { MatDialogModule } from '@angular/material/dialog';


@NgModule({
  declarations: [
    AdministratorComponent,
    ManagerComponent,
    StaffComponent,
    WaiterComponent
  ],
  imports: [
    CommonModule,
    UsersRoutingModule,
    AgGridAngular,
    FormsModule,
    ReactiveFormsModule,
    MatDialogModule
]
})
export class UsersModule { }
