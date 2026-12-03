import { Component, OnInit, OnDestroy, TemplateRef, ViewChild, ElementRef } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, Router } from '@angular/router';
import { PosService } from '../../../services/pos.service';
import { MasterService } from '../../../master/services/master.service';
import { PaymentMethod } from '../../../services/payment-method.enum';
import { SERVER_BASE_URL } from '../../../shared/constants/api.constants';
import { PermissionService } from '../../../users/services/permission.service';
import { GeneralSettingsService } from '../../../settings/services/general-settings.service';
import { ReceiptPrintService } from '../../../shared/services/receipt-print.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';
import { PaymentServicesService } from '../../../settings/services/payment-services.service';
import { QuotationService } from '../quotation/quotation.service';
import { SidebarService } from '../../../shared/services/sidebar.service';

import { BranchSubscription, SubscriptionService } from '../../../profile/services/subscription.service';

// DTO for invoice API response (edit invoice)
export interface InvoiceItemDto {
  itemId: number;
  itemName: string;
  regionalName?: string | null;
  hsnCode?: string;
  quantity: number;
  returnedQuantity?: number;
  mrp?: number;
  rate: number;
  savings?: number;
  discountPercent?: number;
  taxPercent?: number;
  tax?: number;
  amount?: number;
  variantId?: number | null;
  multiplier?: number;
  variantName?: string | null;
  gstType?: string;
}

export interface InvoiceResponseDto {
  id: number;
  customerId: number;
  customerName: string;
  customerPhone?: string;
  billNo: string;
  billDates: string;
  branchId: number;
  branchName?: string;
  paymentMethod: string;
  paymentDetails?: any;
  subtotal: number;
  tax: number;
  total: number;
  discount?: number;
  invoiceDiscountPercent?: number;
  taxType?: string;
  cgstAmount?: number;
  sgstAmount?: number;
  igstAmount?: number;
  cashGiven?: number;
  balanceGiven?: number;
  totalInWords?: string;
  status?: number;
  createdByUserId?: string;
  createdByUserName?: string;
  createdByUserEmail?: string;
  totalSavings?: number;
  items: InvoiceItemDto[];
  storeDetails?: any;
  barcodeData?: string;
  qrCodeData?: string | null;
}

/**
 * Interface for POS item - maps to /api/items response
 * Uses itemName (not name) and salesRate (not price) from API
 */
export interface PosItemVariant {
  id: number;
  name: string;
  multiplier: number;
  price: number;
  saleRate: number;
  purchaseRate: number;
  mrp: number;
  tax: number;
  stock: number;
  barcode?: string | null;
  serialNumberAvailable?: boolean;
  serialNumbers?: string[] | null;
}

export interface PosItem {
  id: number;
  itemName: string;      // API field: itemName
  barcode: string;
  salesRate: number;     // API field: salesRate (used as price)
  stock: number;
  tax?: number;          // Item tax percentage for sale calculation
  gstType?: string;      // GST type: Inclusive/Exclusive
  salesInclusive?: boolean;  // If true, salesRate includes tax
  icon?: string;
  imageUrl?: string | null;  // Item image URL from API
  branchId?: number;     // Branch ID for walk-in sales
  categoryId?: number;   // Category ID for filtering
  categoryName?: string; // Category name from API
  mrp?: number;          // Maximum retail price
  hasVariants?: boolean;
  variantType?: number | string | null;
  baseUnit?: string;     // Base unit for variantType 1 (e.g., "kg")
  variants?: PosItemVariant[];
  saleGstType?: string | null;
  regionalName?: string | null;
  switchToRegionalLanguage?: boolean;
  negativeStockEntry?: boolean;
  serialNumberAvailable?: boolean;
  serialNumbers?: string[] | null;
}

/**
 * Interface for POS customer - maps to /api/Pos/customers response
 * Includes branchId needed for sale request
 */
export interface PosCustomer {
  id: number;
  name: string;
  branchId: number;      // Required for sale API request
}

export interface SaleResult {
  success: boolean;
  message: string;
  saleId: number;
  billNo?: string;
}

@Component({
  selector: 'app-pos-sales',
  standalone: false,
  templateUrl: './pos-sales.component.html',
  styleUrl: './pos-sales.component.scss'
})
export class PosSalesComponent implements OnInit, OnDestroy {
  @ViewChild('variantSelectorDialog') variantSelectorDialog!: TemplateRef<unknown>;
  @ViewChild('splitPaymentDialog') splitPaymentDialog!: TemplateRef<unknown>;
  @ViewChild('itemsContainer') itemsContainer!: ElementRef<HTMLElement>;

  showWarning: string | null = null;
  public PaymentMethod = PaymentMethod;
  items: PosItem[] = [];
  filteredItems: PosItem[] = [];
  customers: PosCustomer[] = [];
  branches: any[] = [];
  categories: any[] = [];
  selectedBranchId: number | null = null;
  selectedCategoryId: number | null = null;
  cart: { item: PosItem, quantity: number, variantId?: number | null, variantName?: string | null, multiplier?: number, discountPercent: number, customRate?: number | null, selectedSerialNumbers?: string[] }[] = [];
  selectedCustomerId: number | null = null;
  searchTerm: string = '';
  paymentMethod: PaymentMethod = PaymentMethod.Cash;
  taxType: string = 'GST';
  subtotal: number = 0;
  tax: number = 0;
  invoiceDiscountPercent: number = 0;
  discountAmount: number = 0;
  total: number = 0;
  cashGiven: number = 0;
  balance: number = 0;
  saleResult: SaleResult | null = null;
  showInvoice = false;
  invoiceBillNo: string = '';
  toastMessage: string = '';
  private toastTimeout: any;
  isHolding = false;
  branchSubscriptions: BranchSubscription[] = [];

  // Edit mode state
  isEditMode = false;
  editSaleId: number | null = null;
  editBillNo: string = '';
  returnTo: string | null = null;

  // Restore held cart state
  isRestoreMode = false;
  restoredHeldCartId: number | null = null;

  // Quotation conversion state
  quotationId: number | null = null;

  // Permission flags
  canItemDiscount = false;
  canInvoiceDiscount = false;
  canUpdatePrice = false;
  showCashSection = true;
  printPreviewScreen = true;

  // Variant dialog state
  variantDialogItem: PosItem | null = null;
  variantQuantities: { [variantId: number]: number } = {};
  dialogVariants: PosItemVariant[] = [];

  // Serial number inline panel state
  showSerialPanel = false;
  serialDialogItem: PosItem | null = null;
  serialDialogSelected: Set<string> = new Set();

  // Split payment state
  splitPayments: { paymentMethod: string, amount: number }[] = [];
  splitPaymentMethod: string = 'Cash';
  splitPaymentAmount: number = 0;
  showSplitBreakdown = false;

