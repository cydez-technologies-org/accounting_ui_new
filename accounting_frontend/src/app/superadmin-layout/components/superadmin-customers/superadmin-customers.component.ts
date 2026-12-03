import { Component, OnInit } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import { PlanService } from '../../../distributor/services/plan.service';

export interface SuperAdminCustomer {
  assignmentId?: number;
  dealerId?: number;
  dealerName?: string;
  dealerCode?: string;
  distributorName?: string;
  executiveId?: number;
  executiveName?: string;
  userId: string;
  customerCode?: string;
  fullName?: string;
  email?: string;
  phoneNumber?: string;
  storeName?: string;
  planId?: number;
  planName?: string;
  totalCost?: number;
  paymentMode?: string;
  subscriptionStatus?: string;
  trialStartDate?: string;
  trialEndDate?: string;
  activatedAt?: string;
  subscriptionEndDate?: string;
  activationKeyCode?: string;
  createdAt: string;
  inviteCode?: string;
  referredByUserId?: string;
  referredByName?: string;
  referredByInviteCode?: string;
  referralType?: string;
  source?: string;
  isActive?: boolean;
}

@Component({
  selector: 'app-superadmin-customers',
  standalone: false,
  templateUrl: './superadmin-customers.component.html',
  styleUrls: ['./superadmin-customers.component.scss']
})
export class SuperadminCustomersComponent implements OnInit {
  customers: SuperAdminCustomer[] = [];
  filteredCustomers: SuperAdminCustomer[] = [];

  searchTerm = '';
  filterSource = '';
  filterStatus = '';
  dateFrom = '';
  dateTo = '';

  loading = false;
  errorMessage = '';
  filteringToday = false;

  private readonly apiUrl = `${API_BASE_URL}/DealerUserAssignment/superadmin-customers`;

  constructor(private http: HttpClient, private planService: PlanService) {}

  ngOnInit(): void {
    this.loadCustomers();
    this.loadPlans();
  }

  private getHeaders(): HttpHeaders {
    const token = localStorage.getItem('billing.auth.token') ||
                  sessionStorage.getItem('billing.auth.token') ||
                  localStorage.getItem('token');
    let headers = new HttpHeaders({ 'Content-Type': 'application/json' });
    if (token && token !== 'null' && token !== 'undefined' && token.trim() !== '') {
      headers = headers.set('Authorization', `Bearer ${token}`);
    }
    return headers;
  }

  loadCustomers(): void {
    this.loading = true;
    this.errorMessage = '';
    this.http.get<SuperAdminCustomer[]>(this.apiUrl, { headers: this.getHeaders() }).subscribe({
      next: (data) => {
        this.customers = data.map(c => ({
          ...c,
          source: c.source === 'Dealer Assignment' ? 'Dealer Referral' : c.source
        }));
        this.applyFilters();
        this.loading = false;
      },
      error: (err) => {
        console.error('Error loading customers:', err);
        this.errorMessage = 'Failed to load customers. Please try again.';
        this.loading = false;
      }
    });
  }

  loadPlans(): void {
    this.isLoadingPlans = true;
    this.planService.getAllPlans().subscribe({
      next: (apiPlans) => {
        this.plans = (apiPlans ?? []).map(p => ({
          id: p.id,
          name: p.planName,
          planType: p.planType || 'Online',
          durationDays: p.durationInDays
        }));
        this.isLoadingPlans = false;
      },
      error: () => {
        this.plans = [];
        this.isLoadingPlans = false;
      }
    });
  }

  getActivatePlanType(): string {
    if (this.activatePlanId == null) return '';
    return this.plans.find(p => p.id === this.activatePlanId)?.planType || '';
  }

