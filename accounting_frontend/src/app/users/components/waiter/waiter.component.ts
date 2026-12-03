import { Component, NgZone, TemplateRef, ViewChild } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { MatDialog } from '@angular/material/dialog';
import { ColDef, GridApi } from 'ag-grid-community';
import { UserService } from '../../services/user.service';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import { RegisterRequest } from '../../../auth/models/auth.models';
import { ToastService } from '../../../shared/services/toast.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';

@Component({
  selector: 'app-waiter',
  standalone: false,
  templateUrl: './waiter.component.html',
  styleUrl: './waiter.component.scss'
})
export class WaiterComponent {
  @ViewChild('addWaiterDialog') addWaiterDialog!: TemplateRef<any>;

  allowOnlyNumbers(event: KeyboardEvent): void {
    const charCode = event.charCode;
    if (charCode < 48 || charCode > 57) {
      event.preventDefault();
    }
  }

  filterPhoneInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    input.value = input.value.replace(/[^0-9]/g, '');
    this.waiterForm.controls['phone'].setValue(input.value, { emitEvent: false });
  }

  private gridApi?: GridApi;
  waiterForm!: FormGroup;
  isSubmitting = false;
  submitAttempted = false;
  searchTerm = '';
  showPassword = false;
  showConfirmPassword = false;
  branches: any[] = [];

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

  rowData: any[] = [];

  columnDefs: ColDef[] = [
    {
      headerName: 'USER',
      field: 'fullName',
      flex: 1.6
    },
    {
      headerName: 'ROLE',
      field: 'role',
      width: 140,
      cellRenderer: (p: { value: any }) => `
        <span style="
          padding:4px 10px;
          border-radius:12px;
          background:#EDE9FE;
          color:#6D28D9;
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
      headerName: 'PHONE',
      field: 'phone',
      width: 150,
      valueFormatter: (p: { value: any }) => p.value || '-'
    },
    {
      headerName: 'BRANCH',
      field: 'branchName',
      width: 180,
      cellRenderer: (p: { value: any }) => `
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
    {
      headerName: 'STATUS',
      field: 'isActive',
      width: 130,
      cellRenderer: (p: { value: any }) => `
        <span style="
          padding:4px 10px;
          border-radius:12px;
          background:${p.value ? '#DCFCE7' : '#F1F5F9'};
          color:${p.value ? '#16A34A' : '#64748B'};
          font-size:12px;
          font-weight:500;
        ">
          ${p.value ? 'Active' : 'Inactive'}
        </span>
      `
    }
  ];

  constructor(
    public dialog: MatDialog,
    private fb: FormBuilder,
    private http: HttpClient,
    private userService: UserService,
    private ngZone: NgZone,
    private toast: ToastService
  ) {
    this.columnDefs = [...this.columnDefs, {
      headerName: 'ACTIONS',
      width: 160,
      cellRenderer: (params: any) => {
        const btn = document.createElement('button');
        const isActive = params.data?.isActive;
        if (isActive) {
          btn.innerHTML = `<i class="bi bi-toggle-on" style="font-size:15px;"></i> Deactivate`;
          btn.style.cssText = 'display:flex;align-items:center;gap:5px;padding:5px 12px;border-radius:8px;border:1px solid #FECACA;background:#FEF2F2;color:#B91C1C;font-size:12px;font-weight:500;cursor:pointer;transition:all 0.2s;';
        } else {
          btn.innerHTML = `<i class="bi bi-toggle-off" style="font-size:15px;"></i> Activate`;
          btn.style.cssText = 'display:flex;align-items:center;gap:5px;padding:5px 12px;border-radius:8px;border:1px solid #BBF7D0;background:#F0FDF4;color:#15803D;font-size:12px;font-weight:500;cursor:pointer;transition:all 0.2s;';
        }
        btn.addEventListener('click', () => {
          this.ngZone.run(() => this.toggleStatus(params.data));
        });
        return btn;
      },
      sortable: false,
      filter: false
    }];

    this.initForm();
    this.loadBranchesAndWaiters();
  }

  onGridReady(params: { api: GridApi }): void {
    this.gridApi = params.api;
  }

  onSearchChange(): void {
    this.gridApi?.setGridOption('quickFilterText', this.searchTerm);
  }

  clearSearch(): void {
    this.searchTerm = '';
    this.gridApi?.setGridOption('quickFilterText', '');
  }

  private loadBranchesAndWaiters(): void {
    this.userService.getBranches().subscribe({
      next: (branchResponse) => {
        this.branches = branchResponse.branches || branchResponse.branch || [];
        this.getAllWaiters();
      },
      error: () => {
        this.getAllWaiters();
      }
    });
  }

  private getAllWaiters(): void {
    this.userService.getUsersByRole('waiter').subscribe({
      next: (response) => {
        this.rowData = (response || []).map((user: any) => {
          const branch = this.branches.find((b: any) => b.id === user.branchId);
          return { ...user, branchName: branch?.branchName || '-' };
        });
      },
      error: (error) => {
        console.error('Failed to load waiters:', error);
      }
    });
  }

  private initForm(): void {
    this.waiterForm = this.fb.group({
      fullName: ['', [Validators.required]],
      phone: ['', [Validators.required, Validators.pattern(/^\d{10}$/)]],
      email: ['', [Validators.required, Validators.email]],
      password: ['', [Validators.required, Validators.minLength(6), Validators.pattern(/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z0-9]).{6,}$/)]],
      confirmPassword: ['', [Validators.required]],
      branchId: [null]
    });
    this.showPassword = false;
    this.showConfirmPassword = false;
  }

  get passwordMismatch(): boolean {
    const pw = this.waiterForm.get('password')?.value;
    const cpw = this.waiterForm.get('confirmPassword')?.value;
    return cpw && pw !== cpw;
  }

  private loadBranches(): void {
    this.userService.getBranches().subscribe({
      next: (response) => {
        this.branches = response.branches || response.branch || [];
      },
      error: (error) => {
        console.error('Failed to load branches:', error);
      }
    });
  }

  openDialog(): void {
    this.initForm();
    this.submitAttempted = false;
    this.loadBranches();
    this.dialog.open(this.addWaiterDialog, {
      panelClass: 'custom-student-dialog-filter',
    });
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }

  onSubmit(): void {
    this.submitAttempted = true;
    if (this.waiterForm.invalid || this.isSubmitting || this.passwordMismatch) {
      this.waiterForm.markAllAsTouched();
      this.toast.error('Please fill in all required fields before saving.');
      return;
    }
    this.submitAttempted = false;

    this.isSubmitting = true;
    const formValue = this.waiterForm.value;

    const payload: RegisterRequest = {
      fullName: formValue.fullName,
      phone: formValue.phone || null,
      email: formValue.email,
      password: formValue.password,
      confirmPassword: formValue.confirmPassword,
      role: 'Waiter',
      branchId: formValue.branchId || null
    };

    this.userService.register(payload).subscribe({
      next: (response) => {
        this.isSubmitting = false;
        if (response.message) {
          this.getAllWaiters();
          this.closeDialog();
        }
      },
      error: (error) => {
        this.isSubmitting = false;
        this.toast.error(getApiErrorMessage(error, 'Failed to add waiter.'));
      }
    });
  }

  toggleStatus(waiter: any): void {
    const action = waiter.isActive ? 'deactivate' : 'activate';
    const confirmed = confirm(`Are you sure you want to ${action} ${waiter.fullName}?`);
    if (!confirmed) return;

    this.http.put<{ message: string; isActive: boolean }>(
      `${API_BASE_URL}/Waiter/${waiter.id}/toggle`, {}
    ).subscribe({
      next: (res) => {
        waiter.isActive = res.isActive;
        this.rowData = [...this.rowData];
        const status = res.isActive ? 'activated' : 'deactivated';
        this.toast.success(`${waiter.fullName} has been ${status} successfully.`);
      },
      error: (error) => {
        this.toast.error(getApiErrorMessage(error, 'Failed to update waiter status.'));
      }
    });
  }
}
