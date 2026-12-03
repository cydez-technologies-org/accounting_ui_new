import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { Router } from '@angular/router';
import { ColDef, GridApi } from 'ag-grid-community';
import { SalesReturnsService } from '../sales-returns.service';
import { getApiErrorMessage } from '../../../../shared/utils/api-error.util';
import { ToastService } from '../../../../shared/services/toast.service';

@Component({
  selector: 'app-sales-return-list',
  standalone: false,
  templateUrl: './sales-return-list.component.html',
  styleUrl: './sales-return-list.component.scss'
})
export class SalesReturnListComponent implements OnInit {
  private gridApi!: GridApi;

  isLoading = false;
  listError = '';
  searchTerm = '';

  allData: any[] = [];
  filteredData: any[] = [];
  rowData: any[] = [];

  // Pagination
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [10, 25, 50, 100];

  defaultColDef: ColDef = {
    sortable: true,
    resizable: true,
    cellStyle: {
      display: 'flex',
      alignItems: 'center',
      fontSize: '14px'
    }
  };

  columnDefs: ColDef[] = [
    {
      headerName: '#',
      valueGetter: (params: any) => params.node?.rowIndex != null ? params.node.rowIndex + 1 : '',
      width: 70,
      sortable: false,
      cellStyle: { justifyContent: 'center' }
    },
    {
      headerName: 'Return No',
      field: 'returnNumber',
      flex: 1,
      cellRenderer: (params: any) =>
        `<span style="font-weight:500;">${params.value || '-'}</span>`
    },
    {
      headerName: 'Date',
      field: 'returnDate',
      width: 140,
      cellRenderer: (params: any) => {
        if (!params.value) return '-';
        const d = new Date(params.value);
        return d.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' });
      }
    },
    {
      headerName: 'Customer',
      field: 'customerName',
      flex: 1,
      cellRenderer: (params: any) => {
        return params.value ? params.value : '<span style="color:#999;font-style:italic;">Walk-in Customer</span>';
      }
    },
    {
      headerName: 'Bill No',
      field: 'billNo',
      width: 140
    },
    {
      headerName: 'Refund Method',
      field: 'refundMethod',
      width: 150,
      cellRenderer: (params: any) => {
        const map: { [key: number]: string } = { 1: 'Cash Refund', 2: 'Bank Transfer', 3: 'Credit Note' };
        return map[params.value] || params.value || '-';
      }
    },
    {
      headerName: 'Total Amount',
      field: 'totalAmount',
      width: 150,
      cellRenderer: (params: any) =>
        `<span style="color:#007BFF;font-weight:600;">₹${(params.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2 })}</span>`
    },
    {
      headerName: 'Items',
      field: 'items',
      width: 90,
      cellRenderer: (params: any) => (params.value ? params.value.length : 0),
      sortable: false
    }
  ];

  constructor(
    private salesReturnsService: SalesReturnsService,
    private router: Router,
    private cdr: ChangeDetectorRef,
    private toast: ToastService
  ) { }

  ngOnInit(): void {
    this.loadSalesReturns();
  }

  loadSalesReturns(): void {

    this.isLoading = true;
    this.listError = '';
    this.updateNoRowsOverlay();

    this.salesReturnsService.getSalesReturns().subscribe({

      next: (data) => {

        this.allData = data || [];

        this.applyFilter();

        this.isLoading = false;
        this.cdr.detectChanges();

        this.updateNoRowsOverlay();

      },

      error: (err) => {

        console.error('Failed to load sales returns:', err);

        this.toast.error(getApiErrorMessage(err, 'Failed to load sales returns. Please try again.'));

        this.isLoading = false;
        this.rowData = [];
        this.cdr.detectChanges();

        this.updateNoRowsOverlay();

      }

    });

  }
  onGridReady(params: any): void {
    this.gridApi = params.api;
    this.updateNoRowsOverlay();
  }

  private updateNoRowsOverlay(): void {
    if (!this.gridApi) return;
    if (!this.rowData || this.rowData.length === 0) {
      this.gridApi.showNoRowsOverlay();
    } else {
      this.gridApi.hideOverlay();
    }
  }

  navigateToAdd(): void {
    this.router.navigate(['/app/sales/sales-return/add']);
  }

  // Search & filter
  onSearchChange(): void {
    this.currentPage = 1;
    this.applyFilter();
  }

  applyFilter(): void {
    if (this.searchTerm && this.searchTerm.trim()) {
      const term = this.searchTerm.toLowerCase().trim();
      this.filteredData = this.allData.filter(item =>
        (item.returnNumber && item.returnNumber.toLowerCase().includes(term)) ||
        (item.customerName && item.customerName.toLowerCase().includes(term)) ||
        (item.billNo && item.billNo.toLowerCase().includes(term))
      );
    } else {
      this.filteredData = this.allData;
    }
    // Paginate
    const start = (this.currentPage - 1) * this.pageSize;
    this.rowData = this.filteredData.slice(start, start + this.pageSize);
  }

  get filteredCount(): number {
    return this.filteredData.length;
  }

  get totalPages(): number {
    return Math.max(1, Math.ceil(this.filteredCount / this.pageSize));
  }

  get startItem(): number {
    return this.filteredCount === 0 ? 0 : (this.currentPage - 1) * this.pageSize + 1;
  }

  get endItem(): number {
    return Math.min(this.currentPage * this.pageSize, this.filteredCount);
  }

  goToPage(page: number): void {
    if (page < 1 || page > this.totalPages) return;
    this.currentPage = page;
    this.applyFilter();
  }

  onPageSizeChange(): void {
    this.currentPage = 1;
    this.applyFilter();
  }

  getPageNumbers(): number[] {
    const pages: number[] = [];
    const total = this.totalPages;
    const current = this.currentPage;
    const maxVisible = 5;

    let start = Math.max(1, current - Math.floor(maxVisible / 2));
    let end = Math.min(total, start + maxVisible - 1);
    start = Math.max(1, end - maxVisible + 1);

    for (let i = start; i <= end; i++) {
      pages.push(i);
    }
    return pages;
  }
}
