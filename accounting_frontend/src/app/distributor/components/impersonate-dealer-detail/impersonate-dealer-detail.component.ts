import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { HttpClientModule } from '@angular/common/http';
import { ImpersonateService, DealerTiles } from '../../services/impersonate.service';
import { DealerService, Dealer } from '../../services/dealer.service';
import { DistributorKeyService } from '../../services/distributor-key.service';

@Component({
  selector: 'app-impersonate-dealer-detail',
  standalone: true,
  imports: [CommonModule, RouterModule, HttpClientModule],
  providers: [ImpersonateService, DealerService, DistributorKeyService],
  templateUrl: './impersonate-dealer-detail.component.html',
  styleUrls: ['./impersonate-dealer-detail.component.scss']
})
export class ImpersonateDealerDetailComponent implements OnInit {
  dealerId!: number;
  dealer: Dealer | null = null;

  tiles: DealerTiles = {
    totalCustomers: 0,
    activeCustomers: 0,
    trialCustomers: 0,
    expiringSoon: 0,
    salesMTD: 0
  };

  customers: any[] = [];

  isLoadingDealer = true;
  isLoadingTiles = true;
  isLoadingCustomers = true;

  keysIssued = 0;
  isLoadingKeys = true;

  activeTab: 'overview' | 'customers' = 'overview';

  constructor(
    private route: ActivatedRoute,
    private router: Router,
    private impersonateService: ImpersonateService,
    private dealerService: DealerService,
    private keyService: DistributorKeyService
  ) {}

  ngOnInit(): void {
    this.dealerId = +this.route.snapshot.paramMap.get('dealerId')!;
    this.loadAll();
  }

  loadAll(): void {
    this.loadDealerInfo();
    this.loadTiles();
    this.loadCustomers();
    this.loadKeysIssued();
  }

  loadKeysIssued(): void {
    this.isLoadingKeys = true;
    this.keyService.getDealerTransactions(this.dealerId).subscribe({
      next: (txs) => {
        this.keysIssued = txs.reduce((sum, tx) => sum + tx.keysPurchased, 0);
        this.isLoadingKeys = false;
      },
      error: () => { this.isLoadingKeys = false; }
    });
  }

  loadDealerInfo(): void {
    this.isLoadingDealer = true;
    this.dealerService.getDealerById(this.dealerId).subscribe({
      next: (d) => {
        this.dealer = d;
        this.isLoadingDealer = false;
      },
      error: () => { this.isLoadingDealer = false; }
    });
  }

  loadTiles(): void {
    this.isLoadingTiles = true;
    this.impersonateService.getDealerTiles(this.dealerId).subscribe({
      next: (data) => {
        this.tiles = data;
        this.isLoadingTiles = false;
      },
      error: () => { this.isLoadingTiles = false; }
    });
  }

  loadCustomers(): void {
    this.isLoadingCustomers = true;
    this.impersonateService.getDealerCustomers(this.dealerId).subscribe({
      next: (data) => {
        this.customers = data || [];
        this.isLoadingCustomers = false;
      },
      error: () => { this.isLoadingCustomers = false; }
    });
  }

  exitImpersonation(): void {
    this.router.navigate(['/distributor/dashboard/impersonate']);
  }

  switchTab(tab: 'overview' | 'customers'): void {
    this.activeTab = tab;
  }

  inferPlan(licenses: number): string {
    if (licenses >= 20) return 'Enterprise';
    if (licenses >= 10) return 'Professional';
    return 'Starter';
  }

  formatCurrency(value: number): string {
    return '₹' + (value ?? 0).toLocaleString('en-IN');
  }

  getLastActivity(): string {
    if (this.dealer?.updatedAt) {
      const diff = Date.now() - new Date(this.dealer.updatedAt).getTime();
      const mins = Math.floor(diff / 60000);
      if (mins < 1) return 'Just now';
      if (mins < 60) return `${mins} min ago`;
      const hours = Math.floor(mins / 60);
      if (hours < 24) return `${hours} hr ago`;
      const days = Math.floor(hours / 24);
      return `${days} day${days > 1 ? 's' : ''} ago`;
    }
    return 'N/A';
  }

  formatTimestamp(ts: string): string {
    if (!ts) return '-';
    const d = new Date(ts);
    return d.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' });
  }
}
