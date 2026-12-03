import { Component, OnInit, TemplateRef, ViewChild, inject, ChangeDetectorRef } from '@angular/core';
import { FormBuilder } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { ColDef, GridApi } from 'ag-grid-community';
import { Router } from '@angular/router';
import { InvoiceListService, InvoiceFilter, InvoiceSummary } from './invoice-list.service';
import { PosService } from '../../../services/pos.service';
import { PermissionService } from '../../../users/services/permission.service';
import { ActivityTrackingService } from '../../../shared/services/activity-tracking.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';

interface InvoiceRow {
  id: number;
  invoiceNumber: string;
  date: string;
  totalAmount: number;
}

@Component({
  selector: 'app-invoice-list',
  standalone: false,
  templateUrl: './invoice-list.component.html',
  styleUrl: './invoice-list.component.scss'
})
export class InvoiceListComponent implements OnInit {
  @ViewChild('filterDialog') filterDialog!: TemplateRef<unknown>;
  @ViewChild('permissionDeniedDialog') permissionDeniedDialog!: TemplateRef<unknown>;

  private readonly dialog = inject(MatDialog);
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly posService = inject(PosService);

  private readonly permissionService = inject(PermissionService);
  private readonly activityTracking = inject(ActivityTrackingService);
  private readonly toast = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);

  invoices: InvoiceSummary[] = [];
  branches: any[] = [];
  isLoading = true;
  listError = '';
  searchTerm = '';

  // Pagination
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [5, 10, 20];

  // View toggle
  viewMode: 'cards' | 'table' = 'table';
  private gridApi?: GridApi<InvoiceRow>;
  rowData: InvoiceRow[] = [];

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
      headerName: 'Invoice Number',
      field: 'invoiceNumber',
      flex: 1.5,
      minWidth: 140
    },
    {
      headerName: 'Date',
      field: 'date',
      flex: 1,
      minWidth: 120,
      cellRenderer: (p: { value: string }) => this.formatDate(p.value)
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
      width: 120,
      sortable: false,
      cellRenderer: () => `
        <div class="table-actions">
          <button class="action-btn edit-btn" title="Edit"><i class="bi bi-pencil"></i></button>
          <button class="action-btn delete-btn" title="Delete"><i class="bi bi-trash"></i></button>
        </div>
      `,
      onCellClicked: (params: any) => {
        const target = params.event?.target as HTMLElement;
        const invoice = this.invoices.find(i => i.id === params.data?.id);
        if (!invoice) return;
        if (target?.closest('.edit-btn')) {
          this.editInvoice(invoice.invoiceNumber);
        } else if (target?.closest('.delete-btn')) {
          this.deleteInvoice(invoice);
        }
      },
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center' }
    }
  ];

  // Permission flags
  canEditInvoice = true;
  canDeleteInvoice = true;

  // Active filter state
  filterBranchId: number | null = null;
  filterFromDate: string | null = null;
  filterToDate: string | null = null;
  filterDialogRef: { close: () => void } | null = null;

  readonly filterForm = this.fb.group({
    branchId: [null as number | null],
    fromDate: [''],
    toDate: ['']
  });

  constructor(private invoiceListService: InvoiceListService) {}

  ngOnInit(): void {
    this.loadBranches();
    this.loadPermissions();
  }

  private loadPermissions(): void {
    this.permissionService.getMyPermissions().subscribe({
      next: (res) => {
        const perms = res.permissions || [];
        this.canEditInvoice = perms.some(p => p.permissionCode === 'UPDATE_INVOICE' && p.isGranted);
        this.canDeleteInvoice = perms.some(p => p.permissionCode === 'DELETE_INVOICE' && p.isGranted);
      },
      error: () => {
        // Default to true if permissions can't be loaded
        this.canEditInvoice = true;
        this.canDeleteInvoice = true;
      }
    });
  }

  loadBranches(): void {
    this.posService.getBranches().subscribe({
      next: (response: any) => {
        this.branches = response.branches || response.branch || [];
        // Default to "All Branches"
        this.loadInvoices();
      },
      error: () => {
        this.loadInvoices();
      }
    });
  }

  loadInvoices(): void {
    this.isLoading = true;
    this.listError = '';
    const filter: InvoiceFilter = {
      branchId: this.filterBranchId,
      fromDate: this.filterFromDate,
      toDate: this.filterToDate
    };
    this.invoiceListService.getInvoices(filter).subscribe({
      next: (data) => {
        this.invoices = data;
        this.isLoading = false;
        this.cdr.detectChanges();
        if (this.viewMode === 'table') {
          this.updateRowData();
        }
      },
      error: (err) => {
        this.listError = getApiErrorMessage(err, 'Failed to load invoices. Please try again.');
        this.toast.error(this.listError);
        this.isLoading = false;
        this.cdr.detectChanges();
        console.error('Error loading invoices:', err);
      }
    });
  }

  // --- Filter Dialog ---
  openFilterDialog(): void {
    this.filterForm.patchValue({
      branchId: this.filterBranchId,
      fromDate: this.filterFromDate ?? '',
      toDate: this.filterToDate ?? ''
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
    this.filterBranchId = branchId;
    this.filterFromDate = fromDate || null;
    this.filterToDate = toDate || null;
    this.closeFilterDialog();
    this.loadInvoices();
  }

  resetFilter(): void {
    this.filterForm.reset({ branchId: null, fromDate: '', toDate: '' });
    this.filterBranchId = null;
    this.filterFromDate = null;
    this.filterToDate = null;
    this.closeFilterDialog();
    this.loadInvoices();
  }

  clearFilter(): void {
    this.filterBranchId = null;
    this.filterFromDate = null;
    this.filterToDate = null;
    this.filterForm.reset({ branchId: null, fromDate: '', toDate: '' });
    this.loadInvoices();
  }

  get isFilterActive(): boolean {
    return !!this.filterFromDate || !!this.filterToDate;
  }

  get activeFilterBranchName(): string {
    if (!this.filterBranchId) return '';
    const branch = this.branches.find(b => b.id === this.filterBranchId);
    return branch ? branch.branchName : '';
  }

  get activeFilterSummary(): string {
    const parts: string[] = [];
    if (this.activeFilterBranchName) {
      parts.push('Branch: ' + this.activeFilterBranchName);
    }
    if (this.filterFromDate && this.filterToDate) {
      parts.push(this.formatDate(this.filterFromDate) + ' - ' + this.formatDate(this.filterToDate));
    } else if (this.filterFromDate) {
      parts.push('From: ' + this.formatDate(this.filterFromDate));
    } else if (this.filterToDate) {
      parts.push('To: ' + this.formatDate(this.filterToDate));
    }
    return parts.join('  |  ');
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

  onGridReady(params: { api: GridApi<InvoiceRow> }): void {
    this.gridApi = params.api;
    this.updateRowData();
  }

  private updateRowData(): void {
    this.rowData = this.paginatedInvoices.map(inv => ({
      id: inv.id,
      invoiceNumber: inv.invoiceNumber,
      date: inv.date,
      totalAmount: inv.totalAmount ?? 0
    }));
  }

  // --- Computed ---
  get filteredInvoices(): InvoiceSummary[] {
    if (!this.searchTerm.trim()) {
      return this.invoices;
    }
    const term = this.searchTerm.toLowerCase();
    return this.invoices.filter(inv =>
      inv.invoiceNumber?.toLowerCase().includes(term) ||
      inv.id?.toString().includes(term)
    );
  }

  get totalInvoices(): number {
    return this.invoices.length;
  }

  get totalAmount(): number {
    return this.invoices.reduce((sum, inv) => sum + (inv.totalAmount ?? 0), 0);
  }

  // --- Pagination ---
  get totalFilteredCount(): number {
    return this.filteredInvoices.length;
  }

  get totalPages(): number {
    return Math.ceil(this.totalFilteredCount / this.pageSize) || 1;
  }

  get paginatedInvoices(): InvoiceSummary[] {
    const start = (this.currentPage - 1) * this.pageSize;
    return this.filteredInvoices.slice(start, start + this.pageSize);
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

  trackByInvoiceId(_: number, invoice: InvoiceSummary): number {
    return invoice.id;
  }

  editInvoice(invoiceNumber: string): void {
    if (!this.canEditInvoice) {
      this.showPermissionDenied('Update Invoice');
      return;
    }
    this.router.navigate(['/app/sales/pos-sales'], { queryParams: { edit: invoiceNumber } });
  }

  deleteInvoice(invoice: InvoiceSummary): void {
    if (!this.canDeleteInvoice) {
      this.showPermissionDenied('Delete Invoice');
      return;
    }
    const confirmed = confirm(`Delete invoice ${invoice.invoiceNumber}? This action cannot be undone.`);
    if (!confirmed) return;

    this.invoiceListService.deleteInvoice(invoice.id).subscribe({
      next: () => {
        this.activityTracking.logDeleteInvoice(invoice.invoiceNumber, invoice.totalAmount);
        this.invoices = this.invoices.filter(inv => inv.id !== invoice.id);
        // If current page is now beyond total pages, go back
        if (this.currentPage > this.totalPages) {
          this.currentPage = this.totalPages;
        }
        if (this.viewMode === 'table') {
          this.updateRowData();
        }
      },
      error: (err) => {
        console.error('Error deleting invoice:', err);
        this.toast.error(getApiErrorMessage(err, 'Failed to delete invoice. Please try again.'));
      }
    });
  }

  formatDate(dateStr: string): string {
    if (!dateStr) return '';
    const date = new Date(dateStr);
    return date.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' });
  }

  private showPermissionDenied(action: string): void {
    this.dialog.open(this.permissionDeniedDialog, {
      panelClass: 'permission-denied-dialog-panel',
      data: { action }
    });
    this.deniedAction = action;
  }

  deniedAction = '';

  closePermissionDialog(): void {
    this.dialog.closeAll();
  }
}
