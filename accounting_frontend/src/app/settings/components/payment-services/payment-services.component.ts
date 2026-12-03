import { Component, OnInit, OnDestroy } from '@angular/core';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import {
  PaymentServicesService,
  BranchPaymentSettingsDto,
  PosTerminalDto,
  UpiAccountDto,
  BranchPaymentServiceInfo,
  UpdatePaymentServicesDto
} from '../../services/payment-services.service';
import { ToastService } from '../../../shared/services/toast.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';

@Component({
  selector: 'app-payment-services',
  standalone: false,
  templateUrl: './payment-services.component.html',
  styleUrls: ['./payment-services.component.scss']
})
export class PaymentServicesComponent implements OnInit, OnDestroy {
  private destroy$ = new Subject<void>();

  branches: BranchPaymentSettingsDto[] = [];
  branchPaymentServices: BranchPaymentServiceInfo[] = [];
  loading = false;
  selectedBranchIndex = 0;
  activeTab: 'methods' | 'setup' = 'methods';
  savingPaymentMethods = false;

  // Modal states
  showAddPosModal = false;
  showAddUpiModal = false;
  newPosTerminalName = '';
  newUpiId = '';
  newUpiAccountName = '';
  isSubmitting = false;

  // Payment method settings per branch
  paymentMethodSettings: { [branchId: number]: UpdatePaymentServicesDto } = {};

  constructor(private service: PaymentServicesService, private toast: ToastService) {}

