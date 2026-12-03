import { Component, DestroyRef, OnInit, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ColDef, ValueFormatterParams } from 'ag-grid-community';
import { AbstractControl, FormBuilder, FormGroup, ValidatorFn, Validators } from '@angular/forms';
import { finalize, map, of, switchMap } from 'rxjs';
import { OnboardingService } from '../../services/onboarding.service';
import { DealerAssignedUser, DealerUserAssignmentPayload, DealerUserAssignmentService, ActivateSubscriptionRequest, ActivateBranchRequest, ActivateReferredBranchRequest, CustomerBranch, DealerReferredCustomer } from '../../services/dealer-user-assignment.service';
import { ExecutiveDto, ExecutiveService } from '../../services/executive.service';
import { AuthService } from '../../../auth/services/auth.service';
import { KeyManagementService, AvailableDealerKey } from '../../services/key-management.service';
import { PlanService } from '../../../distributor/services/plan.service';

interface PlanOption {
  id: number;
  name: string;
  durationDays: number;
  status: string;
  planType: string;
}

interface DealerCustomerRow {
  assignmentId?: number;
  userId?: string;
  customer: string;
  storeName: string;
  city: string;
  customerCode: string;
  executive: string;
  executiveId?: number | null;
  status: string;
  plan: string;
  planId: number;
  subscription: string;
  salesMtd: number;
  totalSales: number;
  email?: string | null;
  phone?: string | null;
  subscriptionStatus: string;
  trialEndDate?: string;
  subscriptionEndDate?: string | null;
  activationKeyCode?: string | null;
  expanded?: boolean;
  branches?: CustomerBranch[];
  loadingBranches?: boolean;
}

@Component({
  selector: 'app-dealer-customers',
  standalone: false,
  templateUrl: './dealer-customers.component.html',
  styleUrls: ['./dealer-customers.component.scss']
})
export class DealerCustomersComponent implements OnInit {
  openMenuRowIndex: number | null = null;
  showForm = false;
  customerForm: FormGroup;
  isSubmitting = false;
  successMessage = '';
  errorMessage = '';

  // OTP state
  isSendingOtp = false;
  otpSent = false;
  otpEmail = '';
  otpExpired = false;
  isResendingOtp = false;

  // Confirmation dialog state
  showConfirmDialog = false;
  confirmCustomer: DealerCustomerRow | null = null;
  confirmBranch: CustomerBranch | null = null;

  // Activation dialog state
  showActivateDialog = false;
  activatingCustomer: DealerCustomerRow | null = null;
  activatingBranch: CustomerBranch | null = null;
  activateKeyCode = '';
  activatePlanId: number | null = null;
  activateDeviceId = '';
  activateAmount = 0;
  isActivating = false;
  activateError = '';
  availableKeys: AvailableDealerKey[] = [];
  isLoadingKeys = false;

  // Assign Executive dialog state (no longer needed - using inline dropdown)

  // Search & filter state
  searchTerm = '';
  filterStatus = '';
  filterPlan = '';
  filterSubscription = '';
  filteredRows: DealerCustomerRow[] = [];

  // Referral customers state
  referredCustomers: (DealerReferredCustomer & { expanded?: boolean; branches?: CustomerBranch[]; loadingBranches?: boolean })[] = [];
  filteredReferred: (DealerReferredCustomer & { expanded?: boolean; branches?: CustomerBranch[]; loadingBranches?: boolean })[] = [];
  referralSearchTerm = '';
  isLoadingReferred = false;

  // Referral activation dialog state
  showReferralActivateDialog = false;
  activatingReferral: (DealerReferredCustomer & { expanded?: boolean; branches?: CustomerBranch[]; loadingBranches?: boolean }) | null = null;
  activatingReferralBranch: CustomerBranch | null = null;
  referralActivateKeyCode = '';
  referralActivatePlanId: number | null = null;
  referralActivateDeviceId = '';
  referralActivateAmount = 0;
  isReferralActivating = false;
  referralActivateError = '';
  referralAvailableKeys: AvailableDealerKey[] = [];
  isLoadingReferralKeys = false;

  executives: ExecutiveDto[] = [];
  isLoadingExecutives = false;
  isLoadingCustomers = false;
  isLoadingPlans = false;
  plans: PlanOption[] = [];

  private readonly destroyRef = inject(DestroyRef);
  private readonly passwordsMatchValidator: ValidatorFn = (control: AbstractControl) => {
    const password = control.get('password')?.value;
    const confirmPassword = control.get('confirmPassword')?.value;
    if (!password || !confirmPassword) {
      return null;
    }
    return password === confirmPassword ? null : { passwordsMismatch: true };
  };

  defaultColDef: ColDef = {
    flex: 1,
    minWidth: 120,
    resizable: true,
    sortable: true,
    filter: true,
    editable: false,
    suppressMovable: true,
  };

  currencyFormatter(params: ValueFormatterParams<number>) {
    if (params.value == null) return '';
    return `₹${Number(params.value).toLocaleString('en-IN')}`;
  }

  numberParser(params: any) {
    if (typeof params.newValue === 'number') return params.newValue;
    const cleaned = String(params.newValue ?? '').replace(/[^0-9.-]/g, '');
    const parsed = parseFloat(cleaned);
    return isNaN(parsed) ? params.oldValue : parsed;
  }

