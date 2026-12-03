import { Component, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { CakeOrderService, CakeOrder } from '../../../services/cake-order.service';
import { PosService } from '../../../services/pos.service';
import { ToastService } from '../../../shared/services/toast.service';
import { ReceiptPrintService } from '../../../shared/services/receipt-print.service';
import { SERVER_BASE_URL } from '../../../shared/constants/api.constants';

interface ExtraItem {
  itemId: number | null;
  itemName: string;
  quantity: number;
  rate: number;
  amount: number;
}

@Component({
  selector: 'app-cake-delivery',
  standalone: false,
  templateUrl: './cake-delivery.component.html',
  styleUrl: './cake-delivery.component.scss'
})
export class CakeDeliveryComponent implements OnInit {
  order: CakeOrder | null = null;
  isLoading = true;
  isCompleting = false;
  balancePaymentMethod = 'Cash';

  // Extra items
  extraItems: ExtraItem[] = [];
  showItemPicker = false;
  allItems: any[] = [];
  filteredPickerItems: any[] = [];
  pickerSearch = '';

  // Totals
  extraItemsTotal = 0;
  grandTotal = 0;
  finalBalance = 0;

  // Receipt state
  showReceipt = false;
  completedOrder: any = null;

  constructor(
    private route: ActivatedRoute,
    private router: Router,
    private cakeOrderService: CakeOrderService,
    private posService: PosService,
    private toastr: ToastService,
    private receiptPrint: ReceiptPrintService
  ) {}

  ngOnInit() {
    const id = this.route.snapshot.params['id'];
    if (id) {
      this.loadOrder(+id);
    }
    this.loadAllItems();
  }

  loadOrder(id: number) {
    this.isLoading = true;
    this.cakeOrderService.getById(id).subscribe({
      next: (order) => {
        this.order = order;
        this.isLoading = false;
        this.recalculate();
      },
      error: () => {
        this.toastr.error('Order not found');
        this.router.navigate(['/app/cake-orders']);
      }
    });
  }

  loadAllItems() {
    this.posService.getItemsPaginated(1, 500).subscribe({
      next: (res: any) => {
        this.allItems = res.data || [];
        this.filteredPickerItems = this.allItems;
      },
      error: () => {}
    });
  }

  // Extra items management
  toggleItemPicker() {
    this.showItemPicker = !this.showItemPicker;
    this.pickerSearch = '';
    this.filteredPickerItems = this.allItems;
  }

  filterPickerItems() {
    if (!this.pickerSearch) {
      this.filteredPickerItems = this.allItems;
    } else {
      const term = this.pickerSearch.toLowerCase();
      this.filteredPickerItems = this.allItems.filter((i: any) =>
        i.itemName?.toLowerCase().includes(term) ||
        i.barcode?.toLowerCase().includes(term)
      );
    }
  }

  addExtraItem(item: any) {
    // Use gstInSalesRate for tax-exclusive items (matches cake order form behaviour)
    const rate = item.gstInSalesRate || item.salesRate || 0;
    const existing = this.extraItems.find(e => e.itemId === item.id);
    if (existing) {
      existing.quantity++;
      existing.amount = existing.rate * existing.quantity;
    } else {
      this.extraItems.push({
        itemId: item.id,
        itemName: item.itemName,
        quantity: 1,
        rate: rate,
        amount: rate
      });
    }
    this.showItemPicker = false;
    this.recalculate();
  }

  addCustomExtraItem() {
    this.extraItems.push({
      itemId: null,
      itemName: '',
      quantity: 1,
      rate: 0,
      amount: 0
    });
  }

  updateExtraItem(index: number) {
    const item = this.extraItems[index];
    item.amount = item.rate * item.quantity;
    this.recalculate();
  }

  removeExtraItem(index: number) {
    this.extraItems.splice(index, 1);
    this.recalculate();
  }

  recalculate() {
    if (!this.order) return;
    this.extraItemsTotal = this.extraItems.reduce((sum, i) => sum + i.amount, 0);
    this.grandTotal = this.order.totalAmount + this.extraItemsTotal;
    this.finalBalance = this.grandTotal - this.order.advanceAmount;
  }

  getImageUrl(item: any): string {
    const path = item.imagePath || item.imageUrl;
    if (!path) return '';
    if (path.startsWith('http')) return path;
    return `${SERVER_BASE_URL}/${path}`;
  }

  completeOrder() {
    if (!this.order) return;

    if (this.order.status !== 'Pending') {
      this.toastr.warning('This order is already ' + this.order.status);
      return;
    }

    // Validate extra items
    if (this.extraItems.some(i => !i.itemName.trim() || i.rate <= 0)) {
      this.toastr.warning('Please fill all extra item details with valid rate');
      return;
    }

    this.isCompleting = true;
    const payload: any = {
      paymentMethod: this.balancePaymentMethod
    };

    if (this.extraItems.length > 0) {
      payload.extraItems = this.extraItems.map(i => ({
        itemId: i.itemId,
        itemName: i.itemName,
        quantity: i.quantity,
        rate: i.rate,
        amount: i.amount
      }));
    }

    this.cakeOrderService.complete(this.order.id, this.balancePaymentMethod, this.extraItems).subscribe({
      next: (res) => {
        this.toastr.success(res.message || 'Order converted to sale!');
        this.isCompleting = false;
        this.completedOrder = {
          ...this.order,
          extraItems: this.extraItems,
          extraItemsTotal: this.extraItemsTotal,
          grandTotal: this.grandTotal,
          finalBalance: this.finalBalance,
          balancePaymentMethod: this.balancePaymentMethod
        };
        this.showReceipt = true;
      },
      error: (err) => {
        this.toastr.error(err.error?.message || err.error || 'Failed to convert to sale');
        this.isCompleting = false;
      }
    });
  }

  printReceipt() {
    if (this.completedOrder) {
      this.receiptPrint.printCakeOrderBalanceReceipt(this.completedOrder);
    }
  }

  formatDate(date: string): string {
    return new Date(date).toLocaleDateString('en-IN', {
      day: '2-digit', month: 'short', year: 'numeric'
    });
  }

  goBack() {
    this.router.navigate(['/app/cake-orders']);
  }
}
