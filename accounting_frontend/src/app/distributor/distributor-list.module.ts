import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule, Routes } from '@angular/router';
import { ReactiveFormsModule, FormsModule } from '@angular/forms';
import { DistributorListComponent } from './components/distributor-list/distributor-list.component';
import { DistributorFormComponent } from './components/distributor-form/distributor-form.component';
import { SharedModule } from '../shared/shared.module';

const routes: Routes = [
  {
    path: '',
    component: DistributorListComponent
  }
];

@NgModule({
  declarations: [
    DistributorListComponent,
    DistributorFormComponent
  ],
  imports: [
    CommonModule,
    ReactiveFormsModule,
    FormsModule,
    SharedModule,
    RouterModule.forChild(routes)
  ]
})
export class DistributorListModule { }
