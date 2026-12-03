import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { AdministratorComponent } from './components/administrator/administrator.component';
import { ManagerComponent } from './components/manager/manager.component';
import { StaffComponent } from './components/staff/staff.component';
import { WaiterComponent } from './components/waiter/waiter.component';

const routes: Routes = [{ path: 'administrator', component: AdministratorComponent },
{ path: 'manager', component: ManagerComponent },
{ path: 'staff', component: StaffComponent },
{ path: 'waiter', component: WaiterComponent },
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class UsersRoutingModule { }