  // Enabled payment methods (from Payment Services settings)
  enabledPayments = { cash: true, card: true, upi: true, credit: true, split: true };

  // Pagination
  itemCurrentPage = 1;
  itemPageSize = 30;
  itemTotalCount = 0;
  itemTotalPages = 1;
  isLoadingItems = false;

  constructor(
    private posService: PosService,
    private masterService: MasterService,
    private permissionService: PermissionService,
    private generalSettingsService: GeneralSettingsService,
    private receiptPrintService: ReceiptPrintService,
    private paymentServicesService: PaymentServicesService,
    private quotationService: QuotationService,
    private sidebarService: SidebarService,
    private subscriptionService: SubscriptionService,
    private dialog: MatDialog,
    private route: ActivatedRoute,
    private router: Router,
    private toast: ToastService
  ) { }

  ngOnInit() {
    this.sidebarService.collapse();
    this.loadBranchSubscriptions();
    this.loadCustomers();
    this.loadPermissions();
    this.loadGeneralSettings();

    // Wait for branches to load, then load items by first branch
    // (loadBranches is called by loadBranchSubscriptions)
    // So, move loadItems to after branches are set

    this.route.queryParams.subscribe(params => {
      this.returnTo = params['returnTo'] || null;
      if (params['edit']) {
        this.loadInvoiceForEdit(params['edit']);
      } else if (params['restore']) {
        this.loadHeldCartForRestore(+params['restore']);
      } else if (params['quotation']) {
        this.loadQuotationForConversion(+params['quotation']);
      } else {
        // Only load items if not editing/restoring/quotation
        // (loadBranches will set selectedBranchId and then loadItems)
      }
    });
  }

  ngOnDestroy() {
    this.sidebarService.restore();
  }

  loadPermissions() {
    this.permissionService.getMyPermissions().subscribe({
      next: (res) => {
        const perms = res.permissions || [];
        this.canItemDiscount = perms.some(p => p.permissionCode === 'MANAGE_DISCOUNT' && p.isGranted);
        this.canInvoiceDiscount = perms.some(p => p.permissionCode === 'INVOICE_DISCOUNT' && p.isGranted);
        this.canUpdatePrice = perms.some(p => p.permissionCode === 'UPDATE_PRICE_IN_BILL' && p.isGranted);
      },
      error: () => {
        this.canItemDiscount = false;
        this.canInvoiceDiscount = false;
        this.canUpdatePrice = false;
      }
    });
  }

  private generalSettings: any[] = [];

  loadGeneralSettings() {
    this.generalSettingsService.getAll().subscribe({
      next: (settings) => {
        this.generalSettings = settings;
        this.updateCashSectionVisibility();
      },
      error: () => { }
    });
  }

  private updateCashSectionVisibility() {
    if (this.selectedBranchId === null) {
      this.showCashSection = true;
      return;
    }
    const settings = this.generalSettings.find(s => s.branchId === this.selectedBranchId);
    this.showCashSection = settings ? settings.showCashReceived : true;
    this.printPreviewScreen = settings ? settings.printPreviewScreen : true;
  }

  loadBranchSubscriptions(): void {

    this.subscriptionService.checkSubscription().subscribe({
      next: (res) => {
        this.branchSubscriptions = res.branchSubscriptions || [];
        this.loadBranches();
      },
      error: () => {
        console.log("Unable to load branch subscriptions");
        this.loadBranches();
      }
    });

  }

  isBranchSubscribed(branchId: number | null | undefined): boolean {

    if (!branchId) return false;

    const sub = this.branchSubscriptions.find(b => b.branchId === branchId);

    return sub?.hasActiveSubscription ?? false;

  }

  loadItems() {
    this.isLoadingItems = true;

    // Use getItemsByBranch for initial load (no category/search), fallback to PosService for others
    if (!this.selectedCategoryId && !this.searchTerm) {
      // Use selected branch or first branch
      const branchId = this.selectedBranchId || (this.branches.length > 0 ? this.branches[0].id : null);
      if (!branchId) {
        this.items = [];
        this.filteredItems = [];
        this.itemTotalCount = 0;
        this.itemTotalPages = 1;
        this.isLoadingItems = false;
        return;
      }
      this.masterService.getItemsByBranch(branchId, this.itemCurrentPage, this.itemPageSize).subscribe({
        next: (res: any) => {
          const items = res.data || [];
          this.items = items.map((item: any) => ({
            ...item,
            salesInclusive: (item.saleGstType ?? item.gstType ?? '').toLowerCase() === 'inclusive'
          }));
          this.itemTotalCount = res.totalCount || 0;
          this.itemTotalPages = res.totalPages || 1;
          this.filterItemsByBranch();
          this.isLoadingItems = false;
        },
        error: () => {
          this.isLoadingItems = false;
        }
      });
      return;
    }

    // Fallback to original logic for category/search
    const request$ = this.selectedCategoryId !== null
      ? this.posService.getItemsByCategory(
          this.selectedCategoryId,
          this.itemCurrentPage,
          this.itemPageSize,
          this.searchTerm || undefined,
          this.selectedBranchId ?? undefined
        )
      : this.searchTerm
        ? this.posService.searchItems(this.searchTerm, this.itemCurrentPage, this.itemPageSize, this.selectedBranchId ?? undefined)
        : this.posService.getItemsPaginated(this.itemCurrentPage, this.itemPageSize);

    request$.subscribe({
      next: (res: any) => {
        const items = res.data || [];
        this.items = items.map((item: any) => ({
          ...item,
          salesInclusive: (item.saleGstType ?? item.gstType ?? '').toLowerCase() === 'inclusive'
        }));
        this.itemTotalCount = res.totalCount || 0;
        this.itemTotalPages = res.totalPages || 1;
        this.filterItemsByBranch();
        this.isLoadingItems = false;
      },
      error: () => {
        this.isLoadingItems = false;
      }
    });
  }

  goToItemPage(page: number) {
    if (page >= 1 && page <= this.itemTotalPages && page !== this.itemCurrentPage) {
      this.itemCurrentPage = page;
      this.loadItems();
      if (this.itemsContainer?.nativeElement) {
        this.itemsContainer.nativeElement.scrollTo({ top: 0, behavior: 'smooth' });
      }
    }
  }

  getItemPageNumbers(): number[] {
    const pages: number[] = [];
    const max = 5;
    let start = Math.max(1, this.itemCurrentPage - Math.floor(max / 2));
    let end = Math.min(this.itemTotalPages, start + max - 1);
    if (end - start + 1 < max) {
      start = Math.max(1, end - max + 1);
    }
    for (let i = start; i <= end; i++) pages.push(i);
    return pages;
  }