  customersColumnDefs: ColDef[] = [
    {
      headerName: '',
      headerCheckboxSelection: true,
      checkboxSelection: true,
      maxWidth: 52,
      minWidth: 52,
      width: 52,
      sortable: false,
      filter: false,
      resizable: false,
      suppressMovable: true,
      editable: false,
    },
    {
      headerName: 'Customer',
      field: 'customer',
      minWidth: 200,
      flex: 2.5,
      editable: false,
      cellRenderer: (params: any) => {
        const { customer, city } = params.data;
        return `
          <div class="cell-main">
            <a class="title link">${customer || '\u2014'}</a>
            <div class="sub">${city || '\u2014'}</div>
          </div>
        `;
      }
    },
    { headerName: 'ID', field: 'customerCode', minWidth: 80, maxWidth: 100, editable: false },
    {
      headerName: 'Executive',
      field: 'executive',
      minWidth: 130,
      flex: 1.2,
      editable: false,
      cellRenderer: (params: any) => {
        const row: DealerCustomerRow = params.data;
        const select = document.createElement('select');
        select.className = 'exec-dropdown';

        const defaultOpt = document.createElement('option');
        defaultOpt.value = '';
        defaultOpt.textContent = 'Not Assigned';
        select.appendChild(defaultOpt);

        for (const exec of this.executives) {
          const opt = document.createElement('option');
          opt.value = String(exec.id);
          opt.textContent = exec.name;
          if (exec.id === row.executiveId) {
            opt.selected = true;
          }
          select.appendChild(opt);
        }

        if (!row.executiveId) {
          defaultOpt.selected = true;
        }

        select.addEventListener('change', () => {
          const newExecId = select.value ? Number(select.value) : null;
          this.onExecutiveChanged(row, newExecId);
        });

        return select;
      }
    },
    {
      headerName: 'Status',
      field: 'status',
      minWidth: 100,
      maxWidth: 130,
      editable: false,
      cellRenderer: (params: any) => {
        const status = (params.value || '').toLowerCase();
        const map: any = {
          active: 'badge-success',
          trial: 'badge-info',
          expired: 'badge-expired',
          suspended: 'badge-suspended'
        };
        const cls = map[status] || 'badge-info';
        const label = params.value || '';
        return `<span class="badge ${cls}">${label}</span>`;
      },
    },
    {
      headerName: 'Plan',
      field: 'plan',
      minWidth: 110,
      maxWidth: 150,
      editable: false,
      cellRenderer: (params: any) => {
        const plan = params.value || '';
        if (!plan) return '\u2014';
        return `<span class="plan-pill">${plan}</span>`;
      }
    },
    {
      headerName: 'Subscription',
      field: 'subscription',
      minWidth: 180,
      flex: 2,
      editable: false,
      cellRenderer: (params: any) => {
        const row = params.data;
        let html = '<div class="sub-cell">';

        // Show subscription end date
        if (row?.subscriptionEndDate) {
          const d = new Date(row.subscriptionEndDate);
          const yyyy = d.getFullYear();
          const mm = String(d.getMonth() + 1).padStart(2, '0');
          const dd = String(d.getDate()).padStart(2, '0');
          html += `<span class="sub-date">${yyyy}-${mm}-${dd}</span>`;
        }

        // Expired badge
        if (row?.subscriptionStatus === 'Expired') {
          html += `<span class="pill pill-expired">Expired</span>`;
        }

        // Trial remaining badge
        if (row?.subscriptionStatus === 'Trial' && row?.trialEndDate) {
          const end = new Date(row.trialEndDate);
          const now = new Date();
          const daysLeft = Math.max(0, Math.ceil((end.getTime() - now.getTime()) / (1000 * 60 * 60 * 24)));
          html += `<span class="pill pill-trial">Trial &middot; ${daysLeft}d</span>`;
        }

        html += '</div>';
        return html;
      }
    },
    {
      headerName: 'Sales (MTD)',
      field: 'salesMtd',
      minWidth: 110,
      maxWidth: 150,
      editable: false,
      valueFormatter: this.currencyFormatter,
      valueParser: this.numberParser,
      cellStyle: { 'text-align': 'right', 'justify-content': 'flex-end', 'font-weight': '600', color: '#0f172a' }
    },
    {
      headerName: 'Total Sales',
      field: 'totalSales',
      minWidth: 110,
      maxWidth: 150,
      editable: false,
      valueFormatter: this.currencyFormatter,
      valueParser: this.numberParser,
      cellStyle: { 'text-align': 'right', 'justify-content': 'flex-end', 'font-weight': '600', color: '#0f172a' }
    },
    {
      headerName: '',
      maxWidth: 50,
      minWidth: 50,
      width: 50,
      sortable: false,
      filter: false,
      editable: false,
      cellClass: 'actions-cell',
      pinned: 'right',
      cellRenderer: () => '<button class="actions-btn" type="button"><i class="bi bi-three-dots"></i></button>',
    }
  ];

  customersRowData: DealerCustomerRow[] = [];

  dealerId: number | null = null;

