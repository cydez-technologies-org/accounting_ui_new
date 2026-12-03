import { Component, OnInit } from '@angular/core';
import { ColDef } from 'ag-grid-community';
import { KeyManagementService, KeyLedgerEntry } from '../../../services/key-management.service';
import { AuthService } from '../../../../auth/services/auth.service';

type LedgerType = 'deducted' | 'topup';

interface LedgerRecord {
  id: number;
  dateTime: string;
  type: LedgerType;
  customer: string;
  activationId: string;
  amount: number;
  keysDelta: number;
  balanceAfter: number;
  status: string;
  notes: string;
  keyCodes: string[];
}

@Component({
  selector: 'app-dealer-key-management-ledger',
  standalone: false,
  templateUrl: './dealer-key-management-ledger.component.html',
  styleUrls: ['./dealer-key-management-ledger.component.scss']
})
export class DealerKeyManagementLedgerComponent implements OnInit {
  searchTerm = '';
  typeFilter: LedgerType | 'all' = 'all';
  customerFilter = 'all';
  isLoading = false;
  expandedRecordId: number | null = null;
  showKeyCodesPopup = false;
  selectedKeyCodes: string[] = [];
  selectedKeysDelta = 0;
  popupPosition = { top: 0, left: 0 };

  ledgerRecords: LedgerRecord[] = [];

  customerOptions: string[] = ['all'];
  typeOptions: Array<{ label: string; value: LedgerType | 'all' }> = [
    { label: 'All Types', value: 'all' },
    { label: 'Key Deducted', value: 'deducted' },
    { label: 'Top-up', value: 'topup' }
  ];

  private dealerId: number | null = null;

  private amountFormatter = new Intl.NumberFormat('en-IN', {
    style: 'currency',
    currency: 'INR',
    maximumFractionDigits: 0
  });

  defaultColDef: ColDef = {
    flex: 1,
    minWidth: 100,
    resizable: true,
    sortable: true,
    filter: true,
    suppressMovable: true,
  };

  ledgerColumnDefs: ColDef[] = [
    {
      headerName: 'Date & Time',
      field: 'dateTime',
      minWidth: 160,
      flex: 1.4,
      cellStyle: { color: '#0f172a', 'font-weight': '500' }
    },
    {
      headerName: 'Type',
      field: 'type',
      minWidth: 140,
      flex: 1,
      cellRenderer: (params: any) => {
        const type = params.value;
        if (type === 'topup') {
          return `<span class="type-badge topup"><i class="bi bi-chat-square-text"></i> Top-up</span>`;
        }
        return `<span class="type-badge deducted"><i class="bi bi-key"></i> Key Deducted</span>`;
      }
    },
    {
      headerName: 'Customer',
      field: 'customer',
      minWidth: 140,
      flex: 1.2,
      cellStyle: { color: '#0f172a', 'font-weight': '600' }
    },
    {
      headerName: 'Activation ID',
      field: 'activationId',
      minWidth: 120,
      flex: 1,
      cellRenderer: (params: any) => {
        const val = params.value;
        if (!val || val === '–' || val === '—') return `<span style="color:#94a3b8">–</span>`;
        return `<a class="activation-link">${val}</a>`;
      }
    },
    {
      headerName: 'Amount (₹)',
      field: 'amount',
      minWidth: 110,
      flex: 1,
      cellRenderer: (params: any) => {
        return `<span class="amount">${this.amountFormatter.format(params.value)}</span>`;
      }
    },
    {
      headerName: 'Keys +/–',
      field: 'keysDelta',
      minWidth: 90,
      maxWidth: 100,
      cellRenderer: (params: any) => {
        const delta = params.value;
        const cls = delta > 0 ? 'positive' : '';
        const text = delta > 0 ? `+${delta}` : `${delta}`;
        const hasKeys = params.data?.keyCodes?.length > 0;
        const clickableClass = hasKeys ? 'clickable' : '';
        return `<span class="keys-diff ${cls} ${clickableClass}">${text}</span>`;
      },
      onCellClicked: (params: any) => {
        const record = params.data as LedgerRecord;
        if (record?.keyCodes?.length) {
          const cellEl = params.event?.target as HTMLElement;
          const rect = cellEl?.getBoundingClientRect();
          if (rect) {
            this.popupPosition = {
              top: rect.bottom + 4,
              left: rect.left
            };
          }
          this.selectedKeyCodes = record.keyCodes;
          this.selectedKeysDelta = record.keysDelta;
          this.showKeyCodesPopup = true;
        }
      }
    },
    {
      headerName: 'Balance After',
      field: 'balanceAfter',
      minWidth: 110,
      flex: 1,
      cellRenderer: (params: any) => {
        return `<span class="amount">₹${params.value}</span>`;
      }
    },
    {
      headerName: 'Status',
      field: 'status',
      minWidth: 110,
      flex: 1,
      cellRenderer: (params: any) => {
        return `<span class="status-pill">${params.value}</span>`;
      }
    },
    {
      headerName: 'Notes',
      field: 'notes',
      minWidth: 160,
      flex: 1.4,
      cellStyle: { color: '#374151', 'font-weight': '400' }
    },
    {
      headerName: '',
      maxWidth: 50,
      minWidth: 50,
      width: 50,
      sortable: false,
      filter: false,
      cellRenderer: () => `<button class="row-link" type="button"><i class="bi bi-chevron-right"></i></button>`,
    }
  ];