  ngOnInit(): void {
    this.loadSettings();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadSettings(): void {
    this.loading = true;
    
    // Load branch payment settings (POS, UPI)
    this.service.getAll().pipe(takeUntil(this.destroy$)).subscribe({
      next: (data) => {
        this.branches = data;
        this.loadPaymentMethodSettings();
      },
      error: (err) => {
        this.loading = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to load payment settings.'));
      }
    });
  }

  loadPaymentMethodSettings(): void {
    this.service.getAllBranchesPaymentServices().pipe(takeUntil(this.destroy$)).subscribe({
      next: (response) => {
        this.branchPaymentServices = response.branches;
        // Initialize payment method settings for each branch
        response.branches.forEach(branch => {
          this.paymentMethodSettings[branch.branchId] = {
            cash: branch.settings.cash,
            card: branch.settings.card,
            upi: branch.settings.upi,
            credit: branch.settings.credit,
            split: branch.settings.split
          };
        });
        this.loading = false;
      },
      error: (err) => {
        this.loading = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to load payment method settings.'));
      }
    });
  }

  get currentPaymentSettings(): UpdatePaymentServicesDto {
    const branchId = this.selectedBranch?.branchId;
    if (branchId && this.paymentMethodSettings[branchId]) {
      return this.paymentMethodSettings[branchId];
    }
    return { cash: true, card: false, upi: false, credit: true, split: true };
  }

  get selectedBranch(): BranchPaymentSettingsDto | null {
    return this.branches[this.selectedBranchIndex] ?? null;
  }

  selectBranch(index: number): void {
    this.selectedBranchIndex = index;
  }

  setTab(tab: 'methods' | 'setup'): void {
    this.activeTab = tab;
  }

  // Payment Methods tab toggles
  togglePaymentMethod(method: 'cash' | 'card' | 'upi' | 'credit' | 'split'): void {
    const branchId = this.selectedBranch?.branchId;
    if (!branchId) return;
    
    if (!this.paymentMethodSettings[branchId]) {
      this.paymentMethodSettings[branchId] = { cash: true, card: false, upi: false, credit: true, split: true };
    }
    
    this.paymentMethodSettings[branchId][method] = !this.paymentMethodSettings[branchId][method];
    this.savePaymentMethodSettings();
  }

  savePaymentMethodSettings(): void {
    const branchId = this.selectedBranch?.branchId;
    if (!branchId || this.savingPaymentMethods) return;
    
    this.savingPaymentMethods = true;
    const settings = this.paymentMethodSettings[branchId];
    
    this.service.updatePaymentServices(settings, branchId).pipe(takeUntil(this.destroy$)).subscribe({
      next: () => {
        this.savingPaymentMethods = false;
      },
      error: (err) => {
        this.savingPaymentMethods = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to save payment method settings.'));
      }
    });
  }

  // POS Terminal methods
  openAddPosModal(): void {
    this.newPosTerminalName = '';
    this.showAddPosModal = true;
  }

  closeAddPosModal(): void {
    this.showAddPosModal = false;
    this.newPosTerminalName = '';
  }

  addPosTerminal(): void {
    if (!this.selectedBranch || !this.newPosTerminalName.trim() || this.isSubmitting) return;
    
    this.isSubmitting = true;
    this.service.addPosTerminal({
      branchId: this.selectedBranch.branchId,
      terminalName: this.newPosTerminalName.trim()
    }).pipe(takeUntil(this.destroy$)).subscribe({
      next: () => {
        this.isSubmitting = false;
        this.closeAddPosModal();
        this.loadSettings();
      },
      error: (err) => {
        this.isSubmitting = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to add POS terminal.'));
      }
    });
  }

  setDefaultPosTerminal(terminal: PosTerminalDto): void {
    if (!this.selectedBranch || terminal.isDefault) return;
    
    this.service.setDefaultPosTerminal({
      branchId: this.selectedBranch.branchId,
      posTerminalId: terminal.id
    }).pipe(takeUntil(this.destroy$)).subscribe({
      next: () => this.loadSettings(),
      error: (err) => this.toast.error(getApiErrorMessage(err, 'Failed to set default POS terminal.'))
    });
  }

  deletePosTerminal(terminal: PosTerminalDto): void {
    if (!confirm(`Are you sure you want to delete "${terminal.terminalName}"?`)) return;
    
    this.service.deletePosTerminal(terminal.id).pipe(takeUntil(this.destroy$)).subscribe({
      next: () => this.loadSettings(),
      error: (err) => this.toast.error(getApiErrorMessage(err, 'Failed to delete POS terminal.'))
    });
  }

  // UPI Account methods
  openAddUpiModal(): void {
    this.newUpiId = '';
    this.newUpiAccountName = '';
    this.showAddUpiModal = true;
  }

  closeAddUpiModal(): void {
    this.showAddUpiModal = false;
    this.newUpiId = '';
    this.newUpiAccountName = '';
  }

  addUpiAccount(): void {
    if (!this.selectedBranch || !this.newUpiId.trim() || this.isSubmitting) return;
    
    this.isSubmitting = true;
    this.service.addUpiAccount({
      branchId: this.selectedBranch.branchId,
      upiId: this.newUpiId.trim(),
      accountName: this.newUpiAccountName.trim() || undefined
    }).pipe(takeUntil(this.destroy$)).subscribe({
      next: () => {
        this.isSubmitting = false;
        this.closeAddUpiModal();
        this.loadSettings();
      },
      error: (err) => {
        this.isSubmitting = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to add UPI account.'));
      }
    });
  }

  setDefaultUpiAccount(account: UpiAccountDto): void {
    if (!this.selectedBranch || account.isDefault) return;
    
    this.service.setDefaultUpiAccount({
      branchId: this.selectedBranch.branchId,
      upiAccountId: account.id
    }).pipe(takeUntil(this.destroy$)).subscribe({
      next: () => this.loadSettings(),
      error: (err) => this.toast.error(getApiErrorMessage(err, 'Failed to set default UPI account.'))
    });
  }

  deleteUpiAccount(account: UpiAccountDto): void {
    if (!confirm(`Are you sure you want to delete "${account.upiId}"?`)) return;
    
    this.service.deleteUpiAccount(account.id).pipe(takeUntil(this.destroy$)).subscribe({
      next: () => this.loadSettings(),
      error: (err) => this.toast.error(getApiErrorMessage(err, 'Failed to delete UPI account.'))
    });
  }

  // Get default terminal for display
  getDefaultPosTerminal(): PosTerminalDto | null {
    return this.selectedBranch?.posTerminals.find(t => t.isDefault) ?? null;
  }

  // Get default UPI for display
  getDefaultUpiAccount(): UpiAccountDto | null {
    return this.selectedBranch?.upiAccounts.find(u => u.isDefault) ?? null;
  }
}
