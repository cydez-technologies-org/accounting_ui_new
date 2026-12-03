import { Component, OnInit } from '@angular/core';
import { Router } from '@angular/router';
import { ColDef } from 'ag-grid-community';
import { finalize } from 'rxjs';
import { PurchaseService, PurchaseHeaderDto } from './services/purchase.service';

@Component({
  selector: 'app-purchase',
  standalone: false,
  templateUrl: './purchase.component.html',
  styleUrl: './purchase.component.scss'
})
export class PurchaseComponent implements OnInit {
  purchases: PurchaseHeaderDto[] = [];
  isLoading = false;
  error = '';

  defaultColDef: ColDef = {
    sortable: true,
    resizable: false,
    cellStyle: {
      display: 'flex',
      alignItems: 'center',
      fontSize: '14px'
    }
  };

  columnDefs: ColDef[] = [
    {
      headerName: 'ID',
      field: 'purchaseId',
      width: 80,
      cellStyle: { justifyContent: 'center' }
    },
    {
      headerName: 'Invoice #',
      field: 'invoiceNumber',
      width: 150
    },
    {
      headerName: 'Vendor',
      field: 'vendorName',
      flex: 1.5
    },
    {
      headerName: 'Invoice Date',
      field: 'invoiceDate',
      width: 140,
      valueFormatter: (params: any) => new Date(params.value).toLocaleDateString()
    },
    {
      headerName: 'Sub Total',
      field: 'subTotal',
      width: 130,
      cellRenderer: (p: any) => `₹${p.value.toFixed(2)}`
    },
    {
      headerName: 'Tax Amount',
      field: 'taxAmount',
      width: 130,
      cellRenderer: (p: any) => `₹${p.value.toFixed(2)}`
    },
    {
      headerName: 'Discount',
      field: 'discountAmount',
      width: 120,
      cellRenderer: (p: any) => `₹${p.value.toFixed(2)}`
    },
    {
      headerName: 'Grand Total',
      field: 'grandTotal',
      width: 140,
      cellRenderer: (p: any) => `<span style="color:#007BFF;font-weight:600;">₹${p.value.toFixed(2)}</span>`
    },
    {
      headerName: 'Payment',
      field: 'paymentType',
      width: 110
    },
    {
      headerName: 'Created Date',
      field: 'createdDate',
      width: 140,
      valueFormatter: (params: any) => new Date(params.value).toLocaleDateString()
    }
  ];

  constructor(
    private readonly purchaseService: PurchaseService,
    private readonly router: Router
  ) {}

  ngOnInit(): void {
    this.loadPurchases();
  }

  loadPurchases(): void {
    this.isLoading = true;
    this.error = '';
    this.purchaseService.getPurchases()
      .pipe(finalize(() => this.isLoading = false))
      .subscribe({
        next: (purchases) => this.purchases = purchases,
        error: (err) => this.error = 'Failed to load purchases.'
      });
  }

  navigateToEntry(): void {
    this.router.navigate(['/purchase/purchase-entry']);
  }

  onRowClicked(event: any): void {
    // Navigate to detail view or edit
    console.log('Purchase clicked:', event.data);
  }
}
