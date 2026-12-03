import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule, Routes } from '@angular/router';
import { ReactiveFormsModule, FormsModule } from '@angular/forms';
import { VersionListComponent } from './components/version-list/version-list.component';
import { SharedModule } from '../shared/shared.module';

const routes: Routes = [
  { path: '', component: VersionListComponent }
];

@NgModule({
  declarations: [VersionListComponent],
  imports: [
    CommonModule,
    ReactiveFormsModule,
    FormsModule,
    SharedModule,
    RouterModule.forChild(routes)
  ]
})
export class VersionListModule { }
