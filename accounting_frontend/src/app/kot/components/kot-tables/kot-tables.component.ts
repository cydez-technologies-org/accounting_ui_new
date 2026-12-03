import { Component, OnInit, OnDestroy, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Router, ActivatedRoute, NavigationEnd } from '@angular/router';
import { Location } from '@angular/common';
import { Subject, interval, forkJoin } from 'rxjs';
import { takeUntil, filter } from 'rxjs/operators';
import { CompanySettingsService, BranchDto } from '../../../settings/services/company-settings.service';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import { BranchSubscription, SubscriptionService } from '../../../profile/services/subscription.service';

export interface OrderTypeDto {
  id: number;
  name: string;
  isActive: boolean;
  sortOrder: number;
}

interface TableItem {
  label: string;
  number: number;
  tableName: string;
  tableType: string;
  status: string;
  kotNo: string | null;
}

interface TableStatus {
  tableNo: string;
  tableName: string;
  tableType: string;
  status: 'Empty' | 'Occupied' | 'OrderDelay' | 'OrderServed';
  totalKots: number;
  kots: { kotNo: string; status: string; minutesElapsed: number; createdAt: string }[];
}

@Component({
  selector: 'app-kot-tables',
  standalone: false,
  templateUrl: './kot-tables.component.html',
  styleUrl: './kot-tables.component.scss'
})
export class KotTablesComponent implements OnInit, OnDestroy {
  private readonly service = inject(CompanySettingsService);
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly location = inject(Location);
  private readonly subscriptionService = inject(SubscriptionService);

  private readonly destroy$ = new Subject<void>();
  private readonly POLL_INTERVAL_MS = 30_000;

  branches: BranchDto[] = [];
  selectedBranch: BranchDto | null = null;
  tables: TableItem[] = [];
  selectedTable: TableItem | null = null;
  branchSubscriptions: BranchSubscription[] = [];

  orderTypes: OrderTypeDto[] = [];
  selectedOrderType: OrderTypeDto | null = null;
  searchTerm = '';
  isLoading = true;
  loadError = '';

  // ── Merge tables ──
  isMergeMode = false;
  mergedTables: TableItem[] = [];

  get filteredTables(): TableItem[] {
    let result = this.tables;

    // Filter by order type if it's a dine-in type
    if (this.selectedOrderType) {
      const orderTypeName = this.selectedOrderType.name.toLowerCase().trim();
      const isDineIn = orderTypeName === 'dine in' || orderTypeName === 'dinein';
      const isDineInAc = orderTypeName === 'dine in ac' || orderTypeName === 'dineinac';
      if (isDineIn || isDineInAc) {
        result = result.filter(t => {
          const type = (t.tableType || '').toLowerCase().trim();
          return isDineInAc ? (type === 'dine in ac' || type === 'dineinac') : (type === 'dine in' || type === 'dinein' || type === '');
        });
      }
    }

    if (!this.searchTerm.trim()) return result;
    const term = this.searchTerm.toLowerCase();
    return result.filter(t => t.label.toLowerCase().includes(term) || t.tableName.toLowerCase().includes(term));
  }

  getTableCardClass(table: TableItem): string {
    const status = (table.status || 'Empty').toLowerCase();
    const selected = this.isMergeMode
      ? (this.isMergeSelected(table) ? 'merge-selected' : '')
      : (this.selectedTable?.label === table.label ? 'selected' : '');
    return `table-card status-${status} ${selected}`.trim();
  }

  isBranchSubscribed(branchId: number | null | undefined): boolean {
    if (!branchId) return false;
    const sub = this.branchSubscriptions.find(b => b.branchId === branchId);
    return sub?.hasActiveSubscription ?? false;
  }

