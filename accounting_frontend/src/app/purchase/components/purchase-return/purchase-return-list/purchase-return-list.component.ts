import { Component, OnInit, OnDestroy, TemplateRef, ViewChild, inject, ChangeDetectorRef } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder } from '@angular/forms';
import { ColDef, GridApi } from 'ag-grid-community';
import { Subject, takeUntil, forkJoin } from 'rxjs';
import { MatDialog } from '@angular/material/dialog';
import { PurchaseReturnService, PurchaseReturnDto, PaginatedPurchaseReturnResponse } from '../../../services/purchase-return.service';
import { MasterService, VendorDto } from '../../../../master/services/master.service';
import { getApiErrorMessage } from '../../../../shared/utils/api-error.util';
import { ToastService } from '../../../../shared/services/toast.service';

@Component({
  selector: 'app-purchase-return-list',
  standalone: false,
  templateUrl: './purchase-return-list.component.html',
  styleUrl: './purchase-return-list.component.scss'
})
export class PurchaseReturnListComponent implements OnInit, OnDestroy {
  @ViewChild('filterDialog') filterDialog!: TemplateRef<unknown>;

  private readonly dialog = inject(MatDialog);
  private readonly masterService = inject(MasterService);
  private readonly fb = inject(FormBuilder);
  private readonly toast = inject(ToastService);

  private gridApi!: GridApi;
  private readonly destroy$ = new Subject<void>();

  isLoading = true;
  listError = '';
  searchTerm = '';

  allData: PurchaseReturnDto[] = [];
  rowData: PurchaseReturnDto[] = [];

  // Filter
  vendors: VendorDto[] = [];
  branches: any[] = [];
  filterVendorId: number | null = null;
  filterBranchId: number | null = null;
  filterReturnNumber: string | null = null;
  filterReturnDate: string | null = null;
  filterDialogRef: { close: () => void } | null = null;

