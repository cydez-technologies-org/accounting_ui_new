import { Component, OnInit, OnDestroy, TemplateRef, ViewChild, inject } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder } from '@angular/forms';
import { ColDef, GridApi } from 'ag-grid-community';
import { Subject, takeUntil, forkJoin } from 'rxjs';
import { MatDialog } from '@angular/material/dialog';
import {
  PurchaseOrderService,
  PurchaseOrderHeaderDto,
  PaginatedPurchaseOrderResponse,
  CreatePurchaseOrderDto
} from '../../../services/purchase-order.service';
import { MasterService, VendorDto } from '../../../../master/services/master.service';
import { getApiErrorMessage } from '../../../../shared/utils/api-error.util';
import { ToastService } from '../../../../shared/services/toast.service';

@Component({
  selector: 'app-purchase-order-list',
  standalone: false,
  templateUrl: './purchase-order-list.component.html',
  styleUrl: './purchase-order-list.component.scss'
})
export class PurchaseOrderListComponent implements OnInit, OnDestroy {
  @ViewChild('filterDialog') filterDialog!: TemplateRef<unknown>;

  private readonly dialog = inject(MatDialog);
  private readonly masterService = inject(MasterService);
  private readonly fb = inject(FormBuilder);
  private readonly toast = inject(ToastService);

  private gridApi!: GridApi;
  private readonly destroy$ = new Subject<void>();

  isLoading = false;
  listError = '';
  successMessage = '';
  searchTerm = '';

  allData: PurchaseOrderHeaderDto[] = [];
  rowData: PurchaseOrderHeaderDto[] = [];

  // Filter
  vendors: VendorDto[] = [];
  branches: any[] = [];
  filterVendorId: number | null = null;
  filterBranchId: number | null = null;
  filterOrderNumber: string | null = null;
  filterOrderDate: string | null = null;
  filterDialogRef: { close: () => void } | null = null;