  constructor(
    private fb: FormBuilder,
    private onboardingService: OnboardingService,
    private assignmentService: DealerUserAssignmentService,
    private executiveService: ExecutiveService,
    private authService: AuthService,
    private keyManagementService: KeyManagementService,
    private planService: PlanService
  ) {
    const defaultPlanId = this.getDefaultPlanId();
    this.dealerId = this.authService.getDealerId();
    this.customerForm = this.fb.group({
      customer: ['', [Validators.required, Validators.maxLength(120)]],
      customerName: ['', [Validators.required, Validators.maxLength(120)]],
      city: ['', [Validators.maxLength(80)]],
      status: ['Active', [Validators.required]],
      planId: [defaultPlanId, [Validators.required]],
      subscription: [''],
      phone: ['', [Validators.required, Validators.maxLength(20)]],
      email: ['', [Validators.required, Validators.email, Validators.maxLength(150)]],
      otp: ['', [Validators.required, Validators.minLength(6), Validators.maxLength(6)]],
      password: ['', [Validators.required, Validators.minLength(6)]],
      confirmPassword: ['', [Validators.required]],
      role: ['Administrator', Validators.required],
      businessType: [''],
      storePhone: [''],
      storeEmail: [''],
      address: [''],
      state: ['', [Validators.required]],
      gstin: ['', [Validators.maxLength(15)]],
      branchName: [''],
      branchCity: [''],
      branchState: [''],
      branchPincode: [''],
      branchType: ['Main'],
      regionalLanguage: ['en'],
      invoicePrefix: ['INV'],
      invoiceLastNumber: [0]
    }, { validators: this.passwordsMatchValidator });
  }

  ngOnInit(): void {
    this.loadPlans();
    this.loadExecutives();
    this.loadAvailableKeys();
    this.loadDealerCustomers();
    this.loadReferredCustomers();
  }

  onCellClicked(event: any) {
    if (event.column.getColId() === '' && event.event.target.closest('.actions-btn')) {
      const rowIndex = event.rowIndex;
      this.openMenuRowIndex = this.openMenuRowIndex === rowIndex ? null : rowIndex;
      event.event.stopPropagation();
    } else {
      this.openMenuRowIndex = null;
    }
  }

  closeMenu() {
    this.openMenuRowIndex = null;
  }

  onView(customer: any) {
    console.log('View customer:', customer);
    this.closeMenu();
  }

  onSubscription(customer: any) {
    console.log('View subscription:', customer);
    this.closeMenu();
  }

  onEdit(customer: any) {
    console.log('Edit customer:', customer);
    this.closeMenu();
  }

  onSendReminder(customer: any) {
    console.log('Send reminder to:', customer);
    this.closeMenu();
  }

  onSuspend(customer: any) {
    console.log('Suspend customer:', customer);
    this.closeMenu();
  }

  openAddCustomer() {
    this.showForm = true;
    this.otpSent = false;
    this.otpEmail = '';
    this.otpExpired = false;
    this.isResendingOtp = false;
    this.errorMessage = '';
    this.successMessage = '';
  }

  sendOtp() {
    const emailControl = this.customerForm.get('email');
    if (!emailControl || emailControl.invalid) {
      emailControl?.markAsTouched();
      return;
    }

    this.isSendingOtp = true;
    this.errorMessage = '';
    const email = emailControl.value.trim();
    const phone = this.customerForm.get('phone')?.value?.trim() || '';
    const fullName = this.customerForm.get('fullName')?.value?.trim() || this.customerForm.get('customerName')?.value?.trim() || '';

    this.onboardingService.sendOtp(email, phone, fullName)
      .pipe(finalize(() => this.isSendingOtp = false))
      .subscribe({
        next: () => {
          this.otpSent = true;
          this.otpExpired = false;
          this.otpEmail = email;
          this.successMessage = `OTP sent to WhatsApp. Please check your messages.`;
        },
        error: (err) => {
          this.errorMessage = err?.error?.message || err?.error?.Message || 'Failed to send OTP. Please try again.';
        }
      });
  }

  resendOtp() {
    if (!this.otpEmail) return;

    this.isResendingOtp = true;
    this.errorMessage = '';
    this.successMessage = '';

    const phone = this.customerForm.get('phone')?.value?.trim() || '';
    const fullName = this.customerForm.get('fullName')?.value?.trim() || this.customerForm.get('customerName')?.value?.trim() || '';

    this.onboardingService.sendOtp(this.otpEmail, phone, fullName)
      .pipe(finalize(() => this.isResendingOtp = false))
      .subscribe({
        next: () => {
          this.otpExpired = false;
          this.otpSent = true;
          this.customerForm.get('otp')?.reset();
          this.successMessage = `New OTP sent to WhatsApp. Please check your messages.`;
        },
        error: (err) => {
          this.errorMessage = err?.error?.message || err?.error?.Message || 'Failed to resend OTP. Please try again.';
        }
      });
  }

