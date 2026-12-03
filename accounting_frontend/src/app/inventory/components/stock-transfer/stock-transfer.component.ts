import { Component, OnInit, inject } from '@angular/core';
import { FormBuilder, Validators } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { ToastService } from '../../../shared/services/toast.service';
import { MasterService } from '../../../master/services/master.service';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

interface TransferItem {
  itemId: number;
  itemName: string;
  itemCode: string;
  category: string;
  availableStock: number;
  qty: number;
  added: boolean;
}

@Component({
  selector: 'app-stock-transfer',
  standalone: false,
  templateUrl: './stock-transfer.component.html',
  styleUrl: './stock-transfer.component.scss'
})
export class StockTransferComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly http = inject(HttpClient);
  private readonly toast = inject(ToastService);
  private readonly masterService = inject(MasterService);

  isLoading = false;
  isSaving = false;
  branches: any[] = [];
  allItems: TransferItem[] = [];
  searchTerm = '';

  readonly transferForm = this.fb.nonNullable.group({
    fromBranchId: [null as number | null, Validators.required],
    toBranchId:   [null as number | null, Validators.required],
  });

  get filteredItems(): TransferItem[] {
    const q = this.searchTerm.trim().toLowerCase();
    if (!q) return this.allItems;
    return this.allItems.filter(i =>
      i.itemName.toLowerCase().includes(q) || i.itemCode.toLowerCase().includes(q)
    );
  }

  get addedItems(): TransferItem[] {
    return this.allItems.filter(i => i.added);
  }

  ngOnInit(): void {
    this.loadBranches();
  }

  private loadBranches(): void {
    this.http.get<any>(`${API_BASE_URL}/Branch`).subscribe({
      next: (res) => {
        // API returns { branchId, branches: BranchDto[] } or { branchId, branch: BranchDto[] }
        this.branches = res.branches ?? (Array.isArray(res.branch) ? res.branch : (res.branch ? [res.branch] : []));
        if (this.branches.length > 0) {
          this.transferForm.patchValue({ fromBranchId: this.branches[0].id });
          this.onFromBranchChange();
        }
      },
      error: () => { this.branches = []; }
    });
  }

  onFromBranchChange(): void {
    const branchId = this.transferForm.value.fromBranchId;
    this.allItems = [];
    this.searchTerm = '';
    if (!branchId) return;
    this.isLoading = true;
    this.masterService.getItemsByBranch(branchId, 1, 500).subscribe({
      next: (res: any) => {
        const raw: any[] = res?.data ?? res ?? [];
        this.allItems = raw.map((i: any) => ({
          itemId: i.id,
          itemName: i.itemName,
          itemCode: i.itemCode,
          category: i.categoryName ?? 'Default',
          availableStock: i.stock ?? 0,
          qty: 1,
          added: false
        }));
        this.isLoading = false;
      },
      error: () => { this.isLoading = false; }
    });
  }

  addItem(item: TransferItem): void {
    item.added = true;
    item.qty = 1;
  }

  removeItem(item: TransferItem): void {
    item.added = false;
  }

  increment(item: TransferItem): void {
    item.qty = (item.qty || 0) + 1;
  }

  decrement(item: TransferItem): void {
    if (item.qty > 1) item.qty--;
    else this.removeItem(item);
  }

  submitTransfer(): void {
    if (this.transferForm.invalid) {
      this.toast.error('Please select From and To branches.');
      return;
    }
    const { fromBranchId, toBranchId } = this.transferForm.value;
    if (fromBranchId === toBranchId) {
      this.toast.error('Source and destination branches must be different.');
      return;
    }
    const added = this.addedItems;
    if (added.length === 0) {
      this.toast.error('Add at least one item to transfer.');
      return;
    }
    const invalid = added.filter(i => !i.qty || i.qty <= 0);
    if (invalid.length) {
      this.toast.error('All quantities must be greater than 0.');
      return;
    }

    const payload = {
      fromBranchId,
      toBranchId,
      remarks: null,
      items: added.map(i => ({
        fromItemId: i.itemId,
        variantId: null,
        quantity: i.qty
      }))
    };

    this.isSaving = true;
    this.http.post(`${API_BASE_URL}/StockTransfer`, payload).subscribe({
      next: () => {
        this.toast.success('Stock transfer completed successfully.');
        this.isSaving = false;
        this.searchTerm = '';
        this.reloadItems();
      },
      error: (err) => {
        const msg = err?.error?.message || err?.error || 'Stock transfer failed.';
        this.toast.error(msg);
        this.isSaving = false;
      }
    });
  }

  private reloadItems(): void {
    const branchId = this.transferForm.value.fromBranchId;
    if (!branchId) return;
    this.masterService.getItemsByBranch(branchId, 1, 500).subscribe({
      next: (res: any) => {
        const raw: any[] = res?.data ?? res ?? [];
        this.allItems = raw.map((i: any) => ({
          itemId: i.id,
          itemName: i.itemName,
          itemCode: i.itemCode,
          category: i.categoryName ?? 'Default',
          availableStock: i.stock ?? 0,
          qty: 1,
          added: false
        }));
      },
      error: () => {}
    });
  }

  toBranchOptions(): any[] {
    const fromId = this.transferForm.value.fromBranchId;
    return this.branches.filter(b => b.id !== fromId);
  }
}
