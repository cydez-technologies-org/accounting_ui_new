import { Component, NgZone, OnInit, TemplateRef, ViewChild, inject } from '@angular/core';
import { FormBuilder } from '@angular/forms';
import { ColDef, GridApi } from 'ag-grid-community';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, Router } from '@angular/router';
import { finalize } from 'rxjs';
import { getApiErrorMessage } from '../../shared/utils/api-error.util';
import { MasterService, ItemDto, CategoryDto, ItemClass } from '../services/master.service';
import { PermissionService } from '../../users/services/permission.service';
import { PosService } from '../../services/pos.service';
import { ToastService } from '../../shared/services/toast.service';
import { DatePipe } from '@angular/common';

interface ItemRow {
  id: number;
  code: string;
  name: string;
  barcode: string;
  category: string;
  categoryId: number;
  itemClass: ItemClass;
  itemClassLabel: string;
  isActive: boolean;
  purchaseRate: number;
  salesRate: number;
  purchaseInclusive: boolean;
  salesInclusive: boolean;
  mrp: number;
  stock: number;
  tax: number;
}

@Component({
  selector: 'app-items',
  standalone: false,
  templateUrl: './items.component.html',
  styleUrls: ['./items.component.scss']
})
export class ItemsComponent implements OnInit {
  @ViewChild('filterDialog') filterDialog!: TemplateRef<unknown>;
  @ViewChild('permissionDeniedDialog') permissionDeniedDialog!: TemplateRef<unknown>;
  @ViewChild('historyDateDialog') historyDateDialog!: TemplateRef<unknown>;

  private readonly dialog = inject(MatDialog);
  private readonly masterService = inject(MasterService);
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly permissionService = inject(PermissionService);
  private readonly posService = inject(PosService);
  private readonly toast = inject(ToastService);
  private readonly ngZone = inject(NgZone);

  readonly itemClasses = [
    { value: ItemClass.General, label: 'General' },
    { value: ItemClass.Raw, label: 'Raw' },
    { value: ItemClass.Service, label: 'Service' }
  ];

  categories: CategoryDto[] = [];
  branches: any[] = [];
  rowData: ItemRow[] = [];
  isLoading = true;
  private searchDebounceTimer: any;
  private gridApi?: GridApi<ItemRow>;
  private items: ItemDto[] = [];
  searchTerm = '';
  isDeleting = false;
  filterCategoryId: number | null = null;
  filterBranchId: number | null = null;
  selectedBranchId: number | null = null;
  categoryName: string | null = null;
  filterDialogRef: { close: () => void } | null = null;

  // Permission flag
  canManageInventory = false;
  deniedAction = '';

  // Movement history
  historyItemId: number | null = null;
  historyFromDate = '';
  historyToDate = '';
  activeQuickDate: 'today' | 'week' | 'month' | null = 'month';
  private historyDialogRef: { close: () => void } | null = null;
  private datePipe = new DatePipe('en-US');

  // Pagination
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [10, 20, 30, 50];
  totalItemCount = 0;

  readonly filterForm = this.fb.group({
    branchId: [null as number | null],
    categoryId: [null as number | null]
  });

  defaultColDef: ColDef = {
    sortable: true,
    resizable: false,
    tooltipValueGetter: (params: any) => params.value,

    cellStyle: {
      display: 'flex',
      alignItems: 'center',
      fontSize: '14px',
      color: '#333'
    }
  };