  readonly filterForm = this.fb.group({
    vendorId: [null as number | null],
    branchId: [null as number | null],
    orderNumber: ['' as string | null],
    orderDate: [null as string | null]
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
      headerName: 'Order No',
      field: 'orderNumber',
      minWidth: 150,
      flex: 1,
      cellRenderer: (params: any) =>
        `<span style="font-weight:500;">${params.value || '-'}</span>`
    },
    {
      headerName: 'Date',
      field: 'orderDate',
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
      headerName: 'Items',
      field: 'purchaseOrderItems',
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
      width: 280,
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
            params.context.componentParent.viewOrder(params.data);
          }
        });
        
        // Convert to Purchase button
        const convertBtn = document.createElement('button');
        convertBtn.innerHTML = 'Convert to Purchase';
        convertBtn.className = 'convert-purchase-text-btn';
        convertBtn.addEventListener('click', () => {
          if (params.context?.componentParent) {
            params.context.componentParent.convertToPurchase(params.data);
          }
        });
        
        // Edit button
        const editBtn = document.createElement('button');
        editBtn.innerHTML = '<i class="bi bi-pencil"></i>';
        editBtn.className = 'action-btn edit-btn';
        editBtn.title = 'Edit';
        editBtn.addEventListener('click', () => {
          if (params.context?.componentParent) {
            params.context.componentParent.editOrder(params.data);
          }
        });
        
        // Delete button
        const deleteBtn = document.createElement('button');
        deleteBtn.innerHTML = '<i class="bi bi-trash"></i>';
        deleteBtn.className = 'action-btn delete-btn';
        deleteBtn.title = 'Delete';
        deleteBtn.addEventListener('click', () => {
          if (params.context?.componentParent) {
            params.context.componentParent.deleteOrder(params.data);
          }
        });
        
        container.appendChild(viewBtn);
        container.appendChild(convertBtn);
        container.appendChild(editBtn);
        container.appendChild(deleteBtn);
        return container;
      }
    }
  ];

  // Grid context for cell renderer callbacks
  gridContext: { componentParent: PurchaseOrderListComponent } = { componentParent: this };

  constructor(
    private readonly purchaseOrderService: PurchaseOrderService,
    private readonly router: Router
  ) {}

  ngOnInit(): void {
    this.loadPurchaseOrders();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadPurchaseOrders(): void {
    this.isLoading = true;
    this.listError = '';

    // Show loading overlay
    if (this.gridApi) {
      this.gridApi.showLoadingOverlay();
    }

    // Check if any filters are applied
    const hasFilters = this.filterVendorId || this.filterBranchId || 
                       this.filterOrderNumber?.trim() || this.filterOrderDate;

    let request$;
    if (hasFilters) {
      request$ = this.purchaseOrderService.filterPurchaseOrders(
        this.currentPage,
        this.pageSize,
        this.filterVendorId,
        this.filterBranchId,
        this.filterOrderNumber,
        this.filterOrderDate
      );
    } else if (this.searchTerm?.trim()) {
      request$ = this.purchaseOrderService.searchPurchaseOrders(this.searchTerm.trim(), this.currentPage, this.pageSize);
    } else {
      request$ = this.purchaseOrderService.getPurchaseOrdersPaginated(this.currentPage, this.pageSize);
    }

    request$
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (response: PaginatedPurchaseOrderResponse) => {
          this.allData = response.data || [];
          this.totalCount = response.totalCount || 0;
          this.rowData = [...this.allData];
          if (this.gridApi) {
            this.gridApi.setGridOption('rowData', this.rowData);
            if (this.rowData.length === 0) {
              this.gridApi.showNoRowsOverlay();
            } else {
              this.gridApi.hideOverlay();
            }
          }
          this.isLoading = false;
        },
        error: (err) => {
          console.error('Failed to load purchase orders:', err);
          this.listError = getApiErrorMessage(err, 'Failed to load purchase orders. Please try again.');
          this.toast.error(this.listError);
          this.isLoading = false;
          if (this.gridApi) {
            this.gridApi.showNoRowsOverlay();
          }
        }
      });
  }

  onGridReady(params: any): void {
    this.gridApi = params.api;
  }

  navigateToAdd(): void {
    this.router.navigate(['/app/purchase/purchase-order/add']);
  }

  editOrder(order: PurchaseOrderHeaderDto): void {
    this.router.navigate(['/app/purchase/purchase-order/edit', order.purchaseOrderId]);
  }

  viewOrder(order: PurchaseOrderHeaderDto): void {
    this.router.navigate(['/app/purchase/purchase-order/view', order.purchaseOrderId]);
  }

  convertToPurchase(order: PurchaseOrderHeaderDto): void {
    if (!confirm(`Convert order ${order.orderNumber} to purchase?`)) return;
    
    // Build the DTO from order data
    const dto: CreatePurchaseOrderDto = {
      branchId: order.branchId || 0,
      vendorId: order.vendorId,
      orderDate: order.orderDate,
      subTotal: order.subTotal,
      taxAmount: order.taxAmount,
      discountAmount: order.discountAmount,
      grandTotal: order.grandTotal,
      paymentType: order.paymentType,
      taxType: order.taxType,
      remarks: order.remarks,
      purchaseOrderItems: (order.purchaseOrderItems || []).map(item => ({
        itemId: item.itemId,
        quantity: item.quantity,
        rate: item.rate,
        saleRate: item.saleRate,
        mrp: item.mrp,
        discountPercent: item.discountPercent,
        saleTaxInclusive: item.saleTaxInclusive,
        purchaseTaxInclusive: item.purchaseTaxInclusive,
        variantId: item.variantId,
        multiplier: item.multiplier,
        variantName: item.variantName
      }))
    };
    
    this.purchaseOrderService.convertToPurchase(order.purchaseOrderId, dto)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: () => {
          this.successMessage = `Order ${order.orderNumber} converted to purchase successfully.`;
          this.loadPurchaseOrders();
          setTimeout(() => this.successMessage = '', 3000);
        },
        error: (err) => {
          this.listError = getApiErrorMessage(err, 'Failed to convert order to purchase.');
          this.toast.error(this.listError);
        }
      });
  }

  deleteOrder(order: PurchaseOrderHeaderDto): void {
    if (!confirm(`Are you sure you want to delete order ${order.orderNumber}?`)) return;
    
    this.purchaseOrderService.deletePurchaseOrder(order.purchaseOrderId)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: () => {
          this.successMessage = `Order ${order.orderNumber} deleted successfully.`;
          this.loadPurchaseOrders();
          setTimeout(() => this.successMessage = '', 3000);
        },
        error: (err) => {
          this.listError = getApiErrorMessage(err, 'Failed to delete order.');
          this.toast.error(this.listError);
        }
      });
  }

  // Search
  onSearchChange(): void {
    this.currentPage = 1;
    this.loadPurchaseOrders();
  }

  clearSearch(): void {
    this.searchTerm = '';
    this.currentPage = 1;
    this.loadPurchaseOrders();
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
    this.loadPurchaseOrders();
  }

  onPageSizeChange(): void {
    this.currentPage = 1;
    this.loadPurchaseOrders();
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
      orderNumber: this.filterOrderNumber,
      orderDate: this.filterOrderDate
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
    const { vendorId, branchId, orderNumber, orderDate } = this.filterForm.getRawValue();
    this.filterVendorId = vendorId;
    this.filterBranchId = branchId;
    this.filterOrderNumber = orderNumber;
    this.filterOrderDate = orderDate;
    this.currentPage = 1;
    this.searchTerm = ''; // Clear search when filtering
    this.closeFilterDialog();
    this.loadPurchaseOrders();
  }

  resetFilter(): void {
    this.filterForm.reset({ vendorId: null, branchId: null, orderNumber: '', orderDate: null });
    this.filterVendorId = null;
    this.filterBranchId = null;
    this.filterOrderNumber = null;
    this.filterOrderDate = null;
    this.searchTerm = '';
    this.currentPage = 1;
    this.closeFilterDialog();
    this.loadPurchaseOrders();
  }

  get hasActiveFilters(): boolean {
    return !!(this.filterVendorId || this.filterBranchId || 
              this.filterOrderNumber?.trim() || this.filterOrderDate);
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
