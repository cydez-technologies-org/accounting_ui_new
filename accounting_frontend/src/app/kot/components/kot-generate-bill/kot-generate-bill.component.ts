import { Component, OnInit, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { ActivatedRoute, Router } from '@angular/router';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import { AuthService } from '../../../auth/services/auth.service';
import { SidebarService } from '../../../shared/services/sidebar.service';
import { ToastService } from '../../../shared/services/toast.service';
import { PosService } from '../../../services/pos.service';
import { PaymentServicesService } from '../../../settings/services/payment-services.service';

interface BillKotDetail {
  kotId: number;
  kotNo: string;
  tableNo: string | null;
  tableName: string | null;
  status: string;
  kotNote: string | null;
  customerName: string | null;
  orderTypeId: number | null;
  orderTypeName: string | null;
  waiterName: string | null;
  createdAt: Date;
  subtotal: number;
  tax: number;
  total: number;
  items: BillKotItem[];
}

interface BillKotItem {
  kotItemId: number;
  itemId: number;
  itemName: string;
  quantity: number;
  rate: number;
  discountPercent: number;
  taxPercent: number;
  tax: number;
  amount: number;
  variantName: string | null;
  note: string | null;
  status: string;
}

interface RemoveItemModal {
  kotIndex: number;
  itemIndex: number;
  kotItemId: number;
  itemName: string;
  quantity: number;
  reason: string;
}

@Component({
  selector: 'app-kot-generate-bill',
  standalone: false,
  templateUrl: './kot-generate-bill.component.html',
  styleUrl: './kot-generate-bill.component.scss'
})
export class KotGenerateBillComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly authService = inject(AuthService);
  private readonly sidebarService = inject(SidebarService);
  private readonly toast = inject(ToastService);
  private readonly posService = inject(PosService);
  private readonly paymentServicesService = inject(PaymentServicesService);

  // Query params
  kotId: number | null = null;
  branchId: number | null = null;
  isEditMode = false;
  editBillNo: string | null = null;
  editSaleId: number | null = null;

  // Data
  kots: BillKotDetail[] = [];
  isLoading = true;
  errorMsg = '';

  // Tax type
  taxType: 'GST' | 'IGST' = 'GST';

  // Discount
  discountPercent: number | null = null;

  // Payment
  paymentMethod = 'Cash';
  readonly paymentMethods = ['Cash', 'Credit', 'Split'];

  // Cash payment
  cashGiven: number | null = null;
  readonly cashPresets = [500, 1000, 2000];

  get balanceAmount(): number {
    if (this.cashGiven === null || this.cashGiven === 0) return 0;
    return +(this.cashGiven - this.total).toFixed(2);
  }

  // Split payment
  showSplitModal = false;
  splitEntries: { method: string; amount: number | null }[] = [];
  enabledMethods: string[] = [];
  splitError = '';
  savedSplitEntries: { method: string; amount: number | null }[] = [];

  get splitTotal(): number {
    return this.splitEntries.reduce((s, e) => s + (e.amount || 0), 0);
  }

  get splitRemaining(): number {
    return this.total - this.splitTotal;
  }

  // Remove item modal
  removeItemModal: RemoveItemModal | null = null;
  removeItemSubmitting = false;
  readonly removeReasons = [
    'Food quality issue',
    'Wrong item',
    'Customer cancelled',
    'Item not available',
    'Other'
  ];

  // Settle
  isSettling = false;

  get waiterName(): string {
    return this.kots[0]?.waiterName || this.authService.getFullName() || '';
  }

  get orderTypeName(): string {
    return this.kots[0]?.orderTypeName || '';
  }

  get tableNo(): string {
    return this.kots[0]?.tableName || this.kots[0]?.tableNo || '';
  }

  get customerName(): string {
    return this.kots[0]?.customerName || 'Walk-In';
  }

  get kotNo(): string {
    return this.kots.map(k => k.kotNo).join(', ');
  }

  get allItems(): { kotIndex: number; itemIndex: number; item: BillKotItem }[] {
    const items: { kotIndex: number; itemIndex: number; item: BillKotItem }[] = [];
    this.kots.forEach((kot, ki) => {
      kot.items.forEach((item, ii) => {
        if (item.status !== 'Cancelled') {
          items.push({ kotIndex: ki, itemIndex: ii, item });
        }
      });
    });
    return items;
  }

  get subtotal(): number {
    // Use pre-calculated amount (which is taxableAmount + tax) minus tax to get taxable subtotal
    return this.allItems.reduce((s, { item }) => s + (item.amount - item.tax), 0);
  }

  get totalTax(): number {
    return this.allItems.reduce((s, { item }) => s + item.tax, 0);
  }

  get discountAmount(): number {
    if (!this.discountPercent || this.discountPercent <= 0) return 0;
    return (this.subtotal * this.discountPercent) / 100;
  }

  get total(): number {
    return this.allItems.reduce((s, { item }) => s + item.amount, 0) - this.discountAmount;
  }

  ngOnInit(): void {
    this.sidebarService.collapse();
    this.loadEnabledPaymentMethods();
    this.route.queryParams.subscribe(params => {
      this.kotId = params['kotId'] ? +params['kotId'] : null;
      this.branchId = params['branchId'] ? +params['branchId'] : null;
      this.isEditMode = params['edit'] === 'true';
      this.editBillNo = params['billNo'] || null;

      if (this.isEditMode && this.editBillNo) {
        this.loadInvoiceForEdit(this.editBillNo);
      } else if (this.kotId) {
        this.loadSingleKot();
      } else {
        this.loadGeneratedBills();
      }
    });
  }

  private loadSingleKot(): void {
    let params = new HttpParams();
    if (this.branchId) params = params.set('branchId', this.branchId.toString());

    this.http.get<any>(`${API_BASE_URL}/Kot/generated-bills`, { params }).subscribe({
      next: res => {
        // Capture branchId from response if not already set
        if (!this.branchId && res.branchId) {
          this.branchId = res.branchId;
        }
        const bills = res.bills ?? [];
        const found = bills.filter((b: any) => b.kotId === this.kotId);
        if (found.length > 0) {
          this.kots = found.map((k: any) => this.mapKot(k));
        } else {
          this.kots = bills.map((k: any) => this.mapKot(k));
          const match = this.kots.find(k => k.kotId === this.kotId);
          if (match) this.kots = [match];
        }
        this.isLoading = false;
      },
      error: () => {
        this.errorMsg = 'Failed to load bill details.';
        this.isLoading = false;
      }
    });
  }

  private loadGeneratedBills(): void {
    let params = new HttpParams();
    if (this.branchId) params = params.set('branchId', this.branchId.toString());

    this.http.get<any>(`${API_BASE_URL}/Kot/generated-bills`, { params }).subscribe({
      next: res => {
        if (!this.branchId && res.branchId) {
          this.branchId = res.branchId;
        }
        const bills = res.bills ?? [];
        this.kots = bills.map((k: any) => this.mapKot(k));
        this.isLoading = false;
      },
      error: () => {
        this.errorMsg = 'Failed to load generated bills.';
        this.isLoading = false;
      }
    });
  }

  private mapKot(k: any): BillKotDetail {
    return {
      kotId: k.kotId,
      kotNo: k.kotNo,
      tableNo: k.tableNo ?? null,
      tableName: k.tableName ?? null,
      status: k.status,
      kotNote: k.kotNote ?? null,
      customerName: k.customerName ?? null,
      orderTypeId: k.orderTypeId ?? null,
      orderTypeName: k.orderTypeName ?? null,
      waiterName: k.waiterName ?? null,
      createdAt: new Date(k.createdAt),
      subtotal: k.subtotal ?? 0,
      tax: k.tax ?? 0,
      total: k.total ?? 0,
      items: (k.items ?? []).map((i: any) => ({
        kotItemId: i.kotItemId,
        itemId: i.itemId,
        itemName: i.itemName,
        quantity: i.quantity,
        rate: i.rate,
        discountPercent: i.discountPercent ?? 0,
        taxPercent: i.taxPercent ?? 0,
        tax: i.tax ?? 0,
        amount: i.amount,
        variantName: i.variantName ?? null,
        note: i.note ?? null,
        status: i.status ?? 'Pending'
      }))
    };
  }

  // ── Quantity change ──
  changeQty(kotIndex: number, itemIndex: number, delta: number): void {
    const item = this.kots[kotIndex].items[itemIndex];
    const newQty = item.quantity + delta;
    if (newQty < 1) return;
    // Use per-unit amount and tax from original data
    const perUnitAmount = item.amount / item.quantity;
    const perUnitTax = item.tax / item.quantity;
    item.quantity = newQty;
    item.amount = +(perUnitAmount * newQty).toFixed(2);
    item.tax = +(perUnitTax * newQty).toFixed(2);
  }

  // ── Remove Item Modal ──
  openRemoveModal(kotIndex: number, itemIndex: number): void {
    const item = this.kots[kotIndex].items[itemIndex];
    this.removeItemModal = {
      kotIndex,
      itemIndex,
      kotItemId: item.kotItemId,
      itemName: item.itemName + (item.variantName ? ` (${item.variantName})` : ''),
      quantity: item.quantity,
      reason: ''
    };
  }

  closeRemoveModal(): void {
    this.removeItemModal = null;
    this.removeItemSubmitting = false;
  }

  selectRemoveReason(reason: string): void {
    if (!this.removeItemModal) return;
    this.removeItemModal.reason = reason;
  }

  confirmRemoveItem(): void {
    if (!this.removeItemModal) return;
    this.removeItemSubmitting = true;

    const { kotIndex, itemIndex, kotItemId, quantity, reason } = this.removeItemModal;

    this.http.patch<any>(
      `${API_BASE_URL}/Kot/items/${kotItemId}/cancel`,
      { cancelQuantity: quantity, reason: reason.trim() || null }
    ).subscribe({
      next: () => {
        // Remove item from local list
        this.kots[kotIndex].items.splice(itemIndex, 1);
        this.recalcKotTotals(kotIndex);
        this.closeRemoveModal();
      },
      error: () => {
        this.removeItemSubmitting = false;
      }
    });
  }

  private recalcKotTotals(kotIndex: number): void {
    const kot = this.kots[kotIndex];
    kot.subtotal = kot.items.reduce((s, i) => s + i.rate * i.quantity, 0);
    kot.tax = kot.items.reduce((s, i) => s + i.tax, 0);
    kot.total = kot.subtotal + kot.tax;
  }

  // ── Discount presets ──
  setDiscount(percent: number): void {
    this.discountPercent = percent;
  }

  // ── Settle Bill (for unsettled KOTs) ──
  settleBill(): void {
    if (this.allItems.length === 0 || this.isSettling) return;

    if (this.paymentMethod === 'Credit' && (!this.kots[0]?.customerName || this.customerName === 'Walk-In')) {
      this.toast.warning('Customer is required for credit sales');
      return;
    }

    this.isSettling = true;
    this.errorMsg = '';

    const kotIds = this.kots.map(k => k.kotId);

    const isSplit = this.paymentMethod === 'Split';
    const payload = {
      kotIds,
      branchId: this.branchId,
      paymentMethod: isSplit ? 'Split Payment' : this.paymentMethod,
      paymentDetails: isSplit
        ? this.savedSplitEntries.filter(e => e.amount && e.amount > 0)
            .map(e => ({ paymentMethod: e.method, amount: e.amount }))
        : [{ paymentMethod: this.paymentMethod, amount: this.total }],
      cashGiven: this.paymentMethod === 'Cash' ? (this.cashGiven ?? 0) : 0,
      billDates: new Date().toISOString(),
      taxType: this.taxType,
      invoiceDiscountPercent: this.discountPercent ?? 0
    };

    this.http.post<any>(`${API_BASE_URL}/Kot/settle-bill`, payload).subscribe({
      next: () => {
        this.isSettling = false;
        this.toast.success('Bill generated successfully.');
        this.router.navigate(['/app']);
      },
      error: () => {
        this.isSettling = false;
        this.errorMsg = 'Failed to settle bill. Please try again.';
      }
    });
  }

  // ── Update Bill (for settled invoices in edit mode) ──
  updateBill(): void {
    if (this.allItems.length === 0 || this.isSettling || !this.editSaleId) return;
    this.isSettling = true;
    this.errorMsg = '';

    const isSplit = this.paymentMethod === 'Split';
    const sale = {
      branchId: this.branchId,
      customerId: null,
      items: this.allItems.map(({ item }) => ({
        itemId: item.itemId,
        quantity: item.quantity,
        rate: item.rate,
        discountPercent: item.discountPercent || 0,
        tax: item.tax,
        amount: item.amount,
        gstType: '',
        variantId: null,
        multiplier: 1
      })),
      paymentMethod: isSplit ? 'Split Payment' : this.paymentMethod,
      paymentDetails: isSplit
        ? this.savedSplitEntries.filter(e => e.amount && e.amount > 0)
            .map(e => ({ paymentMethod: e.method, amount: e.amount }))
        : [{ paymentMethod: this.paymentMethod, amount: this.total }],
      subtotal: this.subtotal,
      tax: this.totalTax,
      total: this.total,
      invoiceDiscountPercent: this.discountPercent ?? 0,
      cashGiven: this.paymentMethod === 'Cash' ? (this.cashGiven ?? 0) : 0,
      billDate: new Date().toISOString(),
      taxType: this.taxType
    };

    this.posService.updateSale(this.editSaleId, sale).subscribe({
      next: () => {
        this.isSettling = false;
        this.toast.success('Invoice updated successfully.');
        this.router.navigate(['/app/kot/invoices']);
      },
      error: () => {
        this.isSettling = false;
        this.errorMsg = 'Failed to update invoice. Please try again.';
      }
    });
  }

  // ── Load Invoice for Edit ──
  private loadInvoiceForEdit(billNo: string): void {
    this.isLoading = true;
    this.posService.getSaleByBillNo(billNo).subscribe({
      next: (invoice: any) => {
        this.editSaleId = invoice.id;
        this.editBillNo = invoice.billNo;
        this.branchId = invoice.branchId || this.branchId;
        this.taxType = invoice.taxType || 'GST';
        this.discountPercent = invoice.invoiceDiscountPercent || null;
        this.cashGiven = invoice.cashGiven || null;

        // Restore payment method
        const pm = invoice.paymentMethod as string;
        if (pm === 'Split Payment' || pm === 'Other') {
          this.paymentMethod = 'Split';
          if (invoice.paymentDetails && Array.isArray(invoice.paymentDetails)) {
            this.savedSplitEntries = invoice.paymentDetails.map((pd: any) => ({
              method: pd.paymentMethod,
              amount: pd.amount
            }));
          }
        } else {
          this.paymentMethod = pm || 'Cash';
        }

        // Map invoice items into the existing kots structure
        const items: BillKotItem[] = (invoice.items || []).map((item: any, idx: number) => ({
          kotItemId: item.id || idx,
          itemId: item.itemId,
          itemName: item.itemName,
          quantity: item.quantity,
          rate: item.rate,
          discountPercent: item.discountPercent ?? 0,
          taxPercent: item.taxPercent ?? 0,
          tax: item.tax ?? 0,
          amount: item.amount,
          variantName: item.variantName ?? null,
          note: null,
          status: 'Active'
        }));

        this.kots = [{
          kotId: 0,
          kotNo: invoice.billNo,
          tableNo: null,
          tableName: null,
          status: 'Settled',
          kotNote: null,
          customerName: invoice.customerName || null,
          orderTypeId: null,
          orderTypeName: null,
          waiterName: null,
          createdAt: new Date(invoice.billDates || invoice.createdAt),
          subtotal: invoice.subtotal ?? 0,
          tax: invoice.tax ?? 0,
          total: invoice.total ?? 0,
          items
        }];

        this.isLoading = false;
      },
      error: () => {
        this.errorMsg = 'Failed to load invoice for editing.';
        this.isLoading = false;
      }
    });
  }

  // ── Payment Methods ──
  private loadEnabledPaymentMethods(): void {
    this.paymentServicesService.getPaymentServices(this.branchId ?? undefined).subscribe({
      next: (ps: any) => {
        const methods: string[] = [];
        if (ps.cash) methods.push('Cash');
        if (ps.card) methods.push('Card');
        if (ps.upi) methods.push('UPI');
        if (ps.credit) methods.push('Credit');
        this.enabledMethods = methods.length > 0 ? methods : ['Cash', 'Credit'];
      },
      error: () => {
        this.enabledMethods = ['Cash', 'Credit'];
      }
    });
  }

  selectPaymentMethod(method: string): void {
    if (method === 'Split') {
      this.openSplitModal();
    } else {
      this.paymentMethod = method;
      this.cashGiven = null;
      this.savedSplitEntries = [];
    }
  }

  openSplitModal(): void {
    this.splitError = '';
    this.splitEntries = this.enabledMethods.map(m => {
      const existing = this.savedSplitEntries.find(e => e.method === m);
      return { method: m, amount: existing?.amount ?? null };
    });
    this.showSplitModal = true;
  }

  closeSplitModal(): void {
    this.showSplitModal = false;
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
    this.paymentMethod = 'Split';
    this.savedSplitEntries = [...this.splitEntries];
    this.showSplitModal = false;
  }

  // ── Add More Items ──
  addMoreItems(): void {
    if (this.editBillNo) {
      this.router.navigate(['/app/sales/pos-sales'], {
        queryParams: { edit: this.editBillNo, returnTo: 'kot' }
      });
    }
  }

  goBack(): void {
    this.router.navigate(['/app/kot/invoices']);
  }
}