  cancelForm(resetMessages = true) {
    this.showForm = false;
    this.otpSent = false;
    this.otpEmail = '';
    this.otpExpired = false;
    this.isResendingOtp = false;
    if (resetMessages) {
      this.errorMessage = '';
      this.successMessage = '';
    }
    this.customerForm.reset({
      customer: '',
      customerName: '',
      city: '',
      status: 'Active',
      planId: this.getDefaultPlanId(),
      subscription: '',
      phone: '',
      email: '',
      otp: '',
      password: '',
      confirmPassword: '',
      role: 'Administrator',
      businessType: '',
      storePhone: '',
      storeEmail: '',
      address: '',
      state: '',
      gstin: '',
      branchName: '',
      branchCity: '',
      branchState: '',
      branchPincode: '',
      branchType: 'Main',
      regionalLanguage: 'en',
      invoicePrefix: 'INV',
      invoiceLastNumber: 0
    });
  }

  submitCustomer() {
    if (this.customerForm.invalid) {
      this.customerForm.markAllAsTouched();
      return;
    }

    if (!this.otpSent) {
      this.errorMessage = 'Please verify your email with OTP first.';
      return;
    }

    const formValue = this.customerForm.getRawValue();
    const effectiveDealerId = this.dealerId;
    if (!effectiveDealerId) {
      this.errorMessage = 'Dealer context not found. Please sign in again.';
      return;
    }

    this.isSubmitting = true;
    this.errorMessage = '';
    this.successMessage = '';

    const formData = this.buildOnboardingFormData(formValue);

    this.onboardingService.createUserAndStore(formData).pipe(
      switchMap(res => {
        const assignmentPayload = this.buildAssignmentPayload(res.userId, formValue);
        if (!assignmentPayload) {
          return of(res);
        }
        return this.assignmentService.createAssignment(assignmentPayload).pipe(map(() => res));
      }),
      finalize(() => this.isSubmitting = false)
    ).subscribe({
      next: res => {
        this.successMessage = res?.message || 'Customer onboarded successfully.';
        this.cancelForm(false);
        // Reload from API to get full data (assignmentId, branches, etc.)
        this.loadDealerCustomers();
      },
      error: err => {
        const msg = this.extractErrorMessage(err);
        this.errorMessage = msg;
        // Detect OTP expiry from backend response
        if (msg.toLowerCase().includes('otp') && msg.toLowerCase().includes('expired')) {
          this.otpExpired = true;
        }
      }
    });
  }



  private loadDealerCustomers() {
    const dealerQueryId = this.getDealerIdForQuery();
    if (!dealerQueryId) {
      this.errorMessage = 'Dealer context missing. Please sign in again.';
      return;
    }

    this.isLoadingCustomers = true;
    this.assignmentService.getDealerUsers(dealerQueryId)
      .pipe(takeUntilDestroyed(this.destroyRef), finalize(() => this.isLoadingCustomers = false))
      .subscribe({
        next: users => {
          const mapped = (users ?? []).map(user => this.mapDealerUserToRow(user));
          this.customersRowData = mapped;
          this.applyFilters();
        },
        error: err => {
          this.customersRowData = [];
          this.applyFilters();
          this.errorMessage = this.extractErrorMessage(err);
        }
      });
  }

  private loadExecutives() {
    this.isLoadingExecutives = true;
    this.executiveService.getAll()
      .pipe(takeUntilDestroyed(this.destroyRef), finalize(() => this.isLoadingExecutives = false))
      .subscribe({
        next: execs => this.executives = execs ?? [],
        error: () => {
          this.executives = [];
        }
      });
  }

  private loadReferredCustomers() {
    this.isLoadingReferred = true;
    this.assignmentService.getDealerReferredCustomers()
      .pipe(takeUntilDestroyed(this.destroyRef), finalize(() => this.isLoadingReferred = false))
      .subscribe({
        next: customers => {
          this.referredCustomers = (customers ?? []).map(c => ({ ...c, expanded: false, branches: undefined, loadingBranches: false }));
          this.applyReferralFilter();
        },
        error: () => {
          this.referredCustomers = [];
          this.filteredReferred = [];
        }
      });
  }

  applyReferralFilter(): void {
    let list = this.referredCustomers;
    if (this.referralSearchTerm.trim()) {
      const term = this.referralSearchTerm.trim().toLowerCase();
      list = list.filter(r =>
        (r.fullName || '').toLowerCase().includes(term) ||
        (r.storeName || '').toLowerCase().includes(term) ||
        (r.email || '').toLowerCase().includes(term) ||
        (r.phoneNumber || '').toLowerCase().includes(term) ||
        (r.customerCode || '').toLowerCase().includes(term)
      );
    }
    this.filteredReferred = list;
  }

  onReferralSearchChange(value: string): void {
    this.referralSearchTerm = value;
    this.applyReferralFilter();
  }

  toggleReferralExpand(ref: DealerReferredCustomer & { expanded?: boolean; branches?: CustomerBranch[]; loadingBranches?: boolean }): void {
    if (ref.expanded) {
      ref.expanded = false;
      return;
    }
    ref.expanded = true;
    if (!ref.branches && ref.userId) {
      ref.loadingBranches = true;
      this.assignmentService.getUserBranches(ref.userId)
        .pipe(finalize(() => ref.loadingBranches = false))
        .subscribe({
          next: (branches) => ref.branches = branches,
          error: () => ref.branches = []
        });
    }
  }

