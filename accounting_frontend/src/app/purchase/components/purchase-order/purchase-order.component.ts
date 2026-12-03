import { Component, OnDestroy, OnInit, TemplateRef, ViewChild, ElementRef } from '@angular/core';
import { FormBuilder, FormControl, FormGroup, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, Router } from '@angular/router';
import { finalize, forkJoin, Subject, takeUntil } from 'rxjs';

import { MasterService, ItemDto, VendorDto, CategoryDto } from '../../../master/services/master.service';
import { CreatePurchaseOrderDto, PurchaseOrderService, PurchaseOrderHeaderDto } from '../../services/purchase-order.service';
import { PosService } from '../../../services/pos.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { SERVER_BASE_URL } from '../../../shared/constants/api.constants';
import { SidebarService } from '../../../shared/services/sidebar.service';
import { ToastService } from '../../../shared/services/toast.service';
import { BranchSubscription, SubscriptionService } from '../../../profile/services/subscription.service';

interface PurchaseOrderGridRow {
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
}

@Component({
  selector: 'app-purchase-order',
  standalone: false,
  templateUrl: './purchase-order.component.html',
  styleUrl: './purchase-order.component.scss'
})
export class PurchaseOrderComponent implements OnInit, OnDestroy {
  @ViewChild('editOrderItemDialog') editOrderItemDialog!: TemplateRef<unknown>;
  @ViewChild('variantSelectorDialog') variantSelectorDialog!: TemplateRef<unknown>;
  @ViewChild('itemsContainer') itemsContainer!: ElementRef<HTMLElement>;

  orderForm: FormGroup;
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
  taxTypeControl: FormControl;
  remarksControl: FormControl;

  rowData: PurchaseOrderGridRow[] = [];

  isLoadingLookups = false;
  isSaving = false;
  formError: string | null = null;
  listError: string | null = null;
  successMessage: string | null = null;

  // Edit mode
  isEditMode = false;
  isConvertMode = false;
  editingOrderId: number | null = null;
  isConverting = false;

  // Quick Add Vendor
  showQuickAddVendor = false;
  quickVendorName = '';
  quickVendorContact = '';
  quickVendorError = '';
  quickVendorSubmitting = false;

  private readonly destroy$ = new Subject<void>();
  private rowIdCounter = 0;

