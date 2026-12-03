import { Component, NgZone, TemplateRef, ViewChild } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { ColDef } from 'ag-grid-community';
import { UserService } from '../../services/user.service';
import { PermissionService, Permission } from '../../services/permission.service';
import { RegisterRequest } from '../../../auth/models/auth.models';
import { ToastService } from '../../../shared/services/toast.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';

@Component({
  selector: 'app-administrator',
  standalone: false,
  templateUrl: './administrator.component.html',
  styleUrl: './administrator.component.scss'
})
export class AdministratorComponent {
  submitAttempted = false;
  @ViewChild('addUserDialog') addUserDialog!: TemplateRef<any>;
  @ViewChild('permissionsDialog') permissionsDialog!: TemplateRef<any>;

  adminForm!: FormGroup;
  isSubmitting = false;
  searchTerm = '';
  showPassword = false;
  showConfirmPassword = false;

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

  rowData: any[] = []; // Administrator data from API
  allUsers: any[] = [];
  isLoading = false;

  onGridReady(params: any): void {
    // Grid ready handler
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
      u.role?.toLowerCase().includes(term)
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
      headerName: 'PHONE',
      field: 'phone',
      width: 160,
    },

    {
      headerName: 'ROLE',
      field: 'role',
      width: 140,
      cellRenderer: (p: { value: any; }) => `
        <span style="
          padding:4px 10px;
          border-radius:12px;
          background:#FEE2E2;
          color:#DC2626;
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
      flex: 1.8
    },

    // {
    //   headerName: 'BRANCH',
    //   field: 'branchName',
    //   width: 180,
    //   cellRenderer: (p: { value: any; }) => `
    //     <span style="
    //       padding:4px 10px;
    //       border-radius:12px;
    //       background:#DCFCE7;
    //       color:#16A34A;
    //       font-size:12px;
    //       font-weight:500;
    //     ">
    //       ${p.value || '-'}
    //     </span>
    //   `
    // },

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
    private toast: ToastService
  ) {
    this.initForm();
    this.getAllAdministrators(); // Load administrators on init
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

  // Fetch all administrator users from API
  private getAllAdministrators(): void {
    this.isLoading = true;
    this.userService.getUsersByRole('Administrator').subscribe({
      next: (response) => {
        this.allUsers = response || [];
        this.isLoading = false;
        this.currentPage = 1;
        this.applyPagination();
      },
      error: (error) => {
        this.isLoading = false;
        console.error('Failed to load administrators:', error);
        this.toast.error(getApiErrorMessage(error, 'Failed to load administrators.'));
      }
    });
  }

  private initForm(): void {
    this.adminForm = this.fb.group({
      fullName: ['', [Validators.required]],
      phone: ['', [Validators.required, Validators.pattern(/^\+?\d{10,15}$/)]],
      email: ['', [Validators.required, Validators.pattern(/^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$/)]],
      password: ['', [Validators.required, Validators.minLength(6), Validators.pattern(/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z0-9]).{6,}$/)]],
      confirmPassword: ['', [Validators.required]]
    });
    this.showPassword = false;
    this.showConfirmPassword = false;
  }

  get passwordMismatch(): boolean {
    const pw = this.adminForm.get('password')?.value;
    const cpw = this.adminForm.get('confirmPassword')?.value;
    return cpw && pw !== cpw;
  }

  openDialog(): void {
    this.initForm();
    this.submitAttempted = false;
    this.dialog.open(this.addUserDialog, {
      panelClass: 'custom-student-dialog-filter',
    });
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }

  onSubmit(): void {
    this.submitAttempted = true;
    if (this.adminForm.invalid || this.isSubmitting || this.passwordMismatch) {
      this.adminForm.markAllAsTouched();

      const passwordErrors = this.adminForm.get('password')?.errors;
      if (passwordErrors) {
        if (passwordErrors['required']) {
          this.toast.error('Password is required.');
        } else if (passwordErrors['minlength'] || passwordErrors['pattern']) {
          this.toast.error('Password must be at least 6 characters and include an uppercase letter, a lowercase letter, a number, and a special character.');
        }
      } else if (this.passwordMismatch) {
        this.toast.error('Passwords do not match.');
      } else {
        this.toast.error('Please fill in all required fields before saving.');
      }
      return;
    }
    this.submitAttempted = false;

    this.isSubmitting = true;
    const formValue = this.adminForm.value;

    const payload: RegisterRequest = {
      fullName: formValue.fullName,
      phone: formValue.phone || null,
      email: formValue.email,
      password: formValue.password,
      confirmPassword: formValue.confirmPassword,
      role: 'Administrator',
      branchId: 0
    };

    this.userService.register(payload).subscribe({
      next: (response) => {
        this.isSubmitting = false;
        if (response.message) {
          // Refresh list from API after adding
          this.getAllAdministrators();
          this.closeDialog();
          this.toast.success('Administrator added successfully.');
        }
      },
      error: (error) => {
        this.isSubmitting = false;
        this.toast.error(getApiErrorMessage(error, 'Failed to add administrator.'));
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
        this.dialog.open(this.permissionsDialog, {
          panelClass: 'permissions-dialog-panel',
        });
      },
      error: (error) => {
        console.error('Failed to load permissions:', error);
        this.toast.error(getApiErrorMessage(error, 'Failed to load permissions.'));
        this.isLoadingPermissions = false;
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
      branchId: this.selectedUser.branchId || null,
      permissions: this.permissions.map(p => ({
        permissionId: p.id,
        isGranted: p.isGranted
      }))
    };

    this.permissionService.bulkUpdatePermissions(this.selectedUser.id, payload).subscribe({
      next: () => {
        this.isUpdatingPermissions = false;
        this.toast.success('Permissions updated successfully.');
        this.closeDialog();
      },
      error: (error) => {
        this.isUpdatingPermissions = false;
        this.toast.error(getApiErrorMessage(error, 'Failed to update permissions.'));
        console.error('Failed to update permissions:', error);
      }
    });
  }
}