  openReferralActivateDialog(ref: DealerReferredCustomer & { expanded?: boolean; branches?: CustomerBranch[]; loadingBranches?: boolean }, branch: CustomerBranch): void {
    this.activatingReferral = ref;
    this.activatingReferralBranch = branch;
    this.referralActivateKeyCode = '';
    this.referralActivateAmount = 0;
    this.referralActivateError = '';
    this.referralAvailableKeys = [];
    this.isLoadingReferralKeys = true;
    this.showReferralActivateDialog = true;

    if (this.dealerId) {
      this.keyManagementService.getAvailableKeys(this.dealerId)
        .pipe(finalize(() => this.isLoadingReferralKeys = false))
        .subscribe({
          next: (keys) => this.referralAvailableKeys = keys,
          error: () => this.referralAvailableKeys = []
        });
    } else {
      this.isLoadingReferralKeys = false;
    }
  }

  cancelReferralActivateDialog(): void {
    this.showReferralActivateDialog = false;
    this.activatingReferral = null;
    this.activatingReferralBranch = null;
    this.referralActivateKeyCode = '';
    this.referralActivatePlanId = null;
    this.referralActivateDeviceId = '';
    this.referralActivateAmount = 0;
    this.referralActivateError = '';
    this.isReferralActivating = false;
    this.referralAvailableKeys = [];
    this.isLoadingReferralKeys = false;
  }

  onReferralKeyChange(keyCode: string): void {
    this.referralActivateKeyCode = keyCode;
    const key = this.referralAvailableKeys.find(k => k.keyCode === keyCode);
    if (key?.planId) {
      this.referralActivatePlanId = key.planId;
    } else {
      this.referralActivatePlanId = null;
    }
  }

  submitReferralActivation(): void {
    if (!this.activatingReferral?.userId || !this.activatingReferralBranch || !this.referralActivateKeyCode) {
      this.referralActivateError = 'Please select a key from the dropdown.';
      return;
    }

    this.isReferralActivating = true;
    this.referralActivateError = '';

    const request: ActivateReferredBranchRequest = {
      userId: this.activatingReferral.userId,
      branchId: this.activatingReferralBranch.branchId,
      keyCode: this.referralActivateKeyCode.trim(),
      amountPaid: this.referralActivateAmount,
      planId: this.referralActivatePlanId ?? undefined,
      deviceId: this.referralActivateDeviceId.trim() || undefined
    };

    this.assignmentService.activateReferredBranch(request)
      .pipe(finalize(() => this.isReferralActivating = false))
      .subscribe({
        next: () => {
          this.successMessage = `Branch '${this.activatingReferralBranch?.branchName}' activated for ${this.activatingReferral?.storeName || this.activatingReferral?.fullName} using key ${this.referralActivateKeyCode}.`;
          const ref = this.activatingReferral;
          this.cancelReferralActivateDialog();
          if (ref) {
            ref.branches = undefined;
            ref.expanded = false;
            this.toggleReferralExpand(ref);
          }
          this.loadReferredCustomers();
          this.loadAvailableKeys();
        },
        error: (err) => {
          this.referralActivateError = err?.error?.message || err?.error?.Message || 'Activation failed. Please try again.';
        }
      });
  }

  private mapDealerUserToRow(user: DealerAssignedUser): DealerCustomerRow {
    const plan = user.planId ? this.getPlanById(user.planId) : undefined;
    const fallbackCode = user.assignmentId
      ? `CUS-${user.assignmentId.toString().padStart(3, '0')}`
      : user.userId;
    const customerCode = user.customerCode ?? fallbackCode ?? 'N/A';
    const displayName = (user.fullName?.trim() || user.email || user.userId || 'Customer').trim();

    // Compute live status based on subscription fields
    let status = user.subscriptionStatus || 'Trial';
    if (status === 'Trial') {
      const trialEnd = new Date(user.trialEndDate);
      if (trialEnd < new Date()) {
        status = 'Expired';
      }
    } else if (status === 'Active' && user.subscriptionEndDate) {
      const subEnd = new Date(user.subscriptionEndDate);
      if (subEnd < new Date()) {
        status = 'Expired';
      }
    }

    return {
      assignmentId: user.assignmentId,
      userId: user.userId,
      customer: displayName,
      storeName: user.storeName || displayName,
      city: '—',
      customerCode,
      executive: user.executiveName || 'Not Assigned',
      executiveId: user.executiveId ?? null,
      status,
      plan: user.planName ?? plan?.name ?? (user.planId ? `Plan ${user.planId}` : 'Not Assigned'),
      planId: plan?.id ?? user.planId ?? 0,
      subscription: this.formatSubscriptionDate(user.createdAt),
      salesMtd: user.salesMtd ?? 0,
      totalSales: user.totalSales ?? 0,
      email: user.email ?? null,
      phone: user.phoneNumber ?? null,
      subscriptionStatus: status,
      trialEndDate: user.trialEndDate,
      subscriptionEndDate: user.subscriptionEndDate ?? null,
      activationKeyCode: user.activationKeyCode ?? null,
      expanded: false,
      branches: undefined,
      loadingBranches: false
    };
  }

