import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ToastService } from '../../../shared/services/toast.service';
import { MasterService, ItemDto } from '../../services/master.service';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

export interface PriceItem {
  itemId: number;
  itemCode: string;
  itemName: string;
  category: string;
  hasVariants: boolean;
  salesRate: number;
  newRate: number;
  isExpanded: boolean;
  variantsLoaded: boolean;
  variants: PriceVariant[];
}

export interface PriceVariant {
  variantId: number;
  itemId: number;
  name: string;
  saleRate: number;
  newRate: number;
}

@Component({
  selector: 'app-price-updater',
  standalone: false,
  templateUrl: './price-updater.component.html',
  styleUrl: './price-updater.component.scss'
})
export class PriceUpdaterComponent implements OnInit {
  private readonly toast = inject(ToastService);
  private readonly masterService = inject(MasterService);
  private readonly http = inject(HttpClient);

  isLoading = false;
  isSaving = false;
  searchTerm = '';
  selectedBranchId: number | null = null;
  branches: any[] = [];

  allItems: PriceItem[] = [];
  filteredItems: PriceItem[] = [];

  private searchDebounce: any;

  ngOnInit(): void {
    this.loadBranches();
  }

  private loadBranches(): void {
    this.masterService.getBranches().subscribe({
      next: (res) => {
        this.branches = res.branches || res.branch || res || [];
      },
      error: () => { this.branches = []; }
    });
  }

  loadItems(): void {
    if (!this.selectedBranchId) return;
    this.isLoading = true;
    this.allItems = [];
    this.filteredItems = [];

    this.masterService.getItemsByBranch(this.selectedBranchId, 1, 500).subscribe({
      next: (res: any) => {
        const data: ItemDto[] = res?.data ?? res ?? [];
        this.allItems = data.map(item => ({
          itemId: item.id,
          itemCode: item.itemCode,
          itemName: item.itemName,
          category: item.categoryName ?? '',
          hasVariants: item.hasVariants === true,
          salesRate: Number(item.salesRate ?? 0),
          newRate: Number(item.salesRate ?? 0),
          isExpanded: false,
          variantsLoaded: false,
          variants: []
        }));
        this.applyFilter();
        this.isLoading = false;
      },
      error: () => {
        this.isLoading = false;
        this.toast.error('Unable to load items.');
      }
    });
  }

  onBranchChange(): void {
    this.loadItems();
  }

  onSearchChange(): void {
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.applyFilter(), 250);
  }

  applyFilter(): void {
    if (!this.searchTerm.trim()) {
      this.filteredItems = [...this.allItems];
    } else {
      const term = this.searchTerm.toLowerCase();
      this.filteredItems = this.allItems.filter(
        item => item.itemName.toLowerCase().includes(term) || item.itemCode.toLowerCase().includes(term)
      );
    }
  }

  toggleVariants(item: PriceItem): void {
    item.isExpanded = !item.isExpanded;
    if (item.isExpanded && !item.variantsLoaded) {
      this.http.get<ItemDto>(`${API_BASE_URL}/Items/${item.itemId}/with-variants`).subscribe({
        next: (result) => {
          item.variants = (result.variants ?? []).map(v => ({
            variantId: v.id,
            itemId: item.itemId,
            name: v.name,
            saleRate: Number(v.saleRate ?? 0),
            newRate: Number(v.saleRate ?? 0)
          }));
          item.variantsLoaded = true;
        },
        error: () => {
          item.variants = [];
          item.variantsLoaded = true;
        }
      });
    }
  }

  saveUpdatedPrices(): void {
    const entries: { itemId: number | null; variantId: number | null; saleRate: number }[] = [];

    for (const item of this.allItems) {
      if (!item.hasVariants) {
        if (item.newRate !== item.salesRate) {
          entries.push({ itemId: item.itemId, variantId: null, saleRate: item.newRate });
        }
      } else if (item.variantsLoaded) {
        for (const v of item.variants) {
          if (v.newRate !== v.saleRate) {
            if (v.variantId === 0) {
              entries.push({ itemId: item.itemId, variantId: null, saleRate: v.newRate });
            } else {
              entries.push({ itemId: null, variantId: v.variantId, saleRate: v.newRate });
            }
          }
        }
      }
    }

    if (entries.length === 0) {
      this.toast.info('No price changes to save.');
      return;
    }

    this.isSaving = true;
    this.http.post<{ success: boolean; message: string }>(
      `${API_BASE_URL}/Pos/items/update-sale-rate`,
      { items: entries }
    ).subscribe({
      next: (res) => {
        this.isSaving = false;
        this.toast.success(res?.message ?? `${entries.length} price(s) updated successfully.`);
        // Reflect saved rates back to current
        for (const item of this.allItems) {
          if (!item.hasVariants && item.newRate !== item.salesRate) {
            item.salesRate = item.newRate;
          }
          for (const v of item.variants) {
            if (v.newRate !== v.saleRate) {
              v.saleRate = v.newRate;
            }
          }
        }
      },
      error: (err) => {
        this.isSaving = false;
        this.toast.error(err?.error?.message ?? 'Failed to update prices.');
      }
    });
  }
}
