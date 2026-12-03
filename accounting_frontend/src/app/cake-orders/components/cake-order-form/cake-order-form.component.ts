import { Component, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { CakeOrderService } from '../../../services/cake-order.service';
import { PosService } from '../../../services/pos.service';
import { ToastService } from '../../../shared/services/toast.service';
import { ReceiptPrintService } from '../../../shared/services/receipt-print.service';
import { SERVER_BASE_URL } from '../../../shared/constants/api.constants';
import { BranchSubscription, SubscriptionService } from '../../../profile/services/subscription.service';

interface CakeItemForm {
  itemId: number | null;
  variantId: number | null;
  cakeName: string;
  cakeFlavour: string;
  weight: string;
  quantity: number;
  rate: number;
  customizationCharge: number;
  amount: number;
  remarks: string;
  cakeDesign: string;
  customizationDetails: string;
  imageUrl: string;
  hsnCode: string;
  isCustom: boolean;
}

@Component({
  selector: 'app-cake-order-form',
  standalone: false,
  templateUrl: './cake-order-form.component.html',
  styleUrl: './cake-order-form.component.scss'
})
export class CakeOrderFormComponent implements OnInit {
  customerName = '';
  customerPhone = '';
  deliveryDate = '';
  deliveryTime = '';
  remarks = '';
  advancePaymentMethod = 'Cash';
  customAdvance: number | null = null;

  // Items from master (filtered to cake category only)
  allItems: any[] = [];
  filteredItems: any[] = [];
  categories: any[] = [];
  cakeCategoryId: number | null = null;
  selectedCategoryId: number | null = null;
  itemSearchTerm = '';
  cakeCategoryMissing = false;

  cakeItems: CakeItemForm[] = [];

  // Variant picker
  showVariantPicker = false;
  variantPickerItem: any = null;

  totalAmount = 0;
  advanceAmount = 0;
  balanceAmount = 0;
  isSubmitting = false;

  showReceipt = false;
  receiptOrder: any = null;
  branchId: number | null = null;

  // Branch selector for item catalog
  branches: any[] = [];
  selectedCatalogBranchId: number | null = null;
  branchSubscriptions: BranchSubscription[] = [];

  isBranchSubscribed(branchId: number | null | undefined): boolean {
    if (!branchId) return false;
    const sub = this.branchSubscriptions.find(b => b.branchId === branchId);
    return sub?.hasActiveSubscription ?? false;
  }

  constructor(
    private cakeOrderService: CakeOrderService,
    private posService: PosService,
    private toastr: ToastService,
    private router: Router,
    private route: ActivatedRoute,
    private receiptPrint: ReceiptPrintService,
    private subscriptionService: SubscriptionService
  ) {}

  ngOnInit() {
    this.subscriptionService.checkSubscription().subscribe({
      next: res => { this.branchSubscriptions = res.branchSubscriptions || []; },
      error: () => {}
    });

    const bid = this.route.snapshot.queryParamMap.get('branchId');
    if (bid) {
      this.branchId = +bid;
      this.selectedCatalogBranchId = +bid;
    }
    this.loadBranches();
    this.setMinDeliveryDate();
  }

  loadBranches() {
    this.posService.getBranches().subscribe({
      next: (res: any) => {
        const list: any[] = res.branches || res.branch || res || [];
        this.branches = list;
        // Auto-select first subscribed branch if none set
        if (!this.selectedCatalogBranchId && list.length > 0) {
          const firstSubscribed = list.find(b => this.isBranchSubscribed(b.id)) ?? list[0];
          this.selectedCatalogBranchId = firstSubscribed.id;
          if (!this.branchId) this.branchId = firstSubscribed.id;
        }
        // Load categories and items now that the branch is known
        this.loadCategoriesThenItems();
      },
      error: () => {
        this.loadCategoriesThenItems();
      }
    });
  }

  onCatalogBranchChange() {
    this.loadItemsByCategory();
  }

  formatTime12h(t: string): string {
    if (!t) return '';
    const [hStr, mStr] = t.split(':');
    let h = parseInt(hStr, 10);
    const m = mStr || '00';
    const ampm = h >= 12 ? 'PM' : 'AM';
    h = h % 12 || 12;
    return `${h}:${m} ${ampm}`;
  }

  loadCategoriesThenItems() {
    this.posService.getCategories().subscribe({
      next: (cats: any[]) => {
        this.categories = cats;
        console.log('📂 Categories:', JSON.stringify(cats));
        // Find the "Cakes" category (case-insensitive, check multiple field names)
        const cakeCat = cats.find((c: any) => {
          const name = (c.categoryName || c.name || c.CategoryName || '').toLowerCase();
          return name.includes('cake');
        });
        if (cakeCat) {
          this.cakeCategoryId = cakeCat.categoryId || cakeCat.id || cakeCat.CategoryId;
          this.cakeCategoryMissing = false;
          this.loadItemsByCategory();
        } else {
          // No cake category — do NOT fall back to all items
          this.cakeCategoryMissing = true;
          this.allItems = [];
          this.filteredItems = [];
        }
      },
      error: () => {
        this.cakeCategoryMissing = true;
        this.allItems = [];
        this.filteredItems = [];
      }
    });
  }

  loadItemsByCategory() {
    this.posService.getItemsByCategory(this.cakeCategoryId!, 1, 500, undefined, this.selectedCatalogBranchId ?? undefined).subscribe({
      next: (res: any) => {
        const items: any[] = res.data || res || [];
        // Deduplicate by itemId in case API returns multi-branch duplicates
        const seen = new Set<number>();
        this.allItems = items.filter((i: any) => {
          const id = i.itemId ?? i.id;
          if (seen.has(id)) return false;
          seen.add(id);
          return true;
        });
        this.filterItems();
      },
      error: () => {
        this.allItems = [];
        this.filterItems();
      }
    });
  }

  loadAllItems() {
    this.posService.getItemsPaginated(1, 500).subscribe({
      next: (res: any) => {
        const all = res.data || [];
        if (this.cakeCategoryId) {
          this.allItems = all.filter((i: any) =>
            (i.categoryId || i.CategoryId) === this.cakeCategoryId
          );
        } else {
          this.allItems = all;
        }
        this.filterItems();
      },
      error: () => {}
    });
  }

  filterItems() {
    let items = this.allItems;
    if (this.itemSearchTerm) {
      const term = this.itemSearchTerm.toLowerCase();
      items = items.filter((i: any) => i.itemName?.toLowerCase().includes(term));
    }
    this.filteredItems = items;
  }

  onItemSearch() {
    this.filterItems();
  }

  setMinDeliveryDate() {
    const today = new Date();
    this.deliveryDate = today.toISOString().split('T')[0];
  }

  addItemToOrder(item: any) {
    if (item.hasVariants && item.variants?.length > 0) {
      this.variantPickerItem = item;
      this.showVariantPicker = true;
      return;
    }
    this.pushCakeItem(item, null, item.gstInSalesRate || item.salesRate || 0, item.baseUnit || '1 kg');
  }

  selectVariant(variant: any) {
    if (!this.variantPickerItem) return;
    const rate = variant.gstInSalesRate || (variant.saleRate ?? variant.price ?? 0);
    this.pushCakeItem(this.variantPickerItem, variant.id || null, rate, variant.name || '1 kg');
    this.closeVariantPicker();
  }

  closeVariantPicker() {
    this.showVariantPicker = false;
    this.variantPickerItem = null;
  }

  private pushCakeItem(item: any, variantId: number | null, rate: number, weight: string) {
    this.cakeItems.push({
      itemId: item.id,
      variantId,
      cakeName: item.itemName,
      cakeFlavour: '',
      weight,
      quantity: 1,
      rate,
      customizationCharge: 0,
      amount: rate,
      remarks: '',
      cakeDesign: '',
      customizationDetails: '',
      imageUrl: item.imageUrl || '',
      hsnCode: item.hsnCode || '',
      isCustom: false
    });
    this.calculateTotals();
  }

  addCustomCake() {
    this.cakeItems.push({
      itemId: null,
      variantId: null,
      cakeName: '',
      cakeFlavour: '',
      weight: '1 kg',
      quantity: 1,
      rate: 0,
      customizationCharge: 0,
      amount: 0,
      remarks: '',
      cakeDesign: '',
      customizationDetails: '',
      imageUrl: '',
      hsnCode: '',
      isCustom: true
    });
  }

  removeCakeItem(index: number) {
    this.cakeItems.splice(index, 1);
    this.calculateTotals();
  }

  cancelOrder() {
    this.cakeItems = [];
    this.customerName = '';
    this.customerPhone = '';
    this.deliveryDate = '';
    this.deliveryTime = '';
    this.remarks = '';
    this.customAdvance = null;
    this.advancePaymentMethod = 'Cash';
    this.totalAmount = 0;
    this.advanceAmount = 0;
    this.balanceAmount = 0;
    this.setMinDeliveryDate();
  }

  onItemChange(index: number) {
    const item = this.cakeItems[index];
    item.amount = (item.rate + item.customizationCharge) * item.quantity;
    this.calculateTotals();
  }

  calculateTotals() {
    this.totalAmount = this.cakeItems.reduce((sum, item) => sum + item.amount, 0);
    if (this.customAdvance && this.customAdvance > 0) {
      this.advanceAmount = this.customAdvance;
    } else {
      this.advanceAmount = Math.round(this.totalAmount * 0.30 * 100) / 100;
    }
    this.balanceAmount = this.totalAmount - this.advanceAmount;
  }

  onAdvanceChange() {
    this.calculateTotals();
  }

  getImageUrl(path: string): string {
    if (!path) return '';
    if (path.startsWith('http')) return path;
    return SERVER_BASE_URL + path;
  }

  isInCart(item: any): boolean {
    return this.cakeItems.some(i => i.itemId === item.id);
  }

  submitOrder() {
    if (!this.customerName.trim()) { this.toastr.warning('Please enter customer name'); return; }
    if (!this.deliveryDate) { this.toastr.warning('Please select delivery date'); return; }
    if (this.cakeItems.length === 0) { this.toastr.warning('Please add at least one cake'); return; }
    if (this.cakeItems.some(i => !i.cakeName.trim() || i.rate <= 0)) {
      this.toastr.warning('Please fill all cake details with valid rate'); return;
    }
    if (this.branchId && !this.isBranchSubscribed(this.branchId)) {
      this.toastr.warning('This branch does not have an active subscription'); return;
    }

    this.isSubmitting = true;
    const order = {
      branchId: this.branchId ?? undefined,
      customerName: this.customerName,
      customerPhone: this.customerPhone,
      deliveryDate: this.deliveryDate,
      deliveryTime: this.deliveryTime,
      advanceAmount: this.customAdvance && this.customAdvance > 0 ? this.customAdvance : undefined,
      advancePaymentMethod: this.advancePaymentMethod,
      remarks: this.remarks,
      items: this.cakeItems.map(i => ({
        itemId: i.itemId || undefined,
        cakeName: i.cakeName,
        cakeFlavour: i.cakeFlavour || undefined,
        weight: i.weight,
        quantity: i.quantity,
        rate: i.rate,
        customizationCharge: i.customizationCharge,
        amount: i.amount,
        remarks: i.remarks || undefined,
        cakeDesign: i.cakeDesign || undefined,
        customizationDetails: i.customizationDetails || undefined,
        imageUrl: i.imageUrl || undefined
      }))
    };

    this.cakeOrderService.create(order).subscribe({
      next: (res) => {
        this.toastr.success(res.message || 'Cake order placed!');
        this.isSubmitting = false;
        this.receiptOrder = {
          orderNo: res.orderNo,
          customerName: this.customerName,
          customerPhone: this.customerPhone,
          deliveryDate: this.deliveryDate,
          deliveryTime: this.deliveryTime,
          totalAmount: res.totalAmount,
          advanceAmount: res.advanceAmount,
          balanceAmount: res.balanceAmount,
          advancePaymentMethod: this.advancePaymentMethod,
          remarks: this.remarks,
          items: this.cakeItems
        };
        this.showReceipt = true;
      },
      error: (err) => {
        this.toastr.error(err.error?.message || 'Failed to place order');
        this.isSubmitting = false;
      }
    });
  }

  printReceipt() {
    if (this.receiptOrder) this.receiptPrint.printCakeOrderAdvanceReceipt(this.receiptOrder);
  }

  goToOrders() {
    this.router.navigate(['/app/cake-orders']);
  }
}
