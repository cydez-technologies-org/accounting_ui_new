import { Component, OnInit, OnDestroy, TemplateRef, ViewChild, ElementRef } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, Router } from '@angular/router';
import { QuotationService } from './quotation.service';
import { PosService } from '../../../services/pos.service';
import { MasterService } from '../../../master/services/master.service';
import { SERVER_BASE_URL } from '../../../shared/constants/api.constants';
import { SidebarService } from '../../../shared/services/sidebar.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';
import { BranchSubscription, SubscriptionService } from '../../../profile/services/subscription.service';

interface QuoteItemVariant {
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
}

interface QuoteItem {
  id: number;
  itemName: string;
  salesRate: number;
  tax: number;
  salesInclusive: boolean;
  stock: number;
  imageUrl?: string | null;
  icon?: string;
  branchId?: number;
  categoryId?: number;
  categoryName?: string;
  mrp?: number;
  hasVariants?: boolean;
  variantType?: number | string | null;
  baseUnit?: string;
  variants?: QuoteItemVariant[];
  saleGstType?: string | null;
  gstType?: string;
  regionalName?: string | null;
  switchToRegionalLanguage?: boolean;
  negativeStockEntry?: boolean;
}

interface CartEntry {
  item: QuoteItem;
  quantity: number;
  variantId?: number | null;
  variantName?: string | null;
  multiplier?: number;
}

@Component({
  selector: 'app-quotation',
  standalone: false,
  templateUrl: './quotation.component.html',
  styleUrl: './quotation.component.scss'
})
export class QuotationComponent implements OnInit, OnDestroy {
  @ViewChild('variantSelectorDialog') variantSelectorDialog!: TemplateRef<unknown>;

  // Items grid
  items: QuoteItem[] = [];
  filteredItems: QuoteItem[] = [];
  searchTerm = '';
  selectedCategoryId: number | null = null;
  selectedBranchId: number | null = null;
  categories: any[] = [];
  branches: any[] = [];
  isLoadingItems = false;

  // Pagination
  itemCurrentPage = 1;
  itemPageSize = 30;
  itemTotalCount = 0;
  itemTotalPages = 1;

  // Cart
  cart: CartEntry[] = [];
  customers: any[] = [];
  selectedCustomerId: number | null = null;
  remarks = '';

  // Summary
  subtotal = 0;
  taxAmount = 0;
  grandTotal = 0;

  // UI state
  isSaving = false;
  toastMessage = '';
  private toastTimeout: any;

  // Edit mode
  isEditMode = false;
  editQuotationId: number | null = null;

  branchSubscriptions: BranchSubscription[] = [];

  // Variant dialog state
  variantDialogItem: QuoteItem | null = null;
  variantQuantities: { [variantId: number]: number } = {};
  dialogVariants: QuoteItemVariant[] = [];

  constructor(
    private quotationService: QuotationService,
    private posService: PosService,
    private masterService: MasterService,
    private sidebarService: SidebarService,
    private subscriptionService: SubscriptionService,
    private dialog: MatDialog,
    private router: Router,
    private route: ActivatedRoute,
    private toast: ToastService
  ) { }

  ngOnInit(): void {
    this.sidebarService.collapse();
    this.loadBranchSubscriptions();
    this.loadCustomers();

    this.route.queryParams.subscribe(params => {
      if (params['edit']) {
        this.loadQuotationForEdit(+params['edit']);
      }
    });
  }

  ngOnDestroy(): void {
    this.sidebarService.restore();
  }

  // ─── Data Loading ──────────────────────────────────────────

