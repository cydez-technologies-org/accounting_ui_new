import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClientModule } from '@angular/common/http';
import {
  ImpersonateService,
  DistributorSubscriptionsResponse,
  DistributorSubscriptionItem
} from '../../services/impersonate.service';

@Component({
  selector: 'app-distributor-subscriptions',
  standalone: true,
  imports: [CommonModule, FormsModule, HttpClientModule],
  providers: [ImpersonateService],
  templateUrl: './distributor-subscriptions.component.html',
  styleUrls: ['./distributor-subscriptions.component.scss']
})
export class DistributorSubscriptionsComponent implements OnInit {

  loading = false;
  activeTab: 'all' | 'demo' | 'plans' = 'all';
  statusFilter = 'all';
  searchTerm = '';

  // Summary tiles
  activeSubscriptions = 0;
  activeTrials = 0;
  pastDue = 0;
  monthlyRevenue = 0;

  // Data
  subscriptions: DistributorSubscriptionItem[] = [];
  filteredSubscriptions: DistributorSubscriptionItem[] = [];

  // Edit modal
  showEditModal = false;
  selectedSubscription: DistributorSubscriptionItem | null = null;
  newTrialDays = 7;

  constructor(private impersonateService: ImpersonateService) {}

  ngOnInit(): void {
    this.loadSubscriptions();
  }

  loadSubscriptions(): void {
    this.loading = true;
    this.impersonateService.getDistributorSubscriptions().subscribe({
      next: (data: DistributorSubscriptionsResponse) => {
        this.activeSubscriptions = data.activeSubscriptions;
        this.activeTrials = data.activeTrials;
        this.pastDue = data.pastDue;
        this.monthlyRevenue = data.monthlyRevenue;
        this.subscriptions = data.subscriptions;
        this.applyFilters();
        this.loading = false;
      },
      error: (err) => {
        console.error('Failed to load subscriptions', err);
        this.loading = false;
      }
    });
  }

  setTab(tab: 'all' | 'demo' | 'plans'): void {
    this.activeTab = tab;
    this.applyFilters();
  }

  applyFilters(): void {
    let items = [...this.subscriptions];

    // Tab filter
    if (this.activeTab === 'demo') {
      items = items.filter(s => s.status === 'Trial');
    }

    // Status filter
    if (this.statusFilter !== 'all') {
      items = items.filter(s => s.status.toLowerCase() === this.statusFilter.toLowerCase());
    }

    // Search filter
    if (this.searchTerm.trim()) {
      const term = this.searchTerm.toLowerCase();
      items = items.filter(s =>
        (s.dealerName?.toLowerCase().includes(term)) ||
        (s.customerName?.toLowerCase().includes(term)) ||
        (s.storeName?.toLowerCase().includes(term)) ||
        (s.planName?.toLowerCase().includes(term))
      );
    }

    this.filteredSubscriptions = items;
  }

  onSearchChange(): void {
    this.applyFilters();
  }

  onStatusFilterChange(): void {
    this.applyFilters();
  }

  getStatusClass(status: string): string {
    switch (status.toLowerCase()) {
      case 'active': return 'status-active';
      case 'trial': return 'status-trial';
      case 'expired': return 'status-expired';
      default: return 'status-default';
    }
  }

  getPlanClass(planName: string | null): string {
    if (!planName) return 'plan-default';
    const name = planName.toLowerCase();
    if (name.includes('enterprise')) return 'plan-enterprise';
    if (name.includes('professional') || name.includes('pro')) return 'plan-professional';
    if (name.includes('basic') || name.includes('starter')) return 'plan-basic';
    return 'plan-default';
  }

  getLicensePercent(item: DistributorSubscriptionItem): number {
    if (!item.totalLicenses || item.totalLicenses === 0) return 0;
    return Math.round((item.activeLicenses / item.totalLicenses) * 100);
  }

  formatCurrency(amount: number): string {
    return '₹' + amount.toLocaleString('en-IN');
  }

  exportCSV(): void {
    const headers = ['Customer', 'Dealer', 'Plan', 'Status', 'Demo Days', 'Billing', 'Amount', 'Licenses', 'Period'];
    const rows = this.filteredSubscriptions.map(s => [
      s.customerName,
      s.dealerName,
      s.planName || 'N/A',
      s.status,
      s.demoDaysRemaining ?? 'N/A',
      s.billing,
      s.totalCost,
      `${s.activeLicenses}/${s.totalLicenses}`,
      s.period
    ]);

    const csvContent = [headers, ...rows].map(r => r.map(cell => `"${cell}"`).join(',')).join('\n');
    const blob = new Blob([csvContent], { type: 'text/csv;charset=utf-8;' });
    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = `subscriptions_${new Date().toISOString().slice(0, 10)}.csv`;
    link.click();
  }

  get totalSubscriptions(): number {
    return this.subscriptions.length;
  }

  // --- UI helpers ---
  private avatarColors = [
    '#3b82f6','#8b5cf6','#ec4899','#f59e0b','#10b981','#06b6d4',
    '#6366f1','#ef4444','#14b8a6','#f97316','#84cc16','#a855f7',
    '#0ea5e9','#e11d48','#22c55e','#eab308'
  ];

  getAvatarColor(index: number): string {
    return this.avatarColors[index % this.avatarColors.length];
  }

  openEditModal(subscription: DistributorSubscriptionItem): void {
    if (subscription.status !== 'Trial') {
      alert('Can only edit trial days for Trial subscriptions.');
      return;
    }
    this.selectedSubscription = subscription;
    this.newTrialDays = subscription.demoDaysRemaining || 7;
    this.showEditModal = true;
  }

  closeEditModal(): void {
    this.showEditModal = false;
    this.selectedSubscription = null;
    this.newTrialDays = 7;
  }

  saveTrialDays(): void {
    if (!this.selectedSubscription || this.newTrialDays <= 0) {
      alert('Please enter a valid number of trial days.');
      return;
    }

    const sub = this.selectedSubscription;
    const request$ = sub.assignmentId
      ? this.impersonateService.updateTrialDays(sub.assignmentId, this.newTrialDays)
      : this.impersonateService.updateSubscriptionTrial(sub.userId, this.newTrialDays);

    request$.subscribe({
      next: () => {
        alert('Trial days updated successfully!');
        this.closeEditModal();
        this.loadSubscriptions();
      },
      error: (err) => {
        console.error('Failed to update trial days', err);
        alert('Failed to update trial days: ' + (err.error?.message || 'Unknown error'));
      }
    });
  }
}
