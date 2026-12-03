import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ToastService } from '../../../shared/services/toast.service';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

export interface AdjustmentRow {
  itemId: number;
  itemName: string;
  variantId: number | null;
  variantName: string | null;
  variantType: number;
  systemStock: number;
  newQty: number | null;
}

@Component({
  selector: 'app-stock-adjustment',
  standalone: false,
  templateUrl: './stock-adjustment.component.html',
  styleUrl: './stock-adjustment.component.scss'
})
export class StockAdjustmentComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly toast = inject(ToastService);

  isLoading = false;
  isSaving = false;
  searchTerm = '';

  branches: any[] = [];
  selectedBranchId: number | null = null;

  allRows: AdjustmentRow[] = [];
  groups: any[] = [];
  filteredGroups: any[] = [];

  ngOnInit(): void {
    this.loadBranches();
  }

  private loadBranches(): void {
    this.http.get<any>(`${API_BASE_URL}/Branch`).subscribe({
      next: (res) => {
        this.branches = res.branches ?? (Array.isArray(res.branch) ? res.branch : (res.branch ? [res.branch] : []));
        if (this.branches.length > 0) {
          this.selectedBranchId = this.branches[0].id;
          this.loadList();
        }
      },
      error: () => {}
    });
  }

  onBranchChange(): void {
    this.allRows = [];
    this.groups = [];
    this.filteredGroups = [];
    this.searchTerm = '';
    this.loadList();
  }

  loadList(): void {
    if (!this.selectedBranchId) return;
    this.isLoading = true;
    this.http.get<any>(`${API_BASE_URL}/Items?page=1&pageSize=100&branchId=${this.selectedBranchId}`).subscribe({
      next: (res) => {
        const items: any[] = res?.data ?? res ?? [];
        this.allRows = items.map(i => ({
          itemId: i.id,
          itemName: i.itemName,
          variantId: null,
          variantName: null,
          variantType: 0,
          systemStock: i.stock ?? 0,
          newQty: null
        }));
        this.buildGroups();
        this.isLoading = false;
      },
      error: () => { this.isLoading = false; }
    });
  }

  private buildGroups(): void {
    const map = new Map<number, any>();
    for (const row of this.allRows) {
      if (!map.has(row.itemId)) {
        map.set(row.itemId, {
          itemId: row.itemId,
          itemName: row.itemName,
          variantType: row.variantType,
          hasVariants: row.variantType !== 0,
          rows: [],
          expanded: false
        });
      }
      map.get(row.itemId).rows.push(row);
    }
    this.groups = Array.from(map.values());
    this.applyFilter();
  }

  applyFilter(): void {
    const q = this.searchTerm.trim().toLowerCase();
    this.filteredGroups = this.groups.filter(g =>
      !q || g.itemName.toLowerCase().includes(q)
    );
  }

  toggleExpand(group: any): void {
    group.expanded = !group.expanded;
  }

  get dirtyCount(): number {
    return this.allRows.filter(r => r.newQty !== null && r.newQty !== undefined).length;
  }

  getSelectedBranchName(): string {
    const b = this.branches.find(x => x.id === this.selectedBranchId);
    return b?.branchName ?? 'Select Branch';
  }

  getInitial(name: string): string {
    return name ? name[0].toUpperCase() : '?';
  }

  submitAdjustment(): void {
    const dirty = this.allRows.filter(r => r.newQty !== null && r.newQty !== undefined);
    if (dirty.length === 0) {
      this.toast.error('Enter new stock qty for at least one item.');
      return;
    }
    const payload = {
      adjustmentDate: new Date().toISOString(),
      items: dirty.map(r => ({
        itemId: r.itemId,
        variantId: r.variantId ?? null,
        physicalStock: r.newQty,
        reason: ''
      }))
    };
    this.isSaving = true;
    this.http.post(`${API_BASE_URL}/stock-adjustment/save?branchId=${this.selectedBranchId}`, payload).subscribe({
      next: () => {
        this.toast.success('Stock adjustment saved successfully.');
        this.isSaving = false;
        this.loadList();
      },
      error: (err) => {
        const msg = err?.error?.message || 'Stock adjustment failed.';
        this.toast.error(msg);
        this.isSaving = false;
      }
    });
  }
}