  applyFilters(): void {
    this.filteredCustomers = this.customers.filter(c => {
      const q = this.searchTerm.toLowerCase();
      const matchesSearch = !this.searchTerm ||
        c.fullName?.toLowerCase().includes(q) ||
        c.email?.toLowerCase().includes(q) ||
        c.phoneNumber?.includes(this.searchTerm) ||
        c.storeName?.toLowerCase().includes(q) ||
        c.customerCode?.toLowerCase().includes(q) ||
        c.dealerName?.toLowerCase().includes(q) ||
        c.referredByName?.toLowerCase().includes(q);

      const matchesSource = !this.filterSource || c.source === this.filterSource;

      const status = c.subscriptionStatus?.toLowerCase() || '';
      const matchesStatus = !this.filterStatus ||
        status === this.filterStatus.toLowerCase() ||
        (!c.subscriptionStatus && this.filterStatus === 'Unassigned');

      let matchesDate = true;
      if (this.dateFrom || this.dateTo) {
        const created = c.createdAt ? new Date(c.createdAt) : null;
        if (!created) {
          matchesDate = false;
        } else {
          if (this.dateFrom) {
            const from = new Date(this.dateFrom);
            from.setHours(0, 0, 0, 0);
            if (created < from) matchesDate = false;
          }
          if (this.dateTo) {
            const to = new Date(this.dateTo);
            to.setHours(23, 59, 59, 999);
            if (created > to) matchesDate = false;
          }
        }
      }

      return matchesSearch && matchesSource && matchesStatus && matchesDate;
    });
  }

  onSearch(): void {
    this.applyFilters();
  }

  get todayCount(): number {
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    return this.customers.filter(c => {
      if (!c.createdAt) return false;
      const d = new Date(c.createdAt);
      return d >= today;
    }).length;
  }

  filterToday(): void {
    const today = new Date();
    const yyyy = today.getFullYear();
    const mm = String(today.getMonth() + 1).padStart(2, '0');
    const dd = String(today.getDate()).padStart(2, '0');
    const dateStr = `${yyyy}-${mm}-${dd}`;
    this.filterSource = '';
    this.filterStatus = '';
    this.searchTerm = '';
    this.dateFrom = dateStr;
    this.dateTo = dateStr;
    this.filteringToday = true;
    this.applyFilters();
  }

  clearFilters(): void {
    this.searchTerm = '';
    this.filterSource = '';
    this.filterStatus = '';
    this.dateFrom = '';
    this.dateTo = '';
    this.filteringToday = false;
    this.applyFilters();
  }

  clearDates(): void {
    this.dateFrom = '';
    this.dateTo = '';
    this.applyFilters();
  }

  // Dealer assignment
  dealers: { id: number; dealerCompanyName: string; dealerId: string; distributorName?: string }[] = [];
  assigningUserId: string | null = null;
  selectedDealerId: number | null = null;
  assignLoading = false;
  assignSuccess = false;
  assignError = '';

  loadDealers(): void {
    this.http.get<any[]>(`${API_BASE_URL}/Dealer`, { headers: this.getHeaders() }).subscribe({
      next: (data) => { this.dealers = data; },
      error: () => {}
    });
  }

  openAssignDealer(userId: string): void {
    this.assigningUserId = userId;
    this.selectedDealerId = null;
    this.assignSuccess = false;
    this.assignError = '';
    if (this.dealers.length === 0) this.loadDealers();
  }

  cancelAssign(): void {
    this.assigningUserId = null;
    this.selectedDealerId = null;
    this.assignError = '';
  }

  confirmAssignDealer(): void {
    if (!this.assigningUserId || !this.selectedDealerId) return;
    this.assignLoading = true;
    this.assignError = '';
    this.http.post(`${API_BASE_URL}/DealerUserAssignment/assign-dealer`,
      { userId: this.assigningUserId, dealerId: this.selectedDealerId },
      { headers: this.getHeaders() }
    ).subscribe({
      next: (res: any) => {
        this.assignLoading = false;
        this.assignSuccess = true;
        // Update the customer row locally
        const customer = this.customers.find(c => c.userId === this.assigningUserId);
        if (customer) {
          customer.dealerId = this.selectedDealerId!;
          customer.dealerName = res.dealerName;
          customer.source = 'Dealer Referral';
        }
        this.applyFilters();
        setTimeout(() => { this.cancelAssign(); }, 1200);
      },
      error: (err) => {
        this.assignLoading = false;
        this.assignError = err?.error?.message || 'Failed to assign dealer.';
      }
    });
  }

  get totalCount(): number { return this.customers.length; }
  get directCount(): number { return this.customers.filter(c => c.source === 'Direct Registration').length; }
  get dealerReferralCount(): number { return this.customers.filter(c => c.source === 'Dealer Referral').length; }
  get customerReferralCount(): number { return this.customers.filter(c => c.source === 'Customer Referral').length; }