  readonly filterForm = this.fb.group({
    vendorId: [null as number | null],
    branchId: [null as number | null],
    returnNumber: ['' as string | null],
    returnDate: [null as string | null]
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
      headerName: 'Vendor',
      field: 'vendorName',
      flex: 1,
      cellRenderer: (params: any) => {
        return params.value ? params.value : '<span style="color:#999;font-style:italic;">Unknown Vendor</span>';
      }
    },
    {
      headerName: 'Invoice No',
      field: 'purchaseInvoiceNumber',
      width: 140
    },
    {
      headerName: 'Payment Type',
      field: 'paymentType',
      width: 150,
      cellRenderer: (params: any) => params.value || '-'
    },
    {
      headerName: 'Total Amount',
      field: 'grandTotal',
      width: 150,
      cellRenderer: (params: any) =>
        `<span style="color:#007BFF;font-weight:600;">₹${(params.value || 0).toLocaleString('en-IN', { minimumFractionDigits: 2 })}</span>`
    },
    {
      headerName: 'Items',
      field: 'totalItemsReturned',
      width: 90,
      cellRenderer: (params: any) => params.value ?? 0,
      sortable: false
    },
    {
      headerName: 'Status',
      field: 'returnStatus',
      width: 130,
      cellRenderer: (params: any) => {
        const status = params.value || 'Pending';
        const color = status === 'Completed' ? '#0E9F6E' : '#F59E0B';
        return `<span style="color:${color};font-weight:600;">${status}</span>`;
      }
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

        const viewBtn = document.createElement('button');
        viewBtn.innerHTML = '<i class="bi bi-eye"></i>';
        viewBtn.className = 'action-btn view-btn';
        viewBtn.title = 'View';
        viewBtn.addEventListener('click', () => {
          if (params.context?.componentParent) {
            params.context.componentParent.viewPurchaseReturn(params.data);
          }
        });

        const deleteBtn = document.createElement('button');
        deleteBtn.innerHTML = '<i class="bi bi-trash"></i>';
        deleteBtn.className = 'action-btn delete-btn';
        deleteBtn.title = 'Delete';
        deleteBtn.addEventListener('click', () => {
          if (params.context?.componentParent) {
            params.context.componentParent.deletePurchaseReturn(params.data);
          }
        });

        container.appendChild(viewBtn);
        container.appendChild(deleteBtn);
        return container;
      }
    }
  ];

  gridContext: { componentParent: PurchaseReturnListComponent } = { componentParent: this };

  constructor(
    private purchaseReturnService: PurchaseReturnService,
    private router: Router,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.loadPurchaseReturns();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadPurchaseReturns(): void {
    this.isLoading = true;
    this.listError = '';

    // Show loading overlay
    if (this.gridApi) {
      this.gridApi.showLoadingOverlay();
    }

    // Check if any filters are applied
    const hasFilters = this.filterVendorId || this.filterBranchId || 
                       this.filterReturnNumber?.trim() || this.filterReturnDate;

    let request$;
    if (hasFilters) {
      request$ = this.purchaseReturnService.filterPurchaseReturns(
        this.currentPage,
        this.pageSize,
        this.filterVendorId,
        this.filterBranchId,
        this.filterReturnNumber,
        this.filterReturnDate
      );
    } else if (this.searchTerm?.trim()) {
      request$ = this.purchaseReturnService.searchPurchaseReturns(this.searchTerm.trim(), this.currentPage, this.pageSize);
    } else {
      request$ = this.purchaseReturnService.getPurchaseReturnsPaginated(this.currentPage, this.pageSize);
    }

    request$
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (response: PaginatedPurchaseReturnResponse) => {
          this.allData = response.data || [];
          this.totalCount = response.totalCount || 0;
          this.rowData = [...this.allData];
          if (this.gridApi) {
            this.gridApi.setGridOption('rowData', this.rowData);
          }
          this.isLoading = false;
          this.cdr.detectChanges();
          this.updateNoRowsOverlay();
        },
        error: (err) => {
          console.error('Failed to load purchase returns:', err);
          this.listError = getApiErrorMessage(err, 'Failed to load purchase returns. Please try again.');
          this.toast.error(this.listError);
          this.isLoading = false;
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
    this.router.navigate(['/app/purchase/purchase-return/add']);
  }

  viewPurchaseReturn(purchaseReturn: PurchaseReturnDto): void {
    this.router.navigate(['/app/purchase/purchase-return/view', purchaseReturn.purchaseReturnId]);
  }

  deletePurchaseReturn(purchaseReturn: PurchaseReturnDto): void {
    if (!confirm(`Are you sure you want to delete return ${purchaseReturn.returnNumber}?`)) return;

    this.purchaseReturnService.deletePurchaseReturn(purchaseReturn.purchaseReturnId)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: () => {
          this.toast.success(`Return ${purchaseReturn.returnNumber} deleted successfully.`);
          this.loadPurchaseReturns();
        },
        error: (err) => {
          this.toast.error(getApiErrorMessage(err, 'Failed to delete purchase return.'));
        }
      });
  }

  clearSearch(): void {
    this.searchTerm = '';
    this.onSearchChange();
  }

  // Search
  onSearchChange(): void {
    this.currentPage = 1;
    this.loadPurchaseReturns();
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
    this.loadPurchaseReturns();
  }

  onPageSizeChange(): void {
    this.currentPage = 1;
    this.loadPurchaseReturns();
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
      returnNumber: this.filterReturnNumber,
      returnDate: this.filterReturnDate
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
    const { vendorId, branchId, returnNumber, returnDate } = this.filterForm.getRawValue();
    this.filterVendorId = vendorId;
    this.filterBranchId = branchId;
    this.filterReturnNumber = returnNumber;
    this.filterReturnDate = returnDate;
    this.currentPage = 1;
    this.searchTerm = ''; // Clear search when filtering
    this.closeFilterDialog();
    this.loadPurchaseReturns();
  }

  resetFilter(): void {
    this.filterForm.reset({ vendorId: null, branchId: null, returnNumber: '', returnDate: null });
    this.filterVendorId = null;
    this.filterBranchId = null;
    this.filterReturnNumber = null;
    this.filterReturnDate = null;
    this.searchTerm = '';
    this.currentPage = 1;
    this.closeFilterDialog();
    this.loadPurchaseReturns();
  }

  get hasActiveFilters(): boolean {
    return !!(this.filterVendorId || this.filterBranchId || 
              this.filterReturnNumber?.trim() || this.filterReturnDate);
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
