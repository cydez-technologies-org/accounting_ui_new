import { Component, OnInit } from '@angular/core';
import { Router } from '@angular/router';
import { CakeOrderService, CakeOrder } from '../../../services/cake-order.service';
import { ToastService } from '../../../shared/services/toast.service';

@Component({
  selector: 'app-cake-order-list',
  standalone: false,
  templateUrl: './cake-order-list.component.html',
  styleUrl: './cake-order-list.component.scss'
})
export class CakeOrderListComponent implements OnInit {
  orders: CakeOrder[] = [];
  filteredOrders: CakeOrder[] = [];
  statusFilter = 'all';
  searchTerm = '';
  isLoading = true;
  expandedOrderId: number | null = null;

  constructor(
    private cakeOrderService: CakeOrderService,
    private toastr: ToastService,
    private router: Router
  ) {}

  ngOnInit() {
    this.loadOrders();
  }

  loadOrders() {
    this.isLoading = true;
    const status = this.statusFilter === 'all' ? undefined : this.statusFilter;
    this.cakeOrderService.getAll(status).subscribe({
      next: (data) => {
        this.orders = data;
        this.applyFilter();
        this.isLoading = false;
      },
      error: () => {
        this.toastr.error('Failed to load orders');
        this.isLoading = false;
      }
    });
  }

  clearSearch() {
    this.searchTerm = '';
    this.applyFilter();
  }

  applyFilter() {
    let filtered = this.orders;
    if (this.searchTerm) {
      const term = this.searchTerm.toLowerCase();
      filtered = filtered.filter(o =>
        o.orderNo.toLowerCase().includes(term) ||
        o.customerName.toLowerCase().includes(term) ||
        o.customerPhone?.includes(term)
      );
    }
    this.filteredOrders = filtered;
  }

  onStatusChange() {
    this.loadOrders();
  }

  toggleExpand(orderId: number) {
    this.expandedOrderId = this.expandedOrderId === orderId ? null : orderId;
  }

  cancelOrder(order: CakeOrder) {
    if (!confirm(`Cancel order ${order.orderNo}?`)) return;
    this.cakeOrderService.cancel(order.id).subscribe({
      next: () => {
        this.toastr.success(`Order ${order.orderNo} cancelled`);
        this.loadOrders();
      },
      error: (err) => this.toastr.error(err.error?.message || 'Failed to cancel')
    });
  }

  goToDelivery(order: CakeOrder) {
    this.router.navigate(['/app/cake-orders/delivery', order.id]);
  }

  newOrder() {
    this.router.navigate(['/app/cake-orders/new']);
  }

  getStatusClass(status: string): string {
    switch (status?.toLowerCase()) {
      case 'pending': return 'status-pending';
      case 'completed': return 'status-completed';
      case 'cancelled': return 'status-cancelled';
      default: return '';
    }
  }

  formatDate(date: string): string {
    return new Date(date).toLocaleDateString('en-IN', {
      day: '2-digit', month: 'short', year: 'numeric'
    });
  }
}
