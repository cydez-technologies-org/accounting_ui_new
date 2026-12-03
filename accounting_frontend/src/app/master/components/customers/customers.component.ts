import { Component, OnInit, TemplateRef, ViewChild, inject } from '@angular/core';
import { FormBuilder, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { ColDef, GridApi } from 'ag-grid-community';
import { finalize } from 'rxjs';
import { HttpClient } from '@angular/common/http';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';
import { CustomerDto, MasterService } from '../../services/master.service';
import { PermissionService } from '../../../users/services/permission.service';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

interface CustomerRow {
  id: number;
  customersId: string;
  name: string;
  mobileNumber: string;
  email: string;
  location: string;
  gstin: string;
  creditLimit: number;
  totalPurchases: number;
}

@Component({
  selector: 'app-customers',
  standalone: false,
  templateUrl: './customers.component.html',
  styleUrl: './customers.component.scss'
})
export class CustomersComponent implements OnInit {
  @ViewChild('addCustomerDialog') addCustomerDialog!: TemplateRef<unknown>;
  @ViewChild('permissionDeniedDialog') permissionDeniedDialog!: TemplateRef<unknown>;
  @ViewChild('filterDialog') filterDialog!: TemplateRef<unknown>;

  private readonly dialog = inject(MatDialog);
  private readonly masterService = inject(MasterService);
  private readonly fb = inject(FormBuilder);
  private readonly permissionService = inject(PermissionService);
  private readonly toast = inject(ToastService);
  private readonly http = inject(HttpClient);

  readonly customerForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    customersId: [''],
    mobileNumber: ['', [Validators.required, Validators.pattern(/^\d{10}$/)]],
    email: ['', Validators.email],
    location: ['', Validators.maxLength(200)],
    openingBalance: [0, Validators.min(0)],
    creditLimit: [0, Validators.min(0)],
    branchId: [null as number | null, Validators.required],
    gstin: ['', [Validators.pattern(/^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z]{1}[1-9A-Z]{1}Z[0-9A-Z]{1}$/)]]
  });

  readonly filterForm = this.fb.group({
    branchId: [null as number | null]
  });

  customers: CustomerDto[] = [];
  branches: any[] = [];
  areas: { id: number; areaName: string }[] = [];
  filterBranchId: number | null = null;
  filterDialogRef: { close: () => void } | null = null;
  isLoading = false;
  isSaving = false;
  isDeleting = false;
  submitAttempted = false;
  listError = '';
  formError = '';
  searchTerm = '';
  editingCustomerId: number | null = null;
  dialogTitle = 'Add Customer';

  // Permission flag
  canManageCustomer = false;
  deniedAction = '';

  // View toggle
  viewMode: 'cards' | 'table' = 'table';
  private gridApi?: GridApi<CustomerRow>;
  rowData: CustomerRow[] = [];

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
      headerName: 'Customer ID',
      headerTooltip: 'Customer ID',
      field: 'customersId',
      flex: 1,
      minWidth: 100
    },
    {
      headerName: 'Name',
      headerTooltip: 'Name',
      field: 'name',
      flex: 1.5,
      minWidth: 120
    },
    {
      headerName: 'Mobile',
      headerTooltip: 'Mobile',
      field: 'mobileNumber',
      flex: 1,
      minWidth: 110
    },
    {
      headerName: 'Email',
      headerTooltip: 'Email',
      field: 'email',
      flex: 1.5,
      minWidth: 150
    },
    {
      headerName: 'Address',
      headerTooltip: 'Address',
      field: 'location',
      flex: 1.2,
      minWidth: 100
    },
    {
      headerName: 'GSTIN',
      headerTooltip: 'GSTIN',
      field: 'gstin',
      flex: 1.5,
      minWidth: 200
    },
    {
      headerName: 'Credit Limit',
      headerTooltip: 'Credit Limit',
      field: 'creditLimit',
      flex: 1,
      minWidth: 100,
      cellRenderer: (p: { value: number }) => `₹${(p.value ?? 0).toLocaleString('en-IN')}`
    },
    {
      headerName: 'Total Purchases',
      headerTooltip: 'Total Purchases',
      field: 'totalPurchases',
      flex: 1,
      minWidth: 120,
      cellRenderer: (p: { value: number }) => `₹${(p.value ?? 0).toLocaleString('en-IN')}`
    },
    {
      headerName: 'Actions',
      width: 100,
      sortable: false,
      cellRenderer: () => `
        <div class="table-actions">
          <button class="action-btn edit-btn" title="Edit"><i class="bi bi-pencil"></i></button>
          <button class="action-btn delete-btn" title="Delete"><i class="bi bi-trash"></i></button>
        </div>
      `,
      onCellClicked: (params: any) => {
        const target = params.event?.target as HTMLElement;
        const customer = this.customers.find(c => c.id === params.data?.id);
        if (!customer) return;
        if (target?.closest('.edit-btn')) {
          this.openEditDialog(customer);
        } else if (target?.closest('.delete-btn')) {
          this.deleteCustomer(customer);
        }
      },
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center' }
    }
  ];

  // Pagination properties and methods
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [5, 10, 20, 50];

  get pagedCustomers(): CustomerDto[] {
    const start = (this.currentPage - 1) * this.pageSize;
    return this.filteredCustomers.slice(start, start + this.pageSize);
  }

  get totalPages(): number {
    return Math.ceil(this.filteredCustomers.length / this.pageSize) || 1;
  }

  get pageNumbers(): number[] {
    const pages = [];
    for (let i = 1; i <= this.totalPages; i++) {
      pages.push(i);
    }
    return pages;
  }

  get paginationStart(): number {
    return this.filteredCustomers.length === 0 ? 0 : (this.currentPage - 1) * this.pageSize + 1;
  }

  get paginationEnd(): number {
    return Math.min(this.currentPage * this.pageSize, this.filteredCustomers.length);
  }

  goToPage(page: number): void {
    if (page >= 1 && page <= this.totalPages) {
      this.currentPage = page;
      this.updateRowData();
    }
  }

  setPageSize(size: number): void {
    this.pageSize = size;
    this.currentPage = 1;
    this.updateRowData();
  }

  ngOnInit(): void {
    this.loadBranches();
    this.loadCustomers();
    this.loadPermissions();
  }

  private loadPermissions(): void {
    this.permissionService.getMyPermissions().subscribe({
      next: (res) => {
        const perms = res.permissions || [];
        this.canManageCustomer = perms.some(p => p.permissionCode === 'MANAGE_CUSTOMER' && p.isGranted);
      },
      error: () => {
        this.canManageCustomer = false;
      }
    });
  }

  onSearchChange(): void {
    if (this.viewMode === 'table') {
      this.currentPage = 1;
      this.updateRowData();
    }
  }

  get filteredCustomers(): CustomerDto[] {
    let result = this.customers;
    if (this.filterBranchId) {
      result = result.filter(c => c.branchId === this.filterBranchId);
    }
    if (this.searchTerm.trim()) {
      const term = this.searchTerm.toLowerCase();
      result = result.filter(c =>
        c.name?.toLowerCase().includes(term) ||
        c.customersId?.toLowerCase().includes(term) ||
        c.mobileNumber?.includes(term)
      );
    }
    return result;
  }

  get totalCustomers(): number {
    return this.filteredCustomers.length;
  }

  get totalOutstanding(): number {
    return this.filteredCustomers.reduce((sum, c) => sum + Math.max(Number(c.outstandingBalance ?? 0), 0), 0);
  }

  get totalSales(): number {
    return this.filteredCustomers.reduce((sum, c) => sum + Number(c.totalPurchases ?? 0), 0);
  }

  get activeGstCustomers(): number {
    return this.filteredCustomers.filter(c => c.gstin != null && c.gstin.trim() !== '').length;
  }

  trackByCustomerId(_: number, customer: CustomerDto): number {
    return customer.id;
  }

  setViewMode(mode: 'cards' | 'table'): void {
    this.viewMode = mode;
    if (mode === 'table') {
      this.currentPage = 1;
      this.updateRowData();
    }
  }

  onGridReady(params: { api: GridApi<CustomerRow> }): void {
    this.gridApi = params.api;
    this.updateRowData();
  }

  private updateRowData(): void {
    this.rowData = this.pagedCustomers.map(c => ({
      id: c.id,
      customersId: c.customersId ?? 'N/A',
      name: c.name,
      mobileNumber: c.mobileNumber ?? 'Not Provided',
      email: c.email ?? 'Not Provided',
      location: c.location ?? 'Not Provided',
      gstin: c.gstin ?? 'NA',
      creditLimit: c.creditLimit ?? 0,
      totalPurchases: c.totalPurchases ?? 0
    }));
  }

  openAddDialog(): void {
    if (!this.canManageCustomer) {
      this.showPermissionDenied('Add Customer');
      return;
    }
    this.editingCustomerId = null;
    this.dialogTitle = 'Add Customer';
    this.formError = '';
    this.submitAttempted = false;
    this.loadBranches();
    this.loadAreas();
    this.customerForm.controls.branchId.setValidators(Validators.required);
    this.customerForm.controls.branchId.updateValueAndValidity();
    this.customerForm.reset({
      name: '',
      customersId: '',
      mobileNumber: '',
      email: '',
      location: '',
      openingBalance: 0,
      creditLimit: 0,
      branchId: null,
      gstin: ''
    });
    this.dialog.open(this.addCustomerDialog, {
      panelClass: 'custom-student-dialog-filter'
    });
  }

  openEditDialog(customer: CustomerDto): void {
    if (!this.canManageCustomer) {
      this.showPermissionDenied('Edit Customer');
      return;
    }
    this.editingCustomerId = customer.id;
    this.dialogTitle = 'Edit Customer';
    this.formError = '';
    this.submitAttempted = false;
    this.loadBranches();
    this.loadAreas();
    this.customerForm.controls.branchId.clearValidators();
    this.customerForm.controls.branchId.updateValueAndValidity();
    this.customerForm.reset({
      name: customer.name,
      customersId: customer.customersId ?? '',
      mobileNumber: customer.mobileNumber ?? '',
      email: customer.email ?? '',
      location: customer.location ?? '',
      openingBalance: customer.openingBalance ?? 0,
      creditLimit: customer.creditLimit ?? 0,
      branchId: customer.branchId ?? null,
      gstin: customer.gstin ?? ''
    });
    this.dialog.open(this.addCustomerDialog, {
      panelClass: 'custom-student-dialog-filter'
    });
  }

  deleteCustomer(customer: CustomerDto): void {
    if (!this.canManageCustomer) {
      this.showPermissionDenied('Delete Customer');
      return;
    }
    const confirmed = confirm(`Delete customer "${customer.name}"?`);
    if (!confirmed) return;

    this.isDeleting = true;
    this.listError = '';
    this.masterService
      .deleteCustomer(customer.id)
      .pipe(finalize(() => (this.isDeleting = false)))
      .subscribe({
        next: () => {
          this.toast.success('Customer deleted successfully');
          this.loadCustomers();
        },
        error: (err: unknown) => {
          const message = getApiErrorMessage(err, 'Unable to delete customer.');
          this.toast.error(message);
        }
      });
  }

  private loadBranches(): void {
    this.masterService.getBranches().subscribe({
      next: (response) => {
        this.branches = response.branches || response.branch || [];
      },
      error: (err) => {
        console.error('Error fetching branches:', err);
      }
    });
  }

  private loadAreas(): void {
    this.http.get<{ id: number; areaName: string }[]>(`${API_BASE_URL}/CustomerArea`).subscribe({
      next: (data) => { this.areas = data; },
      error: () => { this.areas = []; }
    });
  }

  openFilterDialog(): void {
    this.loadBranches();
    const branchIdToShow = this.filterBranchId !== null
      ? this.filterBranchId
      : (this.branches.length > 0 ? this.branches[0].id : null);
    this.filterForm.reset({ branchId: branchIdToShow });
    this.filterDialogRef = this.dialog.open(this.filterDialog, {
      panelClass: 'custom-student-dialog-filter'
    });
  }

  closeFilterDialog(): void {
    this.filterDialogRef?.close();
    this.filterDialogRef = null;
  }

  applyFilter(): void {
    const { branchId } = this.filterForm.getRawValue();
    this.filterBranchId = branchId;
    this.currentPage = 1;
    this.closeFilterDialog();
    if (this.viewMode === 'table') {
      this.updateRowData();
    }
  }

  resetFilter(): void {
    this.filterForm.reset({ branchId: null });
    this.filterBranchId = null;
    this.searchTerm = '';
    this.currentPage = 1;
    this.closeFilterDialog();
    if (this.viewMode === 'table') {
      this.updateRowData();
    }
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }

  submitCustomer(): void {
    this.submitAttempted = true;
    if (this.customerForm.invalid) {
      this.customerForm.markAllAsTouched();
      this.toast.error('Please fill all required fields correctly.');
      return;
    }

    // Duplicate Name check within the same branch
    const rawVal = this.customerForm.getRawValue();
    const name = rawVal.name?.trim().toLowerCase();
    const branchId = this.editingCustomerId
      ? this.customers.find(c => c.id === this.editingCustomerId)?.branchId
      : rawVal.branchId;
    if (name) {
      const duplicateName = this.customers.some(c =>
        c.name?.trim().toLowerCase() === name &&
        c.branchId === branchId &&
        c.id !== this.editingCustomerId
      );
      if (duplicateName) {
        this.toast.error('Customer name already exists for this branch.');
        this.customerForm.controls.name.setErrors({ duplicateName: true });
        this.customerForm.controls.name.markAsTouched();
        return;
      }
    }

    // Duplicate GSTIN check within the same branch
    const gstin = rawVal.gstin?.trim().toUpperCase();
    if (gstin) {
      const duplicate = this.customers.some(c =>
        c.gstin?.trim().toUpperCase() === gstin &&
        c.branchId === branchId &&
        c.id !== this.editingCustomerId
      );
      if (duplicate) {
        this.customerForm.controls.gstin.setErrors({ duplicateGstin: true });
        this.customerForm.controls.gstin.markAsTouched();
        return;
      }
    }

    this.isSaving = true;
    this.formError = '';
    const rawValue = this.customerForm.getRawValue();

    if (this.editingCustomerId === null) {
      // Create new customer
      const payload = {
        name: rawValue.name,
        mobileNumber: rawValue.mobileNumber,
        email: rawValue.email,
        location: rawValue.location,
        creditLimit: rawValue.creditLimit,
        openingBalance: rawValue.openingBalance,
        gstin: rawValue.gstin?.toUpperCase() || '',
        branchId: rawValue.branchId!
      };
      this.masterService
        .createCustomer(payload)
        .pipe(finalize(() => (this.isSaving = false)))
        .subscribe({
          next: () => {
            this.closeDialog();
            this.toast.success('Customer added successfully');
            this.loadCustomers();
          },
          error: (err: unknown) => {
            this.closeDialog();
            this.toast.error(getApiErrorMessage(err, 'Unable to add customer.'));
          }
        });
    } else {
      // Update existing customer
      const updatePayload = {
        name: rawValue.name,
        customersId: rawValue.customersId,
        mobileNumber: rawValue.mobileNumber,
        email: rawValue.email,
        location: rawValue.location,
        creditLimit: rawValue.creditLimit,
        openingBalance: rawValue.openingBalance,
        gstin: rawValue.gstin?.toUpperCase() || ''
      };
      this.masterService
        .updateCustomer(this.editingCustomerId, updatePayload)
        .pipe(finalize(() => (this.isSaving = false)))
        .subscribe({
          next: () => {
            this.closeDialog();
            this.toast.success('Customer updated successfully');
            this.loadCustomers();
          },
          error: (err: unknown) => {
            this.closeDialog();
            this.toast.error(getApiErrorMessage(err, 'Unable to update customer.'));
          }
        });
    }
  }

  private loadCustomers(): void {
    this.isLoading = true;
    this.listError = '';
    this.masterService
      .getCustomers()
      .pipe(finalize(() => (this.isLoading = false)))
      .subscribe({
        next: customers => {
          this.customers = customers;
          if (this.viewMode === 'table') {
            this.updateRowData();
          }
        },
        error: (err: unknown) => {
          this.listError = getApiErrorMessage(err, 'Unable to load customers.');
          this.toast.error(this.listError);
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
}
