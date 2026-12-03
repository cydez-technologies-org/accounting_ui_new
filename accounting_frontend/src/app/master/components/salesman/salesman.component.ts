import { Component, OnInit, TemplateRef, ViewChild, inject } from '@angular/core';
import { FormBuilder, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { finalize } from 'rxjs';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { MasterService, SalesmanDto } from '../../services/master.service';

@Component({
  selector: 'app-salesman',
  standalone: false,
  templateUrl: './salesman.component.html',
  styleUrl: './salesman.component.scss'
})
export class SalesmanComponent implements OnInit {
  @ViewChild('addSalesmanDialog') addSalesmanDialog!: TemplateRef<unknown>;
  private readonly dialog = inject(MatDialog);
  private readonly masterService = inject(MasterService);
  private readonly fb = inject(FormBuilder);

  salesmen: SalesmanDto[] = [];
  branches: any[] = [];
  isLoading = false;
  isSaving = false;
  isDeleting = false;
  listError = '';
  formError = '';
  searchTerm = '';
  editingSalesmanId: number | null = null;
  editingSalesmanCode: string | null = null;
  dialogTitle = 'Add Salesman';
  private readonly currencyFormatter = new Intl.NumberFormat('en-IN', {
    style: 'currency',
    currency: 'INR',
    maximumFractionDigits: 0
  });

  readonly salesmanForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(120)]],
    mobileNumber: ['', Validators.maxLength(20)],
    email: ['', Validators.email],
    totalSales: [0, [Validators.required, Validators.min(0)]],
    commission: [0, [Validators.required, Validators.min(0)]],
    branchId: [null as number | null, Validators.required]
  });

  ngOnInit(): void {
    this.loadSalesmen();
  }

  openAddDialog(): void {
    this.editingSalesmanId = null;
    this.editingSalesmanCode = null;
    this.dialogTitle = 'Add Salesman';
    this.formError = '';
    this.loadBranches();
    this.salesmanForm.controls.branchId.setValidators(Validators.required);
    this.salesmanForm.controls.branchId.updateValueAndValidity();
    this.salesmanForm.reset({
      name: '',
      mobileNumber: '',
      email: '',
      totalSales: 0,
      commission: 0,
      branchId: null
    });
    this.dialog.open(this.addSalesmanDialog, {
      panelClass: 'custom-student-dialog-filter',
    });
  }

  openEditDialog(salesman: SalesmanDto): void {
    this.editingSalesmanId = salesman.id;
    this.editingSalesmanCode = salesman.salesmanId;
    this.dialogTitle = 'Edit Salesman';
    this.formError = '';
    this.loadBranches();
    this.salesmanForm.controls.branchId.clearValidators();
    this.salesmanForm.controls.branchId.updateValueAndValidity();
    this.salesmanForm.reset({
      name: salesman.name,
      mobileNumber: salesman.mobileNumber ?? '',
      email: salesman.email ?? '',
      totalSales: salesman.totalSales ?? 0,
      commission: salesman.commission ?? 0,
      branchId: null
    });
    this.dialog.open(this.addSalesmanDialog, {
      panelClass: 'custom-student-dialog-filter',
    });
  }

  deleteSalesman(salesman: SalesmanDto): void {
    const confirmed = confirm(`Delete salesman "${salesman.name}"?`);
    if (!confirmed) return;

    this.isDeleting = true;
    this.listError = '';
    this.masterService
      .deleteSalesman(salesman.id)
      .pipe(finalize(() => (this.isDeleting = false)))
      .subscribe({
        next: () => this.loadSalesmen(),
        error: (err: unknown) => (this.listError = getApiErrorMessage(err, 'Unable to delete salesman.'))
      });
  }

  private loadBranches(): void {
    this.masterService.getBranches().subscribe({
      next: (response) => {
        this.branches = response.branches || response.branch || [];
      },
      error: (err) => {
        console.error('Error fetching branches:', err);
      }
    });
  }

  get filteredSalesmen(): SalesmanDto[] {
    if (!this.searchTerm.trim()) {
      return this.salesmen;
    }
    const term = this.searchTerm.toLowerCase();
    return this.salesmen.filter(s =>
      s.name?.toLowerCase().includes(term) ||
      s.id?.toString().includes(term)
    );
  }

  trackBySalesmanId(_: number, salesman: SalesmanDto): number {
    return salesman.id;
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }

  submitSalesman(): void {
    if (this.salesmanForm.invalid) {
      this.salesmanForm.markAllAsTouched();
      return;
    }

    this.isSaving = true;
    this.formError = '';
    const rawValue = this.salesmanForm.getRawValue();

    if (this.editingSalesmanId === null) {
      // Create new salesman
      const payload = {
        ...rawValue,
        branchId: rawValue.branchId!
      };
      this.masterService
        .createSalesman(payload)
        .pipe(finalize(() => (this.isSaving = false)))
        .subscribe({
          next: () => {
            this.closeDialog();
            this.loadSalesmen();
          },
          error: (err: unknown) => (this.formError = getApiErrorMessage(err, 'Unable to add salesman.'))
        });
    } else {
      // Update existing salesman
      const updatePayload = {
        name: rawValue.name,
        salesmanId: this.editingSalesmanCode ?? '',
        mobileNumber: rawValue.mobileNumber,
        email: rawValue.email,
        totalSales: rawValue.totalSales,
        commission: rawValue.commission
      };
      this.masterService
        .updateSalesman(this.editingSalesmanId, updatePayload)
        .pipe(finalize(() => (this.isSaving = false)))
        .subscribe({
          next: () => {
            this.closeDialog();
            this.loadSalesmen();
          },
          error: (err: unknown) => (this.formError = getApiErrorMessage(err, 'Unable to update salesman.'))
        });
    }
  }

  formatCurrency(value: number | null | undefined): string {
    return this.currencyFormatter.format(value ?? 0);
  }

  private loadSalesmen(): void {
    this.isLoading = true;
    this.listError = '';
    this.masterService
      .getSalesmen()
      .pipe(finalize(() => (this.isLoading = false)))
      .subscribe({
        next: data => (this.salesmen = data),
        error: (err: unknown) => (this.listError = getApiErrorMessage(err, 'Unable to load salesmen.'))
      });
  }
}
