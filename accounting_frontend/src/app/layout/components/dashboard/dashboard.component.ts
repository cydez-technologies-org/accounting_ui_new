import { Component, OnInit, OnDestroy, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Subject, interval, of } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { DashboardService } from '../../services/dashboard.service';
import { PosService } from '../../../services/pos.service';
import { Router } from '@angular/router';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import { ModuleService } from '../../../shared/services/module.service';
import { PaymentServicesService } from '../../../settings/services/payment-services.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';
import { GeneralSettingsService, GeneralSettingsDto } from '../../../settings/services/general-settings.service';

interface DashboardStats {
  todaysSales: number;
  yesterdaysSales: number;
  totalOrders: number;
  totalInvoices: number;
  availableStockItems: number;
  heldCartCount: number;
  recentTransactions: any[];
  topSellingItems: any[];
}

@Component({
  selector: 'app-dashboard',
  standalone: false,
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss'
})
export class DashboardComponent implements OnInit, OnDestroy {
  private readonly dashboardService = inject(DashboardService);
  private readonly posService = inject(PosService);
  private readonly router = inject(Router);
  private readonly http = inject(HttpClient);
  private readonly moduleService = inject(ModuleService);
  private readonly paymentServicesService = inject(PaymentServicesService);
  private readonly toast = inject(ToastService);
  private readonly generalSettingsService = inject(GeneralSettingsService);

  private readonly destroy$ = new Subject<void>();
  private readonly POLL_INTERVAL_MS = 30_000;

  get isKotModule(): boolean {
    return this.moduleService.isKotModule();
  }

  Math = Math;

  stats: DashboardStats = {
    todaysSales: 0,
    yesterdaysSales: 0,
    totalOrders: 0,
    totalInvoices: 0,
    availableStockItems: 0,
    heldCartCount: 0,
    recentTransactions: [],
    topSellingItems: []
  };

  loading = true;

  // General Settings
  generalSettings: GeneralSettingsDto[] = [];
  showCashFields = false;

  // KOTs
  runningKots: any[] = [];
  runningKotsLoading = false;
  generatingBillKotId: number | null = null;
  kotFromDate: string = new Date().toLocaleDateString('en-CA');
  kotToDate: string = new Date().toLocaleDateString('en-CA');

  get today(): string {
    return new Date().toLocaleDateString('en-CA');
  }

  generatedBills: any[] = [];
  billsLoading = false;
  expandedBillId: number | null = null;

  // Branch selection
  branches: any[] = [];
  selectedBranchId: number | null = null;

  // Inline settle
  readonly paymentMethods = ['Cash', 'Credit', 'Split'];
  settlingBillId: number | null = null;
  settleError: string = '';

  // Cancel item modal
  cancelItemModal: {
    billIndex: number;
    itemIndex: number;
    kotItemId: number;
    itemName: string;
    quantity: number;
    cancelQuantity: number;
    reason: string;
  } | null = null;
  cancelItemSubmitting = false;
  readonly cancelReasons = [
    'Food quality issue',
    'Wrong item',
    'Customer cancelled',
    'Item not available',
    'Other'
  ];

  // Takeaway bills
  takeawayBills: any[] = [];
  takeawayLoading = false;
  deliveringKotId: number | null = null;

  // Delivery bills
  deliveryBills: any[] = [];
  deliveryLoading = false;
  updatingDeliveryId: number | null = null;

  // Confirmation modal
  confirmModal: { title: string; message: string; action: () => void } | null = null;

  // Split payment modal
  splitBill: any = null;
  showSplitModal = false;
  splitEntries: { method: string; amount: number | null }[] = [];
  enabledMethods: string[] = [];
  splitError = '';

  // Income / Expense
  todayIncome = 0;
  todayExpense = 0;
  incomePercent = 0;
  expensePercent = 0;
  incomeUptrend = true;
  expenseUptrend = false;

  // KOT Invoices
  kotInvoiceCount = 0;
  kotInvoiceTotal = 0;

