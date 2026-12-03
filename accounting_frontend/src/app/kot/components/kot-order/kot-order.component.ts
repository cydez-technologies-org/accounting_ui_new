import { Component, OnInit, OnDestroy, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { ActivatedRoute, Router } from '@angular/router';
import { forkJoin, firstValueFrom } from 'rxjs';
import { API_BASE_URL, SERVER_BASE_URL } from '../../../shared/constants/api.constants';
import { AuthService } from '../../../auth/services/auth.service';
import { ActivityTrackingService } from '../../../shared/services/activity-tracking.service';
import { CompanySettingsService } from '../../../settings/services/company-settings.service';
import { SidebarService } from '../../../shared/services/sidebar.service';
import { PaymentServicesService } from '../../../settings/services/payment-services.service';
import { OrderTypeDto } from '../kot-tables/kot-tables.component';
import { PrinterApiService, PrinterDto } from '../../../settings/services/printer-api.service';
import { LocalPrintService } from '../../../settings/services/local-print.service';
import { ToastService } from '../../../shared/services/toast.service';

interface KotCategory {
  id: number;
  categoryName: string;
  itemCount: number;
}

interface KotItemVariant {
  id: number;
  name: string;
  multiplier: number;
  price: number;
  saleRate: number | null;
  purchaseRate: number | null;
  mrp: number | null;
  tax: number | null;
  stock: number;
  barcode?: string | null;
}

interface KotItem {
  id: number;
  itemName: string;
  regionalName?: string | null;
  switchToRegionalLanguage?: boolean;
  salesRate: number;
  tax: number;
  gstType: string;
  stock: number;
  imageUrl?: string | null;
  hasVariants: boolean;
  variantType?: number | null;
  baseUnit?: string;
  variants?: KotItemVariant[];
  salesInclusive?: boolean;
}

interface CartLine {
  item: KotItem;
  qty: number;
  note: string;
  categoryId?: number;
  variantId?: number | null;
  variantName?: string | null;
  multiplier?: number;
}

interface ExistingKotItem {
  kotItemId: number;
  itemId: number;
  itemName: string;
  quantity: number;
  rate: number;
  amount: number;
  status: string;
  variantName?: string;
}

interface ExistingKot {
  kotId: number;
  kotNo: string;
  status: string;
  createdAt: Date;
  minutesElapsed: number;
  items: ExistingKotItem[];
  total: number;
  invoiceStatus: string;
  customerName: string;
}

interface CustomerSearchResult {
  id: number;
  name: string;
  mobileNumber?: string | null;
}

interface PrintData {
  kotNo: string;
  billNo: string | null;
  tableNo: string;
  tableName: string;
  date: Date;
  lines: CartLine[];
  note: string;
  subtotal: number;
  tax: number;
  total: number;
  paymentMethod: string | null;
  printType?: 'generate' | 'cancel';
}

@Component({
  selector: 'app-kot-order',
  standalone: false,
  templateUrl: './kot-order.component.html',
  styleUrl: './kot-order.component.scss'
})
export class KotOrderComponent implements OnInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly authService = inject(AuthService);
  private readonly companyService = inject(CompanySettingsService);
  private readonly sidebarService = inject(SidebarService);
  private readonly activityTracking = inject(ActivityTrackingService);
  private readonly paymentServicesService = inject(PaymentServicesService);
  private readonly printerApi = inject(PrinterApiService);
  private readonly localPrint = inject(LocalPrintService);
  private readonly toast = inject(ToastService);

  tableNo = '';
  tableName = '';
  mergedTables: string[] = [];
  orderTypeId: number | null = null;
  orderTypeName = '';
  branchId: number | null = null;

  customerName = 'Walk In';
  customerSearch = '';
  selectedCustomerId: number | null = null;
  selectedCustomerMobile: string | null = null;
  customerResults: CustomerSearchResult[] = [];
  showCustomerDropdown = false;
  private allCustomers: CustomerSearchResult[] = [];
  private customersLoaded = false;
  private customerSearchTimeout: ReturnType<typeof setTimeout> | null = null;
  taxType: 'GST' | 'IGST' = 'GST';
  invoiceDiscountPercent: number | null = null;
  readonly discountPresets = [5, 10, 15];

  existingKots: ExistingKot[] = [];

  categories: KotCategory[] = [];
  selectedCategoryId: number | null = null;
  items: KotItem[] = [];
  itemsLoading = false;
  totalItemPages = 1;
  currentItemPage = 1;
  searchTerm = '';
  searchTimeout: ReturnType<typeof setTimeout> | null = null;
  cart: CartLine[] = [];
  kotNote = '';
  paymentMethod = 'Cash';
  readonly paymentMethods = ['Cash', 'Credit', 'Split'];
  readonly deliveryPaymentMethods = ['Cash', 'Credit', 'Split', 'Cash on Delivery'];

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

  isLoading = true;
  isSubmitting = false;
  errorMsg = '';
  successMsg = '';

  printModal: PrintData | null = null;
  activePrintSlip: 'kitchen' | 'bill' = 'kitchen';

  /**
   * Print mode: 'browser' = window.print() with manual printer selection
   *             'service' = automatic printing via Local Print Service
   * Switch this to 'service' when upgrading to automatic printing.
   */
  readonly printMode: 'browser' | 'service' = 'browser';

  // ── KOT Printers for category-based routing ──
  kotPrinters: PrinterDto[] = [];
  defaultPrinter: PrinterDto | null = null;
  cashPrinter: PrinterDto | null = null;
  allPrinters: PrinterDto[] = [];
  localServiceOnline = false;
  printerGroups: { printerName: string; lines: CartLine[] }[] = [];

  targetKotId: number | null = null;
  targetKotNo = '';

  // ── Merge KOTs ──
  isMergeKotMode = false;
  mergeKotIds: Set<number> = new Set();
  isMergingKots = false;

  showAddCustomerModal = false;
  addCustomerName = '';
  addCustomerMobile = '';
  addCustomerSubmitting = false;
  addCustomerError = '';

  // ── Change order type / table picker ──
  showOrderTypePicker = false;
  showTablePicker = false;
  availableOrderTypes: OrderTypeDto[] = [];
  availableTables: { label: string; number: number; tableName: string; tableType: string }[] = [];
  tableSearchTerm = '';

  // ── Variant selector ──
  showVariantSelector = false;
  variantDialogItem: KotItem | null = null;
  variantQuantities: { [variantId: number]: number } = {};
  dialogVariants: KotItemVariant[] = [];

  get isTakeaway(): boolean {
    return !this.tableNo;
  }

  get isTableOrderType(): boolean {
    if (!this.orderTypeName) return false;
    const tableless = ['takeaway', 'delivery', 'quick bill', 'quickbill'];
    return !tableless.includes(this.orderTypeName.toLowerCase().trim());
  }

  get isDelivery(): boolean {
    return this.orderTypeName.toLowerCase().includes('delivery');
  }

  get loggedInUser(): string {
    return this.authService.getFullName() || '';
  }

  get subtotal(): number {
    let sub = 0;
    this.cart.forEach(l => {
      const lineTotal = l.item.salesRate * l.qty;
      const taxPct = l.item.tax ?? 0;
      if (l.item.salesInclusive && taxPct > 0) {
        sub += lineTotal - (l.item.salesRate * taxPct / (100 + taxPct)) * l.qty;
      } else {
        sub += lineTotal;
      }
    });
    return +sub.toFixed(2);
  }

  get totalTax(): number {
    let tax = 0;
    this.cart.forEach(l => {
      const taxPct = l.item.tax ?? 0;
      if (l.item.salesInclusive && taxPct > 0) {
        tax += (l.item.salesRate * taxPct / (100 + taxPct)) * l.qty;
      } else {
        tax += (l.item.salesRate * l.qty * taxPct) / 100;
      }
    });
    return +tax.toFixed(2);
  }

  get total(): number {
    let tot = 0;
    this.cart.forEach(l => {
      const lineTotal = l.item.salesRate * l.qty;
      const taxPct = l.item.tax ?? 0;
      if (l.item.salesInclusive) {
        tot += lineTotal; // tax already included
      } else {
        tot += lineTotal + (lineTotal * taxPct) / 100;
      }
    });
    return +(tot - this.discountAmount).toFixed(2);
  }

  get discountAmount(): number {
    if (!this.invoiceDiscountPercent || this.invoiceDiscountPercent <= 0) return 0;
    return (this.subtotal * this.invoiceDiscountPercent) / 100;
  }

  get cartItemCount(): number {
    return this.cart.reduce((s, l) => s + l.qty, 0);
  }

  ngOnInit(): void {
    this.sidebarService.collapse();
    this.route.queryParams.subscribe(params => {
      this.tableNo = params['tableLabel'] ?? (params['table'] ? `T${params['table']}` : '');
      this.tableName = params['tableName'] ?? this.tableNo;
      this.orderTypeId = params['orderType'] ? +params['orderType'] : null;
      this.orderTypeName = params['orderTypeName'] ?? '';
      this.branchId = params['branchId'] ? +params['branchId'] : null;
      this.mergedTables = params['mergedTables'] ? params['mergedTables'].split(',') : [];

      this.loadCategories();
      this.loadEnabledPaymentMethods();
      this.loadKotPrinters();
      if (this.tableNo) {
        this.loadExistingKots();
      }
    });
  }

  ngOnDestroy(): void {
    this.sidebarService.restore();
  }

  get isMerged(): boolean {
    return this.mergedTables.length > 1;
  }

  get mergedTablesDisplay(): string {
    return this.mergedTables.join(', ');
  }

  loadExistingKots(): void {
    const tables = this.isMerged ? this.mergedTables : [this.tableNo];

    // Backend accepts single tableNo per call, so fetch each table separately and combine
    const requests = tables.map(t => {
      let params = new HttpParams().set('tableNo', t);
      if (this.branchId) params = params.set('branchId', this.branchId);
      return this.http.get<any>(`${API_BASE_URL}/Kot/table-kots`, { params });
    });

    forkJoin(requests).subscribe({
      next: results => {
        const allKots: any[] = [];
        results.forEach(res => allKots.push(...(res.kots ?? [])));

        this.existingKots = allKots.map((k: any) => ({
          kotId: k.kotId,
          kotNo: k.kotNo,
          status: k.generateBillStatus ? 'Billed' : k.status,
          createdAt: new Date(k.createdAt),
          minutesElapsed: k.minutesElapsed,
          total: k.total,
          invoiceStatus: k.invoiceStatus ?? 'individual',
          customerName: k.customerName || 'Walk In',
          items: (k.items ?? []).map((i: any) => ({
            kotItemId: i.kotItemId,
            itemId: i.itemId,
            itemName: i.itemName,
            quantity: i.quantity,
            rate: i.rate,
            amount: i.amount,
            status: i.status,
            variantName: i.variantName
          }))
        }));

        // Auto-target the latest active KOT so items can be added immediately
        if (this.existingKots.length > 0 && !this.targetKotId) {
          const activeKots = this.existingKots.filter(
            k => k.status !== 'Billed' && k.status !== 'Cancelled'
          );
          if (activeKots.length > 0) {
            this.setTargetKot(activeKots[activeKots.length - 1]);
          }
        }
      }
    });
  }

  loadCategories(): void {
    let params = new HttpParams();
    if (this.branchId) params = params.set('branchId', this.branchId);

    this.http.get<KotCategory[]>(`${API_BASE_URL}/Kot/categories`, { params }).subscribe({
      next: cats => {
        this.categories = cats;
        this.isLoading = false;
        if (cats.length > 0) {
          this.selectCategory(cats[0].id);
        }
      },
      error: () => {
        this.errorMsg = 'Failed to load categories.';
        this.isLoading = false;
      }
    });
  }

  selectCategory(categoryId: number): void {
    this.selectedCategoryId = categoryId;
    this.searchTerm = '';
    this.currentItemPage = 1;
    this.loadItems();
  }

  loadItems(page = 1): void {
    if (this.selectedCategoryId === null) return;
    this.itemsLoading = true;

    let params = new HttpParams().set('page', page).set('pageSize', 30);
    if (this.searchTerm.trim()) params = params.set('search', this.searchTerm.trim());
    if (this.branchId) params = params.set('branchId', this.branchId);

    this.http.get<{ data: KotItem[]; totalPages: number }>(
      `${API_BASE_URL}/Kot/categories/${this.selectedCategoryId}/items`, { params }
    ).subscribe({
      next: res => {
        this.items = res.data ?? [];
        this.totalItemPages = res.totalPages ?? 1;
        this.currentItemPage = page;
        this.itemsLoading = false;
      },
      error: () => { this.itemsLoading = false; }
    });
  }

  onSearch(): void {
    if (this.searchTimeout) clearTimeout(this.searchTimeout);
    this.searchTimeout = setTimeout(() => this.loadItems(1), 350);
  }

  getImageUrl(imageUrl: string | null | undefined): string | null {
    if (!imageUrl) return null;
    return `${SERVER_BASE_URL}${imageUrl}`;
  }

  getItemDisplayName(item: KotItem): string {
    return (item.switchToRegionalLanguage && item.regionalName) ? item.regionalName : item.itemName;
  }

  getItemDisplayPrice(item: KotItem): number {
    if (!item.salesInclusive && item.tax > 0) {
      return item.salesRate * (1 + item.tax / 100);
    }
    return item.salesRate;
  }

  cartLine(item: KotItem): CartLine | undefined {
    return this.cart.find(l => l.item.id === item.id && !l.variantId);
  }

  cartCountForItem(item: KotItem): number {
    return this.cart.filter(l => l.item.id === item.id).reduce((s, l) => s + l.qty, 0);
  }

  addToCart(item: KotItem): void {
    if (item.hasVariants && item.variants && item.variants.length > 0) {
      this.openVariantSelector(item);
      return;
    }
    const line = this.cartLine(item);
    if (line) {
      line.qty++;
    } else {
      this.cart.push({ item, qty: 1, note: '', categoryId: this.selectedCategoryId ?? undefined });
    }
  }

  // ── Variant Selector ──

  openVariantSelector(item: KotItem): void {
    this.variantDialogItem = item;
    this.variantQuantities = {};

    let variants = [...(item.variants ?? [])];

    // For variantType 1 (Qty), base variant is already included from API
    this.dialogVariants = variants;

    // Pre-fill from cart
    this.dialogVariants.forEach(v => {
      const existing = this.cart.find(ci => ci.item.id === item.id && ci.variantId === v.id);
      this.variantQuantities[v.id] = existing ? existing.qty : 0;
    });

    this.showVariantSelector = true;
  }

  closeVariantSelector(): void {
    this.showVariantSelector = false;
    this.variantDialogItem = null;
    this.dialogVariants = [];
    this.variantQuantities = {};
  }

  changeVariantQty(variantId: number, delta: number): void {
    const current = this.variantQuantities[variantId] || 0;
    this.variantQuantities[variantId] = Math.max(0, current + delta);
  }

  hasAnyVariantSelected(): boolean {
    return Object.values(this.variantQuantities).some(qty => qty > 0);
  }

  getVariantDisplayPrice(v: KotItemVariant): number {
    let price: number;
    if (this.variantDialogItem?.variantType == 1 && v.id !== 0) {
      price = v.price;
    } else {
      price = v.saleRate ?? v.price;
    }
    const item = this.variantDialogItem;
    const tax = v.tax ?? item?.tax ?? 0;
    if (item && !item.salesInclusive && tax > 0) {
      return price * (1 + tax / 100);
    }
    return price;
  }

  addSelectedVariantsToCart(): void {
    if (!this.variantDialogItem) return;
    const item = this.variantDialogItem;

    for (const variant of this.dialogVariants) {
      const qty = this.variantQuantities[variant.id] || 0;
      if (qty <= 0) {
        // Remove from cart if quantity set to 0
        this.cart = this.cart.filter(ci => !(ci.item.id === item.id && ci.variantId === variant.id));
        continue;
      }

      const existing = this.cart.find(ci => ci.item.id === item.id && ci.variantId === variant.id);
      if (existing) {
        existing.qty = qty;
      } else {
        let effectiveRate: number;
        if (item.variantType == 1) {
          effectiveRate = variant.id === 0 ? item.salesRate : variant.price;
        } else {
          effectiveRate = variant.saleRate ?? variant.price;
        }

        const variantItem: KotItem = {
          ...item,
          salesRate: effectiveRate,
          tax: variant.tax ?? item.tax,
          stock: variant.stock
        };

        this.cart.push({
          item: variantItem,
          qty,
          note: '',
          categoryId: this.selectedCategoryId ?? undefined,
          variantId: variant.id === 0 ? null : variant.id,
          variantName: variant.name,
          multiplier: variant.multiplier
        });
      }
    }

    this.closeVariantSelector();
  }

  changeQty(line: CartLine, delta: number): void {
    line.qty += delta;
    if (line.qty <= 0) {
      this.cart = this.cart.filter(l => l !== line);
    }
  }

  removeLine(line: CartLine): void {
    this.cart = this.cart.filter(l => l !== line);
  }

  clearCart(): void {
    this.cart = [];
    this.kotNote = '';
  }

  onCustomerSearch(): void {
    if (this.customerSearchTimeout) clearTimeout(this.customerSearchTimeout);
    this.customerSearchTimeout = setTimeout(() => {
      if (!this.customersLoaded) {
        this.http.get<CustomerSearchResult[]>(`${API_BASE_URL}/customer`).subscribe({
          next: list => {
            this.allCustomers = list;
            this.customersLoaded = true;
            this.filterCustomers();
          }
        });
      } else {
        this.filterCustomers();
      }
    }, 300);
  }

  onCustomerFocus(): void {
    if (!this.customersLoaded) {
      this.http.get<CustomerSearchResult[]>(`${API_BASE_URL}/customer`).subscribe({
        next: list => {
          this.allCustomers = list;
          this.customersLoaded = true;
          this.filterCustomers();
        }
      });
    } else {
      this.filterCustomers();
    }
  }

  private filterCustomers(): void {
    const term = this.customerSearch.toLowerCase().trim();
    if (!term) {
      this.customerResults = this.allCustomers.slice(0, 10);
    } else {
      this.customerResults = this.allCustomers
        .filter(c =>
          c.name.toLowerCase().includes(term) ||
          (c.mobileNumber ?? '').includes(term)
        )
        .slice(0, 10);
    }
    this.showCustomerDropdown = this.customerResults.length > 0;
  }

  selectCustomer(c: CustomerSearchResult): void {
    this.customerName = c.name;
    this.customerSearch = c.name;
    this.selectedCustomerId = c.id;
    this.selectedCustomerMobile = c.mobileNumber ?? null;
    this.showCustomerDropdown = false;
    this.customerResults = [];
  }

  closeCustomerDropdown(): void {
    setTimeout(() => {
      this.showCustomerDropdown = false;
    }, 150);
  }

  walkIn(): void {
    this.customerName = 'Walk In';
    this.customerSearch = '';
    this.selectedCustomerId = null;
    this.selectedCustomerMobile = null;
    this.showCustomerDropdown = false;
    this.customerResults = [];
  }

  openAddCustomer(): void {
    this.addCustomerName = this.customerSearch.trim();
    this.addCustomerMobile = '';
    this.addCustomerError = '';
    this.showAddCustomerModal = true;
  }

  closeAddCustomer(): void {
    this.showAddCustomerModal = false;
  }

  submitAddCustomer(): void {
    if (!this.addCustomerName.trim() || !this.addCustomerMobile.trim()) return;
    this.addCustomerSubmitting = true;
    this.addCustomerError = '';

    this.http.post<any>(`${API_BASE_URL}/customer`, {
      name: this.addCustomerName.trim(),
      mobileNumber: this.addCustomerMobile.trim(),
      branchId: this.branchId ?? 0
    }).subscribe({
      next: res => {
        this.addCustomerSubmitting = false;
        this.customerName = res.name ?? this.addCustomerName.trim();
        this.customerSearch = this.customerName;
        this.selectedCustomerId = res.id ?? null;
        this.selectedCustomerMobile = this.addCustomerMobile.trim() || null;
        this.customersLoaded = false; // refresh list on next search
        this.closeAddCustomer();
      },
      error: () => {
        this.addCustomerSubmitting = false;
        this.addCustomerError = 'Failed to add customer. Please try again.';
      }
    });
  }

  setTargetKot(kot: ExistingKot): void {
    this.targetKotId = kot.kotId;
    this.targetKotNo = kot.kotNo;
  }

  clearTargetKot(): void {
    this.targetKotId = null;
    this.targetKotNo = '';
  }

  addItemsToKot(): void {
    if (!this.targetKotId || this.cart.length === 0) return;
    this.isSubmitting = true;
    this.errorMsg = '';

    const payload = {
      items: this.cart.map(l => ({
        itemId: l.item.id,
        quantity: l.qty,
        rate: l.item.salesRate,
        tax: l.item.tax ?? 0,
        amount: l.item.salesRate * l.qty,
        gstType: this.taxType === 'IGST' ? 'IGST' : (l.item.gstType ?? 'Exclusive'),
        note: l.note || null
      }))
    };

    this.http.post<{ success: boolean; kotNo: string; message: string }>(
      `${API_BASE_URL}/Kot/${this.targetKotId}/add-items`, payload
    ).subscribe({
      next: res => {
        this.isSubmitting = false;
        this.openPrintModal(res.kotNo, null);
        this.clearTargetKot();
      },
      error: () => {
        this.isSubmitting = false;
        this.errorMsg = 'Failed to add items to KOT. Please try again.';
      }
    });
  }

  statusDropdownIndex: number | null = null;

  toggleStatusDropdown(kotIndex: number): void {
    this.statusDropdownIndex = this.statusDropdownIndex === kotIndex ? null : kotIndex;
  }

  changeKotStatus(kotId: number, kotIndex: number, status: string): void {
    this.statusDropdownIndex = null;
    if (status === 'Completed' && !confirm('Mark this KOT as Complete? All items will be marked as Served.')) return;
    this.http.patch<{ success: boolean; message: string }>(
      `${API_BASE_URL}/Kot/${kotId}/status`, { status }
    ).subscribe({
      next: () => {
        this.existingKots[kotIndex].status = status;
        if (status === 'Completed') {
          this.existingKots[kotIndex].items.forEach(item => item.status = 'Served');
        }
      }
    });
  }

  // ── Cancel Item Modal ──
  cancelItemModal: {
    kotIndex: number;
    itemIndex: number;
    kotItemId: number;
    itemName: string;
    currentQty: number;
    rate: number;
    cancelQty: number;
    reason: string;
  } | null = null;
  cancelItemSubmitting = false;

  openCancelItemModal(kotIndex: number, itemIndex: number): void {
    const item = this.existingKots[kotIndex].items[itemIndex];
    this.cancelItemModal = {
      kotIndex,
      itemIndex,
      kotItemId: item.kotItemId,
      itemName: item.itemName + (item.variantName ? ` (${item.variantName})` : ''),
      currentQty: item.quantity,
      rate: item.rate,
      cancelQty: 1,
      reason: ''
    };
  }

  closeCancelItemModal(): void {
    this.cancelItemModal = null;
    this.cancelItemSubmitting = false;
  }

  changeCancelQty(delta: number): void {
    if (!this.cancelItemModal) return;
    const newQty = this.cancelItemModal.cancelQty + delta;
    if (newQty >= 1 && newQty <= this.cancelItemModal.currentQty) {
      this.cancelItemModal.cancelQty = newQty;
    }
  }

  confirmCancelItem(): void {
    if (!this.cancelItemModal || this.cancelItemSubmitting) return;
    this.cancelItemSubmitting = true;

    const { kotIndex, itemIndex, kotItemId, cancelQty, reason, itemName, rate } = this.cancelItemModal;
    const kotNo = this.existingKots[kotIndex].kotNo;

    this.http.patch<any>(
      `${API_BASE_URL}/Kot/items/${kotItemId}/cancel`,
      { cancelQuantity: cancelQty, reason: reason.trim() || null }
    ).subscribe({
      next: () => {
        this.activityTracking.logCancelKotItem(kotNo, itemName, reason.trim() || 'No reason');
        const item = this.existingKots[kotIndex].items[itemIndex];
        if (cancelQty >= item.quantity) {
          this.existingKots[kotIndex].items.splice(itemIndex, 1);
          if (this.existingKots[kotIndex].items.length === 0) {
            this.existingKots[kotIndex].status = 'Cancelled';
            if (this.targetKotId === this.existingKots[kotIndex].kotId) {
              this.targetKotId = null;
              this.targetKotNo = '';
            }
            this.loadExistingKots();
          }
        } else {
          item.quantity -= cancelQty;
          item.amount = item.rate * item.quantity;
        }
        this.existingKots[kotIndex].total = this.existingKots[kotIndex].items
          .reduce((sum, i) => sum + (i.rate * i.quantity), 0);

        this.closeCancelItemModal();
        this.openCancelPrintModal(kotNo, [{ itemName, quantity: cancelQty, rate }]);
      },
      error: () => {
        this.cancelItemSubmitting = false;
      }
    });
  }

  cancelKot(kotId: number, kotIndex: number): void {
    const kot = this.existingKots[kotIndex];
    if (kot.items.some(item => item.status === 'Served')) {
      alert('Cannot delete this KOT — one or more items have already been served.');
      return;
    }
    if (!confirm('Are you sure you want to cancel this KOT?')) return;
    const cancelledItems = kot.items.map(i => ({ itemName: i.itemName, quantity: i.quantity, rate: i.rate }));
    const kotNo = kot.kotNo;
    this.http.patch<{ success: boolean; message: string }>(
      `${API_BASE_URL}/Kot/${kotId}/status`, { status: 'Cancelled' }
    ).subscribe({
      next: () => {
        this.activityTracking.logCancelKot(kotNo, 'Full KOT cancelled');
        if (this.targetKotId === kotId) {
          this.targetKotId = null;
          this.targetKotNo = '';
        }
        this.loadExistingKots();
        this.openCancelPrintModal(kotNo, cancelledItems);
      }
    });
  }

  generateBillForKot(kotId: number, kotIndex: number): void {
    this.http.post<{
      success: boolean; message: string; billNo?: string; kotNo?: string;
      customerName?: string; tablNo?: string; orderTypeName?: string;
      waiterName?: string; kotNote?: string;
      subtotal: number; tax: number; total: number;
      discount: number; invoiceDiscountPercent: number;
      billDates?: string; createdAt?: string;
      items: { itemName: string; variantName?: string; quantity: number; rate: number; amount: number; taxPercent: number; tax: number; note?: string }[];
    }>(
      `${API_BASE_URL}/Kot/generate-bill`, { kotId, generateBillStatus: true }
    ).subscribe({
      next: res => {
        this.existingKots[kotIndex].status = 'Billed';
        if (res.billNo && res.items?.length) {
          this.printBillToDefaultPrinter(res);
        }
      }
    });
  }

  private buildPayload(includePayment: boolean): object {
    return {
      customerName: this.customerName || 'Walk-in',
      customerId: this.selectedCustomerId ?? null,
      branchId: this.branchId,
      orderTypeId: this.orderTypeId,
      tableNo: this.isMerged ? this.mergedTables : (this.tableNo ? [this.tableNo] : []),
      subtotal: this.subtotal,
      tax: this.totalTax,
      total: this.total,
      billDate: new Date().toISOString(),
      taxType: this.taxType,
      invoiceDiscountPercent: this.invoiceDiscountPercent ?? 0,
      kotNote: this.kotNote.trim() || null,
      ...(includePayment ? {
        paymentMethod: this.paymentMethod,
        paymentDetails: this.paymentMethod === 'Split Payment'
          ? this.splitEntries.filter(e => e.amount && e.amount > 0).map(e => ({ paymentMethod: e.method, amount: e.amount }))
          : [{ paymentMethod: this.paymentMethod, amount: this.total }],
        cashGiven: this.paymentMethod === 'Cash' ? (this.cashGiven ?? 0) : 0
      } : {}),
      items: this.cart.map(l => ({
        itemId: l.item.id,
        quantity: l.qty,
        rate: l.item.salesRate,
        tax: l.item.tax ?? 0,
        amount: l.item.salesRate * l.qty,
        gstType: this.taxType === 'IGST' ? 'IGST' : (l.item.gstType ?? 'Exclusive'),
        note: l.note || null,
        variantId: l.variantId ?? null,
        variantName: l.variantName ?? null,
        multiplier: l.multiplier ?? 1
      }))
    };
  }

  generateKot(): void {
    if (this.cart.length === 0) return;
    this.isSubmitting = true;
    this.errorMsg = '';

    this.http.post<{ success: boolean; kotId: number; kotNo: string; message: string }>(
      `${API_BASE_URL}/Kot/generate-kot`, this.buildPayload(false)
    ).subscribe({
      next: res => {
        this.isSubmitting = false;
        this.openPrintModal(res.kotNo, null);

        if (this.printMode === 'service') {
          this.triggerKotPrint(res.kotId);
        }
      },
      error: () => {
        this.isSubmitting = false;
        this.errorMsg = 'Failed to generate KOT. Please try again.';
      }
    });
  }

  /** Future: sends print job to Local Print Service via backend API */
  private triggerKotPrint(kotId: number): void {
    this.http.post(`${API_BASE_URL}/Kot/print`, {
      kotId,
      branchId: this.branchId
    }).subscribe({
      next: () => {},
      error: () => console.warn('KOT print request failed — printers may not be configured.')
    });
  }

  quickBill(): void {
    if (this.cart.length === 0) return;

    if (this.paymentMethod === 'Credit' && !this.selectedCustomerId) {
      this.toast.warning('Customer is required for credit sales');
      return;
    }

    this.isSubmitting = true;
    this.errorMsg = '';

    const isCOD = this.isDelivery && this.paymentMethod === 'Cash on Delivery';
    const endpoint = this.isDelivery ? 'quick-bill-delivery' : 'quick-bill';
    const payload = this.buildPayload(!isCOD);

    this.http.post<{ success: boolean; kotNo: string; billNo: string; message: string }>(
      `${API_BASE_URL}/Kot/${endpoint}`, payload
    ).subscribe({
      next: res => {
        this.isSubmitting = false;
        if (isCOD) {
          this.toast.success(`Delivery order ${res.kotNo} placed (Cash on Delivery)`);
          this.openPrintModal(res.kotNo, null);
        } else {
          this.openPrintModal(res.kotNo, res.billNo);
        }
      },
      error: () => {
        this.isSubmitting = false;
        this.errorMsg = 'Failed to process Quick Bill. Please try again.';
      }
    });
  }

  private openPrintModal(kotNo: string, billNo: string | null): void {
    this.printModal = {
      kotNo,
      billNo,
      tableNo: this.tableNo,
      tableName: this.tableName,
      date: new Date(),
      lines: [...this.cart],
      note: this.kotNote.trim(),
      subtotal: this.subtotal,
      tax: this.totalTax,
      total: this.total,
      paymentMethod: billNo ? this.paymentMethod : null,
      printType: 'generate'
    };
    this.buildPrinterGroups(this.printModal.lines);
    this.cart = [];
    this.kotNote = '';
    this.loadExistingKots();
  }

  private openCancelPrintModal(kotNo: string, items: { itemName: string; quantity: number; rate: number }[]): void {
    const lines: CartLine[] = items.map(i => ({
      item: { id: 0, itemName: i.itemName, salesRate: i.rate, tax: 0, gstType: '', stock: 0, hasVariants: false } as KotItem,
      qty: i.quantity,
      note: ''
    }));
    this.printModal = {
      kotNo,
      billNo: null,
      tableNo: this.tableNo,
      tableName: this.tableName,
      date: new Date(),
      lines,
      note: '',
      subtotal: lines.reduce((s, l) => s + l.item.salesRate * l.qty, 0),
      tax: 0,
      total: lines.reduce((s, l) => s + l.item.salesRate * l.qty, 0),
      paymentMethod: null,
      printType: 'cancel'
    };
    this.buildPrinterGroups(lines);
  }

  private buildPrinterGroups(lines: CartLine[]): void {
    if (!this.localServiceOnline || this.allPrinters.length === 0) {
      this.printerGroups = [];
      return;
    }

    const grouped = new Map<number, CartLine[]>();
    for (const line of lines) {
      const catId = line.categoryId ?? 0;
      if (!grouped.has(catId)) grouped.set(catId, []);
      grouped.get(catId)!.push(line);
    }

    const printerJobs = new Map<string, CartLine[]>();
    let unmatchedLines: CartLine[] = [];

    for (const [catId, catLines] of grouped) {
      const printer = this.kotPrinters.find(p =>
        p.isKot && p.assignedCategories.some(c => c.categoryId === catId)
      );
      if (printer) {
        const key = printer.name;
        if (!printerJobs.has(key)) printerJobs.set(key, []);
        printerJobs.get(key)!.push(...catLines);
      } else {
        unmatchedLines.push(...catLines);
      }
    }

    // Default printer = fallback for unassigned categories
    if (unmatchedLines.length > 0) {
      const defaultPrinter = this.allPrinters.find(p => p.isDefault);
      if (defaultPrinter) {
        printerJobs.set(defaultPrinter.name, unmatchedLines);
      } else if (this.kotPrinters.length > 0) {
        const firstKot = this.kotPrinters[0];
        if (!printerJobs.has(firstKot.name)) printerJobs.set(firstKot.name, []);
        printerJobs.get(firstKot.name)!.push(...unmatchedLines);
      }
    }

    // Print All printer = gets ALL items
    const printAllPrinter = this.allPrinters.find(p => p.isPrintAll);
    if (printAllPrinter) {
      printerJobs.set(printAllPrinter.name, [...lines]);
    }

    this.printerGroups = Array.from(printerJobs.entries()).map(([printerName, pLines]) => ({
      printerName,
      lines: pLines
    }));
  }

  printKot(): void {
    if (!this.printModal) { globalThis.print(); return; }
    this.routeKotPrint(this.printModal.lines).then(routed => {
      if (!routed) globalThis.print();
    });
  }

  printKitchenKot(): void {
    this.activePrintSlip = 'kitchen';
    if (!this.printModal) { setTimeout(() => globalThis.print(), 100); return; }
    this.routeKotPrint(this.printModal.lines).then(routed => {
      if (!routed) setTimeout(() => globalThis.print(), 100);
    });
  }

  printCustomerBill(): void {
    this.activePrintSlip = 'bill';
    if (this.printModal) {
      this.printBillFromModal();
    } else {
      setTimeout(() => globalThis.print(), 100);
    }
  }

  /** Print both Kitchen KOT and Customer Bill in sequence */
  printBoth(): void {
    this.activePrintSlip = 'kitchen';
    const printKitchen = (): Promise<void> => {
      if (!this.printModal) { globalThis.print(); return Promise.resolve(); }
      return this.routeKotPrint(this.printModal.lines).then(routed => {
        if (!routed) globalThis.print();
      });
    };

    printKitchen().then(() => {
      setTimeout(() => {
        this.activePrintSlip = 'bill';
        if (this.printModal) {
          this.printBillFromModal();
        } else {
          setTimeout(() => globalThis.print(), 200);
        }
      }, 500);
    });
  }

  private printBillFromModal(): void {
    if (!this.printModal) return;
    const bill = {
      billNo: this.printModal.billNo ?? undefined,
      kotNo: this.printModal.kotNo,
      customerName: this.customerName,
      orderTypeName: this.orderTypeName,
      kotNote: this.printModal.note,
      subtotal: this.printModal.subtotal,
      tax: this.printModal.tax,
      total: this.printModal.total,
      discount: 0,
      invoiceDiscountPercent: this.invoiceDiscountPercent ?? 0,
      items: this.printModal.lines.map(l => ({
        itemName: l.item.itemName,
        quantity: l.qty,
        rate: l.item.salesRate,
        amount: l.item.salesRate * l.qty,
        taxPercent: l.item.tax ?? 0,
        tax: (l.item.salesRate * l.qty * (l.item.tax ?? 0)) / 100,
      }))
    };
    if (this.invoiceDiscountPercent && this.invoiceDiscountPercent > 0) {
      bill.discount = (bill.subtotal * this.invoiceDiscountPercent) / 100;
    }
    this.printBillToDefaultPrinter(bill);
  }

  /**
   * Route KOT lines to category-assigned printers via Local Print Service.
   * Returns true if at least one print job was sent; false if fallback is needed.
   */
  private async routeKotPrint(lines: CartLine[]): Promise<boolean> {
    if (!this.localServiceOnline || this.allPrinters.length === 0 || !this.printModal) return false;

    // Group lines by categoryId
    const grouped = new Map<number, CartLine[]>();
    for (const line of lines) {
      const catId = line.categoryId ?? 0;
      if (!grouped.has(catId)) grouped.set(catId, []);
      grouped.get(catId)!.push(line);
    }

    // Build printer → lines mapping
    const printerJobs = new Map<PrinterDto, CartLine[]>();
    let unmatchedLines: CartLine[] = [];

    for (const [catId, catLines] of grouped) {
      // Find a KOT printer that has this category assigned
      const printer = this.kotPrinters.find(p =>
        p.isKot && p.assignedCategories.some(c => c.categoryId === catId)
      );
      if (printer) {
        if (!printerJobs.has(printer)) printerJobs.set(printer, []);
        printerJobs.get(printer)!.push(...catLines);
      } else {
        unmatchedLines.push(...catLines);
      }
    }

    // Default printer = fallback for unassigned categories
    if (unmatchedLines.length > 0) {
      const defaultPrinter = this.allPrinters.find(p => p.isDefault && p.isActive);
      if (defaultPrinter) {
        printerJobs.set(defaultPrinter, unmatchedLines);
      } else if (this.kotPrinters.length > 0) {
        const firstKot = this.kotPrinters[0];
        if (!printerJobs.has(firstKot)) printerJobs.set(firstKot, []);
        printerJobs.get(firstKot)!.push(...unmatchedLines);
      }
    }

    // Print All printer = gets ALL items
    const printAllPrinter = this.allPrinters.find(p => p.isPrintAll && p.isActive);
    if (printAllPrinter) {
      printerJobs.set(printAllPrinter, [...lines]);
    }

    if (printerJobs.size === 0) return false;

    // Send print jobs
    let sent = false;
    const succeeded: string[] = [];
    const failed: string[] = [];
    for (const [printer, jobLines] of printerJobs) {
      const html = this.buildKotSlipHtml(jobLines, printer.name);
      try {
        const result = await firstValueFrom(this.localPrint.printHtml(html, printer.address || printer.name));
        if (result.success) {
          sent = true;
          succeeded.push(printer.name);
        } else {
          failed.push(printer.name);
          console.warn(`Print failed for ${printer.name}: ${result.error}`);
        }
      } catch {
        failed.push(printer.name);
        console.warn(`Failed to print to ${printer.name}`);
      }
    }
    if (succeeded.length > 0) {
      this.toast.success(`Printed to: ${succeeded.join(', ')}`);
    }
    if (failed.length > 0) {
      this.toast.error(`Print failed for: ${failed.join(', ')}`);
    }
    return sent;
  }

  /**
   * Build a minimal KOT slip HTML string for a subset of lines.
   */
  private buildKotSlipHtml(lines: CartLine[], printerLabel: string): string {
    const pm = this.printModal!;
    const isCancel = pm.printType === 'cancel';
    const title = isCancel ? 'KOT CANCELLED' : 'KOT — KITCHEN';
    const rows = lines.map(l =>
      `<tr><td>${this.getItemDisplayName(l.item)}</td><td style="text-align:right">x${l.qty}</td></tr>`
    ).join('');

    return `
      <div style="font-family:monospace;width:100%;font-size:12px;">
        <h3 style="text-align:center;margin:0">${title}</h3>
        <p style="text-align:center;margin:2px 0">KOT No: ${pm.kotNo}</p>
        ${pm.tableNo ? `<p style="text-align:center;margin:2px 0">Table: ${pm.tableName || pm.tableNo}</p>` : ''}
        ${this.isTakeaway ? `<p style="text-align:center;margin:2px 0">${this.orderTypeName || 'Takeaway'}</p>` : ''}
        <p style="text-align:center;margin:2px 0">${new Date(pm.date).toLocaleDateString('en-GB')}</p>
        ${this.loggedInUser ? `<p style="text-align:center;margin:2px 0">By: ${this.loggedInUser}</p>` : ''}
        <p style="text-align:center;margin:2px 0;font-size:10px">[${printerLabel}]</p>
        <hr/>
        <table style="width:100%;border-collapse:collapse">
          <thead><tr><th style="text-align:left">Item</th><th style="text-align:right">Qty</th></tr></thead>
          <tbody>${rows}</tbody>
        </table>
        <hr/>
        ${pm.note ? `<p style="font-size:11px">Note: ${pm.note}</p>` : ''}
      </div>
    `;
  }

  private printBillToDefaultPrinter(bill: {
    billNo?: string; kotNo?: string; customerName?: string;
    orderTypeName?: string; kotNote?: string;
    subtotal: number; tax: number; total: number;
    discount: number; invoiceDiscountPercent: number;
    billDates?: string; createdAt?: string;
    items: { itemName: string; variantName?: string; quantity: number; rate: number; amount: number; taxPercent: number; tax: number; note?: string }[];
  }): void {
    const html = this.buildBillSlipHtml(bill);

    const receiptPrinter = this.cashPrinter || this.defaultPrinter;
    if (!this.localServiceOnline || !receiptPrinter) {
      this.browserPrintHtml(html);
      return;
    }

    const printerTarget = receiptPrinter.address || receiptPrinter.name;
    this.localPrint.printHtml(html, printerTarget).subscribe({
      next: result => {
        if (result.success) {
          this.toast.success(`Bill printed to: ${receiptPrinter.name}`);
        } else {
          this.toast.warning('Print service failed, opening browser print...');
          this.browserPrintHtml(html);
        }
      },
      error: () => {
        this.toast.warning('Print service unreachable, opening browser print...');
        this.browserPrintHtml(html);
      }
    });
  }

  private browserPrintHtml(html: string): void {
    const iframe = document.createElement('iframe');
    iframe.style.cssText = 'position:fixed;right:0;bottom:0;width:0;height:0;border:none;';
    document.body.appendChild(iframe);
    const doc = iframe.contentWindow?.document;
    if (!doc) { document.body.removeChild(iframe); return; }
    doc.open();
    doc.write(html);
    doc.close();
    setTimeout(() => {
      iframe.contentWindow!.focus();
      iframe.contentWindow!.print();
      setTimeout(() => { if (iframe.parentNode) document.body.removeChild(iframe); }, 1000);
    }, 300);
  }

  private buildBillSlipHtml(bill: {
    billNo?: string; kotNo?: string; customerName?: string;
    orderTypeName?: string; kotNote?: string;
    subtotal: number; tax: number; total: number;
    discount: number; invoiceDiscountPercent: number;
    billDates?: string; createdAt?: string;
    items: { itemName: string; variantName?: string; quantity: number; rate: number; amount: number; taxPercent: number; tax: number; note?: string }[];
  }): string {
    const date = bill.billDates || bill.createdAt
      ? new Date(bill.billDates || bill.createdAt!).toLocaleDateString('en-GB')
      : new Date().toLocaleDateString('en-GB');

    const rows = bill.items.map(i => {
      const name = i.variantName ? `${i.itemName} (${i.variantName})` : i.itemName;
      return `<tr>
        <td>${name}</td>
        <td style="text-align:center">x${i.quantity}</td>
        <td style="text-align:right">${i.rate.toFixed(2)}</td>
        <td style="text-align:right">${i.amount.toFixed(2)}</td>
      </tr>`;
    }).join('');

    const discountLine = bill.discount > 0
      ? `<p style="display:flex;justify-content:space-between;margin:2px 0"><span>Discount (${bill.invoiceDiscountPercent}%)</span><span>-${bill.discount.toFixed(2)}</span></p>`
      : '';

    const taxLine = bill.tax > 0
      ? `<p style="display:flex;justify-content:space-between;margin:2px 0"><span>Tax</span><span>${bill.tax.toFixed(2)}</span></p>`
      : '';

    return `
      <div style="font-family:monospace;width:100%;font-size:12px;">
        <h3 style="text-align:center;margin:0">BILL</h3>
        ${bill.billNo ? `<p style="text-align:center;margin:2px 0">Bill No: ${bill.billNo}</p>` : ''}
        ${bill.kotNo ? `<p style="text-align:center;margin:2px 0">KOT No: ${bill.kotNo}</p>` : ''}
        ${this.tableNo ? `<p style="text-align:center;margin:2px 0">Table: ${this.tableName || this.tableNo}</p>` : ''}
        ${bill.orderTypeName ? `<p style="text-align:center;margin:2px 0">${bill.orderTypeName}</p>` : ''}
        <p style="text-align:center;margin:2px 0">Date: ${date}</p>
        ${bill.customerName && bill.customerName !== 'Walk-in' ? `<p style="text-align:center;margin:2px 0">Customer: ${bill.customerName}</p>` : ''}
        <hr/>
        <table style="width:100%;border-collapse:collapse">
          <thead><tr>
            <th style="text-align:left">Item</th>
            <th style="text-align:center">Qty</th>
            <th style="text-align:right">Rate</th>
            <th style="text-align:right">Amt</th>
          </tr></thead>
          <tbody>${rows}</tbody>
        </table>
        <hr/>
        <p style="display:flex;justify-content:space-between;margin:2px 0"><span>Subtotal</span><span>${bill.subtotal.toFixed(2)}</span></p>
        ${discountLine}
        ${taxLine}
        <p style="display:flex;justify-content:space-between;margin:2px 0;font-weight:bold;font-size:14px"><span>Total</span><span>${bill.total.toFixed(2)}</span></p>
        <hr/>
        ${bill.kotNote ? `<p style="font-size:11px">Note: ${bill.kotNote}</p>` : ''}
        <p style="text-align:center;margin:6px 0;font-size:10px">Thank you!</p>
      </div>
    `;
  }

  private loadKotPrinters(): void {
    if (!this.branchId) return;
    this.printerApi.getByBranch(this.branchId).subscribe({
      next: printers => {
        this.allPrinters = printers.filter(p => p.isActive);
        this.kotPrinters = this.allPrinters.filter(p => p.isKot);
        this.defaultPrinter = this.allPrinters.find(p => p.isDefault) ?? null;
        this.cashPrinter = this.allPrinters.find(p => p.isCash) ?? null;
      },
      error: () => { this.kotPrinters = []; this.defaultPrinter = null; this.cashPrinter = null; this.allPrinters = []; }
    });
    this.localPrint.checkHealth().subscribe({
      next: () => { this.localServiceOnline = true; },
      error: () => { this.localServiceOnline = false; }
    });
  }

  // ── Split Payment ─────────────────────────────────────

  private loadEnabledPaymentMethods(): void {
    this.paymentServicesService.getPaymentServices(this.branchId ?? undefined).subscribe({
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

  selectPaymentMethod(pm: string): void {
    if (pm === 'Split') {
      this.openSplitModal();
    } else {
      this.paymentMethod = pm;
      this.splitEntries = [];
      this.cashGiven = null;
    }
  }

  openSplitModal(): void {
    this.splitError = '';
    this.splitEntries = this.enabledMethods.map(m => ({ method: m, amount: null }));
    this.showSplitModal = true;
  }

  closeSplitModal(): void {
    this.showSplitModal = false;
  }

  get splitTotal(): number {
    return this.splitEntries.reduce((s, e) => s + (e.amount || 0), 0);
  }

  get splitRemaining(): number {
    return this.total - this.splitTotal;
  }

  confirmSplit(): void {
    const filled = this.splitEntries.filter(e => e.amount && e.amount > 0);
    if (filled.length < 2) {
      this.splitError = 'Enter amounts for at least 2 payment methods.';
      return;
    }
    if (Math.abs(this.splitRemaining) > 0.01) {
      this.splitError = 'Total must equal bill amount (₹' + this.total.toFixed(2) + ').';
      return;
    }
    this.splitError = '';
    this.paymentMethod = 'Split Payment';
    this.showSplitModal = false;
  }

  closePrintModal(): void {
    const isCancel = this.printModal?.printType === 'cancel';
    this.printModal = null;
    if (!isCancel) {
      const queryParams: Record<string, any> = {};
      if (this.orderTypeId) queryParams['orderType'] = this.orderTypeId;
      if (this.orderTypeName) queryParams['orderTypeName'] = this.orderTypeName;
      this.router.navigate(['/app/kot/tables'], { queryParams });
    }
  }

  // ── Order Type & Table Pickers ──────────────────────────

  openOrderTypePicker(): void {
    if (this.showOrderTypePicker) {
      this.showOrderTypePicker = false;
      return;
    }
    this.showTablePicker = false;
    if (this.availableOrderTypes.length === 0) {
      this.http.get<OrderTypeDto[]>(`${API_BASE_URL}/OrderType`).subscribe({
        next: types => {
          this.availableOrderTypes = types
            .filter(o => o.isActive)
            .sort((a, b) => a.sortOrder - b.sortOrder);
          this.showOrderTypePicker = true;
        }
      });
    } else {
      this.showOrderTypePicker = true;
    }
  }

  selectNewOrderType(ot: OrderTypeDto): void {
    this.orderTypeId = ot.id;
    this.orderTypeName = ot.name;
    this.showOrderTypePicker = false;

    const tableless = ['takeaway', 'delivery', 'quick bill', 'quickbill'];
    if (tableless.includes(ot.name.toLowerCase().trim())) {
      // Clear table state so isTakeaway becomes true
      this.tableNo = '';
      this.tableName = '';
      this.showTablePicker = false;
      this.existingKots = [];
      this.targetKotId = null;
      this.targetKotNo = '';
    } else if (!this.tableNo) {
      // Table-based order type with no table selected: auto-open table picker
      this.showTablePicker = false;
      this.openTablePicker();
    }
  }

  openTablePicker(): void {
    if (this.showTablePicker) {
      this.showTablePicker = false;
      return;
    }
    this.showOrderTypePicker = false;
    if (this.availableTables.length === 0) {
      this.companyService.getBranches().subscribe({
        next: branches => {
          const branch = this.branchId
            ? branches.find(b => b.id === this.branchId)
            : branches.find(b => b.status === 'Active' && b.tableCount > 0) ?? branches.find(b => b.tableCount > 0);
          const count = branch?.tableCount ?? 0;
          if (!this.branchId && branch) {
            this.branchId = branch.id;
          }
          this.availableTables = Array.from({ length: count }, (_, i) => ({
            label: `T${i + 1}`,
            number: i + 1,
            tableName: `T${i + 1}`,
            tableType: ''
          }));
          // Load real table names from BranchTable API
          if (branch) {
            this.http.get<any>(`${API_BASE_URL}/BranchTable/${branch.id}`).subscribe({
              next: (res: any) => {
                const tables: any[] = res?.tables ?? [];
                this.availableTables = this.availableTables.map(t => {
                  const bt = tables.find((bt: any) => bt.tableNo === t.label);
                  return { ...t, tableName: bt?.tableName || t.tableName, tableType: bt?.tableType || '' };
                });
              }
            });
          }
          this.tableSearchTerm = '';
          this.showTablePicker = true;
        }
      });
    } else {
      this.tableSearchTerm = '';
      this.showTablePicker = true;
    }
  }

  get filteredPickerTables(): { label: string; number: number; tableName: string; tableType: string }[] {
    let result = this.availableTables;
    // Filter by order type (Dine In / Dine In AC)
    if (this.orderTypeName) {
      const otName = this.orderTypeName.toLowerCase().trim();
      const isDineIn = otName === 'dine in' || otName === 'dinein';
      const isDineInAc = otName === 'dine in ac' || otName === 'dineinac';
      if (isDineIn || isDineInAc) {
        result = result.filter(t => {
          const type = (t.tableType || '').toLowerCase().trim();
          return isDineInAc ? (type === 'dine in ac' || type === 'dineinac') : (type === 'dine in' || type === 'dinein' || type === '');
        });
      }
    }
    if (!this.tableSearchTerm.trim()) return result;
    const term = this.tableSearchTerm.toLowerCase();
    return result.filter(t => t.label.toLowerCase().includes(term) || t.tableName.toLowerCase().includes(term));
  }

  selectNewTable(table: { label: string; number: number; tableName: string; tableType: string }): void {
    this.tableNo = table.label;
    this.tableName = table.tableName || table.label;
    this.showTablePicker = false;
    this.existingKots = [];
    this.targetKotId = null;
    this.targetKotNo = '';
    this.loadExistingKots();
  }

  // ── Merge KOTs ──────────────────────────────────────

  get mergeableKots(): ExistingKot[] {
    return this.existingKots.filter(k => k.status === 'Completed');
  }

  toggleMergeKotMode(): void {
    this.isMergeKotMode = !this.isMergeKotMode;
    this.mergeKotIds.clear();
  }

  isMergeKotSelected(kotId: number): boolean {
    return this.mergeKotIds.has(kotId);
  }

  toggleMergeKot(kotId: number): void {
    if (this.mergeKotIds.has(kotId)) {
      this.mergeKotIds.delete(kotId);
    } else {
      this.mergeKotIds.add(kotId);
    }
  }

  get canMergeKots(): boolean {
    return this.mergeKotIds.size >= 2;
  }

  confirmMergeKots(): void {
    if (!this.canMergeKots) return;
    const kotNos = this.existingKots
      .filter(k => this.mergeKotIds.has(k.kotId))
      .map(k => k.kotNo)
      .join(', ');
    if (!confirm(`Merge KOTs ${kotNos}? The first selected KOT will be the primary.`)) return;

    this.isMergingKots = true;
    this.errorMsg = '';

    this.http.post<{ success: boolean; message: string; primaryKotNo?: string }>(
      `${API_BASE_URL}/Kot/merge-kots`,
      { kotIds: Array.from(this.mergeKotIds) }
    ).subscribe({
      next: res => {
        this.isMergingKots = false;
        if (res.success) {
          this.successMsg = res.message;
          this.isMergeKotMode = false;
          this.mergeKotIds.clear();
          this.loadExistingKots();
        } else {
          this.errorMsg = res.message;
        }
      },
      error: () => {
        this.isMergingKots = false;
        this.errorMsg = 'Failed to merge KOTs. Please try again.';
      }
    });
  }

  unmergeKot(kotId: number): void {
    if (!confirm('Unmerge this KOT? All secondary KOTs will be restored.')) return;

    this.http.post<{ success: boolean; message: string }>(
      `${API_BASE_URL}/Kot/${kotId}/unmerge`, {}
    ).subscribe({
      next: res => {
        if (res.success) {
          this.successMsg = res.message;
          this.loadExistingKots();
        } else {
          this.errorMsg = res.message;
        }
      },
      error: () => {
        this.errorMsg = 'Failed to unmerge KOT. Please try again.';
      }
    });
  }

  goBack(): void {
    this.router.navigate(['/app/kot/tables']);
  }
}
