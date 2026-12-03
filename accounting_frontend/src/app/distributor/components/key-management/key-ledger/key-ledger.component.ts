import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { DistributorKeyService, DistributorKeyLedgerEntry, KeyTransaction } from '../../../services/distributor-key.service';
import { AuthService } from '../../../../auth/services/auth.service';
import { ExportService, ExportColumn } from '../../../../shared/services/export.service';
import { IssueKeysDialogComponent } from '../issue-keys-dialog/issue-keys-dialog.component';

@Component({
  selector: 'app-dist-key-ledger',
  standalone: true,
  imports: [CommonModule, FormsModule, IssueKeysDialogComponent],
  templateUrl: './key-ledger.component.html',
  styleUrls: ['./key-ledger.component.scss']
})
export class DistKeyLedgerComponent implements OnInit {
  searchTerm = '';
  dealerFilter = 'all';
  typeFilter = 'all';
  timeFilter = 'all';
  isLoading = false;
  showIssueDialog = false;
  distributorId: number;

  ledgerEntries: DistributorKeyLedgerEntry[] = [];
  dealerOptions: string[] = [];

  typeOptions = [
    { label: 'All Types', value: 'all' },
    { label: 'Issued', value: 'Issued' },
    { label: 'Consumed', value: 'Consumed' },
    { label: 'Adjustment', value: 'Adjustment' }
  ];

  timeOptions = [
    { label: 'All Time', value: 'all' },
    { label: 'Today', value: 'today' },
    { label: 'This Week', value: 'week' },
    { label: 'This Month', value: 'month' },
    { label: 'Last 3 Months', value: '3m' }
  ];

  constructor(
    private readonly keyService: DistributorKeyService,
    private readonly authService: AuthService,
    private readonly exportService: ExportService
  ) {
    this.distributorId = this.authService.getDistributorId() ?? 1;
  }

  ngOnInit(): void {
    this.loadLedger();
  }

  private loadLedger(): void {
    this.isLoading = true;
    this.keyService.getDistributorLedger(this.distributorId).subscribe({
      next: (entries) => {
        this.ledgerEntries = entries;
        this.buildDealerOptions();
        this.isLoading = false;
      },
      error: () => {
        this.ledgerEntries = [];
        this.isLoading = false;
      }
    });
  }

  private buildDealerOptions(): void {
    const unique = Array.from(
      new Set(this.ledgerEntries.map(e => e.dealerName).filter(Boolean))
    );
    this.dealerOptions = unique;
  }

  get filteredEntries(): DistributorKeyLedgerEntry[] {
    return this.ledgerEntries.filter(e => {
      // Search
      if (this.searchTerm) {
        const s = this.searchTerm.toLowerCase();
        const match = e.keyLedgerId.toLowerCase().includes(s)
          || e.dealerName.toLowerCase().includes(s)
          || e.customerName.toLowerCase().includes(s)
          || e.customerBusiness.toLowerCase().includes(s);
        if (!match) return false;
      }

      // Dealer filter
      if (this.dealerFilter !== 'all' && e.dealerName !== this.dealerFilter) return false;

      // Type filter
      if (this.typeFilter !== 'all' && e.type !== this.typeFilter) return false;

      // Time filter
      if (this.timeFilter !== 'all') {
        const entryDate = new Date(e.dateTime);
        const now = new Date();
        switch (this.timeFilter) {
          case 'today':
            if (entryDate.toDateString() !== now.toDateString()) return false;
            break;
          case 'week': {
            const weekAgo = new Date(now);
            weekAgo.setDate(weekAgo.getDate() - 7);
            if (entryDate < weekAgo) return false;
            break;
          }
          case 'month': {
            if (entryDate.getMonth() !== now.getMonth() || entryDate.getFullYear() !== now.getFullYear()) return false;
            break;
          }
          case '3m': {
            const threeMonths = new Date(now);
            threeMonths.setMonth(threeMonths.getMonth() - 3);
            if (entryDate < threeMonths) return false;
            break;
          }
        }
      }

      return true;
    });
  }

  formatDateTime(iso: string): string {
    const d = new Date(iso);
    if (isNaN(d.getTime())) return iso;
    const date = d.toISOString().slice(0, 10);
    const time = d.toTimeString().slice(0, 5);
    return `${date} ${time}`;
  }

  getTypeBadgeClass(type: string): string {
    switch (type) {
      case 'Issued': return 'badge-issued';
      case 'Consumed': return 'badge-consumed';
      case 'Adjustment': return 'badge-adjustment';
      default: return '';
    }
  }

  getKeysClass(keys: number): string {
    return keys > 0 ? 'text-green' : 'text-red';
  }

  formatKeys(keys: number): string {
    return keys > 0 ? `+${keys}` : `${keys}`;
  }

  onIssueKeys(): void {
    this.showIssueDialog = true;
  }


  onKeysIssued(txn: KeyTransaction): void {
    // Refresh ledger after keys are issued
    this.loadLedger();
  }

  onExport(): void {
    const columns: ExportColumn[] = [
      { header: 'Dealer', field: 'dealerName' },
      { header: 'Key ID', field: 'keyLedgerId' },
      { header: 'Date', field: 'dateTime', formatter: (v: string) => this.formatDateTime(v) },
      { header: 'Type', field: 'type' },
      { header: 'Customer', field: 'customerName' },
      { header: 'Business', field: 'customerBusiness' },
      { header: 'Keys Issued', field: 'keysIssued' },
      { header: 'Key Codes', field: 'keyCodes', formatter: (v: string[]) => (v ?? []).join(', ') }
    ];
    this.exportService.exportToExcel(this.filteredEntries, {
      fileName: 'Key_Ledger',
      sheetName: 'Key Ledger',
      columns
    });
  }
}