  columnDefs: ColDef[] = [
    {
      headerName: 'Code',
      headerTooltip: 'Code',
      field: 'code',
      flex: 0.7,
      minWidth: 70
    },
    {
      headerName: 'Name',
      headerTooltip: 'Name',
      field: 'name',
      flex: 1.5,
      minWidth: 120,
      tooltipField: 'name'
    },
    {
      headerName: 'Barcode',
      headerTooltip: 'Barcode',
      field: 'barcode',
      flex: 1,
      minWidth: 90
    },
    {
      headerName: 'Category',
      headerTooltip: 'Category',
      field: 'category',
      flex: 1,
      minWidth: 80
    },
    {
  headerName: 'Purchase Rate',
  headerTooltip: 'Purchase Rate',
  field: 'purchaseRate',
  flex: 1,
  minWidth: 110,
  tooltipValueGetter: (params: any) => {
    const tag = params.data?.purchaseInclusive ? 'Inc' : 'Exc';
    return `₹${params.value} - ${tag}`;
  },
  cellRenderer: (p: any) => {
    const tag = p.data?.purchaseInclusive ? 'Inc' : 'Exc';
    const color = p.data?.purchaseInclusive ? '#28a745' : '#dc3545';
    return `₹${p.value} <span style="color:${color};font-weight:600;font-size:12px">- ${tag}</span>`;
  }
},
   {
  headerName: 'Sales Rate',
  headerTooltip: 'Sales Rate',
  field: 'salesRate',
  flex: 0.9,
  minWidth: 90,
  tooltipValueGetter: (params: any) => {
    const tag = params.data?.salesInclusive ? 'Inc' : 'Exc';
    return `₹${params.value} - ${tag}`;
  },
  cellRenderer: (p: any) => {
    const tag = p.data?.salesInclusive ? 'Inc' : 'Exc';
    const color = p.data?.salesInclusive ? '#28a745' : '#dc3545';
    return `₹${p.value} <span style="color:${color};font-weight:600;font-size:12px">- ${tag}</span>`;
  }
},
   {
  headerName: 'MRP',
  headerTooltip: 'MRP',
  field: 'mrp',
  flex: 0.7,
  minWidth: 70,
  tooltipValueGetter: (params: any) => `₹${params.value}`,
  cellRenderer: (p: { value: number }) => `₹${p.value}`
},
{
  headerName: 'Stock',
  headerTooltip: 'Stock',
  field: 'stock',
  flex: 0.6,
  minWidth: 55
},
{
  headerName: 'Tax',
  headerTooltip: 'Tax',
  field: 'tax',
  flex: 0.6,
  minWidth: 55,
  tooltipValueGetter: (params: any) => `${params.value}%`,
  cellRenderer: (p: { value: number }) => `${p.value}%`
},
{
  headerName: 'Status',
  headerTooltip: 'Status',
  field: 'isActive',
  flex: 0.7,
  minWidth: 70,
  cellRenderer: (p: { value: boolean }) => {
    const label = p.value ? 'Active' : 'Inactive';
    const cls = p.value ? 'status-active' : 'status-inactive';
    return `<span class="${cls}">${label}</span>`;
  }
},
{
  headerName: 'Action',
  headerTooltip: 'Action',
  field: 'id',
  width: 130,
  sortable: false,
  cellRenderer: (params: { value: number }) => {
    const container = document.createElement('div');
    container.classList.add('action-btns');

    const editBtn = document.createElement('button');
    editBtn.classList.add('action-icon-btn', 'edit-btn');
    editBtn.title = 'Edit';
    editBtn.innerHTML = '<i class="bi bi-pencil-square"></i>';
    editBtn.addEventListener('click', (e) => {
      e.stopPropagation();
      this.ngZone.run(() => this.editItem(params.value));
    });

    const historyBtn = document.createElement('button');
    historyBtn.classList.add('action-icon-btn', 'history-btn');
    historyBtn.title = 'Movement History';
    historyBtn.innerHTML = '<i class="bi bi-clock-history"></i>';
    historyBtn.addEventListener('click', (e) => {
      e.stopPropagation();
      this.ngZone.run(() => this.openHistoryDialog(params.value));
    });

    const deleteBtn = document.createElement('button');
    deleteBtn.classList.add('action-icon-btn', 'delete-btn');
    deleteBtn.title = 'Delete';
    deleteBtn.innerHTML = '<i class="bi bi-trash"></i>';
    deleteBtn.addEventListener('click', (e) => {
      e.stopPropagation();
      this.ngZone.run(() => {
        const row = this.items.find(i => i.id === params.value);
        this.deleteItem(params.value, row?.itemName ?? '');
      });
    });

    container.appendChild(editBtn);
    container.appendChild(historyBtn);
    container.appendChild(deleteBtn);
    return container;
  },
  cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center' }
}
  ];