  constructor(
    private readonly fb: FormBuilder,
    private readonly dialog: MatDialog,
    private readonly router: Router,
    private readonly route: ActivatedRoute,
    private readonly masterService: MasterService,
    private readonly purchaseOrderService: PurchaseOrderService,
    private readonly posService: PosService,
    private readonly sidebarService: SidebarService,
    private readonly subscriptionService: SubscriptionService,
    private readonly toastr: ToastService
  ) {
    this.orderForm = this.fb.group({
      branchId: [null, Validators.required],
      vendorId: [null, Validators.required],
      orderDate: [this.todayIsoString(), Validators.required],
      paymentType: ['Cash', Validators.required],
      taxType: ['GST', Validators.required],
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
    this.branchControl = this.orderForm.get('branchId') as FormControl;
    this.vendorControl = this.orderForm.get('vendorId') as FormControl;
    this.taxTypeControl = this.orderForm.get('taxType') as FormControl;
    this.remarksControl = this.orderForm.get('remarks') as FormControl;
  }

  ngOnInit(): void {
    this.sidebarService.collapse();
    this.loadBranchSubscriptions();

    // Check for edit or convert mode
    const idParam = this.route.snapshot.paramMap.get('id');
    const url = this.route.snapshot.url.map(s => s.path).join('/');

    if (idParam) {
      this.editingOrderId = Number(idParam);
      if (url.includes('convert')) {
        this.isConvertMode = true;
      } else {
        this.isEditMode = true;
      }
      this.loadOrderForEdit(this.editingOrderId);
    }
  }

  ngOnDestroy(): void {
    this.sidebarService.restore();
    this.destroy$.next();
    this.destroy$.complete();
  }

  // Navigation
  goBack(): void {
    this.router.navigate(['/app/purchase/purchase-order']);
  }

  // Computed Totals
  get subTotal(): number {
    return this.roundToTwo(this.rowData.reduce((sum, row) => sum + row.taxableAmount, 0));
  }

  get totalTaxAmount(): number {
    return this.roundToTwo(this.rowData.reduce((sum, row) => sum + row.taxAmount, 0));
  }

  get totalDiscountAmount(): number {
    return this.roundToTwo(this.rowData.reduce((sum, row) => sum + row.discountAmount, 0));
  }

  get grandTotal(): number {
    return this.roundToTwo(this.subTotal + this.totalTaxAmount);
  }

  // Dialog Computed Values
  get dialogGrossAmount(): number {
    const quantity = Number(this.addItemForm?.get('quantity')?.value) || 0;
    const rate = Number(this.addItemForm?.get('rate')?.value) || 0;
    return this.roundToTwo(quantity * rate);
  }

  get dialogDiscountAmount(): number {
    const discountPercent = Number(this.addItemForm?.get('discountPercent')?.value) || 0;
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
    const amountAfterDiscount = Math.max(this.dialogGrossAmount - this.dialogDiscountAmount, 0);
    if (this.dialogPurchaseTaxInclusive) {
      return this.roundToTwo(amountAfterDiscount * 100 / (100 + this.dialogTaxPercent));
    }
    return this.roundToTwo(amountAfterDiscount);
  }

  get dialogTaxAmount(): number {
    const amountAfterDiscount = Math.max(this.dialogGrossAmount - this.dialogDiscountAmount, 0);
    if (this.dialogPurchaseTaxInclusive) {
      return this.roundToTwo(amountAfterDiscount - this.dialogCost);
    }
    return this.roundToTwo(this.dialogCost * this.dialogTaxPercent / 100);
  }

  get dialogCostInc(): number {
    return this.roundToTwo(this.dialogCost + this.dialogTaxAmount);
  }

  get dialogTotal(): number {
    return this.dialogCostInc;
  }

  //Load Branch Subscriptions
  loadBranchSubscriptions(): void {

    this.subscriptionService.checkSubscription()
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (res) => {
          this.branchSubscriptions = res.branchSubscriptions || [];
          this.loadLookups();
        },
        error: () => {
          console.log("Unable to load branch subscriptions");
          this.loadLookups();
        }
      });

  }
  isBranchSubscribed(branchId: number | null | undefined): boolean {

    if (!branchId) return false;

    const sub = this.branchSubscriptions.find(b => b.branchId === branchId);

    return sub?.hasActiveSubscription ?? false;

  }

  // Search & Filter
  onSearch(term: string): void {
    this.searchTerm = term;
    if (term && term.trim().length > 0) {
      this.itemCurrentPage = 1;
      if (this.selectedCategoryId !== null) {
        this.searchItemsByCategoryFromApi(this.selectedCategoryId, term.trim());
      } else {
        this.searchItemsFromApi(term.trim());
      }
    } else {
      this.itemCurrentPage = 1;
      if (this.selectedCategoryId !== null) {
        this.loadItemsByCategory(this.selectedCategoryId);
      } else {
        this.loadItems();
      }
    }
  }

  searchItemsFromApi(search: string): void {
    const branchId = Number(this.orderForm.get('branchId')?.value);
    if (!branchId) return;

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
    const branchId = Number(this.orderForm.get('branchId')?.value);
    if (!branchId) return;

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
    if (this.isLoadingLookups) return;
    this.itemCurrentPage = 1;
    if (this.selectedCategoryId !== null) {
      this.loadItemsByCategory(this.selectedCategoryId);
    } else {
      this.loadItems();
    }
  }

