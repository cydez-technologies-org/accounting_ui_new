import { Component, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { DistributorService } from '../../services/distributor.service';
import { Distributor } from '../../models/distributor.model';

@Component({
  selector: 'app-distributor-list',
  standalone: false,
  templateUrl: './distributor-list.component.html',
  styleUrls: ['./distributor-list.component.scss']
})
export class DistributorListComponent implements OnInit {
  distributors: Distributor[] = [];
  filteredDistributors: Distributor[] = [];
  paginatedDistributors: Distributor[] = [];
  searchText: string = '';
  showForm = false;
  editingDistributor: Distributor | null = null;
  loading = false;
  errorMessage = '';
  successMessage = '';
  
  // Pagination
  currentPage = 1;
  pageSize = 10;
  totalPages = 0;
  pageSizeOptions = [5, 10, 25, 50, 100];
  Math = Math; // Expose Math to template

  constructor(
    private distributorService: DistributorService
  ) {}

  ngOnInit(): void {
    this.loadDistributors();
  }

  loadDistributors(): void {
    this.loading = true;
    this.distributorService.getAllDistributors().subscribe({
      next: (data) => {
        this.distributors = data;
        this.filteredDistributors = data;
        this.updatePagination();
        this.loading = false;
      },
      error: (error) => {
        this.errorMessage = 'Failed to load distributors';
        this.loading = false;
        console.error(error);
      }
    });
  }

  updatePagination(): void {
    this.totalPages = Math.ceil(this.filteredDistributors.length / this.pageSize);
    if (this.currentPage > this.totalPages) {
      this.currentPage = 1;
    }
    const startIndex = (this.currentPage - 1) * this.pageSize;
    const endIndex = startIndex + this.pageSize;
    this.paginatedDistributors = this.filteredDistributors.slice(startIndex, endIndex);
  }

  changePage(page: number): void {
    if (page >= 1 && page <= this.totalPages) {
      this.currentPage = page;
      this.updatePagination();
    }
  }

  changePageSize(size: number): void {
    this.pageSize = size;
    this.currentPage = 1;
    this.updatePagination();
  }

  getPageNumbers(): number[] {
    const pages: number[] = [];
    const maxPagesToShow = 5;
    let startPage = Math.max(1, this.currentPage - Math.floor(maxPagesToShow / 2));
    let endPage = Math.min(this.totalPages, startPage + maxPagesToShow - 1);
    
    if (endPage - startPage + 1 < maxPagesToShow) {
      startPage = Math.max(1, endPage - maxPagesToShow + 1);
    }
    
    for (let i = startPage; i <= endPage; i++) {
      pages.push(i);
    }
    return pages;
  }

  filterDistributors(): void {
    if (!this.searchText.trim()) {
      this.filteredDistributors = this.distributors;
    } else {
      const searchLower = this.searchText.toLowerCase().trim();
      this.filteredDistributors = this.distributors.filter(distributor => 
        (distributor.companyName?.toLowerCase().includes(searchLower)) ||
        (distributor.email?.toLowerCase().includes(searchLower)) ||
        (distributor.contactPersonName?.toLowerCase().includes(searchLower)) ||
        (distributor.contactPersonEmail?.toLowerCase().includes(searchLower)) ||
        (distributor.location?.toLowerCase().includes(searchLower)) ||
        (distributor.businessType?.toLowerCase().includes(searchLower)) ||
        (distributor.phoneNumber?.includes(searchLower))
      );
    }
    this.currentPage = 1;
    this.updatePagination();
  }

  clearSearch(): void {
    this.searchText = '';
    this.filteredDistributors = this.distributors;
    this.currentPage = 1;
    this.updatePagination();
  }

  openAddForm(): void {
    this.editingDistributor = null;
    this.showForm = true;
  }

  openEditForm(distributor: Distributor): void {
    this.editingDistributor = distributor;
    this.showForm = true;
  }

  closeForm(): void {
    this.showForm = false;
    this.editingDistributor = null;
  }

  onFormSuccess(message: string): void {
    this.successMessage = message;
    this.showForm = false;
    this.loadDistributors();
    setTimeout(() => this.successMessage = '', 3000);
  }

  deleteDistributor(id: number, companyName: string): void {
    if (confirm(`Are you sure you want to delete distributor "${companyName}"? This will also delete the associated admin account.`)) {
      this.distributorService.deleteDistributor(id).subscribe({
        next: (response) => {
          console.log('Delete response:', response);
          this.successMessage = 'Distributor deleted successfully';
          // Remove from local array immediately
          this.distributors = this.distributors.filter(d => d.id !== id);
          this.filterDistributors();
          setTimeout(() => this.successMessage = '', 3000);
        },
        error: (error) => {
          console.error('Delete error:', error);
          this.errorMessage = 'Failed to delete distributor';
          setTimeout(() => this.errorMessage = '', 3000);
        }
      });
    }
  }

  private avatarColors = [
    '#3b82f6', '#8b5cf6', '#06b6d4', '#10b981', '#f59e0b',
    '#ef4444', '#ec4899', '#6366f1', '#14b8a6', '#f97316'
  ];

  getAvatarColor(index: number): string {
    return this.avatarColors[index % this.avatarColors.length];
  }
}
