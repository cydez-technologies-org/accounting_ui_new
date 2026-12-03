import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { HttpClientModule } from '@angular/common/http';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { DealerService, Dealer } from '../../services/dealer.service';
import { ImpersonateService } from '../../services/impersonate.service';
import { AuthService } from '../../../auth/services/auth.service';
import { DistributorKeyService } from '../../services/distributor-key.service';

interface DealerCard extends Dealer {
  customerCount: number;
  keysIssued: number;
  plan: string;
}

@Component({
  selector: 'app-impersonate-dealer',
  standalone: true,
  imports: [CommonModule, FormsModule, HttpClientModule],
  providers: [DealerService, ImpersonateService, DistributorKeyService],
  templateUrl: './impersonate-dealer.component.html',
  styleUrls: ['./impersonate-dealer.component.scss']
})
export class ImpersonateDealerComponent implements OnInit {
  dealers: DealerCard[] = [];
  filteredDealers: DealerCard[] = [];
  searchTerm = '';
  loading = false;

  avatarColors = [
    '#f44336','#e91e63','#9c27b0','#673ab7','#3f51b5','#2196f3','#03a9f4','#00bcd4',
    '#009688','#4caf50','#8bc34a','#cddc39','#ff9800','#ff5722','#795548','#607d8b'
  ];

  private distributorId: number;

  constructor(
    private dealerService: DealerService,
    private impersonateService: ImpersonateService,
    private keyService: DistributorKeyService,
    private authService: AuthService,
    private router: Router
  ) {
    this.distributorId = this.authService.getDistributorId() ?? 0;
  }

  ngOnInit(): void {
    this.loadDealers();
  }

  loadDealers(): void {
    this.loading = true;
    const dealers$ = this.distributorId
      ? this.dealerService.getDealersByDistributor(this.distributorId)
      : this.dealerService.getAllDealers();
    dealers$.subscribe({
      next: (dealers) => {
        // For each dealer, fetch their customer count via tiles
        const tileRequests = dealers.map(d =>
          this.impersonateService.getDealerTiles(d.id!).pipe(
            catchError(() => of({ totalCustomers: 0, activeCustomers: 0, trialCustomers: 0, expiringSoon: 0, salesMTD: 0 }))
          )
        );

        // Also fetch key transactions to sum keys issued per dealer
        const txRequest = this.keyService.getDistributorTransactions(this.distributorId).pipe(
          catchError(() => of([]))
        );

        if (tileRequests.length === 0) {
          this.dealers = [];
          this.filteredDealers = [];
          this.loading = false;
          return;
        }

        forkJoin([forkJoin(tileRequests), txRequest]).subscribe({
          next: ([tilesArray, transactions]) => {
            // Build a map of dealerId → total keys issued
            const keysMap: Record<number, number> = {};
            for (const tx of transactions) {
              keysMap[tx.dealerId] = (keysMap[tx.dealerId] || 0) + tx.keysPurchased;
            }

            this.dealers = dealers.map((d, i) => ({
              ...d,
              customerCount: tilesArray[i].totalCustomers || 0,
              keysIssued: keysMap[d.id!] || 0,
              plan: this.inferPlan(d.billexLicenses)
            }));
            this.applyFilter();
            this.loading = false;
          },
          error: () => {
            this.dealers = dealers.map(d => ({
              ...d,
              customerCount: 0,
              keysIssued: 0,
              plan: this.inferPlan(d.billexLicenses)
            }));
            this.applyFilter();
            this.loading = false;
          }
        });
      },
      error: () => {
        this.loading = false;
      }
    });
  }

  applyFilter(): void {
    const term = this.searchTerm.toLowerCase();
    this.filteredDealers = this.dealers.filter(d =>
      !term ||
      d.dealerCompanyName.toLowerCase().includes(term) ||
      (d.dealerId?.toLowerCase().includes(term)) ||
      d.region.toLowerCase().includes(term)
    );
  }

  onSearch(): void {
    this.applyFilter();
  }

  impersonate(dealer: DealerCard): void {
    this.router.navigate(['/distributor/dashboard/impersonate', dealer.id]);
  }

  getStatusClass(status: string): string {
    switch (status?.toLowerCase()) {
      case 'active': return 'status-active';
      case 'suspended': return 'status-suspended';
      case 'inactive': case 'pending': return 'status-inactive';
      default: return 'status-default';
    }
  }

  getAvatarColor(index: number): string {
    return this.avatarColors[index % this.avatarColors.length];
  }

  private inferPlan(licenses: number): string {
    if (licenses >= 20) return 'Enterprise';
    if (licenses >= 10) return 'Professional';
    return 'Starter';
  }
}