  loadCustomers() {
    this.posService.getPosCustomers().subscribe(customers => {
      this.customers = customers;
    });
  }

  loadBranches() {
    this.posService.getBranches().subscribe((response: any) => {
      this.branches = response.branches || response.branch || [];
      // Auto-select first branch with active subscription if available
      if (this.branches.length > 0) {
        const subscribedBranch = this.branches.find(b =>
          this.isBranchSubscribed(b.id)
        );
        if (subscribedBranch) {
          this.selectedBranchId = subscribedBranch.id;
        } else {
          this.selectedBranchId = this.branches[0].id;
        }
      }
      // Always load items and categories after branches are set
      this.loadCategories();
      this.loadItems();
    });
  }

  loadPaymentServices() {
    const branchId = this.selectedBranchId ?? undefined;
    this.paymentServicesService.getPaymentServices(branchId).subscribe({
      next: (settings) => {
        this.enabledPayments = {
          cash: settings.cash,
          card: settings.card,
          upi: settings.upi,
          credit: settings.credit,
          split: settings.split
        };
        // If current payment method is now disabled, fall back to first enabled
        if (!this.isPaymentMethodEnabled(this.paymentMethod)) {
          this.paymentMethod = this.getFirstEnabledPaymentMethod();
          // Clear split state if split is no longer selected
          if (this.paymentMethod !== PaymentMethod.SplitPayment && this.splitPayments.length > 0) {
            this.splitPayments = [];
            this.showSplitBreakdown = false;
          }
        }
      },
      error: () => {
        // On error, keep all methods enabled (safe default)
        this.enabledPayments = { cash: true, card: true, upi: true, credit: true, split: true };
      }
    });
  }

  private isPaymentMethodEnabled(method: PaymentMethod): boolean {
    switch (method) {
      case PaymentMethod.Cash: return this.enabledPayments.cash;
      case PaymentMethod.Card: return this.enabledPayments.card;
      case PaymentMethod.UPI: return this.enabledPayments.upi;
      case PaymentMethod.Credit: return this.enabledPayments.credit;
      case PaymentMethod.SplitPayment: return this.enabledPayments.split;
      default: return true;
    }
  }

  private getFirstEnabledPaymentMethod(): PaymentMethod {
    if (this.enabledPayments.cash) return PaymentMethod.Cash;
    if (this.enabledPayments.card) return PaymentMethod.Card;
    if (this.enabledPayments.upi) return PaymentMethod.UPI;
    if (this.enabledPayments.credit) return PaymentMethod.Credit;
    if (this.enabledPayments.split) return PaymentMethod.SplitPayment;
    return PaymentMethod.Cash; // ultimate fallback
  }

  get enabledSplitMethods(): string[] {
    const methods: string[] = [];
    if (this.enabledPayments.cash) methods.push('Cash');
    if (this.enabledPayments.card) methods.push('Card');
    if (this.enabledPayments.upi) methods.push('UPI');
    if (this.enabledPayments.credit) methods.push('Credit');
    return methods;
  }

  get enabledPaymentCount(): number {
    return [this.enabledPayments.cash, this.enabledPayments.card, this.enabledPayments.upi,
    this.enabledPayments.credit, this.enabledPayments.split].filter(Boolean).length;
  }

  loadCategories() {
    this.posService.getCategories(this.selectedBranchId ?? undefined).subscribe((categories: any) => {
      this.categories = categories;
    });
  }

  onBranchChange() {
    if (!this.isBranchSubscribed(this.selectedBranchId)) {
      alert("This branch does not have an active subscription.");
      this.selectedBranchId = null;
      this.items = [];
      this.filteredItems = [];
      this.itemTotalCount = 0;
      this.itemTotalPages = 1;
      this.categories = [];
      return;
    }
    this.updateCashSectionVisibility();
    this.loadPaymentServices();
    this.loadCategories();
    this.loadItems();
  }

  onCategoryChange() {
    this.itemCurrentPage = 1;
    this.loadItems();
  }

  selectCategory(categoryId: number | null) {
    // Backend sends "All" category with id=0; treat it as null (load all items)
    this.selectedCategoryId = categoryId === 0 ? null : categoryId;
    this.onCategoryChange();
  }

  filterItemsByBranch() {
    let filtered = this.items;

    // Filter by selected branch
    if (this.selectedBranchId !== null) {
      filtered = filtered.filter(item => item.branchId === this.selectedBranchId);
    }

    // Category filtering and search are now done server-side via loadItems()

    this.filteredItems = [...filtered].reverse();
  }

  private searchDebounceTimer: any;

  onSearch(term: string) {
    this.searchTerm = term;
    clearTimeout(this.searchDebounceTimer);
    this.searchDebounceTimer = setTimeout(() => {
      this.itemCurrentPage = 1;
      this.loadItems();
    }, 300);
  }

  openSerialPanel(item: PosItem): void {
    const freshItem = this.items.find(i => i.id === item.id) || item;
    this.serialDialogItem = freshItem;
    this.serialDialogSelected = new Set();
    const existing = this.cart.find(ci => ci.item.id === item.id && !ci.variantId);
    if (existing?.selectedSerialNumbers) {
      existing.selectedSerialNumbers.forEach(s => this.serialDialogSelected.add(s));
    }
    this.showSerialPanel = true;
  }

  closeSerialPanel(): void {
    this.showSerialPanel = false;
    this.serialDialogItem = null;
    this.serialDialogSelected = new Set();
  }

  addToCart(item: PosItem) {
    // If item has serial tracking, show inline serial panel
    if (item.serialNumberAvailable && item.serialNumbers && item.serialNumbers.length > 0) {
      this.openSerialPanel(item);
      return;
    }

    // Check if item is out of stock (allow if negativeStockEntry is enabled)
    if (item.stock <= 0 && !item.negativeStockEntry) {
      this.showToast(`"${this.getDisplayName(item)}" is out of stock`);
      return;
    }

    const found = this.cart.find(ci => ci.item.id === item.id && !ci.variantId);
    if (found) {
      const newQty = found.quantity + 1;
      if (!item.negativeStockEntry && newQty > item.stock) {
        this.showToast(`"${this.getDisplayName(item)}" has only ${item.stock} in stock`);
        return;
      }
      found.quantity = newQty;
    } else {
      this.cart.push({ item, quantity: 1, variantId: null, variantName: null, multiplier: 1, discountPercent: 0, customRate: null });
    }
    this.updateTotals();
    this.showToast(`"${this.getDisplayName(item)}" added to cart`);
  }

  // ─── Variant Operations ───────────────────────────────────

