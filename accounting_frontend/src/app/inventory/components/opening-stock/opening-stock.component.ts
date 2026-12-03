import { Component, OnInit } from '@angular/core';
import { ColDef } from 'ag-grid-community';
import { OpeningStockService, OpeningStockDto, SaveOpeningStockRequest } from '../../services/opening-stock.service';

@Component({
  selector: 'app-opening-stock',
  standalone: false,
  templateUrl: './opening-stock.component.html',
  styleUrl: './opening-stock.component.scss'
})
export class OpeningStockComponent implements OnInit {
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

  rowData: any[] = [];
  columnDefs: ColDef[] = [
    {
      headerName: 'ITEM NAME',
      field: 'itemName',
      flex: 1.8,
      cellStyle: { paddingLeft: '6px' }
    },
    {
      headerName: 'OPENING QTY',
      field: 'quantity',
      width: 160,
      cellRenderer: (p: { value: any; }) => `
        <div style="width:90px;height:38px;background:#F6F6F6;border-radius:10px;display:flex;align-items:center;justify-content:center;color:#555;">${p.value}</div>
      `
    },
    {
      headerName: 'COST/UNIT',
      field: 'cost',
      width: 140,
      cellRenderer: (p: { value: any; }) => `
        <span style="color:#1E63FF; font-weight:600;">₹${p.value}</span>
      `
    },
    {
      headerName: 'LOCKED',
      field: 'isLocked',
      width: 100,
      cellRenderer: (p: { value: boolean; }) => p.value ? '<span style="color:#28C76F;font-weight:600;">Yes</span>' : '<span style="color:#FF4D4F;font-weight:600;">No</span>'
    }
  ];

  totalItems = 0;
  totalUnits = 0;
  totalValue = 0;
  avgCost = 0;
  isLocked = false;

  constructor(private openingStockService: OpeningStockService) {}

  ngOnInit() {
    this.loadOpeningStock();
    this.getStatus();
  }

  loadOpeningStock() {
    this.openingStockService.getOpeningStockList().subscribe(data => {
      this.rowData = data;
      this.totalItems = data.length;
      this.totalUnits = data.reduce((sum, x) => sum + x.quantity, 0);
      this.totalValue = data.reduce((sum, x) => sum + (x.quantity * x.cost), 0);
      this.avgCost = this.totalUnits ? Math.round(this.totalValue / this.totalUnits) : 0;
    });
  }

  getStatus() {
    this.openingStockService.getOpeningStockStatus().subscribe(status => {
      this.isLocked = status;
    });
  }

  importExcel(event: any) {
    const file = event.target.files[0];
    if (file) {
      this.openingStockService.importOpeningStock(file).subscribe(() => {
        this.loadOpeningStock();
      });
    }
  }

  saveOpeningStock() {
    const request: SaveOpeningStockRequest = {
      items: this.rowData,
      openingDate: new Date().toISOString()
    };
    this.openingStockService.saveOpeningStock(request).subscribe(() => {
      this.getStatus();
      this.loadOpeningStock();
    });
  }
}
