import { Component } from '@angular/core';
import { ColDef } from 'ag-grid-community';

@Component({
  selector: 'app-bulk-price',
  standalone: false,
  templateUrl: './bulk-price.component.html',
  styleUrl: './bulk-price.component.scss'
})
export class BulkPriceComponent {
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
      code: 'ITM001',
      item: 'Chicken Biryani (Regular)',
      current: 180,
      newPrice: 198,
      change: 10
    },
    {
      code: 'ITM002',
      item: 'Paneer Butter Masala',
      current: 160,
      newPrice: 176,
      change: 10
    },
    {
      code: 'ITM003',
      item: 'Butter Naan',
      current: 40,
      newPrice: 44,
      change: 10
    },
    {
      code: 'ITM004',
      item: 'Shawarma Roll',
      current: 120,
      newPrice: 132,
      change: 10
    }
  ];

  columnDefs: ColDef[] = [
    {
      headerName: '',
      width: 60,
      checkboxSelection: true,
      headerCheckboxSelection: true,
      cellStyle: { justifyContent: 'center' }
    },

    {
      headerName: 'Code',
      field: 'code',
      width: 120
    },

    {
      headerName: 'ITEM NAME',
      field: 'item',
      flex: 2
    },

    {
      headerName: 'CURRENT PRICE',
      field: 'current',
      width: 160,
      cellRenderer: (p: { value: any; }) => `₹${p.value}`
    },

    {
      headerName: 'NEW PRICE',
      field: 'newPrice',
      width: 220,
      cellRenderer: (p: { value: any; }) => `
        <input
          value="${p.value}"
          style="
            width:160px;
            height:38px;
            border-radius:10px;
            border:1px solid #E5E7EB;
            padding:0 12px;
            background:#F9FAFB;
            font-size:14px;
          "
        />
      `
    },

    {
      headerName: 'CHANGE',
      field: 'change',
      width: 140,
      cellRenderer: (p: { value: any; }) => `
        <span style="
          display:flex;
          align-items:center;
          gap:4px;
          color:#16A34A;
          font-weight:500;
        ">
          ↑ ${p.value}%
        </span>
      `
    }
  ];
}
