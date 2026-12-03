import { Component, OnInit, inject, ViewChild, TemplateRef } from '@angular/core';
import { FormBuilder } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { Router } from '@angular/router';
import { ColDef, GridApi } from 'ag-grid-community';
import { PosService, HeldCart } from '../../../services/pos.service';
import { finalize } from 'rxjs';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';

interface HeldCartRow {
  id: number;
  customerName: string | null;
  heldByUserName: string;
  itemCount: number;
  paymentMethod: string;
  createdAt: string;
  totalAmount: number;
}

@Component({
  selector: 'app-held-cart',
  standalone: false,
  templateUrl: './held-cart.component.html',
  styleUrl: './held-cart.component.scss'
})
export class HeldCartComponent implements OnInit {
  @ViewChild('filterDialog') filterDialog!: TemplateRef<unknown>;
  @ViewChild('cartDetailDialog') cartDetailDialog!: TemplateRef<unknown>;

  private readonly posService = inject(PosService);
  private readonly toast = inject(ToastService);

  private readonly dialog = inject(MatDialog);
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);

  heldCarts: HeldCart[] = [];
  branches: any[] = [];
  isLoading = false;
  listError = '';
  searchTerm = '';
  branchId = 0;
  fromDate = '';
  toDate = '';

  // Pagination
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [5, 10, 20];
  filterDialogRef: { close: () => void } | null = null;

  // View toggle
  viewMode: 'cards' | 'table' = 'table';
  selectedCart: HeldCart | null = null;
  private cartDetailDialogRef: { close: () => void } | null = null;
  private gridApi?: GridApi<HeldCartRow>;
  rowData: HeldCartRow[] = [];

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

  columnDefs: ColDef[] = [
    {
      headerName: 'Customer',
      field: 'customerName',
      flex: 1.5,
      minWidth: 140,
      cellRenderer: (p: { value: string }) => p.value || 'Walk-in Customer'
    },
    {
      headerName: 'Held By',
      field: 'heldByUserName',
      flex: 1,
      minWidth: 120
    },
    {
      headerName: 'Items',
      field: 'itemCount',
      flex: 0.7,
      minWidth: 80
    },
    {
      headerName: 'Payment',
      field: 'paymentMethod',
      flex: 1,
      minWidth: 100
    },
    {
      headerName: 'Date',
      field: 'createdAt',
      flex: 1.2,
      minWidth: 150,
      cellRenderer: (p: { value: string }) => this.formatDisplayDate(p.value)
    },
    {
      headerName: 'Total Amount',
      field: 'totalAmount',
      flex: 1,
      minWidth: 120,
      cellRenderer: (p: { value: number }) => `₹${(p.value ?? 0).toLocaleString('en-IN', { minimumFractionDigits: 1, maximumFractionDigits: 1 })}`
    },
    {
      headerName: 'Actions',
      width: 160,
      sortable: false,
      cellRenderer: () => `
        <div class="table-actions">
          <button class="action-btn view-btn" title="View Details"><i class="bi bi-eye"></i></button>
          <button class="action-btn edit-btn" title="Convert to Sale"><i class="bi bi-cart-check"></i></button>
          <button class="action-btn delete-btn" title="Delete"><i class="bi bi-trash"></i></button>
        </div>
      `,
      onCellClicked: (params: any) => {
        const target = params.event?.target as HTMLElement;
        const cart = this.heldCarts.find(c => c.id === params.data?.id);
        if (!cart) return;
        if (target?.closest('.view-btn')) {
          this.viewCartDetails(cart);
        } else if (target?.closest('.edit-btn')) {
          this.restoreHeldCart(cart);
        } else if (target?.closest('.delete-btn')) {
          this.deleteHeldCart(cart);
        }
      },
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center' }
    }
  ];

  readonly filterForm = this.fb.group({
    branchId: [0 as number],
    fromDate: [''],
    toDate: ['']
  });

  ngOnInit(): void {
    this.setDefaultDates();
    this.loadBranches();
  }

  private loadBranches(): void {
    this.posService.getBranches().subscribe({
      next: (response: any) => {
        this.branches = response.branches || response.branch || [];
        if (this.branches.length > 0) {
          this.branchId = this.branches[0].id;
        }
        this.loadHeldCarts();
      },
      error: () => {
        this.branchId = 1;
        this.loadHeldCarts();
      }
    });
  }

  get filteredCarts(): HeldCart[] {
    if (!this.searchTerm.trim()) return this.heldCarts;
    const term = this.searchTerm.toLowerCase();
    return this.heldCarts.filter(c =>
      c.heldByUserName?.toLowerCase().includes(term) ||
      c.customerName?.toLowerCase().includes(term) ||
      c.branchName?.toLowerCase().includes(term) ||
      c.id.toString().includes(term) ||
      c.items.some(item => item.itemName.toLowerCase().includes(term))
    );
  }

  setViewMode(mode: 'cards' | 'table'): void {
    this.viewMode = mode;
    if (mode === 'table') {
      this.updateRowData();
    }
  }

  onSearchChange(): void {
    this.currentPage = 1;
    if (this.viewMode === 'table') {
      this.updateRowData();
    }
  }

  clearSearch(): void {
    this.searchTerm = '';
    this.onSearchChange();
  }

  onGridReady(params: { api: GridApi<HeldCartRow> }): void {
    this.gridApi = params.api;
    this.updateRowData();
  }

  private updateRowData(): void {
    this.rowData = this.paginatedCarts.map(c => ({
      id: c.id,
      customerName: c.customerName,
      heldByUserName: c.heldByUserName,
      itemCount: c.itemCount,
      paymentMethod: c.paymentMethod,
      createdAt: c.createdAt,
      totalAmount: c.totalAmount
    }));
  }

  get totalHeldAmount(): number {
    return this.heldCarts.reduce((sum, c) => sum + c.totalAmount, 0);
  }

  get totalHeldCarts(): number {
    return this.heldCarts.reduce((sum, c) => sum + c.itemCount, 0);
  }

  // --- Pagination ---
  get totalFilteredCount(): number {
    return this.filteredCarts.length;
  }

  get totalPages(): number {
    return Math.ceil(this.totalFilteredCount / this.pageSize) || 1;
  }

  get paginatedCarts(): HeldCart[] {
    const start = (this.currentPage - 1) * this.pageSize;
    return this.filteredCarts.slice(start, start + this.pageSize);
  }

  get showingFrom(): number {
    if (this.totalFilteredCount === 0) return 0;
    return (this.currentPage - 1) * this.pageSize + 1;
  }

  get showingTo(): number {
    return Math.min(this.currentPage * this.pageSize, this.totalFilteredCount);
  }

  get paginationPages(): number[] {
    const pages: number[] = [];
    for (let i = 1; i <= this.totalPages; i++) {
      pages.push(i);
    }
    return pages;
  }

  goToPage(page: number): void {
    if (page < 1 || page > this.totalPages || page === this.currentPage) return;
    this.currentPage = page;
    if (this.viewMode === 'table') {
      this.updateRowData();
    }
  }

  onPageSizeChange(size: number): void {
    this.pageSize = size;
    this.currentPage = 1;
    if (this.viewMode === 'table') {
      this.updateRowData();
    }
  }

  loadHeldCarts(): void {
    this.isLoading = true;
    this.listError = '';
    this.posService.getHeldCarts(this.branchId, this.fromDate, this.toDate)
      .pipe(finalize(() => (this.isLoading = false)))
      .subscribe({
        next: (carts) => {
          this.heldCarts = carts;
          if (this.viewMode === 'table') {
            this.updateRowData();
          }
        },
        error: (err) => {
          console.error('Error loading held carts:', err);
          this.listError = getApiErrorMessage(err, 'Unable to load held items. Please try again.');
          this.toast.error(this.listError);
        }
      });
  }

  onDateChange(): void {
    if (this.fromDate && this.toDate) {
      this.loadHeldCarts();
    }
  }

  onBranchChange(): void {
    this.loadHeldCarts();
  }

  openFilterDialog(): void {
    this.filterForm.patchValue({
      branchId: this.branchId,
      fromDate: this.toInputDate(this.fromDate),
      toDate: this.toInputDate(this.toDate)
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
    const { branchId, fromDate, toDate } = this.filterForm.getRawValue();
    if (branchId !== null && branchId !== undefined) {
      this.branchId = branchId;
    }
    if (fromDate) {
      const [yyyy, mm, dd] = fromDate.split('-');
      this.fromDate = `${mm}-${dd}-${yyyy}`;
    }
    if (toDate) {
      const [yyyy, mm, dd] = toDate.split('-');
      this.toDate = `${mm}-${dd}-${yyyy}`;
    }
    this.currentPage = 1;
    this.closeFilterDialog();
    this.loadHeldCarts();
  }

  resetFilter(): void {
    this.setDefaultDates();
    if (this.branches.length > 0) {
      this.branchId = this.branches[0].id;
    }
    this.filterForm.patchValue({
      branchId: this.branchId,
      fromDate: this.toInputDate(this.fromDate),
      toDate: this.toInputDate(this.toDate)
    });
    this.currentPage = 1;
    this.closeFilterDialog();
    this.loadHeldCarts();
  }

  deleteHeldCart(cart: HeldCart): void {
    const confirmed = confirm(`Delete held cart #${cart.id} by ${cart.heldByUserName}?`);
    if (!confirmed) return;

    this.posService.deleteHeldCart(cart.id).subscribe({
      next: () => this.loadHeldCarts(),
      error: (err) => {
        console.error('Error deleting held cart:', err);
        this.toast.error(getApiErrorMessage(err, 'Unable to delete held cart.'));
      }
    });
  }

  restoreHeldCart(cart: HeldCart): void {
    this.router.navigate(['/app/sales/pos-sales'], { queryParams: { restore: cart.id } });
  }

  getTimeAgo(dateStr: string): string {
    if (!dateStr) return '';
    const date = new Date(dateStr);
    const now = new Date();
    const diffMs = now.getTime() - date.getTime();
    const diffMins = Math.floor(diffMs / (1000 * 60));
    if (diffMins < 1) return 'Just now';
    if (diffMins < 60) return `${diffMins} min ago`;
    const diffHours = Math.floor(diffMins / 60);
    if (diffHours < 24) return `${diffHours} hr${diffHours > 1 ? 's' : ''} ago`;
    const diffDays = Math.floor(diffHours / 24);
    return `${diffDays} day${diffDays > 1 ? 's' : ''} ago`;
  }

  viewCartDetails(cart: HeldCart): void {
    this.selectedCart = cart;
    this.cartDetailDialogRef = this.dialog.open(this.cartDetailDialog, {
      panelClass: 'cart-detail-dialog',
      width: '600px',
      maxWidth: '95vw'
    });
  }

  closeCartDetailDialog(): void {
    this.cartDetailDialogRef?.close();
    this.cartDetailDialogRef = null;
    this.selectedCart = null;
  }

  getItemDisplayName(item: any): string {
    let name = item.itemName || 'Item';
    if (item.variantName) name += ` (${item.variantName})`;
    return name;
  }

  formatItems(items: any[]): string {
    if (!items || items.length === 0) return '';
    const first3 = items.slice(0, 3).map(i => `${i.itemName} x${i.quantity}`);
    const remaining = items.length - 3;
    if (remaining > 0) {
      return first3.join(', ') + ` +${remaining} more`;
    }
    return first3.join(', ');
  }

  isExpired(expiresAt: string): boolean {
    return new Date(expiresAt) < new Date();
  }

  private setDefaultDates(): void {
    const today = new Date();
    const yesterday = new Date();
    yesterday.setDate(today.getDate() - 1);
    this.fromDate = this.formatDate(yesterday);
    this.toDate = this.formatDate(today);
  }

  private formatDate(date: Date): string {
    const mm = String(date.getMonth() + 1).padStart(2, '0');
    const dd = String(date.getDate()).padStart(2, '0');
    const yyyy = date.getFullYear();
    return `${mm}-${dd}-${yyyy}`;
  }

  formatDisplayDate(dateStr: string): string {
    if (!dateStr) return '';
    const date = new Date(dateStr + 'Z');
    const options: Intl.DateTimeFormatOptions = {
      day: 'numeric',
      month: 'short',
      year: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
      hour12: true,
      timeZone: 'Asia/Kolkata'
    };
    return date.toLocaleString('en-IN', options);
  }

  /** Convert MM-DD-YYYY to YYYY-MM-DD for date input binding */
  toInputDate(apiDate: string): string {
    if (!apiDate) return '';
    const [mm, dd, yyyy] = apiDate.split('-');
    return `${yyyy}-${mm}-${dd}`;
  }

  /** Convert YYYY-MM-DD from input to MM-DD-YYYY for API */
  onFromDateInput(event: Event): void {
    const val = (event.target as HTMLInputElement).value;
    if (val) {
      const [yyyy, mm, dd] = val.split('-');
      this.fromDate = `${mm}-${dd}-${yyyy}`;
      this.onDateChange();
    }
  }

  onToDateInput(event: Event): void {
    const val = (event.target as HTMLInputElement).value;
    if (val) {
      const [yyyy, mm, dd] = val.split('-');
      this.toDate = `${mm}-${dd}-${yyyy}`;
      this.onDateChange();
    }
  }
}
