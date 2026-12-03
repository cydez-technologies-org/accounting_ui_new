import { Component, OnInit, OnDestroy, TemplateRef, ViewChild, inject, ChangeDetectorRef } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder } from '@angular/forms';
import { ColDef, GridApi } from 'ag-grid-community';
import { Subject, takeUntil, forkJoin } from 'rxjs';
import { MatDialog } from '@angular/material/dialog';
import {
  PurchaseService,
  PurchaseHeaderDto,
  PaginatedPurchaseResponse
} from '../../../services/purchase.service';
import { MasterService, VendorDto } from '../../../../master/services/master.service';
import { getApiErrorMessage } from '../../../../shared/utils/api-error.util';
import { ToastService } from '../../../../shared/services/toast.service';

@Component({
  selector: 'app-purchase-list',
  standalone: false,
  templateUrl: './purchase-list.component.html',
  styleUrl: './purchase-list.component.scss'
})
export class PurchaseListComponent implements OnInit, OnDestroy {
  @ViewChild('filterDialog') filterDialog!: TemplateRef<unknown>;

  private readonly dialog = inject(MatDialog);
  private readonly masterService = inject(MasterService);
  private readonly fb = inject(FormBuilder);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly toast = inject(ToastService);

  private gridApi!: GridApi;
  private readonly destroy$ = new Subject<void>();

  isLoading = false;
  isLoadingPurchases = true;
  listError = '';
  successMessage = '';
  searchTerm = '';

  allData: PurchaseHeaderDto[] = [];
  rowData: PurchaseHeaderDto[] = [];

  // Filter
  vendors: VendorDto[] = [];
  branches: any[] = [];
  filterVendorId: number | null = null;
  filterBranchId: number | null = null;
  filterInvoiceNumber: string | null = null;
  filterInvoiceDate: string | null = null;
  filterDialogRef: { close: () => void } | null = null;

  readonly filterForm = this.fb.group({
    vendorId: [null as number | null],
    branchId: [null as number | null],
    invoiceNumber: ['' as string | null],
    invoiceDate: [null as string | null]
  });