  // ── SuperAdmin Activate ──────────────────────────────────────────
  // ── Expandable Branch Rows ────────────────────────────────────────
  expandedCustomerIds = new Set<string>();
  expandedBranches = new Map<string, any[]>();
  expandedBranchesLoading = new Set<string>();

  toggleExpand(userId: string): void {
    if (this.expandedCustomerIds.has(userId)) {
      this.expandedCustomerIds.delete(userId);
      return;
    }
    this.expandedCustomerIds.add(userId);
    if (this.expandedBranches.has(userId)) return;
    this.expandedBranchesLoading.add(userId);
    this.http.get<any[]>(
      `${API_BASE_URL}/DealerUserAssignment/user-branches/${userId}`,
      { headers: this.getHeaders() }
    ).subscribe({
      next: (branches) => {
        this.expandedBranches.set(userId, branches);
        this.expandedBranchesLoading.delete(userId);
      },
      error: () => {
        this.expandedBranches.set(userId, []);
        this.expandedBranchesLoading.delete(userId);
      }
    });
  }

  getBranchStatusClass(status: string): string {
    switch (status?.toLowerCase()) {
      case 'active': return 'status-active';
      case 'trial': return 'status-trial';
      case 'expired': return 'status-expired';
      default: return 'status-unassigned';
    }
  }

  getAggregateStatus(userId: string, fallback: string): string {
    const branches = this.expandedBranches.get(userId);
    if (!branches || branches.length === 0) return fallback || 'Unassigned';
    const statuses = branches.map((b: any) => (b.subscriptionStatus || '').toLowerCase());
    if (statuses.every(s => s === 'active')) return 'Active';
    if (statuses.every(s => s === 'expired' || s === 'inactive')) return 'Expired';
    if (statuses.every(s => s === 'trial')) return 'Trial';
    // Priority: if any active exists, show Active as primary
    if (statuses.some(s => s === 'active')) return 'Active';
    if (statuses.some(s => s === 'trial')) return 'Trial';
    return 'Expired';
  }

  getExpiredBranchCount(userId: string): number {
    const branches = this.expandedBranches.get(userId);
    if (!branches) return 0;
    return branches.filter((b: any) =>
      (b.subscriptionStatus || '').toLowerCase() === 'expired' ||
      (b.subscriptionStatus || '').toLowerCase() === 'inactive'
    ).length;
  }

  getAggregateStatusClass(userId: string, fallback: string): string {
    return this.getStatusClass(this.getAggregateStatus(userId, fallback));
  }

  hasMixedStatus(userId: string): boolean {
    if (!this.expandedBranches.has(userId)) return false;
    const expired = this.getExpiredBranchCount(userId);
    const branches = this.expandedBranches.get(userId) || [];
    return expired > 0 && expired < branches.length;
  }

  activateUserId: string | null = null;
  activateDays = 365;
  activateLoading = false;
  activateError = '';
  activateBranches: { id: number; branchName: string }[] = [];
  activateBranchId: number | null = null;
  activateBranchesLoading = false;
  activatePlanId: number | null = null;
  activateDeviceId = '';

  plans: { id: number; name: string; planType: string; durationDays: number }[] = [];
  isLoadingPlans = false;

  openActivate(userId: string, prefillBranchId?: number): void {
    this.activateUserId = userId;
    this.activateDays = 365;
    this.activatePlanId = null;
    this.activateDeviceId = '';
    this.activateError = '';
    this.activateLoading = false;
    const cached = this.expandedBranches.get(userId);
    if (cached) {
      this.activateBranches = cached.map((b: any) => ({ id: b.branchId, branchName: b.branchName }));
      this.activateBranchId = prefillBranchId ?? (this.activateBranches.length > 0 ? this.activateBranches[0].id : null);
      this.activateBranchesLoading = false;
    } else {
      this.activateBranches = [];
      this.activateBranchId = null;
      this.activateBranchesLoading = true;
      this.http.get<{ branchId: number; branchName: string }[]>(
        `${API_BASE_URL}/DealerUserAssignment/user-branches/${userId}`,
        { headers: this.getHeaders() }
      ).subscribe({
        next: (branches) => {
          this.activateBranches = branches.map(b => ({ id: b.branchId, branchName: b.branchName }));
          this.activateBranchId = prefillBranchId ?? (this.activateBranches.length > 0 ? this.activateBranches[0].id : null);
          this.activateBranchesLoading = false;
        },
        error: (err) => {
          this.activateError = 'Could not load branches: ' + (err?.status || err?.message || 'unknown error');
          this.activateBranchesLoading = false;
        }
      });
    }
  }

