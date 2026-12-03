import { Component, OnInit, TemplateRef, ViewChild, inject } from '@angular/core';
import { FormBuilder, Validators, AbstractControl } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { ColDef, GridApi } from 'ag-grid-community';
import { Observable, finalize } from 'rxjs';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';
import { MasterService, VendorDto } from '../../services/master.service';

interface VendorRow {
  id: number;
  code: string;
  vendor: string;
  contact: string;
  mobile: string;
  email: string;
  gstNumber: string;
}

@Component({
  selector: 'app-vendors',
  standalone: false,
  templateUrl: './vendors.component.html',
  styleUrl: './vendors.component.scss'
})
export class VendorsComponent implements OnInit {
  @ViewChild('addVendorDialog') addVendorDialog!: TemplateRef<unknown>;

  private readonly dialog = inject(MatDialog);
  private readonly masterService = inject(MasterService);
  private readonly fb = inject(FormBuilder);
  private readonly toast = inject(ToastService);
  private gridApi?: GridApi<VendorRow>;

  readonly vendorForm = this.fb.nonNullable.group({
    vendorName: ['', [Validators.required, Validators.maxLength(200)]],
    contactPerson: ['', Validators.maxLength(150)],
    mobileNumber: ['', [Validators.pattern(/^[0-9]{10}$/)]],
    email: ['', [Validators.pattern(/^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$/)]],
    gstNumber: ['', [Validators.pattern(/^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z]{1}[1-9A-Z]{1}Z[0-9A-Z]{1}$/)]]
  });

  editingVendorId: number | null = null;
  editingVendorCode: string | null = null;
  editingVendorGst: string | null = null;
  submitAttempted = false;
  rowData: VendorRow[] = [];
  private vendors: VendorDto[] = [];
  isLoading = false;
  isSaving = false;
  deletingVendorId: number | null = null;
  listError = '';
  formError = '';
  dialogTitle = 'Add Vendor';
  searchTerm = '';

  // Pagination
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [5, 10, 20, 50];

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
    { headerName: 'Code', field: 'code', width: 120 },
    { headerName: 'Vendor Name', field: 'vendor', flex: 1, minWidth: 200 },
    { headerName: 'Contact Person', field: 'contact', flex: 1, minWidth: 200 },
    { headerName: 'Mobile Number', field: 'mobile', width: 160 },
    { headerName: 'Email ID', field: 'email', flex: 1, minWidth: 200 },
      { headerName: 'GSTIN', field: 'gstNumber', width: 180 },
    {
      headerName: 'Actions',
      field: 'id',
      width: 120,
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
          this.editVendorById(params.value);
        });

        const deleteBtn = document.createElement('button');
        deleteBtn.classList.add('action-icon-btn', 'delete-btn');
        deleteBtn.title = 'Delete';
        deleteBtn.innerHTML = '<i class="bi bi-trash"></i>';
        deleteBtn.addEventListener('click', (e) => {
          e.stopPropagation();
          this.deleteVendorById(params.value);
        });

        container.appendChild(editBtn);
        container.appendChild(deleteBtn);
        return container;
      },
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center' }
    }
  ];

  ngOnInit(): void {
    this.loadVendors();
  }

  onGridReady(params: { api: GridApi<VendorRow> }): void {
    this.gridApi = params.api;
  }

  onSearchChange(): void {
    this.currentPage = 1;
    this.applyPaginationToGrid();
  }

  get filteredVendors(): VendorDto[] {
    if (!this.searchTerm) return this.vendors;
    const term = this.searchTerm.toLowerCase();
    return this.vendors.filter(v =>
      v.vendorName?.toLowerCase().includes(term) ||
      v.vendorCode?.toLowerCase().includes(term) ||
      v.contactPerson?.toLowerCase().includes(term) ||
      v.mobileNumber?.toLowerCase().includes(term) ||
      v.email?.toLowerCase().includes(term)
    );
  }

  get filteredVendorsCount(): number {
    return this.filteredVendors.length;
  }

  get totalPages(): number {
    return Math.ceil(this.filteredVendorsCount / this.pageSize);
  }

  get startItem(): number {
    return this.filteredVendorsCount === 0 ? 0 : (this.currentPage - 1) * this.pageSize + 1;
  }

  get endItem(): number {
    return Math.min(this.currentPage * this.pageSize, this.filteredVendorsCount);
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
      this.applyPaginationToGrid();
    }
  }

  onPageSizeChange(): void {
    this.currentPage = 1;
    this.applyPaginationToGrid();
  }

  private applyPaginationToGrid(): void {
    const filtered = this.filteredVendors;
    const startIndex = (this.currentPage - 1) * this.pageSize;
    const paginated = filtered.slice(startIndex, startIndex + this.pageSize);
    this.rowData = paginated.map(v => this.mapToRow(v));
  }

  private loadVendors(): void {
    this.isLoading = true;
    this.listError = '';
    this.masterService
      .getVendors()
      .pipe(finalize(() => (this.isLoading = false)))
      .subscribe({
        next: vendors => {
          this.vendors = vendors;
          this.applyPaginationToGrid();
        },
        error: (err: unknown) => {
          this.listError = getApiErrorMessage(err, 'Unable to load vendors.');
          this.toast.error(this.listError);
        }
      });
  }

  private mapToRow(vendor: VendorDto): VendorRow {
    return {
      id: vendor.id,
      code: vendor.vendorCode,
      vendor: vendor.vendorName,
      contact: vendor.contactPerson ?? '—',
      mobile: vendor.mobileNumber ?? '—',
      email: vendor.email ?? '—',
        gstNumber: vendor.gstNumber ?? '—'
    };
  }

  openAddDialog(): void {
    this.editingVendorId = null;
    this.editingVendorCode = null;
    this.editingVendorGst = null;
    this.dialogTitle = 'Add Vendor';
    this.formError = '';
    this.resetForm();
    this.dialog.open(this.addVendorDialog, {
      panelClass: 'custom-student-dialog-filter'
    });
  }

  editVendorById(vendorId: number): void {
    const vendor = this.vendors.find(v => v.id === vendorId);
    if (!vendor) {
      this.listError = 'Unable to locate vendor.';
      return;
    }

    this.editingVendorId = vendor.id;
    this.editingVendorCode = vendor.vendorCode;
    this.editingVendorGst = vendor.gstNumber ?? '';
    this.dialogTitle = 'Edit Vendor';
    this.formError = '';
    this.submitAttempted = false;
    this.vendorForm.reset({
      vendorName: vendor.vendorName,
      contactPerson: vendor.contactPerson ?? '',
      mobileNumber: vendor.mobileNumber ?? '',
      email: vendor.email ?? '',
      gstNumber: vendor.gstNumber ?? ''
    });
    this.dialog.open(this.addVendorDialog, {
      panelClass: 'custom-student-dialog-filter'
    });
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }

  deleteVendorById(vendorId: number): void {
    const vendor = this.vendors.find(v => v.id === vendorId);
    if (!vendor) {
      this.listError = 'Unable to locate vendor.';
      return;
    }

    const confirmed = confirm(`Delete vendor ${vendor.vendorName}?`);
    if (!confirmed) {
      return;
    }

    this.deletingVendorId = vendorId;
    this.listError = '';
    this.masterService
      .deleteVendor(vendor.id)
      .pipe(finalize(() => (this.deletingVendorId = null)))
      .subscribe({
        next: () => {
          this.vendors = this.vendors.filter(v => v.id !== vendorId);
          this.applyPaginationToGrid();
          this.toast.success('Vendor deleted successfully');
        },
        error: (err: unknown) => {
          const message = getApiErrorMessage(err, 'Unable to delete vendor.');
          this.toast.error(message);
        }
      });
  }

  submitVendor(): void {
    this.submitAttempted = true;
    if (this.vendorForm.invalid) {
      this.vendorForm.markAllAsTouched();
      this.toast.error('Please fill in all required fields before saving.');
      return;
    }

    this.isSaving = true;
    this.formError = '';
    const raw = this.vendorForm.getRawValue();
    const formData = {
      vendorName: raw.vendorName,
      contactPerson: raw.contactPerson || undefined,
      mobileNumber: raw.mobileNumber || undefined,
      email: raw.email || undefined,
      gstNumber: raw.gstNumber || undefined
    };
    const request$: Observable<unknown> = this.editingVendorId === null
      ? this.masterService.createVendor(formData)
      : this.masterService.updateVendor(this.editingVendorId, formData);

    request$
      .pipe(finalize(() => (this.isSaving = false)))
      .subscribe({
        next: () => {
          this.closeDialog();
          if (this.editingVendorId !== null) {
            // Update locally to avoid "Loading vendors…" flash
            const vendor = this.vendors.find(v => v.id === this.editingVendorId);
            if (vendor) {
              vendor.vendorName = formData.vendorName;
              vendor.contactPerson = formData.contactPerson;
              vendor.mobileNumber = formData.mobileNumber;
              vendor.email = formData.email;
              vendor.gstNumber = formData.gstNumber;
            }
            this.applyPaginationToGrid();
            this.toast.success('Vendor updated successfully');
          } else {
            this.toast.success('Vendor added successfully');
            this.loadVendors();
          }
        },
        error: (err: unknown) => {
          const message = this.formatVendorError(
            err,
            this.editingVendorId ? 'Unable to update vendor.' : 'Unable to add vendor.'
          );
          this.closeDialog();
          this.toast.error(message);
        }
      });
  }

  private formatVendorError(err: unknown, fallback: string): string {
    const message = getApiErrorMessage(err, fallback);
    const lowerMsg = message.toLowerCase();
    if (lowerMsg.includes('already exists') || lowerMsg.includes('duplicate') ||
        lowerMsg.includes('unique') || lowerMsg.includes('conflict') ||
        lowerMsg.includes('400')) {
      return 'Vendor already exists.';
    }
    return message;
  }

  private resetForm(): void {
    this.submitAttempted = false;
    this.vendorForm.reset({
      vendorName: '',
      contactPerson: '',
      mobileNumber: '',
      email: '',
      gstNumber: ''
    });
  }

}