  openVariantSelector(item: PosItem): void {
    this.variantDialogItem = item;
    this.variantQuantities = {};

    let variants = [...(item.variants ?? [])];

    // For variantType 1, ensure base unit appears first
    if (item.variantType == 1) {
      const hasBaseVariant = variants.some(v => v.id === 0);
      if (!hasBaseVariant) {
        const baseVariant: PosItemVariant = {
          id: 0,
          name: `1${item.baseUnit || ''}`,
          multiplier: 1,
          price: item.salesRate,
          saleRate: item.salesRate,
          purchaseRate: 0,
          mrp: item.mrp || item.salesRate,
          tax: item.tax || 0,
          stock: item.stock,
        };
        variants = [baseVariant, ...variants];
      } else {
        const base = variants.find(v => v.id === 0)!;
        variants = [base, ...variants.filter(v => v.id !== 0)];
      }
    }

    this.dialogVariants = variants;

    this.dialogVariants.forEach(v => {
      const existing = this.cart.find(ci => ci.item.id === item.id && ci.variantId === v.id);
      this.variantQuantities[v.id] = existing ? existing.quantity : 0;
    });
    this.dialog.open(this.variantSelectorDialog, {
      panelClass: 'custom-student-dialog-filter',
      width: '480px',
      maxHeight: '80vh'
    });
  }

  changeVariantQty(variantId: number, delta: number): void {

    if (!this.variantDialogItem) return;

    const variant = this.dialogVariants.find(v => v.id === variantId);
    if (!variant) return;

    const current = this.variantQuantities[variantId] || 0;

    if (delta > 0) {

      if (!this.variantDialogItem.negativeStockEntry && current >= variant.stock) {
        this.showToast(`"${variant.name}" has only ${variant.stock} in stock`);
        return;
      }

      this.variantQuantities[variantId] = current + 1;
    }

    if (delta < 0) {
      this.variantQuantities[variantId] = Math.max(0, current - 1);
    }
  }

  hasAnyVariantSelected(): boolean {
    return Object.values(this.variantQuantities).some(qty => qty > 0);
  }

  getVariantDisplayPrice(v: PosItemVariant): number {
    if (this.variantDialogItem?.variantType == 1 && v.id !== 0) {
      return v.price;
    }
    return v.saleRate;
  }

  addSelectedVariantsToCart(): void {
    if (!this.variantDialogItem) return;
    const item = this.variantDialogItem;
    const salesInclusive = (item.saleGstType ?? item.gstType ?? '').toLowerCase() === 'inclusive';

    for (const variant of this.dialogVariants) {
      const qty = this.variantQuantities[variant.id] || 0;
      if (!item.negativeStockEntry && qty > variant.stock) {
        this.showToast(`"${variant.name}" has only ${variant.stock} in stock`);
        return;
      }
      if (qty <= 0) {
        // Remove from cart if quantity set to 0
        this.cart = this.cart.filter(ci => !(ci.item.id === item.id && ci.variantId === variant.id));
        continue;
      }

      const existing = this.cart.find(ci => ci.item.id === item.id && ci.variantId === variant.id);
      if (existing) {
        existing.quantity = qty;
      } else {
        // Determine correct salesRate based on variant type
        let effectiveSalesRate: number;
        if (item.variantType == 1) {
          // Qty variants: use variant.price (BasePrice × Multiplier)
          effectiveSalesRate = variant.id === 0
            ? item.salesRate
            : (variant.price || item.salesRate * variant.multiplier);
        } else {
          // Feature variants: use variant.saleRate
          effectiveSalesRate = variant.saleRate || item.salesRate;
        }

        // Build a PosItem copy with variant-specific rates
        const variantItem: PosItem = {
          ...item,
          salesRate: effectiveSalesRate,
          tax: variant.tax ?? item.tax,
          stock: variant.stock ?? item.stock,
          salesInclusive
        };
        this.cart.push({
          item: variantItem,
          quantity: qty,
          variantId: variant.id,
          variantName: variant.name,
          multiplier: variant.multiplier || 1,
          discountPercent: 0,
          customRate: null
        });
      }
    }

    this.variantDialogItem = null;
    this.variantQuantities = {};
    this.dialogVariants = [];
    this.closeDialog();
    this.updateTotals();
    this.showToast(`"${this.getDisplayName(item)}" variants added to cart`);
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }

  toggleSerialSelection(serial: string): void {
    if (this.serialDialogSelected.has(serial)) {
      this.serialDialogSelected.delete(serial);
    } else {
      this.serialDialogSelected.add(serial);
    }
  }

  isSerialSelected(serial: string): boolean {
    return this.serialDialogSelected.has(serial);
  }

  confirmSerialSelection(): void {
    if (!this.serialDialogItem || this.serialDialogSelected.size === 0) return;
    const item = this.serialDialogItem;
    const selected = Array.from(this.serialDialogSelected);
    const quantity = selected.length;

    const existing = this.cart.find(ci => ci.item.id === item.id && !ci.variantId);
    if (existing) {
      existing.quantity = quantity;
      existing.selectedSerialNumbers = selected;
    } else {
      this.cart.push({ item, quantity, variantId: null, variantName: null, multiplier: 1, discountPercent: 0, customRate: null, selectedSerialNumbers: selected });
    }
    this.updateTotals();
    this.showToast(`"${this.getDisplayName(item)}" added to cart`);
    this.showSerialPanel = false;
    this.serialDialogItem = null;
  }

  showToast(message: string) {
    this.toastMessage = message;
    clearTimeout(this.toastTimeout);
    this.toastTimeout = setTimeout(() => {
      this.toastMessage = '';
    }, 2000);
  }

  removeFromCart(item: PosItem, variantId?: number | null) {
    this.cart = this.cart.filter(ci => !(ci.item.id === item.id && (ci.variantId ?? null) === (variantId ?? null)));
    this.updateTotals();
  }

  changeQuantity(item: PosItem, delta: number, variantId?: number | null) {
    // Serial-tracked items: open serial panel to manage selection instead of manual qty change
    if (item.serialNumberAvailable && !variantId) {
      this.openSerialPanel(item);
      return;
    }

    const found = this.cart.find(
      ci => ci.item.id === item.id && (ci.variantId ?? null) === (variantId ?? null)
    );

    if (!found) return;

    const newQty = found.quantity + delta;

    let stock = item.stock;

    // 🔹 Correct variant stock lookup
    if (variantId) {
      const originalItem = this.items.find(i => i.id === item.id);
      const variant = originalItem?.variants?.find(v => v.id === variantId);
      if (variant) stock = variant.stock;
    }

    if (delta > 0) {

      if (!item.negativeStockEntry && newQty > stock) {
        this.showToast(`"${this.getDisplayName(item)}" has only ${stock} in stock. Already ${found.quantity} in cart`);
        return;
      }

      found.quantity = newQty;

    } else if (delta < 0) {

      found.quantity = newQty;

      if (found.quantity <= 0) {
        this.removeFromCart(item, variantId);
        return;
      }
    }

    this.updateTotals();
  }

