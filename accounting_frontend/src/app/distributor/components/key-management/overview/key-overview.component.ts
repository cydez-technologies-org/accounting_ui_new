import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { IssueKeysDialogComponent } from '../issue-keys-dialog/issue-keys-dialog.component';
import { AuthService } from '../../../../auth/services/auth.service';
import { ExportService, ExportColumn } from '../../../../shared/services/export.service';
import {
  DistributorKeyService,
  KeyTransaction,
  ConsumptionTrackingResponse,
  DealerConsumptionBreakdown
} from '../../../services/distributor-key.service';

@Component({
  selector: 'app-dist-key-overview',
  standalone: true,
  imports: [CommonModule, IssueKeysDialogComponent],
  templateUrl: './key-overview.component.html',
  styleUrls: ['./key-overview.component.scss']
})
export class DistKeyOverviewComponent implements OnInit {
  showIssueDialog = false;
  distributorId: number;
  loading = true;

  totalDealers = 0;
  totalActivated = 0;
  activatedThisMonth = 0;
  activatedCommercialThisMonth = 0;
  activatedPromotionalThisMonth = 0;
  totalCommercialActivated = 0;
  totalPromotionalActivated = 0;

  dealerBreakdown: DealerConsumptionBreakdown[] = [];

  // Hover popup state
  hoveredDealer: number | null = null;
  hoveredColumn: string = '';
  popupStyle: { [key: string]: string } = {};

  cards = [
    {
      title: 'Key Ledger',
      description: 'Master transaction ledger across all dealers.',
      icon: 'fas fa-book',
      route: '/distributor/dashboard/key-management/ledger',
      accent: 'blue',
      action: ''
    },
    {
      title: 'Consumption Tracking',
      description: 'Track key usage by dealers and customers.',
      icon: 'fas fa-chart-bar',
      route: '/distributor/dashboard/key-management/consumption',
      accent: 'violet',
      action: ''
    },
    {
      title: 'Issue Keys',
      description: 'Issue new keys to dealers from inventory.',
      icon: 'fas fa-key',
      route: '',
      accent: 'teal',
      action: 'issueKeys'
    }
  ];

  constructor(
    private router: Router,
    private authService: AuthService,
    private keyService: DistributorKeyService,
    private exportService: ExportService
  ) {
    this.distributorId = this.authService.getDistributorId() ?? 1;
  }

  ngOnInit(): void {
    this.loadData();
  }

  loadData(): void {
    this.loading = true;
    this.keyService.getConsumptionTracking(this.distributorId).subscribe({
      next: (data) => {
        this.dealerBreakdown = data.dealerBreakdown;
        this.totalDealers = data.dealerBreakdown.length;

        // Total activated = totalConsumed from summary
        this.totalActivated = data.summary.totalConsumed;
        this.totalCommercialActivated = data.summary.commercialConsumed;
        this.totalPromotionalActivated = data.summary.promotionalConsumed;

        // Activated this month
        const now = new Date();
        const monthStart = new Date(now.getFullYear(), now.getMonth(), 1);
        const thisMonthItems = data.customerConsumption.filter(c => {
          if (!c.activatedAt) return false;
          const d = new Date(c.activatedAt);
          return d >= monthStart;
        });
        this.activatedThisMonth = thisMonthItems.length;
        this.activatedCommercialThisMonth = thisMonthItems.filter(c => c.keyType === 'Commercial').length;
        this.activatedPromotionalThisMonth = thisMonthItems.filter(c => c.keyType === 'Promotional').length;

        this.loading = false;
      },
      error: () => {
        this.loading = false;
      }
    });
  }

  navigateTo(card: any): void {
    if (card.action === 'issueKeys') {
      this.showIssueDialog = true;
      return;
    }
    if (card.route) {
      this.router.navigate([card.route]);
    }
  }

  onKeysIssued(txn: KeyTransaction): void {
    this.loadData();
  }

  showPopup(dealerId: number, column: string, event: MouseEvent): void {
    this.hoveredDealer = dealerId;
    this.hoveredColumn = column;
    const target = event.currentTarget as HTMLElement;
    const rect = target.getBoundingClientRect();
    this.popupStyle = {
      top: (rect.top - 8) + 'px',
      left: (rect.left + rect.width / 2) + 'px'
    };
  }

  hidePopup(): void {
    this.hoveredDealer = null;
    this.hoveredColumn = '';
  }

  getDealer(id: number): DealerConsumptionBreakdown | undefined {
    return this.dealerBreakdown.find(d => d.dealerId === id);
  }

  exportToExcel(): void {
    const columns: ExportColumn[] = [
      { header: 'Dealer', field: 'dealerName' },
      { header: 'Total Issued', field: 'totalIssued' },
      { header: 'Commercial Issued', field: 'commercialIssued' },
      { header: 'Promotional Issued', field: 'promotionalIssued' },
      { header: 'Total Consumed', field: 'totalConsumed' },
      { header: 'Commercial Consumed', field: 'commercialConsumed' },
      { header: 'Promotional Consumed', field: 'promotionalConsumed' },
      { header: 'Available', field: 'available' },
      { header: 'Billable Amount', field: 'billableAmount', formatter: (v: number) => `₹${(v ?? 0).toLocaleString()}` }
    ];
    this.exportService.exportToExcel(this.dealerBreakdown, {
      fileName: 'Key_Management_Overview',
      sheetName: 'Dealer Overview',
      columns
    });
  }
}