  loadItems(): void {
    this.isLoadingItems = true;

    // Use getItemsByBranch for initial load (no category/search), matching POS sales behavior
    if (!this.selectedCategoryId && !this.searchTerm) {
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

    // Category/search filtering with branchId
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

  loadCustomers(): void {
    this.posService.getPosCustomers().subscribe(customers => {
      this.customers = customers;
    });
  }

  loadBranches(): void {
    this.posService.getBranches().subscribe((response: any) => {
      this.branches = response.branches || response.branch || [];

      if (this.branches.length > 0) {
        const subscribedBranch = this.branches.find(b =>
          this.isBranchSubscribed(b.id)
        );

        if (subscribedBranch) {
          this.selectedBranchId = subscribedBranch.id;
        }
      }

      // Load items and categories after branches are set (branch-filtered)
      this.loadCategories();
      this.loadItems();
    });
  }

  loadCategories(): void {
    this.posService.getCategories(this.selectedBranchId ?? undefined).subscribe((categories: any) => {
      this.categories = categories;
    });
  }

  // ─── Filtering ─────────────────────────────────────────────

  onBranchChange(): void {

    if (!this.isBranchSubscribed(this.selectedBranchId)) {
      this.toast.warning('This branch does not have an active subscription.');
      this.selectedBranchId = null;
      this.items = [];
      this.filteredItems = [];
      this.itemTotalCount = 0;
      this.itemTotalPages = 1;
      this.categories = [];
      return;
    }

    this.loadCategories();
    this.loadItems();

  }

  onCategoryChange(): void {
    this.itemCurrentPage = 1;
    this.loadItems();
  }

  selectCategory(categoryId: number | null): void {
    this.selectedCategoryId = categoryId === 0 ? null : categoryId;
    this.onCategoryChange();
  }

  filterItemsByBranch(): void {
    let filtered = this.items;
    if (this.selectedBranchId !== null) {
      filtered = filtered.filter(item => item.branchId === this.selectedBranchId);
    }
    this.filteredItems = [...filtered].reverse();
  }

  private searchDebounceTimer: any;

  onSearch(term: string): void {
    this.searchTerm = term;
    clearTimeout(this.searchDebounceTimer);
    this.searchDebounceTimer = setTimeout(() => {
      this.itemCurrentPage = 1;
      this.loadItems();
    }, 300);
  }

  // ─── Pagination ────────────────────────────────────────────

  @ViewChild('itemsContainer') itemsContainer!: ElementRef<HTMLElement>;

  goToItemPage(page: number): void {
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

  // ─── Cart Operations ──────────────────────────────────────

  addToCart(item: QuoteItem): void {
    const found = this.cart.find(ci => ci.item.id === item.id && !ci.variantId);
    if (found) {
      found.quantity++;
    } else {
      this.cart.push({ item, quantity: 1, variantId: null, variantName: null, multiplier: 1 });
    }
    this.updateTotals();
    this.showToast(`"${this.getDisplayName(item)}" added`);
  }

  // ─── Variant Operations ───────────────────────────────────

  openVariantSelector(item: QuoteItem): void {
    this.variantDialogItem = item;
    this.variantQuantities = {};

    let variants = [...(item.variants ?? [])];

    // For variantType 1, ensure base unit appears first
    if (item.variantType == 1) {
      const hasBaseVariant = variants.some(v => v.id === 0);
      if (!hasBaseVariant) {
        const baseVariant: QuoteItemVariant = {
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
      this.variantQuantities[variantId] = current + 1;
    }

    if (delta < 0) {
      this.variantQuantities[variantId] = Math.max(0, current - 1);
    }
  }

  hasAnyVariantSelected(): boolean {
    return Object.values(this.variantQuantities).some(qty => qty > 0);
  }

  getVariantDisplayPrice(v: QuoteItemVariant): number {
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

        // Build a QuoteItem copy with variant-specific rates
        const variantItem: QuoteItem = {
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
          multiplier: variant.multiplier || 1
        });
      }
    }

    this.variantDialogItem = null;
    this.variantQuantities = {};
    this.dialogVariants = [];
    this.closeDialog();
    this.updateTotals();
    this.showToast(`"${this.getDisplayName(item)}" variants added`);
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }

  changeQuantity(ci: CartEntry, delta: number): void {
    ci.quantity += delta;
    if (ci.quantity <= 0) {
      this.removeFromCart(ci);
    } else {
      this.updateTotals();
    }
  }

  removeFromCart(ci: CartEntry): void {
    this.cart = this.cart.filter(c => c !== ci);
    this.updateTotals();
  }

  getCartItemUnitPrice(ci: CartEntry): number {
    const rate = ci.item.salesRate;
    const tax = ci.item.tax || 0;
    if (ci.item.salesInclusive) return rate;
    return rate + (rate * tax / 100);
  }

  getCartItemTotal(ci: CartEntry): number {
    return this.getCartItemUnitPrice(ci) * ci.quantity;
  }

  // ─── Totals ────────────────────────────────────────────────

  updateTotals(): void {
    let calcSubtotal = 0;
    let calcTax = 0;
    let calcTotal = 0;

    this.cart.forEach(ci => {
      const rate = ci.item.salesRate;
      const qty = ci.quantity;
      const taxPct = ci.item.tax || 0;

      if (ci.item.salesInclusive) {
        const itemTotal = rate * qty;
        const itemTax = (rate * taxPct / (100 + taxPct)) * qty;
        calcTotal += itemTotal;
        calcTax += itemTax;
        calcSubtotal += itemTotal - itemTax;
      } else {
        const itemSubtotal = rate * qty;
        const itemTax = (rate * taxPct / 100) * qty;
        calcSubtotal += itemSubtotal;
        calcTax += itemTax;
        calcTotal += itemSubtotal + itemTax;
      }
    });

    this.subtotal = +calcSubtotal.toFixed(2);
    this.taxAmount = +calcTax.toFixed(2);
    this.grandTotal = +calcTotal.toFixed(2);
  }

  // ─── Image / Display ──────────────────────────────────────

  getImageUrl(imageUrl: string | null | undefined): string | null {
    if (!imageUrl) return null;
    return `${SERVER_BASE_URL}${imageUrl}`;
  }

  getDisplayName(item: QuoteItem): string {
    return (item.switchToRegionalLanguage && item.regionalName) ? item.regionalName : item.itemName;
  }

  getDisplayPrice(item: QuoteItem): number {
    const rate = item.salesRate;
    const tax = item.tax || 0;
    if (item.salesInclusive) return rate;
    return rate + (rate * tax / 100);
  }

  // ─── Toast ─────────────────────────────────────────────────

  showToast(message: string): void {
    this.toastMessage = message;
    clearTimeout(this.toastTimeout);
    this.toastTimeout = setTimeout(() => {
      this.toastMessage = '';
    }, 2000);
  }

  // ─── Create Quotation ─────────────────────────────────────

  createQuotation(): void {
    if (this.cart.length === 0 || this.isSaving) return;

    if (!this.selectedCustomerId) {
      this.toast.warning('Please select a customer before creating a quotation.');
      return;
    }

    this.isSaving = true;

    const dto = {
      customerId: this.selectedCustomerId,
      branchId: this.selectedBranchId,
      quotationDate: new Date().toISOString(),
      subTotal: this.subtotal,
      taxAmount: this.taxAmount,
      grandTotal: this.grandTotal,
      remarks: this.remarks || '',
      items: this.cart.map(ci => ({
        itemId: ci.item.id,
        variantId: ci.variantId || null,
        multiplier: ci.multiplier || 1,
        quantity: ci.quantity,
        rate: ci.item.salesRate,
        tax: ci.item.tax || 0,
        amount: this.getCartItemTotal(ci)
      }))
    };

    this.quotationService.createQuotation(dto).subscribe({
      next: () => {
        this.isSaving = false;
        this.toast.success('Quotation created successfully!');
        this.router.navigate(['/app/sales/quotation']);
      },
      error: (err) => {
        this.isSaving = false;
        console.error('Failed to create quotation:', err);
        this.toast.error(getApiErrorMessage(err, 'Failed to create quotation. Please try again.'));
      }
    });
  }

  // ─── Edit Quotation ───────────────────────────────────────

  loadQuotationForEdit(quotationId: number): void {
    this.quotationService.getQuotation(quotationId).subscribe({
      next: (q: any) => {
        this.isEditMode = true;
        this.editQuotationId = quotationId;
        this.selectedCustomerId = q.customerId || null;
        this.selectedBranchId = q.branchId || null;
        this.remarks = q.remarks || '';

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

          const quoteItem: QuoteItem = {
            id: item.itemId,
            itemName: item.itemName || '',
            salesRate: rate,
            tax: tax,
            salesInclusive: isInclusive,
            stock: 9999,
            branchId: q.branchId
          };
          return {
            item: quoteItem,
            quantity: item.quantity,
            variantId: item.variantId || null,
            variantName: item.variantName || null,
            multiplier: item.multiplier || 1
          } as CartEntry;
        });

        this.updateTotals();
        this.filterItemsByBranch();
      },
      error: (err) => {
        console.error('Failed to load quotation:', err);
        this.toast.error(getApiErrorMessage(err, 'Failed to load quotation for editing.'));
      }
    });
  }