  updateTotals() {
    let calculatedSubtotal = 0;
    let calculatedTax = 0;
    let calculatedTotal = 0;

    this.cart.forEach(ci => {
      const item = ci.item;
      const quantity = ci.quantity;
      const salesRate = (ci.customRate != null && ci.customRate >= 0) ? ci.customRate : item.salesRate;
      const taxPercent = item.tax || 0;
      const itemDiscountPct = ci.discountPercent || 0;

      if (item.salesInclusive) {
        // Case 1: salesInclusive = true (Tax is included in salesRate)
        const discountedRate = salesRate * (1 - itemDiscountPct / 100);
        const itemTotal = discountedRate * quantity;
        const itemTax = (discountedRate * taxPercent / (100 + taxPercent)) * quantity;
        const itemSubtotal = itemTotal - itemTax;

        calculatedTotal += itemTotal;
        calculatedTax += itemTax;
        calculatedSubtotal += itemSubtotal;
      } else {
        // Case 2: salesInclusive = false (Tax is NOT included in salesRate)
        const discountedRate = salesRate * (1 - itemDiscountPct / 100);
        const itemSubtotal = discountedRate * quantity;
        const itemTax = (discountedRate * taxPercent / 100) * quantity;
        const itemTotal = itemSubtotal + itemTax;

        calculatedSubtotal += itemSubtotal;
        calculatedTax += itemTax;
        calculatedTotal += itemTotal;
      }
    });

    this.subtotal = +calculatedSubtotal.toFixed(2);
    this.tax = +calculatedTax.toFixed(2);

    // Apply invoice-level discount
    if (this.invoiceDiscountPercent > 0) {
      this.discountAmount = +(calculatedTotal * this.invoiceDiscountPercent / 100).toFixed(2);
      calculatedTotal -= this.discountAmount;
    } else {
      this.discountAmount = 0;
    }

    this.total = +calculatedTotal.toFixed(2);

    // Invalidate stale split payment if total changed
    if (this.paymentMethod === PaymentMethod.SplitPayment && this.showSplitBreakdown && this.splitPayments.length > 0) {
      if (Math.abs(this.splitPaidTotal - this.total) > 0.01) {
        this.showSplitBreakdown = false;
        this.splitPayments = [];
        this.showWarning = 'Cart changed — split payment has been reset. Please reconfigure.';
      }
    }

    this.updateBalance();
  }

  setPaymentMethod(method: PaymentMethod) {
    if (method === PaymentMethod.SplitPayment) {
      if (this.total <= 0) {
        this.showWarning = 'Add items to cart before using split payment.';
        return;
      }
      this.paymentMethod = method;
      this.openSplitPaymentDialog();
    } else {
      this.paymentMethod = method;
      this.showWarning = null;
      // Clear split state when switching away
      if (this.splitPayments.length > 0) {
        this.splitPayments = [];
        this.showSplitBreakdown = false;
      }
    }
  }

  // ─── Split Payment Operations ──────────────────────────────

  openSplitPaymentDialog(): void {
    if (this.total <= 0) return;
    this.splitPaymentMethod = this.enabledSplitMethods[0] || 'Cash';
    this.splitPaymentAmount = 0;
    this.dialog.open(this.splitPaymentDialog, {
      width: '440px',
      maxHeight: '90vh',
      disableClose: true,
      panelClass: 'split-payment-dialog-panel'
    });
  }

  editSplitPayments(): void {
    this.splitPaymentMethod = this.enabledSplitMethods[0] || 'Cash';
    this.splitPaymentAmount = 0;
    this.dialog.open(this.splitPaymentDialog, {
      width: '440px',
      maxHeight: '90vh',
      disableClose: true,
      panelClass: 'split-payment-dialog-panel'
    });
  }

  get splitPaidTotal(): number {
    return +this.splitPayments.reduce((sum, p) => sum + p.amount, 0).toFixed(2);
  }

  get splitRemaining(): number {
    return +(this.total - this.splitPaidTotal).toFixed(2);
  }

  get splitProgressPercent(): number {
    return this.total > 0 ? Math.min((this.splitPaidTotal / this.total) * 100, 100) : 0;
  }

  get isSplitComplete(): boolean {
    return Math.abs(this.splitRemaining) < 0.01;
  }

  setSplitQuickAmount(type: string): void {
    switch (type) {
      case 'remaining': this.splitPaymentAmount = this.splitRemaining; break;
      case 'half': this.splitPaymentAmount = +(this.splitRemaining / 2).toFixed(2); break;
      case '500': this.splitPaymentAmount = Math.min(500, this.splitRemaining); break;
      case '1000': this.splitPaymentAmount = Math.min(1000, this.splitRemaining); break;
    }
  }

  addSplitPayment(): void {
    if (this.splitPaymentAmount <= 0 || this.splitRemaining <= 0) return;
    const amount = Math.min(this.splitPaymentAmount, this.splitRemaining);
    this.splitPayments.push({
      paymentMethod: this.splitPaymentMethod,
      amount: +amount.toFixed(2)
    });
    this.splitPaymentAmount = 0;
  }

  removeSplitPayment(index: number): void {
    this.splitPayments.splice(index, 1);
    // If all entries removed, reset to Cash
    if (this.splitPayments.length === 0) {
      this.paymentMethod = PaymentMethod.Cash;
      this.showSplitBreakdown = false;
    }
  }

  confirmSplitPayment(): void {
    if (!this.isSplitComplete) return;
    this.showSplitBreakdown = true;
    this.dialog.closeAll();
  }

  cancelSplitPayment(): void {
    if (this.splitPayments.length === 0) {
      this.paymentMethod = PaymentMethod.Cash;
      this.showSplitBreakdown = false;
    }
    this.dialog.closeAll();
  }

  getSplitPaymentIcon(method: string): string {
    switch (method) {
      case 'Cash': return 'bi-cash-stack';
      case 'Card': return 'bi-credit-card';
      case 'UPI': return 'bi-phone';
      case 'Credit': return 'bi-receipt';
      default: return 'bi-wallet2';
    }
  }

  setDiscount(percent: number) {
    this.invoiceDiscountPercent = percent;
    this.updateTotals();
  }

  onDiscountChange() {
    if (this.invoiceDiscountPercent < 0) this.invoiceDiscountPercent = 0;
    if (this.invoiceDiscountPercent > 100) this.invoiceDiscountPercent = 100;
    this.updateTotals();
  }

