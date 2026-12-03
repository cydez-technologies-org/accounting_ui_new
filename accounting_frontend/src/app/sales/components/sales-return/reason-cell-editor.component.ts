import { Component } from '@angular/core';
import { ICellEditorAngularComp } from 'ag-grid-angular';

import { FormsModule } from '@angular/forms';
@Component({
  selector: 'app-reason-cell-editor',
  standalone: true,
  imports: [FormsModule],
  template: `
    <div class="reason-dropdown-wrapper">
      <select [(ngModel)]="value" class="reason-dropdown">
        <option value="" disabled selected>Select reason</option>
        <option *ngFor="let reason of reasons" [value]="reason">{{ reason }}</option>
      </select>
      <span class="dropdown-arrow">&#9662;</span>
    </div>
  `,
  styles: [`
    .reason-dropdown-wrapper {
      position: relative;
      width: 100%;
      display: flex;
      align-items: center;
    }
    .reason-dropdown {
      width: 100%;
      height: 38px;
      border-radius: 10px;
      border: 1px solid #e0e0e0;
      font-size: 15px;
      padding: 0 40px 0 12px;
      background: #f7f7f7;
      appearance: none;
      -webkit-appearance: none;
      -moz-appearance: none;
      color: #333;
    }
    .reason-dropdown:focus {
      outline: none;
      border-color: #007BFF;
      background: #fff;
    }
    .dropdown-arrow {
      position: absolute;
      right: 16px;
      pointer-events: none;
      font-size: 18px;
      color: #888;
      top: 50%;
      transform: translateY(-50%);
    }
    option[disabled][selected] {
      color: #aaa;
    }
  `]
})
export class ReasonCellEditorComponent implements ICellEditorAngularComp {
  public value: string = '';
  public reasons: string[] = [
    'Damaged',
    'Expired',
    'Wrong Item Sent',
    'Wrong item delivered',
    'Bad taste',
    'Quantity missing',
    'Late delivery',
    'Customer Return',
    'Other'
  ];

  agInit(params: any): void {
    this.value = params.value;
  }
  getValue(): any {
    return this.value;
  }
}