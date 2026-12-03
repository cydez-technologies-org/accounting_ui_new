import { Component, OnInit, TemplateRef, ViewChild, inject } from '@angular/core';
import { FormBuilder, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { ColDef, GridApi } from 'ag-grid-community';
import { Router } from '@angular/router';
import { finalize } from 'rxjs';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';
import { CategoryDto, CreateCategoryDto, MasterService } from '../../services/master.service';

interface CategoryRow {
  id: number;
  categoryCode: string;
  categoryName: string;
  itemCount: number;
}

@Component({
  selector: 'app-category',
  standalone: false,
  templateUrl: './category.component.html',
  styleUrl: './category.component.scss'
})
export class CategoryComponent implements OnInit {
  @ViewChild('addCategoryDialog') addCategoryDialog!: TemplateRef<unknown>;
  private readonly dialog = inject(MatDialog);
  private readonly masterService = inject(MasterService);
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  categories: CategoryDto[] = [];
  currentPage = 1;
  pageSize = 10;
  pageSizeOptions = [5, 10, 20, 50];
  isLoading = false;
  isSaving = false;
  isDeleting = false;
  listError = '';
  formError = '';
  editingCategoryId: number | null = null;
  dialogTitle = 'Add Category';
  searchTerm = '';

  // View toggle
  viewMode: 'cards' | 'table' = 'table';
  private gridApi?: GridApi<CategoryRow>;
  rowData: CategoryRow[] = [];

  defaultColDef: ColDef = {
    sortable: true,
    resizable: false,
    cellStyle: {
      display: 'flex',
      alignItems: 'center',
      fontSize: '14px',
      color: '#333'
    }
  };

  columnDefs: ColDef[] = [
    {
      headerName: 'Category Code',
      field: 'categoryCode',
      flex: 1.2,
      minWidth: 120
    },
    {
      headerName: 'Category Name',
      field: 'categoryName',
      flex: 2,
      minWidth: 150
    },
    {
      headerName: 'Items',
      field: 'itemCount',
      flex: 0.8,
      minWidth: 80
    },
    {
      headerName: 'Actions',
      width: 120,
      sortable: false,
      cellRenderer: () => `
        <div class="table-actions">
          <button class="action-btn edit-btn" title="Edit"><i class="bi bi-pencil"></i></button>
          <button class="action-btn delete-btn" title="Delete"><i class="bi bi-trash"></i></button>
        </div>
      `,
      onCellClicked: (params: any) => {
        const target = params.event?.target as HTMLElement;
        const category = this.categories.find(c => c.id === params.data?.id);
        if (!category) return;
        if (target?.closest('.edit-btn')) {
          this.openEditDialog(category);
        } else if (target?.closest('.delete-btn')) {
          this.deleteCategory(category);
        }
      },
      cellStyle: { display: 'flex', alignItems: 'center', justifyContent: 'center' }
    }
  ];

  readonly categoryForm = this.fb.nonNullable.group({
    categoryName: ['', [Validators.required, Validators.maxLength(200)]]
  });

  get filteredCategories(): CategoryDto[] {
    if (!this.searchTerm.trim()) {
      return this.categories;
    }
    const term = this.searchTerm.toLowerCase();
    return this.categories.filter(c =>
      c.categoryName?.toLowerCase().includes(term) ||
      c.categoryCode?.toLowerCase().includes(term)
    );
  }

  get pagedCategories(): CategoryDto[] {
    const start = (this.currentPage - 1) * this.pageSize;
    return this.filteredCategories.slice(start, start + this.pageSize);
  }

  get totalPages(): number {
    return Math.ceil(this.filteredCategories.length / this.pageSize);
  }

  get pageNumbers(): number[] {
    const pages = [];
    for (let i = 1; i <= this.totalPages; i++) {
      pages.push(i);
    }
    return pages;
  }

  get paginationStart(): number {
    return (this.currentPage - 1) * this.pageSize + 1;
  }

  get paginationEnd(): number {
    return Math.min(this.currentPage * this.pageSize, this.filteredCategories.length);
  }

  goToPage(page: number): void {
    if (page >= 1 && page <= this.totalPages) {
      this.currentPage = page;
      this.updateRowData();
    }
  }

  setPageSize(size: number): void {
    this.pageSize = size;
    this.currentPage = 1;
    this.updateRowData();
  }

  setViewMode(mode: 'cards' | 'table'): void {
    this.viewMode = mode;
    if (mode === 'table') {
      this.updateRowData();
    }
  }

  onSearchChange(): void {
    if (this.viewMode === 'table') {
      this.updateRowData();
    }
  }

  onGridReady(params: { api: GridApi<CategoryRow> }): void {
    this.gridApi = params.api;
    this.updateRowData();
  }

  private updateRowData(): void {
    this.rowData = this.pagedCategories.map(c => ({
      id: c.id,
      categoryCode: c.categoryCode,
      categoryName: c.categoryName,
      itemCount: c.itemCount ?? 0
    }));
  }

  ngOnInit(): void {
    this.loadCategories();
  }

  openAddDialog(): void {
    this.editingCategoryId = null;
    this.dialogTitle = 'Add Category';
    this.formError = '';
    this.categoryForm.reset({ categoryName: '' });
    this.dialog.open(this.addCategoryDialog, {
      panelClass: 'custom-student-dialog-filter',
    });
  }

  openEditDialog(category: CategoryDto): void {
    this.editingCategoryId = category.id;
    this.dialogTitle = 'Edit Category';
    this.formError = '';
    this.categoryForm.reset({ categoryName: category.categoryName });
    this.dialog.open(this.addCategoryDialog, {
      panelClass: 'custom-student-dialog-filter',
    });
  }

  deleteCategory(category: CategoryDto): void {
    const confirmed = confirm(`Delete category "${category.categoryName}"?`);
    if (!confirmed) return;

    this.isDeleting = true;
    this.listError = '';
    this.masterService
      .deleteCategory(category.id)
      .pipe(finalize(() => (this.isDeleting = false)))
      .subscribe({
        next: () => {
          this.toast.success('Category deleted successfully');
          this.loadCategories();
        },
        error: (err: unknown) => {
          const message = getApiErrorMessage(err, 'Unable to delete category.');
          this.toast.error(message);
        }
      });
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }

  submitCategory(): void {
    if (this.categoryForm.invalid) {
      this.categoryForm.markAllAsTouched();
      return;
    }

    this.isSaving = true;
    this.formError = '';
    const payload: CreateCategoryDto = this.categoryForm.getRawValue();

    if (this.editingCategoryId === null) {
      // Create new category
      this.masterService
        .createCategory(payload)
        .pipe(finalize(() => (this.isSaving = false)))
        .subscribe({
          next: () => {
            this.closeDialog();
            this.toast.success('Category added successfully');
            this.loadCategories();
          },
          error: (err: unknown) => {
            this.formError = this.formatCategoryError(err, 'Unable to add category.');
            this.toast.error(this.formError);
          }
        });
    } else {
      // Update existing category
      this.masterService
        .updateCategory(this.editingCategoryId, payload)
        .pipe(finalize(() => (this.isSaving = false)))
        .subscribe({
          next: () => {
            this.closeDialog();
            this.toast.success('Category updated successfully');
            this.loadCategories();
          },
          error: (err: unknown) => {
            this.formError = this.formatCategoryError(err, 'Unable to update category.');
            this.toast.error(this.formError);
          }
        });
    }
  }

  private formatCategoryError(err: unknown, fallback: string): string {
    const message = getApiErrorMessage(err, fallback);
    // Check for common duplicate/conflict patterns
    const lowerMsg = message.toLowerCase();
    if (lowerMsg.includes('already exists') || lowerMsg.includes('duplicate') || 
        lowerMsg.includes('unique') || lowerMsg.includes('conflict') ||
        lowerMsg.includes('400')) {
      return 'Category name already exists.';
    }
    return message;
  }

  private loadCategories(): void {
    this.isLoading = true;
    this.listError = '';
    this.masterService
      .getCategories()
      .pipe(finalize(() => (this.isLoading = false)))
      .subscribe({
        next: data => {
          this.categories = data.filter(c => c.id !== 0);
          if (this.viewMode === 'table') {
            this.updateRowData();
          }
        },
        error: (err: unknown) => {
          this.listError = getApiErrorMessage(err, 'Unable to load categories.');
          this.toast.error(this.listError);
        }
      });
  }

  viewCategoryItems(category: CategoryDto): void {
    this.router.navigate(['/app/master/items'], {
      queryParams: { categoryId: category.id, categoryName: category.categoryName }
    });
  }
}