  onItemDiscountChange(ci: { discountPercent: number }) {
    if (ci.discountPercent < 0) ci.discountPercent = 0;
    if (ci.discountPercent > 100) ci.discountPercent = 100;
    this.updateTotals();
  }

  onPriceChange(ci: { customRate?: number | null }) {
    if (ci.customRate != null && ci.customRate < 0) ci.customRate = 0;
    this.updateTotals();
  }

  onCashGivenChange() {
    this.updateBalance();
  }

  setCashGiven(amount: number) {
    this.cashGiven = amount;
    this.updateBalance();
  }

  get quickCashDenominations(): number[] {
    const t = Math.ceil(this.total);
    if (t <= 0) return [50, 100, 500, 1000];
    const steps = [10, 20, 50, 100, 200, 500, 1000, 2000, 5000];
    const denoms: number[] = [];
    for (const s of steps) {
      const rounded = Math.ceil(t / s) * s;
      if (rounded > t && !denoms.includes(rounded)) {
        denoms.push(rounded);
        if (denoms.length >= 4) break;
      }
    }
    return denoms;
  }

  private updateBalance() {
    this.balance = +(this.cashGiven - this.total).toFixed(2);
  }

  getImageUrl(imageUrl: string | null | undefined): string | null {
    if (!imageUrl) return null;
    return `${SERVER_BASE_URL}${imageUrl}`;
  }

  /**
   * Returns display price for a cart item (truncated to 2 decimal places, no rounding)
   * Shows the rate (salesRate or customRate) as-is — tax is displayed separately in the summary
   */
  getDisplayPriceForCartItem(ci: { item: PosItem, customRate?: number | null }): number {
    const salesRate = (ci.customRate != null && ci.customRate >= 0) ? ci.customRate : ci.item.salesRate;
    return Math.floor(salesRate * 100) / 100;
  }

  getDisplayName(item: PosItem): string {
    return (item.switchToRegionalLanguage && item.regionalName) ? item.regionalName : item.itemName;
  }

  getDisplayPrice(item: PosItem): number {
    const salesRate = item.salesRate;
    const taxPercent = item.tax || 0;

    let price: number;
    if (item.salesInclusive) {
      price = salesRate;
    } else {
      price = salesRate + (salesRate * taxPercent / 100);
    }
    // Truncate to 2 decimal places without rounding
    return Math.floor(price * 100) / 100;
  }

  private resetCartAndForm() {
    this.cart = [];
    this.selectedCustomerId = null;
    this.paymentMethod = PaymentMethod.Cash;
    this.taxType = 'GST';
    this.subtotal = 0;
    this.tax = 0;
    this.invoiceDiscountPercent = 0;
    this.discountAmount = 0;
    this.total = 0;
    this.cashGiven = 0;
    this.balance = 0;
    this.saleResult = null;
    this.isEditMode = false;
    this.editSaleId = null;
    this.editBillNo = '';
    this.isRestoreMode = false;
    this.restoredHeldCartId = null;
    this.quotationId = null;
    this.splitPayments = [];
    this.splitPaymentAmount = 0;
    this.splitPaymentMethod = 'Cash';
    this.showSplitBreakdown = false;
    this.updateTotals();
  }

  // ─── Restore Held Cart ───────────────────────────────────────

  loadHeldCartForRestore(heldCartId: number): void {
    this.posService.getHeldCartById(heldCartId).subscribe({
      next: (cart: any) => {
        this.isRestoreMode = true;
        this.restoredHeldCartId = heldCartId;

        // Set customer
        this.selectedCustomerId = cart.customerId || null;

        // Set branch
        this.selectedBranchId = cart.branchId || null;

        // Set payment method
        if (cart.paymentMethod) {
          this.paymentMethod = cart.paymentMethod as PaymentMethod;
        }

        // Set discount
        this.invoiceDiscountPercent = cart.invoiceDiscountPercent || 0;

        // Build cart from held cart items
        this.cart = (cart.items || []).map((item: any) => {
          const posItem: PosItem = {
            id: item.itemId,
            itemName: item.itemName,
            barcode: item.itemCode || '',
            salesRate: item.rate,
            stock: item.currentStock || 9999,
            tax: item.tax || 0,
            gstType: item.gstType || '',
            salesInclusive: (item.gstType || '').toLowerCase() === 'inclusive',
            branchId: cart.branchId
          };
          return {
            item: posItem,
            quantity: item.quantity,
            variantId: item.variantId || null,
            variantName: item.variantName || null,
            multiplier: item.multiplier || 1,
            discountPercent: item.discountPercent || 0,
            customRate: null
          };
        });

        this.updateTotals();
        this.filterItemsByBranch();
      },
      error: (err: any) => {
        console.error('Failed to restore held cart:', err);
        this.showWarning = getApiErrorMessage(err, 'Failed to restore held cart.');
        this.toast.error(this.showWarning);
      }
    });
  }

  // ─── Edit Invoice ──────────────────────────────────────────

  loadQuotationForConversion(quotationId: number): void {
    this.quotationService.getQuotation(quotationId).subscribe({
      next: (q: any) => {
        this.quotationId = quotationId;

        // Set customer & branch
        this.selectedCustomerId = q.customerId || null;
        this.selectedBranchId = q.branchId || null;

        // Build cart from quotation items
        this.cart = (q.items || []).map((item: any) => {
          const tax = item.tax || 0;
          const qty = item.quantity || 1;
          const rate = item.rate || 0;
          const storedAmount = item.amount || 0;

          // Infer salesInclusive from stored amount:
          // Inclusive: amount = rate * qty
          // Exclusive: amount = rate * (1 + tax/100) * qty
          const inclusiveAmount = rate * qty;
          const exclusiveAmount = rate * (1 + tax / 100) * qty;
          const isInclusive = tax > 0
            ? Math.abs(storedAmount - inclusiveAmount) < Math.abs(storedAmount - exclusiveAmount)
            : false;

          const posItem: PosItem = {
            id: item.itemId,
            itemName: item.itemName || '',
            barcode: '',
            salesRate: rate,
            stock: 9999,
            tax: tax,
            gstType: isInclusive ? 'inclusive' : '',
            salesInclusive: isInclusive,
            branchId: q.branchId
          };
          return {
            item: posItem,
            quantity: qty,
            variantId: item.variantId || null,
            variantName: item.variantName || null,
            multiplier: item.multiplier || 1,
            discountPercent: 0,
            customRate: null
          };
        });

        this.updateTotals();
        this.filterItemsByBranch();
      },
      error: (err: any) => {
        console.error('Failed to load quotation:', err);
        this.showWarning = getApiErrorMessage(err, 'Failed to load quotation for conversion.');
        this.toast.error(this.showWarning);
      }
    });
  }

