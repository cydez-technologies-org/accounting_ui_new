import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClientModule } from '@angular/common/http';
import { DistributorCustomerService, DistributorCustomer } from '../../services/distributor-customer.service';
import { AuthService } from '../../../auth/services/auth.service';

@Component({
  selector: 'app-distributor-customer-list',
  standalone: true,
  imports: [CommonModule, FormsModule, HttpClientModule],
  providers: [DistributorCustomerService],
  templateUrl: './distributor-customer-list.component.html',
  styleUrls: ['./distributor-customer-list.component.scss']
})
export class DistributorCustomerListComponent implements OnInit {
  customers: DistributorCustomer[] = [];
  filteredCustomers: DistributorCustomer[] = [];
  searchTerm = '';
  filterStatus = '';
  dateFrom = '';
  dateTo = '';
  loading = false;
  errorMessage = '';

  constructor(
    private customerService: DistributorCustomerService,
    private authService: AuthService
  ) {}

  ngOnInit(): void {
    this.loadCustomers();
  }

  loadCustomers(): void {
    this.loading = true;
    this.errorMessage = '';

    const distributorId = this.authService.getDistributorId();
    if (!distributorId) {
      this.errorMessage = 'Unable to resolve distributor. Please log in again.';
      this.loading = false;
      return;
    }

    this.customerService.getDistributorCustomers(distributorId).subscribe({
      next: (data) => {
        this.customers = data;
        this.applyFilters();
        this.loading = false;
      },
      error: (err) => {
        console.error('Error loading customers:', err);
        this.errorMessage = 'Failed to load customers. Please try again.';
        this.loading = false;
      }
    });
  }

  applyFilters(): void {
    this.filteredCustomers = this.customers.filter(c => {
      const matchesSearch = !this.searchTerm ||
        (c.fullName?.toLowerCase().includes(this.searchTerm.toLowerCase())) ||
        (c.email?.toLowerCase().includes(this.searchTerm.toLowerCase())) ||
        (c.phoneNumber?.includes(this.searchTerm)) ||
        (c.storeName?.toLowerCase().includes(this.searchTerm.toLowerCase())) ||
        (c.customerCode?.toLowerCase().includes(this.searchTerm.toLowerCase())) ||
        (c.dealerName?.toLowerCase().includes(this.searchTerm.toLowerCase())) ||
        (c.referredByName?.toLowerCase().includes(this.searchTerm.toLowerCase())) ||
        (c.referredByInviteCode?.toLowerCase().includes(this.searchTerm.toLowerCase()));

      const status = c.subscriptionStatus?.toLowerCase() || '';
      const matchesStatus = !this.filterStatus ||
        status === this.filterStatus.toLowerCase() ||
        (!c.subscriptionStatus && this.filterStatus === 'Unassigned');

      // Date range filter on createdAt
      let matchesDate = true;
      if (this.dateFrom || this.dateTo) {
        const created = c.createdAt ? new Date(c.createdAt) : null;
        if (!created) {
          matchesDate = false;
        } else {
          if (this.dateFrom) {
            const from = new Date(this.dateFrom);
            from.setHours(0, 0, 0, 0);
            if (created < from) matchesDate = false;
          }
          if (this.dateTo) {
            const to = new Date(this.dateTo);
            to.setHours(23, 59, 59, 999);
            if (created > to) matchesDate = false;
          }
        }
      }

      return matchesSearch && matchesStatus && matchesDate;
    });
  }

  onSearch(): void {
    this.applyFilters();
  }

  clearDates(): void {
    this.dateFrom = '';
    this.dateTo = '';
    this.applyFilters();
  }

  getStatusClass(status: string): string {
    switch (status?.toLowerCase()) {
      case 'active': return 'status-active';
      case 'trial': return 'status-trial';
      case 'expired': return 'status-expired';
      default: return 'status-default';
    }
  }

  getDaysRemaining(endDate: string | undefined): string {
    if (!endDate) return '—';
    const end = new Date(endDate);
    const now = new Date();
    const diff = Math.ceil((end.getTime() - now.getTime()) / (1000 * 60 * 60 * 24));
    if (diff < 0) return 'Expired';
    if (diff === 0) return 'Today';
    return `${diff} days`;
  }

  getExpiresClass(endDate: string | undefined): string {
    if (!endDate) return '';
    const end = new Date(endDate);
    const now = new Date();
    const diff = Math.ceil((end.getTime() - now.getTime()) / (1000 * 60 * 60 * 24));
    if (diff < 0) return 'expires-expired';
    if (diff <= 7) return 'expires-soon';
    return 'expires-ok';
  }

  private avatarColors = [
    '#6366f1', '#8b5cf6', '#a855f7', '#d946ef',
    '#ec4899', '#f43f5e', '#ef4444', '#f97316',
    '#eab308', '#84cc16', '#22c55e', '#14b8a6',
    '#06b6d4', '#0ea5e9', '#3b82f6', '#6366f1'
  ];

  getAvatarColor(index: number): string {
    return this.avatarColors[index % this.avatarColors.length];
  }

  toggleCustomerStatus(customer: DistributorCustomer): void {
    const action = customer.isActive !== false ? 'deactivate' : 'activate';
    if (!confirm(`Are you sure you want to ${action} ${customer.fullName || 'this customer'}?`)) return;

    this.customerService.toggleCustomerStatus(customer.userId).subscribe({
      next: (res) => {
        customer.isActive = res.isActive;
      },
      error: (err) => {
        console.error('Error toggling customer status:', err);
        this.errorMessage = `Failed to ${action} customer. Please try again.`;
      }
    });
  }

  exportCustomers(): void {
    const data = this.filteredCustomers;
    if (data.length === 0) {
      alert('No customers to export');
      return;
    }

    const headers = ['Customer Code', 'Name', 'Email', 'Phone', 'Store', 'Dealer', 'Source', 'Referral Code', 'Referred By', 'Referral Type', 'Status', 'Created'];
    const rows = data.map(c => [
      c.customerCode || '',
      c.fullName || '',
      c.email || '',
      c.phoneNumber || '',
      c.storeName || '',
      c.dealerName || '',
      c.source || '',
      c.referredByInviteCode || '',
      c.referredByName || '',
      c.referralType || '',
      c.subscriptionStatus || 'Unassigned',
      c.createdAt ? new Date(c.createdAt).toLocaleDateString() : ''
    ]);

    const csvContent = [
      headers.join(','),
      ...rows.map(row => row.map(cell => `"${String(cell).replace(/"/g, '""')}"`).join(','))
    ].join('\n');

    const blob = new Blob([csvContent], { type: 'text/csv;charset=utf-8;' });
    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = `customers-export-${new Date().toISOString().split('T')[0]}.csv`;
    link.style.visibility = 'hidden';
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
  }
}