  ngOnInit(): void {
    // Pick up success message from add/edit navigation
    const state = history.state;
    if (state?.successMessage) {
      this.toast.success(state.successMessage);
      // Clear state so toast doesn't reappear on refresh
      history.replaceState({}, '');
    }

    this.loadPermissions();

    // Load branches first, then load items by first branch (but do not set filterBranchId)
    this.masterService.getBranches().subscribe({
      next: (response) => {
        this.branches = response.branches || response.branch || [];
        const firstBranchId = this.branches.length > 0 ? this.branches[0].id : null;
        this.selectedBranchId = firstBranchId;
        this.route.queryParams.subscribe(params => {
          if (params['categoryId']) {
            this.filterCategoryId = +params['categoryId'];
          }
          if (params['categoryName']) {
            this.categoryName = params['categoryName'];
          }
          this.loadCategories();
          this.loadItems();
        });
      },
      error: (err) => {
        console.error('Error fetching branches:', err);
        // Fallback to original logic if branches fail to load
        this.route.queryParams.subscribe(params => {
          if (params['categoryId']) {
            this.filterCategoryId = +params['categoryId'];
          }
          if (params['categoryName']) {
            this.categoryName = params['categoryName'];
          }
          this.loadCategories();
          this.loadItems();
        });
      }
    });
  }

  private loadPermissions(): void {
    this.permissionService.getMyPermissions().subscribe({
      next: (res) => {
        const perms = res.permissions || [];
        this.canManageInventory = perms.some(p => p.permissionCode === 'MANAGE_INVENTORY' && p.isGranted);
      },
      error: () => {
        this.canManageInventory = false;
      }
    });
  }

  onGridReady(params: { api: GridApi<ItemRow> }): void {
    this.gridApi = params.api;
    if (this.isLoading) {
      this.gridApi.showLoadingOverlay();
    }
  }

  onSearchChange(): void {
    clearTimeout(this.searchDebounceTimer);
    this.searchDebounceTimer = setTimeout(() => {
      this.currentPage = 1;
      this.loadItems();
    }, 300);
  }

  onBranchChange(): void {
    this.filterBranchId = null;
    this.currentPage = 1;
    this.loadItems();
  }