  loadInvoiceForEdit(billNo: string): void {
    this.posService.getSaleByBillNo(billNo).subscribe({
      next: (invoice: InvoiceResponseDto) => {
        this.isEditMode = true;
        this.editSaleId = invoice.id;
        this.editBillNo = invoice.billNo;

        // Set customer
        this.selectedCustomerId = invoice.customerId || null;

        // Set branch
        this.selectedBranchId = invoice.branchId || null;

        // Set payment method
        if (invoice.paymentMethod) {
          const pm = invoice.paymentMethod as string;
          if (pm === 'Split Payment' || pm === 'Other') {
            this.paymentMethod = PaymentMethod.SplitPayment;
            // Restore split payment entries
            if (invoice.paymentDetails && Array.isArray(invoice.paymentDetails) && invoice.paymentDetails.length > 0) {
              this.splitPayments = invoice.paymentDetails.map((pd: any) => ({
                paymentMethod: pd.paymentMethod,
                amount: pd.amount
              }));
              this.showSplitBreakdown = true;
            }
          } else {
            this.paymentMethod = pm as PaymentMethod;
          }
        }

        // Set tax type
        this.taxType = invoice.taxType || 'GST';

        // Set discount
        this.invoiceDiscountPercent = invoice.invoiceDiscountPercent || 0;

        // Set cash given
        this.cashGiven = invoice.cashGiven || 0;

        // Set invoice-level totals from API
        this.subtotal = invoice.subtotal ?? 0;
        this.tax = invoice.tax ?? 0;
        this.total = invoice.total ?? 0;

        // Build cart from invoice items, using "rate" for salesRate
        this.cart = (invoice.items || []).map((item: InvoiceItemDto) => {
          const posItem: PosItem = {
            id: item.itemId,
            itemName: item.itemName,
            barcode: '',
            salesRate: item.rate, // Use rate from API
            stock: 9999,
            tax: item.taxPercent || 0,
            gstType: item.gstType || '',
            salesInclusive: (item.gstType || '').toLowerCase() === 'inclusive',
            branchId: invoice.branchId
          };
          return {
            item: posItem,
            quantity: item.quantity,
            variantId: item.variantId || null,
            variantName: item.variantName || null,
            multiplier: item.multiplier || 1,
            discountPercent: item.discountPercent || 0,
            customRate: null
          };
        });

        // No need to recalculate totals, as we use API values
        this.filterItemsByBranch();
      },
      error: (err: any) => {
        console.error('Failed to load invoice for edit:', err);
        this.showWarning = getApiErrorMessage(err, 'Failed to load invoice for editing.');
        this.toast.error(this.showWarning);
      }
    });
  }

  goBackToInvoices(): void {
    if (this.returnTo === 'kot') {
      this.router.navigate(['/app/kot/invoices']);
    } else {
      this.router.navigate(['/app/sales/invoices']);
    }
  }

  updateSale(): void {
    this.showWarning = null;
    if (this.cart.length === 0) {
      this.showWarning = 'Please add at least one item to the cart.';
      return;
    }
    if (this.selectedBranchId === null) {
      this.showWarning = 'Please select a branch.';
      return;
    }

    // Validate split payment is complete
    if (this.paymentMethod === PaymentMethod.SplitPayment) {
      if (this.splitPayments.length === 0) {
        this.showWarning = 'Please add payment entries for split payment.';
        return;
      }
      if (!this.isSplitComplete) {
        this.showWarning = 'Split payment total must equal the sale total.';
        return;
      }
    }

    // Validate Credit payment requires a customer
    const hasCreditPayment = this.paymentMethod === PaymentMethod.Credit
      || (this.paymentMethod === PaymentMethod.SplitPayment
        && this.splitPayments.some(p => p.paymentMethod === 'Credit'));
    if (hasCreditPayment && !this.selectedCustomerId) {
      this.showWarning = 'Please select a customer for Credit payment.';
      return;
    }

    const customerName = this.selectedCustomerId
      ? this.customers.find(c => c.id === this.selectedCustomerId)?.name || 'Selected Customer'
      : 'Walk-In Customer';
    const confirmMessage = `Update sale for ${customerName}?\n\nTotal: ₹${this.total.toFixed(2)}`;
    if (!confirm(confirmMessage)) {
      return;
    }

    const sale = {
      customerId: this.selectedCustomerId,
      branchId: this.selectedBranchId,
      items: this.cart.map(ci => ({
        itemId: ci.item.id,
        quantity: ci.quantity,
        rate: (ci.customRate != null && ci.customRate >= 0) ? ci.customRate : ci.item.salesRate,
        discountPercent: ci.discountPercent || 0,
        tax: ci.item.tax || 0,
        amount: ((ci.customRate != null && ci.customRate >= 0) ? ci.customRate : ci.item.salesRate) * (1 - (ci.discountPercent || 0) / 100) * ci.quantity,
        gstType: ci.item.gstType || '',
        variantId: ci.variantId || null,
        multiplier: ci.multiplier || 1,
        serialNumbers: ci.selectedSerialNumbers?.length ? ci.selectedSerialNumbers : null
      })),
      paymentMethod: this.paymentMethod === PaymentMethod.SplitPayment ? 'Split Payment' : this.paymentMethod,
      paymentDetails: this.paymentMethod === PaymentMethod.SplitPayment
        ? this.splitPayments.map(p => ({ paymentMethod: p.paymentMethod, amount: p.amount }))
        : [{ paymentMethod: this.paymentMethod as string, amount: this.total }],
      subtotal: this.subtotal,
      tax: this.tax,
      total: this.total,
      invoiceDiscountPercent: this.invoiceDiscountPercent || 0,
      cashGiven: this.paymentMethod === PaymentMethod.Cash ? (this.cashGiven || 0) : 0,
      billDate: new Date().toISOString(),
      taxType: this.taxType
    };

    this.posService.updateSale(this.editSaleId!, sale).subscribe({
      next: (result: any) => {
        this.saleResult = result;
        this.resetCartAndForm();
        if (result.billNo) {
          if (this.printPreviewScreen) {
            this.invoiceBillNo = result.billNo;
            this.showInvoice = true;
          } else {
            this.printReceiptDirectly(result.billNo);
          }
        } else {
          this.showToast('Invoice updated successfully');
          this.router.navigate(['/app/sales/invoices']);
        }
      },
      error: (err: any) => {
        this.showWarning = getApiErrorMessage(err, 'Failed to update invoice. Please try again.');
        this.toast.error(this.showWarning);
      }
    });
  }