  loadItemsByCategory(categoryId: number): void {
    const branchId = Number(this.orderForm.get('branchId')?.value);
    this.items = [];
    this.filteredItems = [];

    if (!branchId) return;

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

  // Cart Operations
  openVariantSelector(item: ItemDto): void {
    this.variantDialogItem = item;
    this.variantQuantities = {};
    (item.variants ?? []).forEach(v => {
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
        this.rowData = this.rowData.filter(r => !(r.itemId === item.id && r.variantId === variant.id));
        continue;
      }

      const existing = this.rowData.find(r => r.itemId === item.id && r.variantId === variant.id);
      if (existing) {
        const updated = this.calculateRowTotals({ ...existing, quantity: qty });
        this.rowData = this.rowData.map(r => r.rowId === existing.rowId ? updated : r);
      } else {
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
          variantName: variant.name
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
      variantName: null
    });

    this.rowData = [...this.rowData, newRow];
    this.listError = null;
  }

  changeQuantity(row: PurchaseOrderGridRow, delta: number): void {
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

  // Edit Dialog
  openEditDialog(row: PurchaseOrderGridRow): void {
    this.editingRowId = row.rowId;
    this.selectedItem = this.items.find(i => i.id === row.itemId) ?? null;
    this.addItemForm.patchValue({
      quantity: row.quantity,
      rate: row.rate,
      saleRate: row.saleRate,
      mrp: row.mrp,
      discountPercent: row.discountPercent
    });
    this.dialog.open(this.editOrderItemDialog, {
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

    const updated = this.calculateRowTotals({
      ...existingRow,
      quantity: Number(formValue.quantity) || existingRow.quantity,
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

  setPaymentType(type: string): void {
    this.orderForm.patchValue({ paymentType: type });
  }

  // Save Purchase Order
  savePurchaseOrder(): void {
    if (this.orderForm.invalid || !this.rowData.length) {
      this.orderForm.markAllAsTouched();
      this.listError = !this.rowData.length ? 'Add at least one item before saving.' : null;
      this.formError = this.orderForm.invalid ? 'Please fill all mandatory order details.' : null;
      return;
    }

    this.formError = null;
    this.listError = null;
    this.successMessage = null;
    this.isSaving = true;

    const payload = this.buildPayload();

    const request$ = this.isEditMode && this.editingOrderId
      ? this.purchaseOrderService.updatePurchaseOrder(this.editingOrderId, payload)
      : this.purchaseOrderService.createPurchaseOrder(payload);

    request$
      .pipe(takeUntil(this.destroy$), finalize(() => this.isSaving = false))
      .subscribe({
        next: (result) => {
          this.successMessage = this.isEditMode
            ? `Purchase Order ${result.orderNumber} updated successfully.`
            : `Purchase Order ${result.orderNumber} created successfully.`;
          this.resetForm();
          setTimeout(() => {
            this.router.navigate(['/app/purchase/purchase-order/view', result.purchaseOrderId]);
          }, 1500);
        },
        error: (error) => {
          this.formError = getApiErrorMessage(error, this.isEditMode ? 'Unable to update purchase order.' : 'Unable to create purchase order.');
          this.toastr.error(this.formError);
        }
      });
  }

  loadOrderForEdit(orderId: number): void {
    this.purchaseOrderService.getPurchaseOrder(orderId)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (order: PurchaseOrderHeaderDto) => {
          // Populate form with order data
          this.orderForm.patchValue({
            branchId: order.branchId,
            vendorId: order.vendorId,
            orderDate: order.orderDate?.split('T')[0] || this.todayIsoString(),
            paymentType: order.paymentType || 'Cash',
            taxType: order.taxType || 'GST',
            remarks: order.remarks || ''
          });

          // Populate cart items
          this.rowData = (order.purchaseOrderItems || []).map(item => {
            this.rowIdCounter++;
            return this.calculateRowTotals({
              rowId: this.rowIdCounter,
              itemId: item.itemId,
              itemCode: item.itemCode || '',
              itemName: item.itemName || '',
              quantity: item.quantity || 1,
              rate: item.rate || 0,
              saleRate: item.saleRate || 0,
              mrp: item.mrp || 0,
              discountPercent: item.discountPercent || 0,
              taxPercent: item.taxPercent || 0,
              baseAmount: 0,
              discountAmount: 0,
              taxableAmount: 0,
              taxAmount: 0,
              amount: 0,
              saleTaxInclusive: item.saleTaxInclusive || false,
              purchaseTaxInclusive: item.purchaseTaxInclusive || false,
              variantId: item.variantId ?? null,
              multiplier: item.multiplier || 1,
              variantName: item.variantName || null
            });
          });

          // Load items for the selected branch
          if (order.branchId) {
            this.loadItems();
          }
        },
        error: (err) => {
          this.formError = getApiErrorMessage(err, 'Failed to load purchase order for editing.');
          this.toastr.error(this.formError);
        }
      });
  }

  convertToPurchase(): void {
    if (!this.editingOrderId) return;

    if (!confirm('Are you sure you want to convert this order to a purchase?')) return;

    this.isConverting = true;
    this.formError = null;

    const payload = this.buildPayload();

    this.purchaseOrderService.convertToPurchase(this.editingOrderId, payload)
      .pipe(takeUntil(this.destroy$), finalize(() => this.isConverting = false))
      .subscribe({
        next: () => {
          this.successMessage = 'Purchase order converted to purchase successfully.';
          setTimeout(() => {
            this.router.navigate(['/app/purchase/purchase-order/view', this.editingOrderId]);
          }, 1500);
        },
        error: (err) => {
          this.formError = getApiErrorMessage(err, 'Failed to convert order to purchase.');
          this.toastr.error(this.formError);
        }
      });
  }

  resetForm(): void {
    this.orderForm.reset({
      branchId: null,
      vendorId: null,
      orderDate: this.todayIsoString(),
      paymentType: 'Cash',
      taxType: 'GST',
      remarks: ''
    });
    this.rowData = [];
    this.rowIdCounter = 0;
    this.items = [];
    this.filteredItems = [];
  }

  onBranchChange(): void {

    const branchId = this.branchControl.value;

    if (!branchId) return;

    if (!this.isBranchSubscribed(branchId)) {
      alert("This branch does not have an active subscription.");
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
    const branchId = Number(this.orderForm.get('branchId')?.value);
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

  loadItems(): void {
    const branchId = Number(this.orderForm.get('branchId')?.value);
    this.items = [];
    this.filteredItems = [];

    if (!branchId) return;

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

  formatCurrency(value: number | null | undefined): string {
    const amount = Number(value) || 0;
    return amount.toLocaleString('en-IN', {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2
    });
  }

  private calculateRowTotals(row: PurchaseOrderGridRow): PurchaseOrderGridRow {
    const quantity = Math.max(Number(row.quantity) || 0, 0);
    const rate = Math.max(Number(row.rate) || 0, 0);
    const saleRate = Math.max(Number(row.saleRate) || 0, 0);
    const mrp = Math.max(Number(row.mrp) || 0, 0);
    const discountPercent = this.clampPercent(Number(row.discountPercent));
    const taxPercent = this.clampPercent(Number(row.taxPercent));
    const purchaseTaxInclusive = row.purchaseTaxInclusive ?? false;

    const grossAmount = quantity * rate;
    const discountAmount = grossAmount * (discountPercent / 100);
    const amountAfterDiscount = Math.max(grossAmount - discountAmount, 0);

    let taxableAmount: number;
    let taxAmount: number;
    let amount: number;

    if (purchaseTaxInclusive) {
      taxAmount = amountAfterDiscount * taxPercent / (100 + taxPercent);
      taxableAmount = amountAfterDiscount - taxAmount;
      amount = amountAfterDiscount;
    } else {
      taxableAmount = amountAfterDiscount;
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

  private buildPayload(): CreatePurchaseOrderDto {
    const { branchId, vendorId, orderDate, paymentType, taxType, remarks } = this.orderForm.value;

    const purchaseOrderItems = this.rowData.map(row => ({
      itemId: row.itemId,
      quantity: this.roundToTwo(row.quantity),
      rate: this.roundToTwo(row.rate),
      saleRate: this.roundToTwo(row.saleRate),
      mrp: this.roundToTwo(row.mrp),
      discountPercent: this.roundToTwo(row.discountPercent),
      saleTaxInclusive: row.saleTaxInclusive ?? false,
      purchaseTaxInclusive: row.purchaseTaxInclusive ?? false,
      variantId: row.variantId ?? null,
      multiplier: row.multiplier ?? 0,
      variantName: row.variantName ?? null
    }));

    return {
      branchId: Number(branchId),
      vendorId: Number(vendorId),
      orderDate,
      subTotal: this.subTotal,
      taxAmount: this.totalTaxAmount,
      discountAmount: this.totalDiscountAmount,
      grandTotal: this.grandTotal,
      paymentType: paymentType ?? 'Cash',
      taxType: taxType ?? 'GST',
      remarks: remarks?.trim() || null,
      purchaseOrderItems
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

          if (this.branches.length > 0) {
            const subscribedBranch = this.branches.find(b =>
              this.isBranchSubscribed(b.id)
            );

            if (subscribedBranch) {
              this.orderForm.patchValue({ branchId: subscribedBranch.id });
              this.onBranchChange();
            }
          }
        },
        error: (error) => {
          this.formError = getApiErrorMessage(error, 'Unable to load lookup data.');
          this.toastr.error(this.formError);
          this.isLoadingLookups = false;
        }
      });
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