  constructor(
    private keyManagementService: KeyManagementService,
    private authService: AuthService
  ) {
    this.dealerId = this.authService.getDealerId();
  }

  ngOnInit(): void {
    this.loadLedger();
  }

  private loadLedger(): void {
    const id = this.dealerId ?? 1;
    this.isLoading = true;
    this.keyManagementService.getDealerLedger(id).subscribe({
      next: (entries) => {
        this.ledgerRecords = entries.map(e => this.mapEntry(e));
        this.buildCustomerOptions();
        this.isLoading = false;
      },
      error: () => {
        this.ledgerRecords = [];
        this.isLoading = false;
      }
    });
  }

  private mapEntry(entry: KeyLedgerEntry): LedgerRecord {
    return {
      id: entry.id,
      dateTime: this.formatDateTime(entry.dateTime),
      type: entry.type,
      customer: entry.customer,
      activationId: entry.activationId,
      amount: entry.amount,
      keysDelta: entry.keysDelta,
      balanceAfter: entry.balanceAfter,
      status: entry.status,
      notes: entry.notes,
      keyCodes: entry.keyCodes || []
    };
  }

  private formatDateTime(isoDate: string): string {
    const d = new Date(isoDate);
    if (isNaN(d.getTime())) return isoDate;
    const date = d.toISOString().slice(0, 10);
    const time = d.toTimeString().slice(0, 5);
    return `${date} ${time}`;
  }

  private buildCustomerOptions(): void {
    const uniqueCustomers = Array.from(
      new Set(this.ledgerRecords.map(r => r.customer).filter(c => c && c !== '—'))
    );
    this.customerOptions = ['all', ...uniqueCustomers];
  }

  get filteredRecords(): LedgerRecord[] {
    const term = this.searchTerm.trim().toLowerCase();

    return this.ledgerRecords.filter(record => {
      const matchesSearch =
        !term ||
        [record.customer, record.activationId, record.notes]
          .filter(Boolean)
          .some(value => value.toLowerCase().includes(term));

      const matchesType = this.typeFilter === 'all' || record.type === this.typeFilter;
      const matchesCustomer = this.customerFilter === 'all' || record.customer === this.customerFilter;

      return matchesSearch && matchesType && matchesCustomer;
    });
  }

  formatAmount(amount: number): string {
    return this.amountFormatter.format(amount);
  }

  formatKeys(delta: number): string {
    return delta > 0 ? `+${delta}` : `${delta}`;
  }

  getTypeLabel(type: LedgerType): string {
    return type === 'topup' ? 'Top-up' : 'Key Deducted';
  }

  toggleKeyCodes(recordId: number): void {
    this.expandedRecordId = this.expandedRecordId === recordId ? null : recordId;
  }

  closeKeyCodesPopup(): void {
    this.showKeyCodesPopup = false;
    this.selectedKeyCodes = [];
  }
}
