import { ChangeDetectorRef, ChangeDetectionStrategy, Component, NgZone, TemplateRef, ViewChild } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { ColDef } from 'ag-grid-community';
import { UserService } from '../../services/user.service';
import { PermissionService, Permission } from '../../services/permission.service';
import { RegisterRequest } from '../../../auth/models/auth.models';
import { ToastService } from '../../../shared/services/toast.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';

@Component({
  selector: 'app-manager',
  standalone: false,
  templateUrl: './manager.component.html',
  styleUrl: './manager.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ManagerComponent {
    // Prevent non-numeric input in phone number field
    allowOnlyNumbers(event: KeyboardEvent): void {
      const charCode = event.charCode;
      // Allow only digits (0-9)
      if (charCode < 48 || charCode > 57) {
        event.preventDefault();
      }
    }

    filterPhoneInput(event: Event): void {
      const input = event.target as HTMLInputElement;
      input.value = input.value.replace(/[^0-9]/g, '');
      this.managerForm.controls['phone'].setValue(input.value, { emitEvent: false });
    }
  @ViewChild('addManagerDialog') addManagerDialog!: TemplateRef<any>;
  @ViewChild('permissionsDialog') permissionsDialog!: TemplateRef<any>;

  managerForm!: FormGroup;
  isSubmitting = false;
  submitAttempted = false;
  searchTerm = '';
  showPassword = false;
  showConfirmPassword = false;
  branches: any[] = []; // Branch list from API

  // Permission dialog state
  selectedUser: any = null;
  permissions: Permission[] = [];
  isLoadingPermissions = false;
  isUpdatingPermissions = false;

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

  rowData: any[] = []; // Manager data from API
  allUsers: any[] = [];
  isLoading = true;
  private gridApi: any;

  onGridReady(params: any): void {
    this.gridApi = params.api;
    if (this.isLoading) {
      this.gridApi.setGridOption('overlayNoRowsTemplate', 'Loading managers...');
      this.gridApi.showNoRowsOverlay();
    }
  }

  // Pagination
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [5, 10, 20, 50];

  get filteredUsers(): any[] {
    if (!this.searchTerm) return this.allUsers;
    const term = this.searchTerm.toLowerCase();
    return this.allUsers.filter((u: any) =>
      u.fullName?.toLowerCase().includes(term) ||
      u.email?.toLowerCase().includes(term) ||
      u.phone?.toLowerCase().includes(term) ||
      u.role?.toLowerCase().includes(term) ||
      u.branchName?.toLowerCase().includes(term)
    );
  }

  get filteredUsersCount(): number {
    return this.filteredUsers.length;
  }

  get totalPages(): number {
    return Math.ceil(this.filteredUsersCount / this.pageSize);
  }

  get startItem(): number {
    return this.filteredUsersCount === 0 ? 0 : (this.currentPage - 1) * this.pageSize + 1;
  }

  get endItem(): number {
    return Math.min(this.currentPage * this.pageSize, this.filteredUsersCount);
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

  columnDefs: ColDef[] = [
    {
      headerName: 'USER',
      field: 'fullName',
      flex: 1.6
    },

    {
      headerName: 'ROLE',
      field: 'role',
      width: 150,
      cellRenderer: (p: { value: any; }) => `
        <span style="
          padding:4px 10px;
          border-radius:12px;
          background:#FEF3C7;
          color:#D97706;
          font-size:12px;
          font-weight:500;
        ">
          ${p.value}
        </span>
      `
    },

    {
      headerName: 'EMAIL',
      field: 'email',
      flex: 2
    },

    {
      headerName: 'BRANCH',
      field: 'branchName',
      width: 180,
      cellRenderer: (p: { value: any; }) => `
        <span style="
          padding:4px 10px;
          border-radius:12px;
          background:#DCFCE7;
          color:#16A34A;
          font-size:12px;
          font-weight:500;
        ">
          ${p.value || '-'}
        </span>
      `
    },

    // {
    //   headerName: 'LAST LOGIN',
    //   field: 'lastLogin',
    //   width: 180,
    //   valueGetter: () => '-'
    // },

    {
      headerName: 'ACTIONS',
      width: 140,
      cellRenderer: (params: any) => {
        const btn = document.createElement('button');
        btn.innerHTML = `<svg xmlns="http://www.w3.org/2000/svg" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/></svg> Permissions`;
        btn.style.cssText = 'display:flex;align-items:center;gap:5px;padding:5px 12px;border-radius:8px;border:1px solid #E5E7EB;background:#fff;color:#374151;font-size:12px;font-weight:500;cursor:pointer;transition:all 0.2s;';
        btn.addEventListener('mouseenter', () => { btn.style.background = '#4F7DF3'; btn.style.color = '#fff'; btn.style.borderColor = '#4F7DF3'; });
        btn.addEventListener('mouseleave', () => { btn.style.background = '#fff'; btn.style.color = '#374151'; btn.style.borderColor = '#E5E7EB'; });
        btn.addEventListener('click', () => { this.ngZone.run(() => this.openPermissionsDialog(params.data)); });
        return btn;
      },
      sortable: false,
      filter: false
    }
  ];




  constructor(
    public dialog: MatDialog,
    private fb: FormBuilder,
    private userService: UserService,
    private permissionService: PermissionService,
    private ngZone: NgZone,
    private toast: ToastService,
    private cdr: ChangeDetectorRef
  ) {
    this.initForm();
    this.loadBranchesAndManagers(); // Load branches + managers on init
  }

  onSearchChange(): void {
    this.currentPage = 1;
    this.applyPagination();
  }

  clearSearch(): void {
    this.searchTerm = '';
    this.onSearchChange();
  }

  goToPage(page: number): void {
    if (page >= 1 && page <= this.totalPages && page !== this.currentPage) {
      this.currentPage = page;
      this.applyPagination();
    }
  }

  onPageSizeChange(): void {
    this.currentPage = 1;
    this.applyPagination();
  }

  private applyPagination(): void {
    const startIndex = (this.currentPage - 1) * this.pageSize;
    this.rowData = this.filteredUsers.slice(startIndex, startIndex + this.pageSize);
  }

  // Load branches first, then fetch managers and map branchId to branchName
  private loadBranchesAndManagers(): void {
    this.isLoading = true;
    this.userService.getBranches().subscribe({
      next: (branchResponse) => {
        this.branches = branchResponse.branches || branchResponse.branch || [];
        this.getAllManagers();
      },
      error: () => {
        this.getAllManagers(); // Still load managers even if branches fail
      }
    });
  }

  // Fetch all manager users from API
  private getAllManagers(): void {
    this.isLoading = true;
    this.cdr.markForCheck();
    this.userService.getUsersByRole('manager').subscribe({
      next: (response) => {
        this.isLoading = false;
        this.allUsers = (response || []).map((user: any) => {
          const branch = this.branches.find((b: any) => b.id === user.branchId);
          return { ...user, branchName: branch?.branchName || '-' };
        });
        this.currentPage = 1;
        this.applyPagination();
        if (this.gridApi) {
          if (this.allUsers.length === 0) {
            this.gridApi.setGridOption('overlayNoRowsTemplate', 'No rows to show');
            this.gridApi.showNoRowsOverlay();
          } else {
            this.gridApi.hideOverlay();
          }
        }
        this.cdr.markForCheck();
      },
      error: (error) => {
        this.isLoading = false;
        this.rowData = [];
        this.allUsers = [];
        if (this.gridApi) {
          this.gridApi.setGridOption('overlayNoRowsTemplate', 'No rows to show');
          this.gridApi.showNoRowsOverlay();
        }
        this.cdr.markForCheck();
        console.error('Failed to load managers:', error);
        this.toast.error(getApiErrorMessage(error, 'Failed to load managers.'));
      }
    });
  }

  private initForm(): void {
    this.managerForm = this.fb.group({
      fullName: ['', [Validators.required]],
      phone: ['', [Validators.required, Validators.pattern(/^\d{10}$/)]],
      email: ['', [Validators.required, Validators.pattern(/^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$/)]],
      password: ['', [Validators.required, Validators.minLength(6), Validators.pattern(/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z0-9]).{6,}$/)]],
      confirmPassword: ['', [Validators.required]],
      branchId: [null, [Validators.required]] // Selected branch ID
    });
    this.showPassword = false;
    this.showConfirmPassword = false;
  }

  get passwordMismatch(): boolean {
    const pw = this.managerForm.get('password')?.value;
    const cpw = this.managerForm.get('confirmPassword')?.value;
    return cpw && pw !== cpw;
  }

  // Load branches from API
  private loadBranches(): void {
    this.userService.getBranches().subscribe({
      next: (response) => {
        this.branches = response.branches || response.branch || [];
        this.cdr.markForCheck();
      },
      error: (error) => {
        console.error('Failed to load branches:', error);
        this.toast.error(getApiErrorMessage(error, 'Failed to load branches.'));
      }
    });
  }

  openDialog(): void {
    this.initForm();
    this.submitAttempted = false;
    this.loadBranches(); // Fetch branches when dialog opens
    this.dialog.open(this.addManagerDialog, {
      panelClass: 'custom-student-dialog-filter',
    });
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }

  onSubmit(): void {
    this.submitAttempted = true;
    if (this.managerForm.invalid || this.isSubmitting || this.passwordMismatch) {
      this.managerForm.markAllAsTouched();
      this.toast.error('Please fill in all required fields before saving.');
      return;
    }
    this.submitAttempted = false;

    this.isSubmitting = true;
    const formValue = this.managerForm.value;

    const payload: RegisterRequest = {
      fullName: formValue.fullName,
      phone: formValue.phone || null,
      email: formValue.email,
      password: formValue.password,
      confirmPassword: formValue.confirmPassword,
      role: 'Manager',
      branchId: formValue.branchId // Use selected branch ID
    };

    this.userService.register(payload).subscribe({
      next: (response) => {
        this.isSubmitting = false;
        this.cdr.markForCheck();
        if (response.message) {
          // Refresh manager list after adding
          this.getAllManagers();
          this.closeDialog();
          this.toast.success('Manager created successfully.');
        }
      },
      error: (error) => {
        this.isSubmitting = false;
        this.cdr.markForCheck();
        this.toast.error(getApiErrorMessage(error, 'Failed to add manager.'));
      }
    });
  }

  // Permission dialog methods
  openPermissionsDialog(user: any): void {
    this.selectedUser = user;
    this.isLoadingPermissions = true;
    this.permissions = [];

    this.permissionService.getUserPermissions(user.id).subscribe({
      next: (response) => {
        this.selectedUser = {
          ...user,
          userName: response.userName,
          userEmail: response.userEmail
        };
        this.permissions = response.permissions || [];
        this.isLoadingPermissions = false;
        this.cdr.markForCheck();
        this.dialog.open(this.permissionsDialog, {
          panelClass: 'permissions-dialog-panel',
        });
      },
      error: (error) => {
        console.error('Failed to load permissions:', error);
        this.toast.error(getApiErrorMessage(error, 'Failed to load permissions.'));
        this.isLoadingPermissions = false;
        this.cdr.markForCheck();
      }
    });
  }

  onPermissionToggle(permission: Permission): void {
    permission.isGranted = !permission.isGranted;
  }

  updatePermissions(): void {
    if (!this.selectedUser || this.isUpdatingPermissions) return;

    this.isUpdatingPermissions = true;
    const payload = {
      branchId: this.selectedUser.branchId || 0,
      permissions: this.permissions.map(p => ({
        permissionId: p.id,
        isGranted: p.isGranted
      }))
    };

    this.permissionService.bulkUpdatePermissions(this.selectedUser.id, payload).subscribe({
      next: () => {
        this.isUpdatingPermissions = false;
        this.cdr.markForCheck();
        this.toast.success('Permissions updated successfully.');
        this.closeDialog();
      },
      error: (error) => {
        this.isUpdatingPermissions = false;
        this.cdr.markForCheck();
        this.toast.error(getApiErrorMessage(error, 'Failed to update permissions.'));
        console.error('Failed to update permissions:', error);
      }
    });
  }
}