  openFilterDialog(): void {
    this.getbranches();
    const defaultCategoryId = this.filterCategoryId ?? (this.categories.length > 0 ? this.categories[0].id : null);
    // If a branch filter is already set, use it; otherwise, use the selected branch
    const branchIdToShow = this.filterBranchId ?? this.selectedBranchId ?? (this.branches.length > 0 ? this.branches[0].id : null);
    this.filterForm.reset({
      branchId: branchIdToShow,
      categoryId: defaultCategoryId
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
    const { branchId, categoryId } = this.filterForm.getRawValue();
    this.filterBranchId = branchId;
    this.filterCategoryId = categoryId;
    if (branchId) {
      this.selectedBranchId = branchId;
    }
    this.currentPage = 1;
    this.closeFilterDialog();
    this.loadItems();
  }

  resetFilter(): void {
    this.filterForm.reset({ branchId: null, categoryId: null });
    this.filterBranchId = null;
    this.filterCategoryId = null;
    this.selectedBranchId = this.branches.length > 0 ? this.branches[0].id : null;
    this.searchTerm = '';
    this.currentPage = 1;
    this.closeFilterDialog();
    this.loadItems();
  }

  private applyFiltersToGrid(): void {
    const filteredItems = this.getFilteredItems();
    this.rowData = filteredItems.map(item => this.mapToRow(item));
    if (!this.isLoading && this.rowData.length === 0) {
      this.gridApi?.showNoRowsOverlay();
    } else if (this.rowData.length > 0) {
      this.gridApi?.hideOverlay();
    }
  }

  private getFilteredItems(): ItemDto[] {
    let filteredItems = this.items;

    // Apply category filter client-side when data isn't already filtered on the server
    if (this.filterCategoryId) {
      filteredItems = filteredItems.filter(item => item.categoryId === this.filterCategoryId);
    }

    if (this.filterBranchId) {
      filteredItems = filteredItems.filter(item => (item as any).branchId === this.filterBranchId);
    }
    return filteredItems;
  }

  get filteredItemsCount(): number {
    return this.totalItemCount;
  }

  get totalPages(): number {
    return Math.ceil(this.totalItemCount / this.pageSize) || 1;
  }

  get startItem(): number {
    return this.totalItemCount === 0 ? 0 : (this.currentPage - 1) * this.pageSize + 1;
  }

  get endItem(): number {
    return Math.min(this.currentPage * this.pageSize, this.totalItemCount);
  }

  getPageNumbers(): number[] {
    const pages: number[] = [];
    const maxVisiblePages = 5;
    let startPage = Math.max(1, this.currentPage - Math.floor(maxVisiblePages / 2));
    let endPage = Math.min(this.totalPages, startPage + maxVisiblePages - 1);
    
    if (endPage - startPage + 1 < maxVisiblePages) {
      startPage = Math.max(1, endPage - maxVisiblePages + 1);
    }
    
    for (let i = startPage; i <= endPage; i++) {
      pages.push(i);
    }
    return pages;
  }

  goToPage(page: number): void {
    if (page >= 1 && page <= this.totalPages && page !== this.currentPage) {
      this.currentPage = page;
      this.loadItems();
    }
  }

  onPageSizeChange(): void {
    this.currentPage = 1;
    this.loadItems();
  }

  private loadItems(): void {
    this.isLoading = true;
    this.gridApi?.showLoadingOverlay();

    // Use filterBranchId (from filter dialog) if set, otherwise use selectedBranchId (from dropdown)
    const effectiveBranchId = this.filterBranchId || this.selectedBranchId || (this.branches.length > 0 ? this.branches[0].id : null);
    if (!effectiveBranchId) {
      this.isLoading = false;
      this.items = [];
      this.totalItemCount = 0;
      this.applyFiltersToGrid();
      return;
    }

    const request$ = this.masterService.getItemsByBranch(
      effectiveBranchId,
      this.currentPage,
      this.pageSize,
      this.searchTerm || undefined,
      this.filterCategoryId || undefined
    );

    request$
      .pipe(finalize(() => (this.isLoading = false)))
      .subscribe({
        next: (res: any) => {
          const data = res?.data ?? res ?? [];
          this.items = data;
          this.totalItemCount = res?.totalCount ?? data.length ?? 0;
          this.applyFiltersToGrid();
        },
        error: err => {
          this.gridApi?.hideOverlay();
          this.items = [];
          this.totalItemCount = 0;
          this.applyFiltersToGrid();
          this.toast.error(getApiErrorMessage(err, 'Unable to load items.'));
        }
      });
  }

  private loadCategories(): void {
    this.masterService.getCategories().subscribe({
      next: categories => (this.categories = categories),
      error: err => this.toast.error(getApiErrorMessage(err, 'Unable to load categories.'))
    });
  }

  private mapToRow(item: ItemDto): ItemRow {
    const itemClassLabel = this.itemClasses.find(option => option.value === item.itemClass)?.label ?? 'General';
    return {
      id: item.id,
      code: item.itemCode,
      name: item.itemName,
      barcode: item.barcode ?? '—',
      category: item.categoryName ?? 'Uncategorised',
      categoryId: item.categoryId,
      itemClass: item.itemClass,
      itemClassLabel,
      isActive: item.isActive !== false,
      purchaseRate: Number(item.purchaseRate ?? 0),
      salesRate: Number(item.salesRate ?? 0),
      purchaseInclusive: item.purchaseInclusive === true,
      salesInclusive: item.salesInclusive === true,
      mrp: Number(item.mrp ?? 0),
      stock: Number(item.stock ?? 0),
      tax: Number(item.tax ?? 0)
    };
  }

  openAddDialog(): void {
    if (!this.canManageInventory) {
      this.showPermissionDenied('Add Items');
      return;
    }
    this.router.navigate(['/app/master/items/add']);
  }

  editItem(id: number): void {
    if (!this.canManageInventory) {
      this.showPermissionDenied('Edit Items');
      return;
    }
    const effectiveBranchId = this.filterBranchId || this.selectedBranchId || null;
    this.router.navigate(['/app/master/items/edit', id], {
      state: { branchId: effectiveBranchId }
    });
  }

  goBackToCategory(): void {
    this.router.navigate(['/app/master/category']);
  }

  deleteItem(id: number, itemName: string): void {
    if (!this.canManageInventory) {
      this.showPermissionDenied('Delete Items');
      return;
    }
    if (this.isDeleting) return;

    const confirmed = confirm(`Delete item ${itemName}?`);
    if (!confirmed) return;

    this.isDeleting = true;
    this.masterService
      .deleteItem(id)
      .pipe(finalize(() => (this.isDeleting = false)))
      .subscribe({
        next: () => {
          this.toast.success(`Item "${itemName}" deleted successfully`);
          this.loadItems();
        },
        error: (err: unknown) => this.toast.error(getApiErrorMessage(err, 'Unable to delete item.'))
      });
  }

  getbranches(): void {
    this.masterService.getBranches().subscribe({
      next: (response) => {
        this.branches = response.branches || response.branch || [];
      },
      error: (err) => {
        console.error('Error fetching branches:', err);
      }
    });
  }

  private showPermissionDenied(action: string): void {
    this.deniedAction = action;
    this.dialog.open(this.permissionDeniedDialog, {
      panelClass: 'permission-denied-dialog-panel'
    });
  }

  closePermissionDialog(): void {
    this.dialog.closeAll();
  }

  // --- Movement History ---
  openHistoryDialog(itemId: number): void {
    this.historyItemId = itemId;
    this.activeQuickDate = 'today';
    const today = new Date();
    this.historyFromDate = this.formatDate(today);
    this.historyToDate = this.formatDate(today);
    this.historyDialogRef = this.dialog.open(this.historyDateDialog, {
      panelClass: 'history-date-dialog-panel'
    });
  }

  closeHistoryDialog(): void {
    this.historyDialogRef?.close();
    this.historyDialogRef = null;
  }

  setHistoryQuickDate(period: 'today' | 'week' | 'month'): void {
    this.activeQuickDate = period;
    const today = new Date();
    let from: Date;
    switch (period) {
      case 'today':
        from = new Date(today);
        break;
      case 'week': {
        from = new Date(today);
        const day = from.getDay();
        from.setDate(from.getDate() - (day === 0 ? 6 : day - 1));
        break;
      }
      case 'month':
        from = new Date(today.getFullYear(), today.getMonth(), 1);
        break;
    }
    this.historyFromDate = this.formatDate(from);
    this.historyToDate = this.formatDate(today);
  }

  applyHistoryFilter(): void {
    if (!this.historyFromDate || !this.historyToDate || !this.historyItemId) return;
    this.closeHistoryDialog();
    this.router.navigate(['/app/master/items/movement-history', this.historyItemId], {
      state: { fromDate: this.historyFromDate, toDate: this.historyToDate }
    });
  }

  private formatDate(d: Date): string {
    return this.datePipe.transform(d, 'yyyy-MM-dd') ?? '';
  }
}
