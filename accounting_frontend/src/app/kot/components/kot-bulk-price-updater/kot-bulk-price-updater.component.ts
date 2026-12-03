import { Component, OnInit, TemplateRef, ViewChild, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { MatDialog } from '@angular/material/dialog';
import { forkJoin } from 'rxjs';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

interface BranchOption {
  id: number;
  branchName: string;
}

interface OrderTypeDto {
  id: number;
  name: string;
  isActive: boolean;
  sortOrder: number;
}

interface KotItemVariantDto {
  id: number;
  name: string;
  multiplier: number;
  price: number;
  mrp: number | null;
  saleRate: number | null;
  tax: number | null;
  gstInSalesRate: number;
}

interface KotItemDto {
  id: number;
  itemName: string;
  itemCode: string;
  categoryName: string;
  salesRate: number;
  mrp: number;
  tax: number;
  gstType: string;
  gstInSalesRate: number;
  salesInclusive: boolean;
  hasVariants: boolean;
  variantType: string;
  variants: KotItemVariantDto[] | null;
}

/** Flattened row for display – one per variant (or one per non-variant item) */
interface DisplayItem {
  itemId: number;
  variantId: number | null;
  displayName: string;
  itemCode: string;
  categoryName: string;
  salesRate: number;
  mrp: number;
  gstInSalesRate: number;
  tax: number;
  gstType: string;
  salesInclusive: boolean;
  /** unique key for tracking changes */
  key: string;
}

interface KotItemsResponse {
  data: KotItemDto[];
  totalCount: number;
  page: number;
  pageSize: number;
}

interface PriceChange {
  key: string;
  itemId: number;
  variantId: number | null;
  newPrice: number;
  originalPrice: number;
  salesRate: number;
  mrp: number;
  tax: number;
  gstType: string;
  salesInclusive: boolean;
}

interface BulkPriceUpdateResultDto {
  success: boolean;
  message: string;
  totalItems: number;
  updated: number;
  created: number;
}

@Component({
  selector: 'app-kot-bulk-price-updater',
  standalone: false,
  templateUrl: './kot-bulk-price-updater.component.html',
  styleUrl: './kot-bulk-price-updater.component.scss'
})
export class KotBulkPriceUpdaterComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);

  @ViewChild('percentageDialog') percentageDialog!: TemplateRef<unknown>;
  private percentageDialogRef: { close: () => void } | null = null;

  branches: BranchOption[] = [];
  selectedBranchId: number | null = null;

  orderTypes: OrderTypeDto[] = [];
  selectedOrderType: OrderTypeDto | null = null;

  items: KotItemDto[] = [];
  filteredItems: DisplayItem[] = [];
  searchTerm = '';

  isLoading = false;
  isSaving = false;
  successMessage = '';
  errorMessage = '';

  // Price changes tracking
  priceChanges: Map<string, PriceChange> = new Map();
  editedPrices: Map<string, number | null> = new Map();

  // Bulk percentage update
  adjustmentPercent: number | null = null;
  isApplyingPercent = false;

  // Pagination
  currentPage = 1;
  pageSize = 30;
  totalCount = 0;

  get hasChanges(): boolean {
    return this.priceChanges.size > 0;
  }

  get changedItemsCount(): number {
    return this.priceChanges.size;
  }

  get totalPages(): number {
    return Math.ceil(this.totalCount / this.pageSize);
  }

  ngOnInit(): void {
    this.loadInitialData();
  }

  private loadInitialData(): void {
    this.isLoading = true;
    forkJoin({
      branches: this.http.get<any>(`${API_BASE_URL}/Branch`),
      orderTypes: this.http.get<OrderTypeDto[]>(`${API_BASE_URL}/OrderType`)
    }).subscribe({
      next: ({ branches, orderTypes }) => {
        this.branches = branches.branches ?? branches.branch ?? [];
        this.orderTypes = orderTypes.filter(ot => ot.isActive);

        if (this.branches.length > 0) {
          this.selectedBranchId = this.branches[0].id;
        }
        if (this.orderTypes.length > 0) {
          this.selectedOrderType = this.orderTypes[0];
        }

        if (this.selectedBranchId && this.selectedOrderType) {
          this.loadItems();
        } else {
          this.isLoading = false;
        }
      },
      error: () => {
        this.isLoading = false;
        this.errorMessage = 'Failed to load initial data';
      }
    });
  }

  onBranchChange(): void {
    this.resetChanges();
    this.currentPage = 1;
    this.searchTerm = '';
    this.loadItems();
  }

  selectOrderType(ot: OrderTypeDto): void {
    if (this.selectedOrderType?.id === ot.id) return;
    this.selectedOrderType = ot;
    this.resetChanges();
    this.currentPage = 1;
    this.searchTerm = '';
    this.loadItems();
  }

  onSearchChange(): void {
    this.currentPage = 1;
    this.loadItems();
  }

  loadItems(): void {
    if (!this.selectedBranchId || !this.selectedOrderType) return;
    this.isLoading = true;

    const params: any = {
      orderTypeId: this.selectedOrderType.id.toString(),
      page: this.currentPage.toString(),
      pageSize: this.pageSize.toString(),
      branchId: this.selectedBranchId.toString()
    };
    if (this.searchTerm.trim()) {
      params.search = this.searchTerm.trim();
    }

    const categoryId = 0; // 0 = all categories
    this.http.get<KotItemsResponse>(
      `${API_BASE_URL}/Kot/categories/${categoryId}/items`, { params }
    ).subscribe({
      next: (res) => {
        this.items = res.data ?? [];
        this.totalCount = res.totalCount ?? this.items.length;
        this.flattenItemsToDisplay();
        this.isLoading = false;
      },
      error: () => {
        this.items = [];
        this.filteredItems = [];
        this.totalCount = 0;
        this.isLoading = false;
        this.errorMessage = 'Failed to load items';
      }
    });
  }

  private flattenItemsToDisplay(): void {
    const rows: DisplayItem[] = [];
    for (const item of this.items) {
      if (item.hasVariants && item.variants && item.variants.length > 0) {
        for (const v of item.variants) {
          rows.push({
            itemId: item.id,
            variantId: v.id,
            displayName: `${item.itemName} - ${v.name}`,
            itemCode: item.itemCode,
            categoryName: item.categoryName,
            salesRate: v.saleRate ?? v.price,
            mrp: v.mrp ?? item.mrp,
            gstInSalesRate: v.gstInSalesRate ?? item.gstInSalesRate,
            tax: v.tax ?? item.tax,
            gstType: item.gstType,
            salesInclusive: item.salesInclusive,
            key: `${item.id}_${v.id}`
          });
        }
      } else {
        rows.push({
          itemId: item.id,
          variantId: null,
          displayName: item.itemName,
          itemCode: item.itemCode,
          categoryName: item.categoryName,
          salesRate: item.salesRate,
          mrp: item.mrp,
          gstInSalesRate: item.gstInSalesRate,
          tax: item.tax,
          gstType: item.gstType,
          salesInclusive: item.salesInclusive,
          key: `${item.id}_null`
        });
      }
    }
    this.filteredItems = rows;
  }

  getDisplayPrice(item: DisplayItem): number {
    return item.gstInSalesRate;
  }

  getEditedPrice(item: DisplayItem): number {
    if (this.editedPrices.has(item.key)) {
      return this.editedPrices.get(item.key) ?? this.getDisplayPrice(item);
    }
    return this.getDisplayPrice(item);
  }

  onPriceChange(item: DisplayItem, value: string): void {
    const newPrice = parseFloat(value);
    if (isNaN(newPrice) || newPrice < 0) return;

    const originalPrice = this.getDisplayPrice(item);
    this.editedPrices.set(item.key, newPrice);

    if (Math.abs(newPrice - originalPrice) > 0.01) {
      this.priceChanges.set(item.key, {
        key: item.key,
        itemId: item.itemId,
        variantId: item.variantId,
        newPrice,
        originalPrice,
        salesRate: item.salesRate,
        mrp: item.mrp,
        tax: item.tax,
        gstType: item.gstType,
        salesInclusive: item.salesInclusive
      });
    } else {
      this.priceChanges.delete(item.key);
      this.editedPrices.delete(item.key);
    }
  }

  getPercentageChange(item: DisplayItem): number | null {
    const change = this.priceChanges.get(item.key);
    if (!change) return null;
    if (change.originalPrice === 0) return null;
    return ((change.newPrice - change.originalPrice) / change.originalPrice) * 100;
  }

  isItemChanged(item: DisplayItem): boolean {
    return this.priceChanges.has(item.key);
  }

  // ── Bulk Save ──
  saveChanges(): void {
    if (!this.hasChanges || this.isSaving || !this.selectedOrderType) return;
    this.isSaving = true;
    this.errorMessage = '';

    const payload = {
      orderTypeId: this.selectedOrderType.id,
      branchId: this.selectedBranchId,
      items: Array.from(this.priceChanges.values()).map(c => ({
        itemId: c.itemId,
        variantId: c.variantId,
        salesRate: c.newPrice,
        mrp: c.mrp,
        tax: c.tax,
        gstType: c.gstType,
        salesInclusive: c.salesInclusive
      }))
    };

    this.http.post<BulkPriceUpdateResultDto>(
      `${API_BASE_URL}/Kot/item-prices/bulk-update`, payload
    ).subscribe({
      next: (res) => {
        this.isSaving = false;
        if (res.success) {
          this.showSuccess(`${res.updated + res.created} item prices updated successfully`);
          this.resetChanges();
          this.loadItems();
        } else {
          this.errorMessage = res.message || 'Failed to update prices';
        }
      },
      error: (err) => {
        this.isSaving = false;
        this.errorMessage = err?.error?.message || 'Failed to update prices';
      }
    });
  }

  // ── Percentage Update ──
  openPercentageDialog(): void {
    this.adjustmentPercent = null;
    this.percentageDialogRef = this.dialog.open(this.percentageDialog, {
      panelClass: 'custom-student-dialog-filter'
    });
  }

  closePercentageDialog(): void {
    this.percentageDialogRef?.close();
    this.percentageDialogRef = null;
    this.adjustmentPercent = null;
  }

  applyPercentageUpdate(): void {
    if (this.adjustmentPercent === null || this.adjustmentPercent === 0) return;
    if (!this.selectedOrderType || this.isApplyingPercent) return;
    this.isApplyingPercent = true;
    this.errorMessage = '';

    const payload = {
      orderTypeId: this.selectedOrderType.id,
      branchId: this.selectedBranchId,
      adjustmentPercent: this.adjustmentPercent
    };

    this.http.post<BulkPriceUpdateResultDto>(
      `${API_BASE_URL}/Kot/item-prices/bulk-update-all`, payload
    ).subscribe({
      next: (res) => {
        this.isApplyingPercent = false;
        const pct = this.adjustmentPercent;
        this.closePercentageDialog();
        if (res.success) {
          this.showSuccess(`${res.updated + res.created} item prices adjusted by ${pct}%`);
          this.resetChanges();
          this.loadItems();
        } else {
          this.errorMessage = res.message || 'Failed to apply percentage update';
        }
      },
      error: (err) => {
        this.isApplyingPercent = false;
        this.errorMessage = err?.error?.message || 'Failed to apply percentage update';
      }
    });
  }

  // ── Reset ──
  resetChanges(): void {
    this.priceChanges.clear();
    this.editedPrices.clear();
  }

  // ── Pagination ──
  goToPage(page: number): void {
    if (page < 1 || page > this.totalPages || page === this.currentPage) return;
    this.currentPage = page;
    this.loadItems();
  }

  // ── Navigation ──
  goBack(): void {
    this.router.navigate(['/app/kot/tables']);
  }

  // ── Toast ──
  private showSuccess(msg: string): void {
    this.successMessage = msg;
    setTimeout(() => this.successMessage = '', 4000);
  }

  get selectedBranchName(): string {
    return this.branches.find(b => b.id === this.selectedBranchId)?.branchName ?? '';
  }
}