  /**
   * Completes the sale by building the request body and calling the API
   * Request body matches: POST /api/pos/sale
   */
  completeSale() {
    this.showWarning = null;
    if (this.cart.length === 0) {
      this.showWarning = 'Please add at least one item to the cart.';
      return;
    }

    // Validate split payment is complete
    if (this.paymentMethod === PaymentMethod.SplitPayment) {
      if (this.splitPayments.length === 0) {
        this.showWarning = 'Please add payment entries for split payment.';
        return;
      }
      if (!this.isSplitComplete) {
        this.showWarning = 'Split payment total must equal the sale total.';
        return;
      }
    }

    // Validate Credit requires a customer
    const hasCreditPayment = this.paymentMethod === PaymentMethod.Credit
      || (this.paymentMethod === PaymentMethod.SplitPayment
        && this.splitPayments.some(p => p.paymentMethod === 'Credit'));
    if (hasCreditPayment && !this.selectedCustomerId) {
      this.showWarning = 'Please select a customer for Credit payment.';
      return;
    }

    // Confirmation dialog
    const customerName = this.selectedCustomerId
      ? this.customers.find(c => c.id === this.selectedCustomerId)?.name || 'Selected Customer'
      : 'Walk-In Customer';
    const confirmMessage = `Complete sale for ${customerName}?\n\nTotal: ₹${this.total.toFixed(2)}`;
    if (!confirm(confirmMessage)) {
      return;
    }

    // Use selected branch for the sale
    if (this.selectedBranchId === null) {
      this.showWarning = 'Please select a branch.';
      return;
    }
    const branchId = this.selectedBranchId;

    // Build sale request body matching API schema
    const sale = {
      customerId: this.selectedCustomerId,  // null for walk-in sales
      branchId: branchId,
      items: this.cart.map(ci => ({
        itemId: ci.item.id,
        quantity: ci.quantity,
        rate: (ci.customRate != null && ci.customRate >= 0) ? ci.customRate : ci.item.salesRate,
        discountPercent: ci.discountPercent || 0,
        tax: ci.item.tax || 0,
        amount: ((ci.customRate != null && ci.customRate >= 0) ? ci.customRate : ci.item.salesRate) * (1 - (ci.discountPercent || 0) / 100) * ci.quantity,
        gstType: ci.item.gstType || '',
        variantId: ci.variantId || null,
        multiplier: ci.multiplier || 1,
        serialNumbers: ci.selectedSerialNumbers?.length ? ci.selectedSerialNumbers : null
      })),
      paymentMethod: this.paymentMethod === PaymentMethod.SplitPayment ? 'Split Payment' : this.paymentMethod,
      paymentDetails: this.paymentMethod === PaymentMethod.SplitPayment
        ? this.splitPayments.map(p => ({ paymentMethod: p.paymentMethod, amount: p.amount }))
        : [{ paymentMethod: this.paymentMethod as string, amount: this.total }],
      subtotal: this.subtotal,
      tax: this.tax,
      total: this.total,
      invoiceDiscountPercent: this.invoiceDiscountPercent || 0,
      cashGiven: this.paymentMethod === PaymentMethod.Cash ? (this.cashGiven || 0) : 0,
      billDate: new Date().toISOString(),
      taxType: this.taxType,
      quotationId: this.quotationId || null
    };
    const heldCartId = this.restoredHeldCartId;
    this.posService.processSale(sale).subscribe(result => {
      this.saleResult = result;
      if (result.success && result.billNo) {
        // Delete held cart after successful sale
        if (heldCartId) {
          this.posService.deleteHeldCart(heldCartId).subscribe();
        }
        this.resetCartAndForm();
        if (this.printPreviewScreen) {
          this.invoiceBillNo = result.billNo;
          this.showInvoice = true;
        } else {
          this.printReceiptDirectly(result.billNo);
        }
      }
    });
  }

  private printReceiptDirectly(billNo: string): void {
    this.posService.getSaleByBillNo(billNo).subscribe({
      next: (sale: any) => {
        this.receiptPrintService.printSalesInvoice(sale, false);
        this.showToast('Sale completed successfully');
        this.loadItems();
      },
      error: () => {
        this.showToast('Sale completed but failed to print receipt');
        this.loadItems();
      }
    });
  }

  closeInvoice() {
    this.showInvoice = false;
    this.invoiceBillNo = '';
    if (this.isEditMode) {
      this.resetCartAndForm();
      this.router.navigate(['/app/sales/invoices']);
    } else if (this.quotationId) {
      this.resetCartAndForm();
      this.router.navigate(['/app/sales/pos-sales']);
    }
  }

  onNewSale() {
    this.showInvoice = false;
    this.invoiceBillNo = '';
    if (this.isEditMode || this.quotationId) {
      this.resetCartAndForm();
      this.router.navigate(['/app/sales/pos-sales']);
    } else {
      this.loadItems();
    }
  }

  holdSale() {
    this.showWarning = null;
    if (this.cart.length === 0) {
      this.showWarning = 'Please add at least one item to the cart.';
      return;
    }
    if (this.selectedBranchId === null) {
      this.showWarning = 'Please select a branch.';
      return;
    }

    if (!confirm('Are you sure you want to hold this sale? You can resume it later.')) {
      return;
    }

    this.isHolding = true;
    const holdPayload = {
      customerId: this.selectedCustomerId,
      branchId: this.selectedBranchId,
      paymentMethod: this.paymentMethod,
      notes: '',
      invoiceDiscountPercent: this.invoiceDiscountPercent || 0,
      items: this.cart.map(ci => ({
        itemId: ci.item.id,
        quantity: ci.quantity,
        rate: (ci.customRate != null && ci.customRate >= 0) ? ci.customRate : ci.item.salesRate,
        discountPercent: ci.discountPercent || 0,
        tax: ci.item.tax || 0,
        amount: ((ci.customRate != null && ci.customRate >= 0) ? ci.customRate : ci.item.salesRate) * (1 - (ci.discountPercent || 0) / 100) * ci.quantity,
        gstType: ci.item.gstType || '',
        variantId: ci.variantId || null,
        multiplier: ci.multiplier || 1
      }))
    };

    const holdRequest$ = this.restoredHeldCartId
      ? this.posService.updateHeldCart(this.restoredHeldCartId, holdPayload)
      : this.posService.holdCart(holdPayload);

    holdRequest$.subscribe({
      next: (result) => {
        this.isHolding = false;
        if (result.success) {
          this.showToast('Sale held successfully');
          this.resetCartAndForm();
        } else {
          this.showWarning = result.message || 'Failed to hold sale.';
        }
      },
      error: (err: any) => {
        this.isHolding = false;
        this.showWarning = getApiErrorMessage(err, 'Failed to hold sale. Please try again.');
        this.toast.error(this.showWarning);
      }
    });
  }
}
