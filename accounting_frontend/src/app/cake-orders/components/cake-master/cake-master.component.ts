import { Component, OnInit } from '@angular/core';
import { PosService } from '../../../services/pos.service';
import { ToastService } from '../../../shared/services/toast.service';
import { SERVER_BASE_URL } from '../../../shared/constants/api.constants';

@Component({
  selector: 'app-cake-master',
  standalone: false,
  templateUrl: './cake-master.component.html',
  styleUrl: './cake-master.component.scss'
})
export class CakeMasterComponent implements OnInit {
  cakes: any[] = [];
  filteredCakes: any[] = [];
  searchTerm = '';
  isLoading = true;
  cakeCategoryId: number | null = null;

  branches: any[] = [];
  selectedBranchId: number | null = null;
  branchMap: { [id: number]: string } = {};

  constructor(
    private posService: PosService,
    private toastr: ToastService
  ) {}

  ngOnInit() {
    this.loadBranches();
    this.loadCategoriesThenItems();
  }

  loadBranches() {
    this.posService.getBranches().subscribe({
      next: (res: any) => {
        const list: any[] = res.branches || res.branch || [];
        this.branches = list;
        this.branchMap = {};
        list.forEach((b: any) => { this.branchMap[b.id] = b.branchName || b.name || ''; });
      },
      error: () => {}
    });
  }

  onBranchChange() {
    this.applyFilter();
  }

  getBranchName(item: any): string {
    if (!item.branchId) return '';
    return this.branchMap[item.branchId] || `Branch ${item.branchId}`;
  }

  loadCategoriesThenItems() {
    this.isLoading = true;
    this.posService.getCategories().subscribe({
      next: (cats: any[]) => {
        const cakeCat = cats.find((c: any) => {
          const name = (c.categoryName || c.name || '').toLowerCase();
          return name.includes('cake');
        });
        if (cakeCat) {
          this.cakeCategoryId = cakeCat.categoryId || cakeCat.id;
          this.loadItemsByCategory();
        } else {
          this.loadAllItemsFiltered();
        }
      },
      error: () => this.loadAllItemsFiltered()
    });
  }

  loadItemsByCategory() {
    this.posService.getItemsByCategory(this.cakeCategoryId!, 1, 500).subscribe({
      next: (res: any) => {
        this.cakes = res.data || res || [];
        if (this.cakes.length > 0) console.log('🎂 Cake item fields:', JSON.stringify(Object.keys(this.cakes[0])), this.cakes[0]);
        this.applyFilter();
        this.isLoading = false;
      },
      error: () => {
        this.loadAllItemsFiltered();
      }
    });
  }

  loadAllItemsFiltered() {
    this.posService.getItemsPaginated(1, 500).subscribe({
      next: (res: any) => {
        const all = res.data || [];
        if (this.cakeCategoryId) {
          this.cakes = all.filter((i: any) => (i.categoryId || i.CategoryId) === this.cakeCategoryId);
        } else {
          this.cakes = [];
        }
        this.applyFilter();
        this.isLoading = false;
      },
      error: () => {
        this.toastr.error('Failed to load items');
        this.isLoading = false;
      }
    });
  }

  applyFilter() {
    let filtered = this.cakes;
    if (this.selectedBranchId) {
      filtered = filtered.filter((c: any) => c.branchId === this.selectedBranchId);
    }
    if (this.searchTerm) {
      const term = this.searchTerm.toLowerCase();
      filtered = filtered.filter((c: any) =>
        c.itemName?.toLowerCase().includes(term) ||
        c.categoryName?.toLowerCase().includes(term)
      );
    }
    this.filteredCakes = filtered;
  }

  clearSearch() {
    this.searchTerm = '';
    this.applyFilter();
  }

  getImageUrl(item: any): string {
    const path = item.imagePath || item.imageUrl;
    if (!path) return '';
    if (path.startsWith('http')) return path;
    return `${SERVER_BASE_URL}/${path}`;
  }

  getVariantPrice(item: any, variant: any): number {
    if (item.variantType == 1) {
      return variant.price ?? (item.salesRate || 0) * (variant.multiplier || 1);
    }
    return variant.saleRate ?? variant.price ?? 0;
  }
}