  private formatSubscriptionDate(value?: string): string {
    if (!value) {
      return '—';
    }
    const parsed = new Date(value);
    if (Number.isNaN(parsed.getTime())) {
      return value;
    }
    return new Intl.DateTimeFormat('en-IN', { dateStyle: 'medium' }).format(parsed);
  }

  applyFilters(): void {
    let rows = this.customersRowData;

    // Text search across multiple fields
    if (this.searchTerm.trim()) {
      const term = this.searchTerm.trim().toLowerCase();
      rows = rows.filter(r =>
        (r.customer || '').toLowerCase().includes(term) ||
        (r.storeName || '').toLowerCase().includes(term) ||
        (r.customerCode || '').toLowerCase().includes(term) ||
        (r.phone || '').toLowerCase().includes(term) ||
        (r.email || '').toLowerCase().includes(term) ||
        (r.city || '').toLowerCase().includes(term) ||
        (r.executive || '').toLowerCase().includes(term)
      );
    }

    // Status filter
    if (this.filterStatus) {
      rows = rows.filter(r => r.status === this.filterStatus);
    }

    // Plan filter
    if (this.filterPlan) {
      rows = rows.filter(r => r.plan === this.filterPlan);
    }

    // Subscription status filter
    if (this.filterSubscription) {
      rows = rows.filter(r => r.subscriptionStatus === this.filterSubscription);
    }

    this.filteredRows = rows;
  }

  onSearchChange(value: string): void {
    this.searchTerm = value;
    this.applyFilters();
  }

  onFilterStatusChange(value: string): void {
    this.filterStatus = value;
    this.applyFilters();
  }

  onFilterPlanChange(value: string): void {
    this.filterPlan = value;
    this.applyFilters();
  }

  onFilterSubscriptionChange(value: string): void {
    this.filterSubscription = value;
    this.applyFilters();
  }

  get uniqueStatuses(): string[] {
    return [...new Set(this.customersRowData.map(r => r.status).filter(Boolean))];
  }

  get uniquePlans(): string[] {
    return [...new Set(this.customersRowData.map(r => r.plan).filter(Boolean))];
  }

  get uniqueSubscriptions(): string[] {
    return [...new Set(this.customersRowData.map(r => r.subscriptionStatus).filter(Boolean))];
  }

  private getDealerIdForQuery(): number | null {
    if (this.dealerId && this.dealerId > 0) {
      return this.dealerId;
    }
    // Fallback to dealerId=1 so we can still hydrate the grid for demo/testing scenarios.
    return 1;
  }

  private loadPlans(): void {
    this.isLoadingPlans = true;
    this.planService.getAllPlans()
      .pipe(takeUntilDestroyed(this.destroyRef), finalize(() => this.isLoadingPlans = false))
      .subscribe({
        next: (apiPlans) => {
          this.plans = (apiPlans ?? []).map(p => ({
            id: p.id,
            name: p.planName,
            durationDays: p.durationInDays,
            status: p.durationInDays <= 7 ? 'Trial' : 'Active',
            planType: p.planType || 'Online'
          }));
          // Set default planId on form if not yet set
          const currentPlanId = this.customerForm.get('planId')?.value;
          if (!currentPlanId && this.plans.length > 0) {
            this.customerForm.patchValue({ planId: this.plans[0].id });
          }
        },
        error: () => {
          this.plans = [];
        }
      });
  }

  private getDefaultPlanId(): number | null {
    return this.plans.length ? this.plans[0].id : null;
  }

  private getPlanById(planId: any): PlanOption | undefined {
    const numericId = Number(planId);
    if (Number.isNaN(numericId)) {
      return undefined;
    }
    return this.plans.find(plan => plan.id === numericId);
  }

  getSelectedPlanType(planId: number | null): string {
    if (planId == null) return '';
    return this.plans.find(p => p.id === planId)?.planType || '';
  }

  private buildOnboardingFormData(value: any): FormData {
    const formData = new FormData();
    const append = (key: string, val: any) => {
      if (val === undefined || val === null) {
        return;
      }
      formData.append(key, String(val));
    };

    append('FullName', value.customerName || value.customer);
    append('Phone', value.phone);
    append('Email', value.email);
    append('Otp', value.otp);
    append('Password', value.password);
    append('ConfirmPassword', value.confirmPassword);
    append('Role', value.role);
    append('State', value.state);

    append('StoreName', value.customer);
    append('BusinessType', value.businessType);
    append('StorePhone', value.storePhone || value.phone);
    append('StoreEmail', value.storeEmail || value.email);
    append('Address', value.address);
    append('City', value.city);
    append('GSTIN', value.gstin);

    // Auto-fill dealer's referral code
    const dealerInviteCode = this.authService.getInviteCode();
    if (dealerInviteCode) {
      append('ReferralCode', dealerInviteCode);
    }

    append('Branches[0].BranchName', value.branchName || `${value.customer} Branch`);
    append('Branches[0].BranchType', value.branchType || 'Main');
    append('Branches[0].Status', 'Active');
    append('Branches[0].Address', value.address);
    append('Branches[0].City', value.branchCity || value.city);
    append('Branches[0].State', value.branchState);
    append('Branches[0].Pincode', value.branchPincode);
    append('Branches[0].RegionalLanguage', value.regionalLanguage || 'en');
    append('Branches[0].InvoicePrefix', value.invoicePrefix || 'INV');
    append('Branches[0].InvoiceLastNumber', Number(value.invoiceLastNumber ?? 0));

    return formData;
  }

