import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';

import { SharedComponent } from './shared.component';
import { NavbarComponent } from '../layout/components/navbar/navbar.component';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { AgGridModule } from 'ag-grid-angular';
import { MatDialogModule } from '@angular/material/dialog';
import { MatMenuModule } from '@angular/material/menu';
import { MatMenuTrigger } from '@angular/material/menu';
import { ThemeToggleComponent } from './components/theme-toggle/theme-toggle.component';


@NgModule({
  declarations: [
    SharedComponent,
    NavbarComponent
  ],
  imports: [
    CommonModule,
    RouterModule,
    FormsModule,
    ReactiveFormsModule,
    AgGridModule,
    MatDialogModule,
    MatMenuModule,
    MatMenuTrigger,
    ThemeToggleComponent
  ],
  exports:[
    NavbarComponent,
    RouterModule,
    FormsModule,
    ReactiveFormsModule,
    AgGridModule,
    MatDialogModule,
    MatMenuModule,
    MatMenuTrigger
  ]
})
export class SharedModule { }