  // Top Selling Items
  topSellingPeriod: 'today' | 'yesterday' | 'lastweek' = 'today';
  topSellingItems: any[] = [];
  topSellingLoading = false;

  ngOnInit(): void {
    this.loadBranchThenHeldCount();
    this.loadBranches();
    this.loadGeneralSettings();

    // Auto-refresh every 30 seconds
    interval(this.POLL_INTERVAL_MS)
      .pipe(takeUntil(this.destroy$))
      .subscribe(() => {
        this.loadRunningKots();
        if (!this.expandedBillId) {
          this.loadGeneratedBills();
        }
        this.loadTakeawayBills();
        this.loadDeliveryBills();
      });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadBranches(): void {
    this.http.get<any>(`${API_BASE_URL}/Branch`).subscribe({
      next: (res) => {
        this.branches = res.branches ?? res.branch ?? [];
        if (this.branches.length > 0) {
          this.selectedBranchId = res.branchId ?? this.branches[0]?.id ?? null;
        }
        this.updateCashVisibility();
        this.loadDashboardData();
        this.loadRunningKots();
        this.loadGeneratedBills();
        this.loadTakeawayBills();
        this.loadDeliveryBills();
        this.loadEnabledPaymentMethods();
        this.loadDailySummary();
        this.loadKotInvoiceStats();
        this.loadTopSellingItems(this.topSellingPeriod);
      },
      error: () => {
        this.loadDashboardData();
        this.loadRunningKots();
        this.loadGeneratedBills();
        this.loadTakeawayBills();
        this.loadDeliveryBills();
        this.loadEnabledPaymentMethods();
        this.loadDailySummary();
        this.loadKotInvoiceStats();
        this.loadTopSellingItems(this.topSellingPeriod);
      }
    });
  }

  onBranchChange(branchId: number): void {
    this.selectedBranchId = branchId;
    this.expandedBillId = null;
    this.updateCashVisibility();
    this.loadDashboardData();
    this.loadRunningKots();
    this.loadGeneratedBills();
    this.loadTakeawayBills();
    this.loadDeliveryBills();
    this.loadEnabledPaymentMethods();
    this.loadDailySummary();
    this.loadKotInvoiceStats();
    this.loadTopSellingItems(this.topSellingPeriod);
  }

  loadRunningKots(): void {
    const branchId = this.selectedBranchId ?? 1;
    this.runningKotsLoading = true;
    const url = `${API_BASE_URL}/Kot/unbilled/${branchId}?fromDate=${this.kotFromDate}&toDate=${this.kotToDate}`;
    this.http.get<any>(url).subscribe({
      next: (data) => {
        this.runningKots = (data.kots ?? []).map((k: any) => ({
          ...k,
          status: k.generateBillStatus ? 'Billed' : k.status
        }));
        this.runningKotsLoading = false;
      },
      error: () => { this.runningKotsLoading = false; }
    });
  }

  onKotDateRangeChange(): void {
    if (this.kotFromDate && this.kotToDate && this.kotFromDate <= this.kotToDate) {
      this.loadRunningKots();
    }
  }

  generateBillForRunningKot(kot: any): void {
    this.confirmModal = {
      title: 'Generate Bill',
      message: `Generate bill for ${kot.kotNo}${kot.tableName || kot.tableNo ? ' — ' + (kot.tableName || kot.tableNo) : ''}? Total: ₹${(kot.total ?? 0).toFixed(2)}`,
      action: () => this.doGenerateBillForRunningKot(kot)
    };
  }

  private doGenerateBillForRunningKot(kot: any): void {
    if (this.generatingBillKotId) return;
    this.generatingBillKotId = kot.kotId;
    this.http.post<any>(`${API_BASE_URL}/Kot/generate-bill`, { kotId: kot.kotId, generateBillStatus: true }).subscribe({
      next: () => {
        this.generatingBillKotId = null;
        this.toast.success('Bill generated successfully.');
        // Update status to Billed instead of removing
        const billedKot = this.runningKots.find(k => k.kotId === kot.kotId);
        if (billedKot) {
          billedKot.status = 'Billed';
        }
        this.loadGeneratedBills();
      },
      error: () => { this.generatingBillKotId = null; }
    });
  }

  loadGeneratedBills(): void {
    this.billsLoading = true;
    let url = `${API_BASE_URL}/Kot/generated-bills`;
    if (this.selectedBranchId) {
      url += `?branchId=${this.selectedBranchId}`;
    }
    this.http.get<any>(url).subscribe({
      next: (data) => {
        this.generatedBills = (data.bills ?? []).map((b: any) => ({
          ...b,
          _taxType: 'GST',
          _discountPercent: null as number | null,
          _paymentMethod: 'Cash'
        }));
        this.billsLoading = false;
      },
      error: () => {
        this.billsLoading = false;
      }
    });
  }

  openBill(bill: any): void {
    this.expandedBillId = this.expandedBillId === bill.kotId ? null : bill.kotId;
  }

  getDiscountAmount(bill: any): number {
    if (!bill._discountPercent || bill._discountPercent <= 0) return 0;
    return (bill.subtotal * bill._discountPercent) / 100;
  }

  getBillTotal(bill: any): number {
    return bill.subtotal + bill.tax - this.getDiscountAmount(bill);
  }

  setDiscount(bill: any, percent: number): void {
    bill._discountPercent = bill._discountPercent === percent ? null : percent;
  }

  private loadGeneralSettings(): void {
    this.generalSettingsService.getAll().subscribe({
      next: (settings) => {
        this.generalSettings = settings;
        this.updateCashVisibility();
      }
    });
  }

  private updateCashVisibility(): void {
    if (!this.selectedBranchId) {
      this.showCashFields = false;
      return;
    }
    const settings = this.generalSettings.find(s => s.branchId === this.selectedBranchId);
    this.showCashFields = settings ? settings.showCashReceived : false;
  }

  updateCashBalance(bill: any): void {
    bill._cashBalance = (bill._cashGiven || 0) - this.getBillTotal(bill);
  }

  getCashBalance(bill: any): number {
    return (bill._cashGiven || 0) - this.getBillTotal(bill);
  }

  setCashExact(bill: any): void {
    bill._cashGiven = this.getBillTotal(bill);
    this.updateCashBalance(bill);
  }

  settleBill(bill: any): void {
    if (!bill.items?.length || this.settlingBillId) return;
    this.confirmModal = {
      title: 'Settle Bill',
      message: `Settle ${bill.kotNo} for ₹${this.getBillTotal(bill).toFixed(2)}?`,
      action: () => this.doSettleBill(bill)
    };
  }

  private doSettleBill(bill: any): void {
    this.settlingBillId = bill.kotId;
    this.settleError = '';

    const isSplit = bill._paymentMethod === 'Split Payment';
    const payload = {
      kotIds: [bill.kotId],
      branchId: this.selectedBranchId,
      paymentMethod: bill._paymentMethod,
      paymentDetails: isSplit
        ? (bill._splitEntries || []).filter((e: any) => e.amount && e.amount > 0).map((e: any) => ({ paymentMethod: e.method, amount: e.amount }))
        : [{ paymentMethod: bill._paymentMethod, amount: this.getBillTotal(bill) }],
      cashGiven: bill._paymentMethod === 'Cash' ? (bill._cashGiven || 0) : 0,
      billDates: new Date().toISOString(),
      taxType: bill._taxType,
      invoiceDiscountPercent: bill._discountPercent ?? 0
    };

    this.http.post<any>(`${API_BASE_URL}/Kot/settle-bill`, payload).subscribe({
      next: () => {
        this.settlingBillId = null;
        this.generatedBills = this.generatedBills.filter(b => b.kotId !== bill.kotId);
        if (this.expandedBillId === bill.kotId) this.expandedBillId = null;
      },
      error: (err) => {
        this.settlingBillId = null;
        this.settleError = getApiErrorMessage(err, 'Failed to settle bill. Please try again.');
        this.toast.error(this.settleError);
      }
    });
  }

  openCancelItemModal(billIndex: number, itemIndex: number, cancelQty?: number): void {
    const bill = this.generatedBills[billIndex];
    const item = bill.items[itemIndex];
    this.cancelItemModal = {
      billIndex,
      itemIndex,
      kotItemId: item.kotItemId,
      itemName: item.itemName + (item.variantName ? ` (${item.variantName})` : ''),
      quantity: item.quantity,
      cancelQuantity: cancelQty ?? item.quantity,
      reason: ''
    };
  }

  closeCancelItemModal(): void {
    this.cancelItemModal = null;
    this.cancelItemSubmitting = false;
  }

  selectCancelReason(reason: string): void {
    if (this.cancelItemModal) this.cancelItemModal.reason = reason;
  }

  confirmCancelItem(): void {
    if (!this.cancelItemModal || this.cancelItemSubmitting) return;
    this.cancelItemSubmitting = true;
    const { billIndex, itemIndex, kotItemId, cancelQuantity, quantity, reason } = this.cancelItemModal;

    this.http.patch<any>(
      `${API_BASE_URL}/Kot/items/${kotItemId}/cancel`,
      { cancelQuantity, reason: reason.trim() || null }
    ).subscribe({
      next: () => {
        const bill = this.generatedBills[billIndex];
        if (cancelQuantity >= quantity) {
          bill.items.splice(itemIndex, 1);
        } else {
          bill.items[itemIndex].quantity -= cancelQuantity;
        }
        // Recalculate bill total
        bill.subtotal = bill.items.reduce((s: number, i: any) => s + i.rate * i.quantity, 0);
        bill.tax = bill.items.reduce((s: number, i: any) => s + (i.tax ?? 0), 0);
        bill.total = bill.subtotal + bill.tax;
        this.closeCancelItemModal();
      },
      error: () => {
        this.cancelItemSubmitting = false;
      }
    });
  }

  loadDashboardData(): void {
    this.loading = true;
    this.dashboardService.getDashboardStats(this.selectedBranchId).subscribe({
      next: (data) => {
        this.stats = { ...data, heldCartCount: this.stats.heldCartCount };
        this.loading = false;
      },
      error: (error) => {
        console.error('Error loading dashboard:', error);
        this.loading = false;
      }
    });
  }

  loadBranchThenHeldCount(): void {
    const today = new Date();
    const yesterday = new Date();
    yesterday.setDate(today.getDate() - 1);
    const fromDate = this.formatDate(yesterday);
    const toDate = this.formatDate(today);
    // Pass branchId=0 to fetch held carts across all branches
    this.posService.getHeldCarts(0, fromDate, toDate).subscribe({
      next: (carts) => {
        this.stats.heldCartCount = carts.length;
      },
      error: (err) => {
        console.error('Error loading held items count:', err);
      }
    });
  }

  navigateToHeldCart(): void {
    this.router.navigate(['/app/sales/held-cart']);
  }

  private formatDate(date: Date): string {
    const mm = String(date.getMonth() + 1).padStart(2, '0');
    const dd = String(date.getDate()).padStart(2, '0');
    const yyyy = date.getFullYear();
    return `${mm}-${dd}-${yyyy}`;
  }

  loadDailySummary(): void {
    const today = new Date();
    const dateStr = `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}-${String(today.getDate()).padStart(2, '0')}`;
    let url = `${API_BASE_URL}/Reports/DailySummary?date=${dateStr}`;
    if (this.selectedBranchId) url += `&branchId=${this.selectedBranchId}`;
    this.http.get<any>(url).subscribe({
      next: (res) => {
        this.todayIncome = res.income?.amount ?? 0;
        this.incomePercent = res.income?.percentage ?? 0;
        this.incomeUptrend = res.income?.uptrend ?? true;
        this.todayExpense = res.expense?.amount ?? 0;
        this.expensePercent = res.expense?.percentage ?? 0;
        this.expenseUptrend = res.expense?.uptrend ?? false;
      },
      error: () => {}
    });
  }

  loadKotInvoiceStats(): void {
    const today = new Date();
    const dateStr = `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}-${String(today.getDate()).padStart(2, '0')}`;
    let url = `${API_BASE_URL}/Invoice?fromDate=${dateStr}&toDate=${dateStr}`;
    if (this.selectedBranchId) url += `&branchId=${this.selectedBranchId}`;
    this.http.get<any[]>(url).subscribe({
      next: (invoices) => {
        const list = invoices ?? [];
        this.kotInvoiceCount = list.length;
        this.kotInvoiceTotal = list.reduce((sum: number, inv: any) => sum + (inv.totalAmount ?? 0), 0);
      },
      error: () => {
        this.kotInvoiceCount = 0;
        this.kotInvoiceTotal = 0;
      }
    });
  }

  goToInvoices(): void {
    this.router.navigate(['/app/sales/invoices']);
  }

  setTopSellingPeriod(period: 'today' | 'yesterday' | 'lastweek'): void {
    this.topSellingPeriod = period;
    this.loadTopSellingItems(period);
  }

  loadTopSellingItems(period: 'today' | 'yesterday' | 'lastweek'): void {
    this.topSellingLoading = true;
    const today = new Date();
    let fromDate: Date;
    let toDate: Date = new Date(today);

    if (period === 'today') {
      fromDate = new Date(today);
    } else if (period === 'yesterday') {
      fromDate = new Date(today);
      fromDate.setDate(fromDate.getDate() - 1);
      toDate = new Date(fromDate);
    } else {
      fromDate = new Date(today);
      fromDate.setDate(fromDate.getDate() - 6);
    }

    const fmt = (d: Date) =>
      `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;

    let url = `${API_BASE_URL}/Reports/SalesByItems?fromDate=${fmt(fromDate)}&toDate=${fmt(toDate)}`;
    if (this.selectedBranchId) {
      url += `&branchId=${this.selectedBranchId}`;
    }

    this.http.get<any>(url).subscribe({
      next: (res) => {
        const items: any[] = res?.items ?? [];
        this.topSellingItems = items
          .filter((i: any) => i.quantity > 0)
          .sort((a: any, b: any) => b.saleValue - a.saleValue)
          .slice(0, 5)
          .map((i: any) => ({
            name: i.variantName ? `${i.itemName} (${i.variantName})` : i.itemName,
            quantity: Math.round(i.quantity),
            amount: Math.round(i.saleValue)
          }));
        this.topSellingLoading = false;
      },
      error: () => {
        this.topSellingItems = [];
        this.topSellingLoading = false;
      }
    });
  }

  goToInventory(): void {
    this.router.navigate(['/app/inventory']);
  }

  goToBillingEntry(): void {
    this.router.navigate(['/app/sales/pos-sales']);
  }

  goToQuickAdd(): void {
    this.router.navigate(['/app/purchase/purchase-entry/add']);
  }

  goToPaymentVoucher(): void {
    this.router.navigate(['/app/accounts/payment-voucher']);
  }

  goToReceiptVoucher(): void {
    this.router.navigate(['/app/accounts/receipt-voucher']);
  }

  goToKotInvoices(): void {
    this.router.navigate(['/app/kot/invoices']);
  }

  goToDayEndReport(): void {
    this.router.navigate(['/app/reports/day-end-report']);
  }

  // ── Takeaway Bills ──────────────────────────────────

  loadTakeawayBills(): void {
    this.takeawayLoading = true;
    let url = `${API_BASE_URL}/Kot/quick-bills-takeaway`;
    if (this.selectedBranchId) {
      url += `?branchId=${this.selectedBranchId}`;
    }
    this.http.get<any>(url).subscribe({
      next: (data) => {
        this.takeawayBills = data ?? [];
        this.takeawayLoading = false;
      },
      error: () => {
        this.takeawayBills = [];
        this.takeawayLoading = false;
      }
    });
  }

  markDelivered(bill: any): void {
    if (this.deliveringKotId) return;
    this.confirmModal = {
      title: 'Mark Delivered',
      message: `Mark ${bill.kotNo} as delivered?`,
      action: () => this.doMarkDelivered(bill)
    };
  }

  private doMarkDelivered(bill: any): void {
    this.deliveringKotId = bill.id;
    this.http.patch<any>(`${API_BASE_URL}/Kot/${bill.id}/takeaway-status`, {
      takeawayStatus: 'Completed'
    }).subscribe({
      next: () => {
        this.deliveringKotId = null;
        this.takeawayBills = this.takeawayBills.filter(b => b.id !== bill.id);
      },
      error: () => {
        this.deliveringKotId = null;
      }
    });
  }

  // ── Delivery Bills ────────────────────────────────────

  loadDeliveryBills(): void {
    this.deliveryLoading = true;
    let url = `${API_BASE_URL}/Kot/quick-bills-delivery`;
    if (this.selectedBranchId) {
      url += `?branchId=${this.selectedBranchId}`;
    }
    this.http.get<any>(url).subscribe({
      next: (data) => {
        this.deliveryBills = data ?? [];
        this.deliveryLoading = false;
      },
      error: () => {
        this.deliveryBills = [];
        this.deliveryLoading = false;
      }
    });
  }

  markDeliveryPaid(bill: any): void {
    if (this.updatingDeliveryId) return;
    this.confirmModal = {
      title: 'Mark as Paid',
      message: `Mark delivery ${bill.kotNo} as paid?`,
      action: () => this.doMarkDeliveryPaid(bill)
    };
  }

  private doMarkDeliveryPaid(bill: any): void {
    this.updatingDeliveryId = bill.id;
    this.http.post<any>(`${API_BASE_URL}/Kot/settle-bill`, {
      kotId: bill.id,
      paymentMethod: 'Cash',
      paymentDetails: [{ paymentMethod: 'Cash', amount: bill.total }]
    }).subscribe({
      next: () => {
        this.updatingDeliveryId = null;
        this.deliveryBills = this.deliveryBills.filter(b => b.id !== bill.id);
      },
      error: () => {
        this.updatingDeliveryId = null;
      }
    });
  }

  markDeliveryCompleted(bill: any): void {
    if (this.updatingDeliveryId) return;
    this.confirmModal = {
      title: 'Mark Delivered',
      message: `Mark delivery ${bill.kotNo} as delivered?`,
      action: () => this.doMarkDeliveryCompleted(bill)
    };
  }

  private doMarkDeliveryCompleted(bill: any): void {
    this.updatingDeliveryId = bill.id;
    this.http.patch<any>(`${API_BASE_URL}/Kot/${bill.id}/delivery-status`, {
      deliveryStatus: 'Completed'
    }).subscribe({
      next: () => {
        this.updatingDeliveryId = null;
        this.deliveryBills = this.deliveryBills.filter(b => b.id !== bill.id);
      },
      error: () => {
        this.updatingDeliveryId = null;
      }
    });
  }

  markDeliveryPaidAndCompleted(bill: any): void {
    if (this.updatingDeliveryId) return;
    this.confirmModal = {
      title: 'Paid & Delivered',
      message: `Mark delivery ${bill.kotNo} as paid and delivered?`,
      action: () => this.doMarkDeliveryPaidAndCompleted(bill)
    };
  }

  private doMarkDeliveryPaidAndCompleted(bill: any): void {
    this.updatingDeliveryId = bill.id;

    const settle$ = bill.paymentStatus === 'Unpaid'
      ? this.http.post<any>(`${API_BASE_URL}/Kot/settle-bill`, {
          kotIds: [bill.kotId ?? bill.id],
          branchId: this.selectedBranchId,
          paymentMethod: 'Cash',
          paymentDetails: [{ paymentMethod: 'Cash', amount: bill.total ?? bill.totalAmount }],
          cashGiven: 0,
          billDates: new Date().toISOString(),
          invoiceDiscountPercent: 0
        })
      : of(null);

    settle$.subscribe({
      next: () => {
        this.http.patch<any>(`${API_BASE_URL}/Kot/${bill.id}/delivery-status`, {
          deliveryStatus: 'Completed'
        }).subscribe({
          next: () => {
            this.updatingDeliveryId = null;
            this.deliveryBills = this.deliveryBills.filter(b => b.id !== bill.id);
          },
          error: () => { this.updatingDeliveryId = null; }
        });
      },
      error: () => { this.updatingDeliveryId = null; }
    });
  }

  getTodayFormatted(): string {
    const today = new Date();
    return today.toLocaleDateString('en-IN', { day: '2-digit', month: 'short' });
  }

  getPercentageChange(metric: string): string {
    if (metric === 'sales') {
      const today = this.stats.todaysSales ?? 0;
      const yesterday = this.stats.yesterdaysSales ?? 0;
      if (yesterday === 0) {
        return today > 0 ? '+100%' : '0%';
      }
      const change = ((today - yesterday) / yesterday) * 100;
      const sign = change >= 0 ? '+' : '';
      return `${sign}${change.toFixed(1)}%`;
    }
    return '';
  }

  isSalesUp(): boolean {
    return (this.stats.todaysSales ?? 0) >= (this.stats.yesterdaysSales ?? 0);
  }

  confirmAction(): void {
    if (this.confirmModal) {
      this.confirmModal.action();
      this.confirmModal = null;
    }
  }

  cancelConfirm(): void {
    this.confirmModal = null;
  }

  // ── Split Payment ──────────────────────────────────────

  private loadEnabledPaymentMethods(): void {
    this.paymentServicesService.getPaymentServices(this.selectedBranchId ?? undefined).subscribe({
      next: (ps) => {
        const methods: string[] = [];
        if (ps.cash) methods.push('Cash');
        if (ps.card) methods.push('Card');
        if (ps.upi) methods.push('UPI');
        if (ps.credit) methods.push('Credit');
        this.enabledMethods = methods;
      },
      error: () => {
        this.enabledMethods = ['Cash', 'Credit'];
      }
    });
  }

  selectBillPaymentMethod(bill: any, method: string): void {
    if (method === 'Split') {
      this.openBillSplitModal(bill);
    } else {
      bill._paymentMethod = method;
      bill._splitEntries = [];
    }
  }

  openBillSplitModal(bill: any): void {
    this.splitBill = bill;
    this.splitError = '';
    this.splitEntries = this.enabledMethods.map(m => ({ method: m, amount: null }));
    this.showSplitModal = true;
  }

  closeSplitModal(): void {
    this.showSplitModal = false;
    this.splitBill = null;
  }

  get splitTotal(): number {
    return this.splitEntries.reduce((s, e) => s + (e.amount || 0), 0);
  }

  get splitRemaining(): number {
    if (!this.splitBill) return 0;
    return this.getBillTotal(this.splitBill) - this.splitTotal;
  }

  confirmSplit(): void {
    const filled = this.splitEntries.filter(e => e.amount && e.amount > 0);
    if (filled.length < 2) {
      this.splitError = 'Enter amounts for at least 2 payment methods.';
      return;
    }
    if (Math.abs(this.splitRemaining) > 0.01) {
      this.splitError = 'Total must equal bill amount.';
      return;
    }
    this.splitError = '';
    if (this.splitBill) {
      this.splitBill._paymentMethod = 'Split Payment';
      this.splitBill._splitEntries = [...this.splitEntries];
    }
    this.showSplitModal = false;
    this.splitBill = null;
  }
}