  private buildAssignmentPayload(userId: string, value: any): DealerUserAssignmentPayload | null {
    if (!userId || !this.dealerId) {
      return null;
    }
    const parsedPlanId = Number(value.planId);
    const planId = Number.isNaN(parsedPlanId) ? null : parsedPlanId;
    return { userId, dealerId: this.dealerId, planId };
  }

  private appendCustomerRow(value: any, customerCode?: string) {
    const code = customerCode || `CUS-${(this.customersRowData.length + 1).toString().padStart(3, '0')}`;
    const executiveName = 'Dealer';
    const selectedPlan = this.getPlanById(value.planId);
    const planLabel = selectedPlan?.name || 'Custom Plan';
    const planId = selectedPlan?.id ?? this.getDefaultPlanId() ?? 0;
    const now = new Date();
    const trialEnd = new Date(now.getTime() + 7 * 24 * 60 * 60 * 1000);

    this.customersRowData = [
      {
        customer: value.customer,
        storeName: value.customer,
        city: value.city || '—',
        customerCode: code,
        executive: executiveName,
        status: 'Trial',
        plan: planLabel,
        planId,
        subscription: '',
        salesMtd: 0,
        totalSales: 0,
        subscriptionStatus: 'Trial',
        trialEndDate: trialEnd.toISOString(),
        subscriptionEndDate: null,
        activationKeyCode: null,
        expanded: false,
        branches: undefined,
        loadingBranches: false
      },
      ...this.customersRowData
    ];
    this.applyFilters();
  }

  // ── Toggle expand/collapse for a customer row ──
  toggleExpand(row: DealerCustomerRow) {
    if (row.expanded) {
      row.expanded = false;
      return;
    }
    row.expanded = true;
    if (!row.branches && row.assignmentId) {
      row.loadingBranches = true;
      this.assignmentService.getCustomerBranches(row.assignmentId)
        .pipe(finalize(() => row.loadingBranches = false))
        .subscribe({
          next: (branches) => row.branches = branches,
          error: () => row.branches = []
        });
    }
  }

  // ── Confirmation dialog before activation ──
  openConfirmDialog(customer: DealerCustomerRow, branch: CustomerBranch) {
    this.confirmCustomer = customer;
    this.confirmBranch = branch;
    this.showConfirmDialog = true;
    this.closeMenu();
  }

  cancelConfirmDialog() {
    this.showConfirmDialog = false;
    this.confirmCustomer = null;
    this.confirmBranch = null;
  }

  confirmActivation() {
    if (this.confirmCustomer && this.confirmBranch) {
      this.openBranchActivateDialog(this.confirmCustomer, this.confirmBranch);
    }
    this.showConfirmDialog = false;
    this.confirmCustomer = null;
    this.confirmBranch = null;
  }

  // ── Branch-level activation dialog ──
  openBranchActivateDialog(customer: DealerCustomerRow, branch: CustomerBranch) {
    this.activatingCustomer = customer;
    this.activatingBranch = branch;
    this.activateKeyCode = '';
    this.activateAmount = 0;
    this.activateError = '';
    this.availableKeys = [];
    this.isLoadingKeys = true;
    this.showActivateDialog = true;
    this.closeMenu();

    if (this.dealerId) {
      this.keyManagementService.getAvailableKeys(this.dealerId)
        .pipe(finalize(() => this.isLoadingKeys = false))
        .subscribe({
          next: (keys) => this.availableKeys = keys,
          error: () => this.availableKeys = []
        });
    } else {
      this.isLoadingKeys = false;
    }
  }

  // Activation dialog methods
  openActivateDialog(customer: DealerCustomerRow) {
    this.activatingCustomer = customer;
    this.activatingBranch = null;
    this.activateKeyCode = '';
    this.activateAmount = 0;
    this.activateError = '';
    this.availableKeys = [];
    this.isLoadingKeys = true;
    this.showActivateDialog = true;
    this.closeMenu();

    // Load available keys for dropdown
    if (this.dealerId) {
      this.keyManagementService.getAvailableKeys(this.dealerId)
        .pipe(finalize(() => this.isLoadingKeys = false))
        .subscribe({
          next: (keys) => this.availableKeys = keys,
          error: () => this.availableKeys = []
        });
    } else {
      this.isLoadingKeys = false;
    }
  }

  cancelActivateDialog() {
    this.showActivateDialog = false;
    this.activatingCustomer = null;
    this.activatingBranch = null;
    this.activateKeyCode = '';
    this.activatePlanId = null;
    this.activateDeviceId = '';
    this.activateAmount = 0;
    this.activateError = '';
    this.isActivating = false;
    this.availableKeys = [];
    this.isLoadingKeys = false;
  }

  onActivateKeyChange(keyCode: string): void {
    this.activateKeyCode = keyCode;
    const key = this.availableKeys.find(k => k.keyCode === keyCode);
    if (key?.planId) {
      this.activatePlanId = key.planId;
    } else {
      this.activatePlanId = null;
    }
  }