  ngOnInit(): void {
    this.subscriptionService.checkSubscription().subscribe({
      next: res => { this.branchSubscriptions = res.branchSubscriptions || []; },
      error: () => { /* non-critical — allow KOT to proceed without blocking */ }
    });

    forkJoin({
      branches: this.service.getBranches(),
      orderTypes: this.http.get<OrderTypeDto[]>(`${API_BASE_URL}/OrderType`)
    }).subscribe({
      next: ({ branches, orderTypes }) => {
        this.branches = branches.filter(b => b.tableCount > 0);

        const defaultBranch = this.branches.find(b => b.status === 'Active' && this.isBranchSubscribed(b.id))
          ?? this.branches.find(b => b.status === 'Active')
          ?? this.branches[0]
          ?? null;
        this.selectBranch(defaultBranch);

        const displayOrder: Record<string, number> = {
          'dine in': 1, 'dinein': 1,
          'dine in ac': 2, 'dineinac': 2,
          'takeaway': 3, 'take away': 3,
          'delivery': 4,
          'quick bill': 5, 'quickbill': 5
        };
        this.orderTypes = orderTypes
          .filter(o => o.isActive)
          .sort((a, b) => {
            const aKey = a.name.toLowerCase().trim();
            const bKey = b.name.toLowerCase().trim();
            const aOrder = displayOrder[aKey] ?? 99;
            const bOrder = displayOrder[bKey] ?? 99;
            return aOrder - bOrder || a.sortOrder - b.sortOrder;
          });

        if (this.orderTypes.length > 0) {
          const returnOrderTypeId = this.route.snapshot.queryParamMap.get('orderType');
          const matched = returnOrderTypeId
            ? this.orderTypes.find(o => o.id === +returnOrderTypeId)
            : null;
          this.selectedOrderType = matched ?? this.orderTypes[0];
        }

        this.isLoading = false;
      },
      error: () => {
        this.loadError = 'Failed to load data. Please try again.';
        this.isLoading = false;
      }
    });

    // Auto-refresh table statuses every 30 seconds
    interval(this.POLL_INTERVAL_MS)
      .pipe(takeUntil(this.destroy$))
      .subscribe(() => {
        if (this.selectedBranch && this.selectedBranch.tableCount > 0) {
          this.loadTableStatuses(this.selectedBranch.tableCount, this.selectedBranch.id);
        }
      });

    // Refresh immediately when navigating back to this page
    this.router.events
      .pipe(
        filter(e => e instanceof NavigationEnd),
        filter((e: NavigationEnd) => e.urlAfterRedirects.includes('/kot/tables')),
        takeUntil(this.destroy$)
      )
      .subscribe(() => {
        if (this.selectedBranch && this.selectedBranch.tableCount > 0) {
          this.loadTableStatuses(this.selectedBranch.tableCount, this.selectedBranch.id);
        }
      });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  selectBranch(branch: BranchDto | null): void {
    this.selectedBranch = branch;
    const count = branch?.tableCount ?? 0;
    this.tables = Array.from({ length: count }, (_, i) => ({
      label: `T${i + 1}`,
      number: i + 1,
      tableName: `T${i + 1}`,
      tableType: 'Dine in',
      status: 'Empty',
      kotNo: null
    }));
    this.searchTerm = '';
    this.selectedTable = null;

    if (branch && count > 0) {
      this.loadTableStatuses(count, branch.id);
    }
  }

  private loadTableStatuses(tableCount: number, branchId: number): void {
    const params = new HttpParams()
      .set('tableCount', tableCount)
      .set('branchId', branchId);

    this.http.get<TableStatus[]>(`${API_BASE_URL}/Kot/table-statuses`, { params }).subscribe({
      next: statuses => {
        const statusMap = new Map(statuses.map(s => [s.tableNo, s]));
        this.tables = this.tables.map(t => {
          const s = statusMap.get(t.label);
          return {
            ...t,
            tableName: s?.tableName || t.tableName,
            tableType: s?.tableType || t.tableType,
            status: s?.status ?? 'Empty',
            kotNo: s?.kots?.[0]?.kotNo ?? null
          };
        });
      }
    });
  }

  selectOrderType(orderType: OrderTypeDto): void {
    this.selectedOrderType = orderType;
    this.selectedTable = null;
  }

  get isNonTableOrderType(): boolean {
    if (!this.selectedOrderType) return false;
    const name = this.selectedOrderType.name.toLowerCase().replace(/\s+/g, '');
    return name.includes('takeaway') || name.includes('parcel') || name.includes('delivery') || name.includes('quickbill');
  }

  getOrderTypeIcon(name: string): string {
    const lower = name.toLowerCase();
    if (lower.includes('dine in ac')) return 'bi-thermometer-snow';
    if (lower.includes('dine in')) return 'bi-cup-hot';
    if (lower.includes('parcel')) return 'bi-box-seam';
    if (lower.includes('takeaway')) return 'bi-bag';
    if (lower.includes('delivery')) return 'bi-bicycle';
    if (lower.includes('quick bill')) return 'bi-lightning';
    return 'bi-grid';
  }

  selectTable(table: TableItem): void {
    if (this.isMergeMode) {
      this.toggleMergeTable(table);
    } else if (table.status === 'Empty') {
      this.selectedTable = this.selectedTable?.label === table.label ? null : table;
    } else {
      // Occupied/delay/served: navigate directly to the KOT cart
      if (!this.isBranchSubscribed(this.selectedBranch?.id)) {
        alert('This branch does not have an active subscription. Please subscribe to take orders.');
        return;
      }
      this.router.navigate(['/app/kot/order'], {
        queryParams: {
          table: table.number,
          tableLabel: table.label,
          tableName: table.tableName,
          orderType: this.selectedOrderType?.id ?? null,
          orderTypeName: this.selectedOrderType?.name ?? null,
          branchId: this.selectedBranch?.id ?? null
        }
      });
    }
  }

  proceedToOrder(): void {
    if (this.isMergeMode) {
      this.proceedWithMerge();
      return;
    }
    if (!this.selectedOrderType) return;
    if (!this.isNonTableOrderType && !this.selectedTable) return;
    if (!this.isBranchSubscribed(this.selectedBranch?.id)) {
      alert('This branch does not have an active subscription. Please subscribe to take orders.');
      return;
    }
    const queryParams: any = {
      orderType: this.selectedOrderType.id,
      orderTypeName: this.selectedOrderType.name,
      branchId: this.selectedBranch?.id ?? null
    };
    if (this.selectedTable) {
      queryParams.table = this.selectedTable.number;
      queryParams.tableLabel = this.selectedTable.label;
      queryParams.tableName = this.selectedTable.tableName;
    }
    this.router.navigate(['/app/kot/order'], { queryParams });
  }

  // ── Merge Tables ──────────────────────────────────────

  toggleMergeMode(): void {
    this.isMergeMode = !this.isMergeMode;
    if (!this.isMergeMode) {
      this.mergedTables = [];
    } else {
      this.selectedTable = null;
      // If a table was already selected, pre-select it for merge
    }
  }

  isMergeSelected(table: TableItem): boolean {
    return this.mergedTables.some(t => t.label === table.label);
  }

  toggleMergeTable(table: TableItem): void {
    const idx = this.mergedTables.findIndex(t => t.label === table.label);
    if (idx >= 0) {
      this.mergedTables.splice(idx, 1);
    } else {
      if (table.status !== 'Empty') return;
      this.mergedTables.push(table);
    }
  }

  get mergedTablesDisplay(): string {
    return this.mergedTables.map(t => t.label).join(', ');
  }

  get canProceedMerge(): boolean {
    return this.mergedTables.length >= 2 && !!this.selectedOrderType;
  }

  private proceedWithMerge(): void {
    if (!this.canProceedMerge) return;
    const primary = this.mergedTables[0];
    this.router.navigate(['/app/kot/order'], {
      queryParams: {
        table: primary.number,
        tableLabel: primary.label,
        tableName: primary.tableName,
        mergedTables: this.mergedTables.map(t => t.label).join(','),
        mergedTableNames: this.mergedTables.map(t => t.tableName).join(','),
        orderType: this.selectedOrderType!.id,
        orderTypeName: this.selectedOrderType!.name,
        branchId: this.selectedBranch?.id ?? null
      }
    });
  }

  goBack(): void {
    this.location.back();
  }

  onBranchChange(index: number): void {
    this.selectBranch(this.branches[index] ?? null);
  }
}
