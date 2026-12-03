import { Component, OnDestroy, OnInit, TemplateRef, ViewChild, ElementRef } from '@angular/core';
import { FormBuilder, FormControl, FormGroup, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { Router } from '@angular/router';
import { finalize, forkJoin, Subject, takeUntil } from 'rxjs';

import { MasterService, ItemDto, VendorDto, CategoryDto } from '../../../master/services/master.service';
import { CreatePurchaseDto, CreatePurchaseItemDto, PurchaseService } from '../../services/purchase.service';
import { PosService } from '../../../services/pos.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { SERVER_BASE_URL } from '../../../shared/constants/api.constants';
import { SidebarService } from '../../../shared/services/sidebar.service';
import { ToastService } from '../../../shared/services/toast.service';
import { BranchSubscription, SubscriptionService } from '../../../profile/services/subscription.service';

interface PurchaseGridRow {
  rowId: number;
  itemId: number;
  itemCode: string;
  itemName: string;
  quantity: number;
  rate: number;
  saleRate: number;
  mrp: number;
  discountPercent: number;
  taxPercent: number;
  baseAmount: number;
  discountAmount: number;
  taxableAmount: number;
  taxAmount: number;
  amount: number;
  saleTaxInclusive: boolean;
  purchaseTaxInclusive: boolean;
  variantId: number | null;
  multiplier: number;
  variantName: string | null;
  serialNumberAvailable: boolean;
  serialNumbers: string[];
}

@Component({
  selector: 'app-purchase-entry',
  standalone: false,
  templateUrl: './purchase-entry.component.html',
  styleUrl: './purchase-entry.component.scss'
})
export class PurchaseEntryComponent implements OnInit, OnDestroy {
  clearSearch(): void {
    this.searchTerm = '';
    this.onSearch('');
  }
  @ViewChild('editPurchaseItemDialog') editPurchaseItemDialog!: TemplateRef<unknown>;
  @ViewChild('variantSelectorDialog') variantSelectorDialog!: TemplateRef<unknown>;
  @ViewChild('itemsContainer') itemsContainer!: ElementRef<HTMLElement>;

  purchaseForm: FormGroup;
  addItemForm: FormGroup;
  vendors: VendorDto[] = [];
  items: ItemDto[] = [];
  filteredItems: ItemDto[] = [];
  branches: any[] = [];
  categories: CategoryDto[] = [];
  selectedItem: ItemDto | null = null;
  variantDialogItem: ItemDto | null = null;
  variantQuantities: { [variantId: number]: number } = {};
  searchTerm = '';
  selectedCategoryId: number | null = null;
  editingRowId: number | null = null;
  branchSubscriptions: BranchSubscription[] = [];

  // Pagination
  itemCurrentPage = 1;
  itemPageSize = 30;
  itemTotalCount = 0;
  itemTotalPages = 1;
  isLoadingItems = false;

  // Expose form controls for template binding
  branchControl: FormControl;
  vendorControl: FormControl;
  invoiceDateControl: FormControl;
  taxTypeControl: FormControl;
  remarksControl: FormControl;

  rowData: PurchaseGridRow[] = [];

  isLoadingLookups = false;
  isSaving = false;
  formError: string | null = null;
  listError: string | null = null;
  successMessage: string | null = null;

  // Subscription Modal
  showSubscriptionModal = false;
  subscriptionModalBranchName = '';

  // Quick Add Vendor
  showQuickAddVendor = false;
  quickVendorName = '';
  quickVendorContact = '';
  quickVendorError = '';
  quickVendorSubmitting = false;

  private readonly destroy$ = new Subject<void>();
  private rowIdCounter = 0;

  goBack(): void {
    this.router.navigate(['/app/purchase/purchase-entry']);
  }

  constructor(
    private readonly fb: FormBuilder,
    private readonly dialog: MatDialog,
    private readonly router: Router,
    private readonly masterService: MasterService,
    private readonly purchaseService: PurchaseService,
    private readonly posService: PosService,
    private readonly sidebarService: SidebarService,
    private readonly subscriptionService: SubscriptionService,
    private readonly toastr: ToastService,
  ) {
    this.purchaseForm = this.fb.group({
      branchId: [null, Validators.required],
      vendorId: [null, Validators.required],
      invoiceDate: [this.todayIsoString(), Validators.required],
      paymentType: ['Cash', Validators.required],
      taxType: ['GST', Validators.required],
      headerDiscountAmount: [0, [Validators.min(0)]],
      remarks: [''],
    });
    this.addItemForm = this.fb.group({
      quantity: [1, [Validators.required, Validators.min(0.01)]],
      rate: [null, [Validators.required, Validators.min(0.01)]],
      saleRate: [null, [Validators.required, Validators.min(0.01)]],
      mrp: [null, [Validators.required, Validators.min(0)]],
      discountPercent: [0, [Validators.min(0), Validators.max(100)]]
    });

    // Expose form controls for direct template binding
    this.branchControl = this.purchaseForm.get('branchId') as FormControl;
    this.vendorControl = this.purchaseForm.get('vendorId') as FormControl;
    this.invoiceDateControl = this.purchaseForm.get('invoiceDate') as FormControl;
    this.taxTypeControl = this.purchaseForm.get('taxType') as FormControl;
    this.remarksControl = this.purchaseForm.get('remarks') as FormControl;
  }

  ngOnInit(): void {
    this.sidebarService.collapse();
    this.loadBranchSubscriptions();
  }

  ngOnDestroy(): void {
    this.sidebarService.restore();
    this.destroy$.next();
    this.destroy$.complete();
  }

  //Load subscriptions
  loadBranchSubscriptions(): void {

    this.subscriptionService.checkSubscription()
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (res) => {
          this.branchSubscriptions = res.branchSubscriptions || [];
          this.loadLookups(); // important
        },
        error: () => {
          console.log("Unable to load branch subscriptions");
          this.loadLookups(); // still load UI
        }
      });

  }

  isBranchSubscribed(branchId: number | null | undefined): boolean {

    if (!branchId) return false;

    const sub = this.branchSubscriptions.find(b => b.branchId === branchId);

    return sub?.hasActiveSubscription ?? false;

  }

  // ─── Computed Totals ──────────────────────────────────────

  get subTotal(): number {
    return this.roundToTwo(this.rowData.reduce((sum, row) => sum + row.taxableAmount, 0));
  }

  get totalTaxAmount(): number {
    return this.roundToTwo(this.rowData.reduce((sum, row) => sum + row.taxAmount, 0));
  }

  get totalDiscountAmount(): number {
    return this.roundToTwo(this.rowData.reduce((sum, row) => sum + row.discountAmount, 0));
  }

  get headerDiscountAmount(): number {
    const discount = Number(this.purchaseForm.get('headerDiscountAmount')?.value) || 0;
    const maxDiscount = this.subTotal + this.totalTaxAmount;
    return this.roundToTwo(Math.min(Math.max(discount, 0), maxDiscount));
  }

  get grandTotal(): number {
    const grossTotal = this.subTotal + this.totalTaxAmount - this.headerDiscountAmount;
    return this.roundToTwo(Math.max(0, grossTotal));
  }

  // ─── Dialog Computed Values ───────────────────────────────

  get dialogGrossAmount(): number {
    const quantity = Number(this.addItemForm?.get('quantity')?.value) || 0;
    const rate = Number(this.addItemForm?.get('rate')?.value) || 0;
    return this.roundToTwo(quantity * rate);
  }

  get dialogDiscountAmount(): number {
    const discountPercent = Number(this.addItemForm?.get('discountPercent')?.value) || 0;
    if (this.dialogPurchaseTaxInclusive) {
      // For inclusive: discount on base price (excluding tax)
      const basePrice = this.dialogGrossAmount / (1 + this.dialogTaxPercent / 100);
      return this.roundToTwo(basePrice * (discountPercent / 100));
    }
    return this.roundToTwo(this.dialogGrossAmount * (discountPercent / 100));
  }

  get dialogPurchaseTaxInclusive(): boolean {
    // Check boolean property first (from CategoryService), then string property (from ItemService)
    if (this.selectedItem?.purchaseInclusive !== undefined) {
      return this.selectedItem.purchaseInclusive;
    }
    return (this.selectedItem?.purchaseGstType ?? '').toLowerCase() === 'inclusive';
  }

  get dialogTaxPercent(): number {
    return this.selectedItem?.tax ?? 0;
  }

  get dialogCost(): number {
    if (this.dialogPurchaseTaxInclusive) {
      // Base price minus discount (both already exclude tax)
      const basePrice = this.dialogGrossAmount / (1 + this.dialogTaxPercent / 100);
      return this.roundToTwo(basePrice - this.dialogDiscountAmount);
    }
    const amountAfterDiscount = Math.max(this.dialogGrossAmount - this.dialogDiscountAmount, 0);
    return this.roundToTwo(amountAfterDiscount);
  }

  get dialogTaxAmount(): number {
    if (this.dialogPurchaseTaxInclusive) {
      return this.roundToTwo(this.dialogCost * (this.dialogTaxPercent / 100));
    }
    return this.roundToTwo(this.dialogCost * this.dialogTaxPercent / 100);
  }

  get dialogCostInc(): number {
    return this.roundToTwo(this.dialogCost + this.dialogTaxAmount);
  }

  get dialogTotal(): number {
    return this.dialogCostInc;
  }

  // ─── Search & Filter ─────────────────────────────────────

  onSearch(term: string): void {
    this.searchTerm = term;
    if (term && term.trim().length > 0) {
      this.itemCurrentPage = 1;
      if (this.selectedCategoryId !== null) {
        // Search within selected category
        this.searchItemsByCategoryFromApi(this.selectedCategoryId, term.trim());
      } else {
        // Global search
        this.searchItemsFromApi(term.trim());
      }
    } else {
      // No search term - reload based on category selection
      this.itemCurrentPage = 1;
      if (this.selectedCategoryId !== null) {
        this.loadItemsByCategory(this.selectedCategoryId);
      } else {
        this.loadItems();
      }
    }
  }

  searchItemsFromApi(search: string): void {
    const branchId = Number(this.purchaseForm.get('branchId')?.value);
    if (!branchId) {
      return;
    }

    this.isLoadingItems = true;
    this.posService.searchItems(search, this.itemCurrentPage, this.itemPageSize, branchId)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (res: any) => {
          this.filteredItems = res.data || [];
          this.itemTotalCount = res.totalCount || 0;
          this.itemTotalPages = res.totalPages || 1;
          this.isLoadingItems = false;
        },
        error: () => {
          this.isLoadingItems = false;
        }
      });
  }

  searchItemsByCategoryFromApi(categoryId: number, search: string): void {
    const branchId = Number(this.purchaseForm.get('branchId')?.value);
    if (!branchId) {
      return;
    }

    this.isLoadingItems = true;
    this.posService.getItemsByCategory(categoryId, this.itemCurrentPage, this.itemPageSize, search, branchId)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (res: any) => {
          this.filteredItems = res.data || [];
          this.itemTotalCount = res.totalCount || 0;
          this.itemTotalPages = res.totalPages || 1;
          this.isLoadingItems = false;
        },
        error: () => {
          this.isLoadingItems = false;
        }
      });
  }

  onCategoryChange(): void {
    // Skip if lookups are still loading (initialization will handle first load)
    if (this.isLoadingLookups) {
      return;
    }
    this.itemCurrentPage = 1;
    if (this.selectedCategoryId !== null) {
      this.loadItemsByCategory(this.selectedCategoryId);
    } else {
      // No category selected - load all items
      this.loadItems();
    }
  }

  loadItemsByCategory(categoryId: number): void {
    const branchId = Number(this.purchaseForm.get('branchId')?.value);
    this.items = [];
    this.filteredItems = [];

    if (!branchId) {
      return;
    }

    this.isLoadingItems = true;
    this.posService.getItemsByCategory(categoryId, this.itemCurrentPage, this.itemPageSize, undefined, branchId)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (res: any) => {
          this.items = res.data || [];
          this.itemTotalCount = res.totalCount || 0;
          this.itemTotalPages = res.totalPages || 1;
          this.filteredItems = [...this.items];
          this.isLoadingItems = false;
        },
        error: () => {
          this.isLoadingItems = false;
        }
      });
  }

  filterItems(): void {
    this.filteredItems = [...this.items];
  }

  getImageUrl(imageUrl: string | null | undefined): string | null {
    if (!imageUrl) return null;
    return `${SERVER_BASE_URL}${imageUrl}`;
  }

  getDisplayName(item: ItemDto): string {
    return (item.switchToRegionalLanguage && item.regionalName) ? item.regionalName : item.itemName;
  }

  getDisplayPrice(item: ItemDto): number {
    const rate = item.purchaseRate || 0;
    const tax = item.tax || 0;
    const isInclusive = item.purchaseInclusive !== undefined
      ? item.purchaseInclusive
      : (item.purchaseGstType ?? '').toLowerCase() === 'inclusive';
    if (isInclusive) {
      return this.roundToTwo(rate);
    }
    return this.roundToTwo(rate + (rate * tax / 100));
  }

  getVariantDisplayPrice(variant: any, item: ItemDto): number {
    const rate = variant.purchaseRate || 0;
    const tax = item.tax || 0;
    const isInclusive = item.purchaseInclusive !== undefined
      ? item.purchaseInclusive
      : (item.purchaseGstType ?? '').toLowerCase() === 'inclusive';
    if (isInclusive) {
      return this.roundToTwo(rate);
    }
    return this.roundToTwo(rate + (rate * tax / 100));
  }

  selectCategory(categoryId: number | null): void {
    this.selectedCategoryId = categoryId === 0 ? null : categoryId;
    this.onCategoryChange();
  }

  // Check if item has Feature type variants (not Qty which has shared parent stock)
  isFeatureVariant(item: ItemDto): boolean {
    if (!item.hasVariants || !item.variants?.length) return false;
    // variantType can be a number (2 = Feature) or string ("Feature")
    const vt = item.variantType;
    return vt === 2 || vt === 'Feature' || (typeof vt === 'string' && vt.toLowerCase() === 'feature');
  }

  // ─── Cart Operations ─────────────────────────────────────

  openVariantSelector(item: ItemDto): void {
    this.variantDialogItem = item;
    // Initialize all variant quantities to 0
    this.variantQuantities = {};
    (item.variants ?? []).forEach(v => {
      // Pre-fill quantity if variant already in cart
      const existing = this.rowData.find(r => r.itemId === item.id && r.variantId === v.id);
      this.variantQuantities[v.id] = existing ? existing.quantity : 0;
    });
    this.dialog.open(this.variantSelectorDialog, {
      panelClass: 'custom-student-dialog-filter',
      width: '480px',
      maxHeight: '80vh'
    });
  }

  changeVariantQty(variantId: number, delta: number): void {
    const current = this.variantQuantities[variantId] || 0;
    // No stock check needed for purchase - we're adding stock
    this.variantQuantities[variantId] = Math.max(0, current + delta);
  }

  hasAnyVariantSelected(): boolean {
    return Object.values(this.variantQuantities).some(qty => qty > 0);
  }

  addSelectedVariantsToCart(): void {
    if (!this.variantDialogItem) return;
    const item = this.variantDialogItem;
    // Check boolean property first (from CategoryService), then string property (from ItemService)
    const purchaseTaxInclusive = item.purchaseInclusive !== undefined
      ? item.purchaseInclusive
      : (item.purchaseGstType ?? '').toLowerCase() === 'inclusive';
    const saleTaxInclusive = item.salesInclusive !== undefined
      ? item.salesInclusive
      : (item.saleGstType ?? '').toLowerCase() === 'inclusive';

    for (const variant of (item.variants ?? [])) {
      const qty = this.variantQuantities[variant.id] || 0;
      if (qty <= 0) {
        // Remove from cart if quantity set to 0
        this.rowData = this.rowData.filter(r => !(r.itemId === item.id && r.variantId === variant.id));
        continue;
      }

      const existing = this.rowData.find(r => r.itemId === item.id && r.variantId === variant.id);
      if (existing) {
        // Update quantity
        const updated = this.calculateRowTotals({ ...existing, quantity: qty });
        this.rowData = this.rowData.map(r => r.rowId === existing.rowId ? updated : r);
      } else {
        // Add new variant row
        const newRow = this.calculateRowTotals({
          rowId: ++this.rowIdCounter,
          itemId: item.id,
          itemCode: item.itemCode,
          itemName: item.itemName,
          quantity: qty,
          rate: variant.purchaseRate || 0.01,
          saleRate: variant.saleRate || 0.01,
          mrp: variant.mrp || 0,
          discountPercent: 0,
          taxPercent: variant.tax ?? item.tax,
          baseAmount: 0,
          discountAmount: 0,
          taxableAmount: 0,
          taxAmount: 0,
          amount: 0,
          purchaseTaxInclusive,
          saleTaxInclusive,
          variantId: variant.id,
          multiplier: variant.multiplier || 1,
          variantName: variant.name,
          serialNumberAvailable: item.serialNumberAvailable ?? false,
          serialNumbers: []
        });
        this.rowData = [...this.rowData, newRow];
      }
    }

    this.listError = null;
    this.variantDialogItem = null;
    this.variantQuantities = {};
    this.closeDialog();
  }

  addToCart(item: ItemDto): void {
    // No stock check needed for purchase - we're adding stock

    // Check if already in cart — if so, increment quantity
    const existing = this.rowData.find(r => r.itemId === item.id && r.variantId === null);
    if (existing) {
      existing.quantity++;
      const recalculated = this.calculateRowTotals({ ...existing });
      this.rowData = this.rowData.map(r => r.rowId === existing.rowId ? recalculated : r);
      return;
    }

    // Check boolean property first (from CategoryService), then string property (from ItemService)
    const purchaseTaxInclusive = item.purchaseInclusive !== undefined
      ? item.purchaseInclusive
      : (item.purchaseGstType ?? '').toLowerCase() === 'inclusive';
    const saleTaxInclusive = item.salesInclusive !== undefined
      ? item.salesInclusive
      : (item.saleGstType ?? '').toLowerCase() === 'inclusive';

    const newRow = this.calculateRowTotals({
      rowId: ++this.rowIdCounter,
      itemId: item.id,
      itemCode: item.itemCode,
      itemName: item.itemName,
      quantity: 1,
      rate: item.purchaseRate || 0.01,
      saleRate: item.salesRate || 0.01,
      mrp: item.mrp || 0,
      discountPercent: 0,
      taxPercent: item.tax,
      baseAmount: 0,
      discountAmount: 0,
      taxableAmount: 0,
      taxAmount: 0,
      amount: 0,
      purchaseTaxInclusive,
      saleTaxInclusive,
      variantId: null,
      multiplier: 0,
      variantName: null,
      serialNumberAvailable: item.serialNumberAvailable ?? false,
      serialNumbers: []
    });

    this.rowData = [...this.rowData, newRow];
    this.listError = null;
  }

  get serialTrackingRows(): PurchaseGridRow[] {
    return this.rowData.filter(r => r.serialNumberAvailable);
  }

  getSerialSlots(row: PurchaseGridRow): number[] {
    return Array.from({ length: Math.ceil(row.quantity) }, (_, i) => i);
  }

  updateSerialNumber(row: PurchaseGridRow, index: number, value: string): void {
    const target = this.rowData.find(r => r.rowId === row.rowId);
    if (target) {
      target.serialNumbers[index] = value.trim();
    }
  }

  changeQuantity(row: PurchaseGridRow, delta: number): void {
    // No stock check needed for purchase - we're adding stock
    const newQty = row.quantity + delta;
    if (newQty <= 0) {
      this.removeRow(row.rowId);
      return;
    }
    row.quantity = newQty;
    const recalculated = this.calculateRowTotals({ ...row });
    this.rowData = this.rowData.map(r => r.rowId === row.rowId ? recalculated : r);
  }

  removeRow(rowId: number): void {
    this.rowData = this.rowData.filter(r => r.rowId !== rowId);
  }

  // ─── Edit Dialog ──────────────────────────────────────────

  openEditDialog(row: PurchaseGridRow): void {
    this.editingRowId = row.rowId;
    this.selectedItem = this.items.find(i => i.id === row.itemId) ?? null;
    this.addItemForm.patchValue({
      quantity: row.quantity,
      rate: row.rate,
      saleRate: row.saleRate,
      mrp: row.mrp,
      discountPercent: row.discountPercent
    });
    this.dialog.open(this.editPurchaseItemDialog, {
      panelClass: 'custom-student-dialog-filter',
      width: '640px'
    });
  }

  saveEditItem(): void {
    if (this.addItemForm.invalid || this.editingRowId === null) {
      this.addItemForm.markAllAsTouched();
      return;
    }

    const formValue = this.addItemForm.getRawValue();
    const existingRow = this.rowData.find(r => r.rowId === this.editingRowId);
    if (!existingRow) return;

    const newQty = Number(formValue.quantity) || existingRow.quantity;
    // No stock validation needed for purchase - we're adding stock

    const updated = this.calculateRowTotals({
      ...existingRow,
      quantity: newQty,
      rate: Number(formValue.rate) || existingRow.rate,
      saleRate: Number(formValue.saleRate) || existingRow.saleRate,
      mrp: Number(formValue.mrp) ?? existingRow.mrp,
      discountPercent: Number(formValue.discountPercent) || 0,
    });

    this.rowData = this.rowData.map(r => r.rowId === this.editingRowId ? updated : r);
    this.editingRowId = null;
    this.selectedItem = null;
    this.closeDialog();
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }

  // ─── Payment Type ─────────────────────────────────────────

  setPaymentType(type: string): void {
    this.purchaseForm.patchValue({ paymentType: type });
  }

  // ─── Save Purchase ────────────────────────────────────────

  savePurchase(): void {
    if (this.purchaseForm.invalid || !this.rowData.length) {
      this.purchaseForm.markAllAsTouched();
      this.listError = !this.rowData.length ? 'Add at least one purchase item before saving.' : null;
      this.formError = this.purchaseForm.invalid ? 'Please fill all mandatory purchase details.' : null;
      return;
    }

    this.formError = null;
    this.listError = null;
    this.successMessage = null;
    this.isSaving = true;

    const payload = this.buildPayload();

    this.purchaseService.createPurchase(payload)
      .pipe(takeUntil(this.destroy$), finalize(() => this.isSaving = false))
      .subscribe({
        next: (created) => {
          this.successMessage = `Purchase ${created.invoiceNumber} saved successfully.`;
          this.resetForm();
          this.showPurchaseSummary(created.purchaseId);
        },
        error: (error) => {
          this.formError = getApiErrorMessage(error, 'Unable to save purchase.');
          this.toastr.error(this.formError);
        }
      });
  }

  resetForm(): void {
    this.purchaseForm.reset({
      branchId: null,
      vendorId: null,
      invoiceDate: this.todayIsoString(),
      paymentType: 'Cash',
      taxType: 'GST',
      headerDiscountAmount: 0,
      remarks: ''
    });
    this.rowData = [];
    this.rowIdCounter = 0;
    this.items = [];
    this.filteredItems = [];
  }

  // ─── Branch Change ────────────────────────────────────────

  onBranchChange(): void {

    const branchId = this.branchControl.value;
    
    if (!branchId) {
      return;
    }

    if (!this.isBranchSubscribed(branchId)) {
      const branch = this.branches.find(b => b.id === branchId);
      this.subscriptionModalBranchName = branch?.branchName || 'Selected';
      this.showSubscriptionModal = true;
      this.branchControl.setValue(null);
      return;
    }

    this.itemCurrentPage = 1;
    this.loadCategories();

    if (this.selectedCategoryId !== null) {
      this.loadItemsByCategory(this.selectedCategoryId);
    } else {
      this.loadItems();
    }

  }

  loadCategories(): void {
    const branchId = Number(this.purchaseForm.get('branchId')?.value);
    if (!branchId) return;
    this.posService.getCategories(branchId)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (categories: any) => {
          this.categories = categories;
        },
        error: () => {}
      });
  }

  // ─── Items Loading with Pagination ────────────────────────

  loadItems(): void {
    const branchId = Number(this.purchaseForm.get('branchId')?.value);
    this.items = [];
    this.filteredItems = [];

    if (!branchId) {
      return;
    }

    this.isLoadingItems = true;
    this.masterService.getItemsByBranch(branchId, this.itemCurrentPage, this.itemPageSize)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (res: any) => {
          this.items = res.data || [];
          this.itemTotalCount = res.totalCount || 0;
          this.itemTotalPages = res.totalPages || 1;
          this.filteredItems = [...this.items];
          this.isLoadingItems = false;
        },
        error: (error) => {
          this.formError = getApiErrorMessage(error, 'Unable to load items.');
          this.toastr.error(this.formError);
          this.isLoadingItems = false;
        }
      });
  }

  // ─── Pagination ───────────────────────────────────────────

  goToItemPage(page: number): void {
    if (page >= 1 && page <= this.itemTotalPages && page !== this.itemCurrentPage) {
      this.itemCurrentPage = page;
      if (this.selectedCategoryId !== null) {
        this.loadItemsByCategory(this.selectedCategoryId);
      } else {
        this.loadItems();
      }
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

  // ─── Helpers ──────────────────────────────────────────────

  formatCurrency(value: number | null | undefined): string {
    const amount = Number(value) || 0;
    return amount.toLocaleString('en-IN', {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2
    });
  }

  // ─── Private ──────────────────────────────────────────────

  private showPurchaseSummary(purchaseId: number): void {
    this.router.navigate(['/app/purchase/purchase-entry/view', purchaseId]);
  }

  private calculateRowTotals(row: PurchaseGridRow): PurchaseGridRow {
    const quantity = Math.max(Number(row.quantity) || 0, 0);
    const rate = Math.max(Number(row.rate) || 0, 0);
    const saleRate = Math.max(Number(row.saleRate) || 0, 0);
    const mrp = Math.max(Number(row.mrp) || 0, 0);
    const discountPercent = this.clampPercent(Number(row.discountPercent));
    const taxPercent = this.clampPercent(Number(row.taxPercent));
    const purchaseTaxInclusive = row.purchaseTaxInclusive ?? false;

    const grossAmount = quantity * rate;
    let discountAmount: number;
    let taxableAmount: number;
    let taxAmount: number;
    let amount: number;

    if (purchaseTaxInclusive) {
      // Rate includes tax — extract base first, then apply discount on base
      const basePrice = grossAmount / (1 + taxPercent / 100);
      discountAmount = basePrice * (discountPercent / 100);
      taxableAmount = this.roundToTwo(basePrice - discountAmount);
      taxAmount = this.roundToTwo(taxableAmount * (taxPercent / 100));
      amount = taxableAmount + taxAmount;
    } else {
      discountAmount = grossAmount * (discountPercent / 100);
      taxableAmount = Math.max(grossAmount - discountAmount, 0);
      taxAmount = taxableAmount * (taxPercent / 100);
      amount = taxableAmount + taxAmount;
    }

    return {
      ...row,
      quantity: this.roundToTwo(quantity),
      rate: this.roundToTwo(rate),
      saleRate: this.roundToTwo(saleRate),
      mrp: this.roundToTwo(mrp),
      discountPercent: this.roundToTwo(discountPercent),
      taxPercent: this.roundToTwo(taxPercent),
      baseAmount: this.roundToTwo(grossAmount),
      discountAmount: this.roundToTwo(discountAmount),
      taxableAmount: this.roundToTwo(taxableAmount),
      taxAmount: this.roundToTwo(taxAmount),
      amount: this.roundToTwo(amount)
    };
  }

  private clampPercent(input: number): number {
    if (!Number.isFinite(input)) return 0;
    return Math.min(Math.max(input, 0), 100);
  }

  private buildPayload(): CreatePurchaseDto {
    const { branchId, vendorId, invoiceDate, paymentType, taxType, remarks } = this.purchaseForm.value;

    const purchaseItems: CreatePurchaseItemDto[] = this.rowData.map(row => ({
      itemId: row.itemId,
      quantity: this.roundToTwo(row.quantity),
      rate: this.roundToTwo(row.rate),
      saleRate: this.roundToTwo(row.saleRate),
      mrp: this.roundToTwo(row.mrp),
      discountPercent: this.roundToTwo(row.discountPercent),
      saleTaxInclusive: row.saleTaxInclusive ?? false,
      purchaseTaxInclusive: row.purchaseTaxInclusive ?? false,
      variantId: row.variantId || null,
      multiplier: row.multiplier ?? 0,
      variantName: row.variantName || null,
      serialNumbers: row.serialNumberAvailable && row.serialNumbers.length ? row.serialNumbers.filter(s => s) : null
    }));

    // Combine selected date with current time so it falls in the correct business-day window
    const now = new Date();
    const invoiceDateWithTime = `${invoiceDate}T${now.getHours().toString().padStart(2, '0')}:${now.getMinutes().toString().padStart(2, '0')}:${now.getSeconds().toString().padStart(2, '0')}`;

    return {
      branchId: Number(branchId),
      vendorId: Number(vendorId),
      invoiceDate: invoiceDateWithTime,
      subTotal: this.subTotal,
      taxAmount: this.totalTaxAmount,
      discountAmount: this.totalDiscountAmount + this.headerDiscountAmount,
      grandTotal: this.grandTotal,
      paymentType: paymentType ?? 'Cash',
      taxType: taxType ?? 'GST',
      remarks: remarks?.trim() || null,
      purchaseItems
    };
  }

  private loadLookups(): void {
    this.isLoadingLookups = true;
    forkJoin({
      vendors: this.masterService.getVendors(),
      branchesResponse: this.masterService.getBranches()
    })
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: ({ vendors, branchesResponse }) => {
          this.vendors = vendors;
          this.branches = branchesResponse.branches || branchesResponse.branch || [];
          this.isLoadingLookups = false;

          // Auto-select first branch and load its items
          const subscribedBranch = this.branches.find(b =>
            this.isBranchSubscribed(b.id)
          );

          if (subscribedBranch) {
            this.purchaseForm.patchValue({ branchId: subscribedBranch.id });
            this.onBranchChange();
          }
        },
        error: (error) => {
          this.formError = getApiErrorMessage(error, 'Unable to load lookup data.');
          this.toastr.error(this.formError);
          this.isLoadingLookups = false;
        }
      });
  }

  // Subscription Modal
  closeSubscriptionModal(): void {
    this.showSubscriptionModal = false;
  }

  goToPlans(): void {
    this.showSubscriptionModal = false;
    this.router.navigate(['/app/profile/plans']);
  }

  // Quick Add Vendor
  openQuickAddVendor(): void {
    this.quickVendorName = '';
    this.quickVendorContact = '';
    this.quickVendorError = '';
    this.quickVendorSubmitting = false;
    this.showQuickAddVendor = true;
  }

  closeQuickAddVendor(): void {
    this.showQuickAddVendor = false;
    this.quickVendorName = '';
    this.quickVendorContact = '';
    this.quickVendorError = '';
  }

  submitQuickAddVendor(): void {
    const name = this.quickVendorName.trim();
    if (!name) return;

    this.quickVendorSubmitting = true;
    this.quickVendorError = '';

    this.masterService.createVendor({
      vendorName: name,
      contactPerson: this.quickVendorContact.trim() || undefined
    })
      .pipe(takeUntil(this.destroy$), finalize(() => this.quickVendorSubmitting = false))
      .subscribe({
        next: (newVendor) => {
          this.vendors = [...this.vendors, newVendor];
          this.vendorControl.setValue(newVendor.id);
          this.closeQuickAddVendor();
          this.toastr.success(`Vendor "${newVendor.vendorName}" added successfully`);
        },
        error: (err) => {
          this.quickVendorError = getApiErrorMessage(err, 'Failed to add vendor.');
          this.toastr.error(this.quickVendorError);
        }
      });
  }

  private todayIsoString(): string {
    return new Date().toISOString().substring(0, 10);
  }

  private roundToTwo(value: number): number {
    return Math.round((value + Number.EPSILON) * 100) / 100;
  }
}
