import { Component } from '@angular/core';
import { ColDef, GridReadyEvent } from 'ag-grid-community';

@Component({
  selector: 'app-counter-reports',
  standalone: false,
  templateUrl: './counter-reports.component.html',
  styleUrl: './counter-reports.component.scss'
})
export class CounterReportsComponent {
gridApi: any;

  defaultColDef: ColDef = {
    sortable: true,
    resizable: false,
    cellStyle: {
      display: 'flex',
      alignItems: 'center',
      fontSize: '14px',
      color: '#333'
    }
  };

  rowData = [
    {
      slot: '09:00 – 12:00 (Breakfast)',
      txns: 65,
      cash: 22000,
      card: 15500,
      upi: 18200,
      total: 55700
    },
    {
      slot: '12:00 – 15:00 (Lunch Rush)',
      txns: 102,
      cash: 38500,
      card: 29000,
      upi: 42300,
      total: 109800
    },
    {
      slot: '15:00 – 18:00 (Evening Snacks)',
      txns: 58,
      cash: 21900,
      card: 18200,
      upi: 25000,
      total: 65100
    },
    {
      slot: '18:00 – 22:00 (Dinner Peak)',
      txns: 87,
      cash: 30000,
      card: 24000,
      upi: 60300,
      total: 114300
    }
  ];

  columnDefs: ColDef[] = [
    {
      headerName: 'Time Slot',
      field: 'slot',
      flex: 2,
      cellStyle: (p: { node: { rowPinned: any; }; }) => ({
        fontWeight: p.node.rowPinned ? '600' : '400'
      })
    },

    {
      headerName: 'Transactions',
      field: 'txns',
      width: 150,
      cellStyle: (p: { node: { rowPinned: any; }; }) => ({
        justifyContent: 'center',
        fontWeight: p.node.rowPinned ? '600' : '400'
      })
    },

    {
      headerName: 'CASH',
      field: 'cash',
      width: 160,
      cellRenderer: (p: { node: { rowPinned: any; }; value: { toLocaleString: () => any; }; }) => `
        <span style="color:#06B6D4;font-weight:${p.node.rowPinned ? 600 : 500}">
          ₹${p.value.toLocaleString()}
        </span>`
    },

    {
      headerName: 'CARD',
      field: 'card',
      width: 160,
      cellRenderer: (p: { node: { rowPinned: any; }; value: { toLocaleString: () => any; }; }) => `
        <span style="color:#2563EB;font-weight:${p.node.rowPinned ? 600 : 500}">
          ₹${p.value.toLocaleString()}
        </span>`
    },

    {
      headerName: 'UPI',
      field: 'upi',
      width: 160,
      cellRenderer: (p: { node: { rowPinned: any; }; value: { toLocaleString: () => any; }; }) => `
        <span style="color:#22C55E;font-weight:${p.node.rowPinned ? 600 : 500}">
          ₹${p.value.toLocaleString()}
        </span>`
    },

    {
      headerName: 'Total',
      field: 'total',
      width: 170,
      cellRenderer: (p: { node: { rowPinned: any; }; value: { toLocaleString: () => any; }; }) => `
        <span style="font-weight:${p.node.rowPinned ? 700 : 600}">
          ₹${p.value.toLocaleString()}
        </span>`
    }
  ];

  onGridReady(event: GridReadyEvent) {
    this.gridApi = event.api;

    // ✅ PINNED TOTAL ROW (SAFE FOR ALL AG-GRID VERSIONS)
    this.gridApi.setPinnedBottomRowData([
      {
        slot: 'Total',
        txns: 312,
        cash: 112400,
        card: 86700,
        upi: 145800,
        total: 344900
      }
    ]);
  }
}