  updateQuotation(): void {
    if (this.cart.length === 0 || this.isSaving || !this.editQuotationId) return;

    if (!this.selectedCustomerId) {
      this.toast.warning('Please select a customer before updating the quotation.');
      return;
    }

    this.isSaving = true;

    const dto = {
      quotationId: this.editQuotationId,
      customerId: this.selectedCustomerId,
      quotationDate: new Date().toISOString(),
      subTotal: this.subtotal,
      taxAmount: this.taxAmount,
      grandTotal: this.grandTotal,
      remarks: this.remarks || '',
      items: this.cart.map(ci => ({
        itemId: ci.item.id,
        variantId: ci.variantId || null,
        multiplier: ci.multiplier || 1,
        quantity: ci.quantity,
        rate: ci.item.salesRate,
        tax: ci.item.tax || 0,
        amount: this.getCartItemTotal(ci)
      }))
    };

    this.quotationService.updateQuotation(dto).subscribe({
      next: () => {
        this.isSaving = false;
        this.toast.success('Quotation updated successfully!');
        this.router.navigate(['/app/sales/quotation']);
      },
      error: (err) => {
        this.isSaving = false;
        console.error('Failed to update quotation:', err);
        this.toast.error(getApiErrorMessage(err, 'Failed to update quotation. Please try again.'));
      }
    });
  }
}