  submitActivation() {
    if (!this.activatingCustomer?.assignmentId || !this.activateKeyCode) {
      this.activateError = 'Please select a key from the dropdown.';
      return;
    }

    this.isActivating = true;
    this.activateError = '';

    // Branch-level activation
    if (this.activatingBranch) {
      const request: ActivateBranchRequest = {
        branchId: this.activatingBranch.branchId,
        keyCode: this.activateKeyCode.trim(),
        amountPaid: this.activateAmount,
        planId: this.activatePlanId ?? undefined,
        deviceId: this.activateDeviceId.trim() || undefined
      };

      this.assignmentService.activateBranch(this.activatingCustomer.assignmentId, request)
        .pipe(finalize(() => this.isActivating = false))
        .subscribe({
          next: () => {
            this.successMessage = `Branch '${this.activatingBranch?.branchName}' activated for ${this.activatingCustomer?.customer} using key ${this.activateKeyCode}.`;
            // Refresh branches for this customer
            const customer = this.activatingCustomer;
            this.cancelActivateDialog();
            if (customer) {
              customer.branches = undefined;
              customer.expanded = false;
              this.toggleExpand(customer);
            }
            this.loadDealerCustomers();
          },
          error: (err) => {
            this.activateError = err?.error?.message || err?.error?.Message || 'Branch activation failed. Please try again.';
          }
        });
      return;
    }

    // Legacy store-level activation
    const request: ActivateSubscriptionRequest = {
      keyCode: this.activateKeyCode.trim(),
      amountPaid: this.activateAmount
    };

    this.assignmentService.activateSubscription(this.activatingCustomer.assignmentId, request)
      .pipe(finalize(() => this.isActivating = false))
      .subscribe({
        next: () => {
          this.successMessage = `Subscription activated for ${this.activatingCustomer?.customer} using key ${this.activateKeyCode}.`;
          this.cancelActivateDialog();
          this.loadDealerCustomers();
        },
        error: (err) => {
          this.activateError = err?.error?.message || err?.error?.Message || 'Activation failed. Please try again.';
        }
      });
  }

  // ── Load Available Keys for inline dropdowns ──
  private loadAvailableKeys() {
    const dealerQueryId = this.getDealerIdForQuery();
    if (!dealerQueryId) return;

    this.isLoadingKeys = true;
    this.keyManagementService.getAvailableKeys(dealerQueryId)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.isLoadingKeys = false)
      )
      .subscribe({
        next: (keys) => this.availableKeys = keys,
        error: () => this.availableKeys = []
      });
  }

  // ── Inline Key Assignment (auto-activate) ──
  onKeyAssigned(row: DealerCustomerRow, keyCode: string) {
    if (!row.assignmentId) {
      this.errorMessage = 'Cannot activate: invalid customer data.';
      return;
    }

    const request: ActivateSubscriptionRequest = {
      keyCode: keyCode.trim(),
      amountPaid: 0
    };

    this.assignmentService.activateSubscription(row.assignmentId, request)
      .subscribe({
        next: () => {
          this.successMessage = `Subscription activated for ${row.customer} using key ${keyCode}.`;
          // Remove the used key from the available pool
          this.availableKeys = this.availableKeys.filter(k => k.keyCode !== keyCode);
          // Reload to reflect updated status
          this.loadDealerCustomers();
        },
        error: (err) => {
          this.errorMessage = err?.error?.message || err?.error?.Message || 'Activation failed. Please try again.';
          this.loadDealerCustomers();
        }
      });
  }

  private extractErrorMessage(error: any): string {
    return error?.error?.message || error?.error?.Message || 'Failed to onboard customer. Please try again.';
  }

  // ── Inline Executive Dropdown ──
  onExecutiveChanged(row: DealerCustomerRow, newExecId: number | null) {
    if (!row.assignmentId || !row.userId) {
      this.errorMessage = 'Cannot update executive: invalid customer data.';
      return;
    }

    const payload: DealerUserAssignmentPayload = {
      userId: row.userId,
      dealerId: this.dealerId,
      executiveId: newExecId,
      planId: row.planId || null
    };

    this.assignmentService.updateAssignment(row.assignmentId, payload)
      .subscribe({
        next: () => {
          const execName = newExecId
            ? this.executives.find(e => e.id === newExecId)?.name ?? 'Executive'
            : 'Not Assigned';
          // Update local row data without full reload
          row.executiveId = newExecId;
          row.executive = execName;
          this.successMessage = `Executive updated to "${execName}" for ${row.customer}.`;
        },
        error: (err) => {
          this.errorMessage = err?.error?.message || err?.error?.Message || 'Failed to assign executive.';
          // Reload to revert the dropdown
          this.loadDealerCustomers();
        }
      });
  }

  exportCustomers(): void {
    const dealerQueryId = this.getDealerIdForQuery();
    if (!dealerQueryId) return;

    this.assignmentService.exportCustomers(dealerQueryId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (blob) => {
          const url = globalThis.URL.createObjectURL(blob);
          const a = document.createElement('a');
          a.href = url;
          a.download = 'dealer_customers.xlsx';
          a.click();
          globalThis.URL.revokeObjectURL(url);
        },
        error: () => {
          this.errorMessage = 'Failed to export customers.';
        }
      });
  }
}