  cancelActivate(): void {
    this.activateUserId = null;
    this.activateError = '';
    this.activateBranches = [];
    this.activateBranchId = null;
    this.activatePlanId = null;
    this.activateDeviceId = '';
  }

  confirmActivate(): void {
    if (!this.activateUserId) return;
    this.activateLoading = true;
    this.activateError = '';
    const body: any = { userId: this.activateUserId, days: this.activateDays };
    if (this.activateBranchId != null) body.branchId = this.activateBranchId;
    if (this.activatePlanId != null) body.planId = this.activatePlanId;
    if (this.activateDeviceId.trim()) body.deviceId = this.activateDeviceId.trim();
    this.http.post<any>(`${API_BASE_URL}/DealerUserAssignment/superadmin-activate`,
      body,
      { headers: this.getHeaders() }
    ).subscribe({
      next: (res) => {
        this.activateLoading = false;
        const c = this.customers.find(x => x.userId === this.activateUserId);
        if (c) {
          c.subscriptionStatus = 'Active';
          c.subscriptionEndDate = res.endDate;
        }
        this.applyFilters();
        this.cancelActivate();
      },
      error: (err) => {
        this.activateLoading = false;
        this.activateError = err?.error?.message || 'Activation failed.';
      }
    });
  }

  // ── SuperAdmin Extend (edit expiry) ─────────────────────────────
  extendUserId: string | null = null;
  extendDays = 365;
  extendMode: 'add' | 'subtract' = 'add';
  extendLoading = false;
  extendError = '';
  extendBranches: { id: number; branchName: string }[] = [];
  extendBranchId: number | null = null;
  extendBranchesLoading = false;

  openExtend(userId: string, currentEndDate: string | undefined, prefillBranchId?: number): void {
    this.extendUserId = userId;
    this.extendError = '';
    this.extendLoading = false;
    this.extendDays = 365;
    this.extendMode = 'add';
    const cached = this.expandedBranches.get(userId);
    if (cached) {
      this.extendBranches = cached.map((b: any) => ({ id: b.branchId, branchName: b.branchName }));
      this.extendBranchId = prefillBranchId ?? (this.extendBranches.length > 0 ? this.extendBranches[0].id : null);
      this.extendBranchesLoading = false;
    } else {
      this.extendBranches = [];
      this.extendBranchId = null;
      this.extendBranchesLoading = true;
      this.http.get<{ branchId: number; branchName: string }[]>(
        `${API_BASE_URL}/DealerUserAssignment/user-branches/${userId}`,
        { headers: this.getHeaders() }
      ).subscribe({
        next: (branches) => {
          this.extendBranches = branches.map(b => ({ id: b.branchId, branchName: b.branchName }));
          this.extendBranchId = prefillBranchId ?? (this.extendBranches.length > 0 ? this.extendBranches[0].id : null);
          this.extendBranchesLoading = false;
        },
        error: (err) => {
          this.extendError = 'Could not load branches: ' + (err?.status || err?.message || 'unknown error');
          this.extendBranchesLoading = false;
        }
      });
    }
  }

  cancelExtend(): void {
    this.extendUserId = null;
    this.extendError = '';
    this.extendBranches = [];
    this.extendBranchId = null;
  }

  confirmExtend(): void {
    if (!this.extendUserId) return;
    if (!this.extendDays || this.extendDays <= 0) {
      this.extendError = 'Please enter at least 1 day.';
      return;
    }
    const signedDays = this.extendMode === 'subtract' ? -this.extendDays : this.extendDays;
    this.extendLoading = true;
    this.extendError = '';
    const body: any = { userId: this.extendUserId, days: signedDays };
    if (this.extendBranchId != null) body.branchId = this.extendBranchId;
    this.http.post<any>(`${API_BASE_URL}/DealerUserAssignment/superadmin-extend`,
      body,
      { headers: this.getHeaders() }
    ).subscribe({
      next: (res) => {
        this.extendLoading = false;
        const c = this.customers.find(x => x.userId === this.extendUserId);
        if (c) {
          c.subscriptionStatus = res.status ?? 'Active';
          c.subscriptionEndDate = res.endDate;
        }
        this.applyFilters();
        this.cancelExtend();
      },
      error: (err) => {
        this.extendLoading = false;
        this.extendError = err?.error?.message || 'Failed to extend.';
      }
    });
  }