  // Pagination
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [10, 25, 50, 100];
  totalCount = 0;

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
      valueGetter: (params: any) => params.node?.rowIndex != null ? (this.currentPage - 1) * this.pageSize + params.node.rowIndex + 1 : '',
      width: 50,
      sortable: false,
      cellStyle: { justifyContent: 'center' }
    },
    {
      headerName: 'Invoice No',
      field: 'invoiceNumber',
      minWidth: 150,
      flex: 1,
      cellRenderer: (params: any) =>
        `<span style="font-weight:500;">${params.value || '-'}</span>`
    },
    {
      headerName: 'Date',
      field: 'invoiceDate',
      width: 110,
      cellRenderer: (params: any) => {
        if (!params.value) return '-';
        const d = new Date(params.value);
        return d.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' });
      }
    },
    {
      headerName: 'Vendor',
      field: 'vendorName',
      minWidth: 140,
      flex: 1,
      cellRenderer: (params: any) => {
        return params.value ? params.value : '<span style="color:#999;font-style:italic;">Unknown Vendor</span>';
      }
    },
    {
      headerName: 'Branch',
      field: 'branchName',
      minWidth: 100,
      flex: 1
    },
    {
      headerName: 'Items',
      field: 'purchaseItems',
      width: 70,
      cellRenderer: (params: any) => params.value?.length ?? 0,
      sortable: false
    },
    {
      headerName: 'Sub Total',
      field: 'subTotal',
      width: 100,
      cellRenderer: (params: any) =>
        `<span>₹${(params.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2 })}</span>`
    },
    {
      headerName: 'Tax',
      field: 'taxAmount',
      width: 90,
      cellRenderer: (params: any) =>
        `<span style="color:#28a745;">₹${(params.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2 })}</span>`
    },
    {
      headerName: 'Grand Total',
      field: 'grandTotal',
      width: 110,
      cellRenderer: (params: any) =>
        `<span style="color:#007BFF;font-weight:600;">₹${(params.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2 })}</span>`
    },
    {
      headerName: 'Actions',
      width: 120,
      sortable: false,
      cellRenderer: (params: any) => {
        const container = document.createElement('div');
        container.style.display = 'flex';
        container.style.gap = '6px';
        container.style.alignItems = 'center';
        
        // View button
        const viewBtn = document.createElement('button');
        viewBtn.innerHTML = '<i class="bi bi-eye"></i>';
        viewBtn.className = 'action-btn view-btn';
        viewBtn.title = 'View';
        viewBtn.addEventListener('click', () => {
          if (params.context?.componentParent) {
            params.context.componentParent.viewPurchase(params.data);
          }
        });
        
        // Delete button
        const deleteBtn = document.createElement('button');
        deleteBtn.innerHTML = '<i class="bi bi-trash"></i>';
        deleteBtn.className = 'action-btn delete-btn';
        deleteBtn.title = 'Delete';
        deleteBtn.addEventListener('click', () => {
          if (params.context?.componentParent) {
            params.context.componentParent.deletePurchase(params.data);
          }
        });
        
        container.appendChild(viewBtn);
        container.appendChild(deleteBtn);
        return container;
      }
    }
  ];

  // Grid context for cell renderer callbacks
  gridContext: { componentParent: PurchaseListComponent } = { componentParent: this };

  constructor(
    private readonly purchaseService: PurchaseService,
    private readonly router: Router
  ) {}

  ngOnInit(): void {
    this.loadPurchases();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadPurchases(): void {
    this.isLoading = true;
    this.isLoadingPurchases = true;
    this.listError = '';

    // Check if any filters are applied
    const hasFilters = this.filterVendorId || this.filterBranchId || 
                       this.filterInvoiceNumber?.trim() || this.filterInvoiceDate;

    let request$;
    if (hasFilters) {
      request$ = this.purchaseService.filterPurchases(
        this.currentPage,
        this.pageSize,
        this.filterVendorId,
        this.filterBranchId,
        this.filterInvoiceNumber,
        this.filterInvoiceDate
      );
    } else if (this.searchTerm?.trim()) {
      request$ = this.purchaseService.searchPurchases(this.searchTerm.trim(), this.currentPage, this.pageSize);
    } else {
      request$ = this.purchaseService.getPurchasesPaginated(this.currentPage, this.pageSize);
    }

    request$
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (response: PaginatedPurchaseResponse) => {
          this.allData = response.data || [];
          this.totalCount = response.totalCount || 0;
          this.rowData = [...this.allData];
          this.isLoading = false;
          this.isLoadingPurchases = false;
          this.cdr.detectChanges();
          this.updateNoRowsOverlay();
        },
        error: (err) => {
          console.error('Failed to load purchases:', err);
          this.listError = getApiErrorMessage(err, 'Failed to load purchases. Please try again.');
          this.toast.error(this.listError);
          this.isLoading = false;
          this.isLoadingPurchases = false;
          this.cdr.detectChanges();
          this.updateNoRowsOverlay();
        }
      });
  }

  onGridReady(params: any): void {
    this.gridApi = params.api;
    this.updateNoRowsOverlay();
  }

  navigateToAdd(): void {
    this.router.navigate(['/app/purchase/purchase-entry/add']);
  }

  viewPurchase(purchase: PurchaseHeaderDto): void {
    this.router.navigate(['/app/purchase/purchase-entry/view', purchase.purchaseId]);
  }

  deletePurchase(purchase: PurchaseHeaderDto): void {
    if (!confirm(`Are you sure you want to delete purchase ${purchase.invoiceNumber}?`)) return;
    
    this.purchaseService.deletePurchase(purchase.purchaseId)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: () => {
          this.toast.success(`Purchase ${purchase.invoiceNumber} deleted successfully.`);
          this.loadPurchases();
        },
        error: (err) => {
          this.toast.error(getApiErrorMessage(err, 'Failed to delete purchase.'));
        }
      });
  }

  // Search
  onSearchChange(): void {
    this.currentPage = 1;
    this.loadPurchases();
  }

  clearSearch(): void {
    this.searchTerm = '';
    this.onSearchChange();
  }

  get filteredCount(): number {
    return this.totalCount;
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
    this.loadPurchases();
  }

  onPageSizeChange(): void {
    this.currentPage = 1;
    this.loadPurchases();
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

  // Filter methods
  openFilterDialog(): void {
    this.loadFilterData();
    this.filterForm.reset({
      vendorId: this.filterVendorId,
      branchId: this.filterBranchId,
      invoiceNumber: this.filterInvoiceNumber,
      invoiceDate: this.filterInvoiceDate
    });
    this.filterDialogRef = this.dialog.open(this.filterDialog, {
      panelClass: 'custom-student-dialog-filter'
    });
  }

  closeFilterDialog(): void {
    this.filterDialogRef?.close();
    this.filterDialogRef = null;
  }

  applyFilter(): void {
    const { vendorId, branchId, invoiceNumber, invoiceDate } = this.filterForm.getRawValue();
    this.filterVendorId = vendorId;
    this.filterBranchId = branchId;
    this.filterInvoiceNumber = invoiceNumber;
    this.filterInvoiceDate = invoiceDate;
    this.currentPage = 1;
    this.searchTerm = ''; // Clear search when filtering
    this.closeFilterDialog();
    this.loadPurchases();
  }

  resetFilter(): void {
    this.filterForm.reset({ vendorId: null, branchId: null, invoiceNumber: '', invoiceDate: null });
    this.filterVendorId = null;
    this.filterBranchId = null;
    this.filterInvoiceNumber = null;
    this.filterInvoiceDate = null;
    this.searchTerm = '';
    this.currentPage = 1;
    this.closeFilterDialog();
    this.loadPurchases();
  }

  get hasActiveFilters(): boolean {
    return !!(this.filterVendorId || this.filterBranchId || 
              this.filterInvoiceNumber?.trim() || this.filterInvoiceDate);
  }

  private updateNoRowsOverlay(): void {
    if (!this.gridApi) return;
    if (!this.rowData || this.rowData.length === 0) {
      this.gridApi.showNoRowsOverlay();
    } else {
      this.gridApi.hideOverlay();
    }
  }

  private loadFilterData(): void {
    forkJoin({
      vendorsResponse: this.masterService.getVendors(),
      branchesResponse: this.masterService.getBranches()
    }).pipe(takeUntil(this.destroy$)).subscribe({
      next: ({ vendorsResponse, branchesResponse }) => {
        this.vendors = vendorsResponse || [];
        this.branches = branchesResponse.branches || branchesResponse.branch || [];
      },
      error: (err) => {
        console.error('Error loading filter data:', err);
      }
    });
  }
}