  // ── Toggle Customer Active/Inactive ─────────────────────────────
  toggleTarget: SuperAdminCustomer | null = null;
  toggleLoading = false;
  toggleError = '';

  openToggleStatus(customer: SuperAdminCustomer): void {
    this.toggleTarget = customer;
    this.toggleError = '';
    this.toggleLoading = false;
  }

  cancelToggle(): void {
    this.toggleTarget = null;
    this.toggleError = '';
  }

  confirmToggle(): void {
    if (!this.toggleTarget) return;
    this.toggleLoading = true;
    this.toggleError = '';
    this.http.patch<any>(
      `${API_BASE_URL}/DealerUserAssignment/toggle-customer-status/${this.toggleTarget.userId}`,
      {},
      { headers: this.getHeaders() }
    ).subscribe({
      next: (res) => {
        this.toggleLoading = false;
        const c = this.customers.find(x => x.userId === this.toggleTarget!.userId);
        if (c) c.isActive = res.isActive;
        this.applyFilters();
        this.cancelToggle();
      },
      error: (err) => {
        this.toggleLoading = false;
        this.toggleError = err?.error?.message || 'Failed to update status.';
      }
    });
  }

  getStatusClass(status: string): string {
    switch (status?.toLowerCase()) {
      case 'active': return 'status-active';
      case 'trial': return 'status-trial';
      case 'expired': return 'status-expired';
      default: return 'status-unassigned';
    }
  }

  getSourceClass(source: string | undefined): string {
    switch (source) {
      case 'Direct Registration': return 'source-direct';
      case 'Dealer Referral': return 'source-dealer-ref';
      case 'Customer Referral': return 'source-customer-ref';
      default: return '';
    }
  }

  getSourceIcon(source: string | undefined): string {
    switch (source) {
      case 'Direct Registration': return 'fas fa-user-plus';
      case 'Dealer Referral': return 'fas fa-handshake';
      case 'Customer Referral': return 'fas fa-users';
      default: return 'fas fa-user';
    }
  }

  getDaysRemaining(endDate: string | undefined): string {
    if (!endDate) return '—';
    const end = new Date(endDate);
    const now = new Date();
    const diff = Math.ceil((end.getTime() - now.getTime()) / (1000 * 60 * 60 * 24));
    if (diff < 0) return 'Expired';
    if (diff === 0) return 'Today';
    return `${diff}d`;
  }

  getExpiresClass(endDate: string | undefined): string {
    if (!endDate) return '';
    const end = new Date(endDate);
    const diff = Math.ceil((end.getTime() - new Date().getTime()) / (1000 * 60 * 60 * 24));
    if (diff < 0) return 'expires-expired';
    if (diff <= 7) return 'expires-soon';
    return 'expires-ok';
  }

  private avatarColors = [
    '#6366f1', '#8b5cf6', '#a855f7', '#d946ef',
    '#ec4899', '#f43f5e', '#f97316', '#eab308',
    '#22c55e', '#14b8a6', '#06b6d4', '#3b82f6'
  ];

  getAvatarColor(index: number): string {
    return this.avatarColors[index % this.avatarColors.length];
  }

  exportCsv(): void {
    if (this.filteredCustomers.length === 0) return;
    const headers = ['Customer Code', 'Name', 'Email', 'Phone', 'Store', 'Source', 'Dealer', 'Referred By', 'Referral Type', 'Status', 'Plan', 'Created'];
    const rows = this.filteredCustomers.map(c => [
      c.customerCode || '',
      c.fullName || '',
      c.email || '',
      c.phoneNumber || '',
      c.storeName || '',
      c.source || '',
      c.dealerName || '',
      c.referredByName || '',
      c.referralType || '',
      c.subscriptionStatus || 'Unassigned',
      c.planName || '',
      c.createdAt ? new Date(c.createdAt).toLocaleDateString() : ''
    ]);
    const csv = [headers, ...rows].map(r => r.map(v => `"${String(v).replace(/"/g, '""')}"`).join(',')).join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = `all-customers-${new Date().toISOString().split('T')[0]}.csv`;
    a.style.display = 'none';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
  }
}
