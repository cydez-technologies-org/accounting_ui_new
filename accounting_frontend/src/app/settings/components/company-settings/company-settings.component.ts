import { Component, OnInit, OnDestroy } from '@angular/core';
import { FormBuilder, FormGroup, FormArray, Validators } from '@angular/forms';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { CompanySettingsService, BranchDto } from '../../services/company-settings.service';
import { ToastService } from '../../../shared/services/toast.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ModuleService } from '../../../shared/services/module.service';

@Component({
  selector: 'app-company-settings',
  standalone: false,
  templateUrl: './company-settings.component.html',
  styleUrl: './company-settings.component.scss'
})
export class CompanySettingsComponent implements OnInit, OnDestroy {
  activeTab: 'company' | 'shop' = 'company';
  private destroy$ = new Subject<void>();

  storeForm!: FormGroup;
  branchForms!: FormArray;
  branchFormGroups: FormGroup[] = [];

  // Add Shop bottom sheet
  showAddShop = false;
  addShopForm!: FormGroup;
  addingShop = false;

  storeId: number | null = null;
  adminId: string | null = null;
  logoPreview: string | null = null;
  selectedLogoFile: File | null = null;

  loading = false;
  saving = false;

  businessTypes = ['Retail', 'Wholesale', 'Manufacturing', 'Services', 'Restaurant', 'Pharmacy'];
  statuses = ['Active', 'Inactive'];
  regionalLanguages = [
    'English', 'Hindi', 'Malayalam', 'Tamil', 'Telugu',
    'Kannada', 'Marathi', 'Gujarati', 'Bengali', 'Punjabi'
  ];

  constructor(
    private fb: FormBuilder,
    private service: CompanySettingsService,
    private toast: ToastService,
    private readonly moduleService: ModuleService
  ) {}

  get isKotModule(): boolean {
    return this.moduleService.isKotModule();
  }

  ngOnInit(): void {
    this.initStoreForms();
    this.initAddShopForm();
    this.branchForms = this.fb.array([]);
    this.loadData();
  }

  private initStoreForms(): void {
    this.storeForm = this.fb.group({
      storeName: ['', Validators.required],
      state: ['', Validators.required],
      businessType: [''],
      gstin: ['', [Validators.pattern(/^\d{2}[A-Z]{5}\d{4}[A-Z]{1}[1-9A-Z]{1}Z[0-9A-Z]{1}$/)]],
      phone: ['', [Validators.pattern(/^\d{10}$/)]],
      email: ['', [Validators.email, Validators.pattern(/^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$/)]]
    });
  }

  private initAddShopForm(): void {
    this.addShopForm = this.fb.group({
      branchName: ['', Validators.required],
      status: ['Active', Validators.required],
      address: [''],
      state: [''],
      pincode: [''],
      invoicePrefix: [''],
      invoiceLastNumber: [null, [Validators.min(0)]],
      regionalLanguage: [''],
      tableCount: [null, [Validators.min(0)]]
    });
  }

  private loadData(): void {
    this.loading = true;

    // Load store info
    this.service.getStoreInfo().pipe(takeUntil(this.destroy$)).subscribe({
      next: (store) => {
        if (store) {
          this.storeId = store.id;
          this.adminId = store.adminId;
          this.storeForm.patchValue({
            storeName: store.storeName,
            state: store.state || '',
            businessType: store.businessType || '',
            gstin: store.gstin || '',
            phone: store.phone || '',
            email: store.email || ''
          });
          this.logoPreview = this.service.getLogoUrl(store.logo);
        }
        this.loading = false;
      },
      error: () => {
        this.loading = false;
      }
    });

    // Load branches
    this.service.getBranches().pipe(takeUntil(this.destroy$)).subscribe({
      next: (branches) => {
        this.branchForms.clear();
        branches.forEach(b => this.branchForms.push(this.createBranchForm(b)));
        this.branchFormGroups = this.branchForms.controls as FormGroup[];
      }
    });
  }

  private createBranchForm(branch: BranchDto): FormGroup {
    return this.fb.group({
      id: [branch.id],
      branchName: [branch.branchName || ''],
      status: [branch.status || 'Active'],
      address: [branch.address || ''],
      state: [branch.state || ''],
      pincode: [branch.pincode || ''],
      invoicePrefix: [branch.invoicePrefix || ''],
      invoiceLastNumber: [branch.invoiceLastNumber ?? null, [Validators.min(0)]],
      regionalLanguage: [branch.regionalLanguage || ''],
      tableCount: [branch.tableCount ?? null, [Validators.min(0)]]
    });
  }

  switchTab(tab: 'company' | 'shop'): void {
    this.activeTab = tab;
  }

  // ── Logo Upload ──
  onLogoSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files[0]) {
      this.selectedLogoFile = input.files[0];
      const reader = new FileReader();
      reader.onload = (e) => {
        this.logoPreview = e.target?.result as string;
      };
      reader.readAsDataURL(this.selectedLogoFile);
    }
  }

  triggerLogoUpload(fileInput: HTMLInputElement): void {
    fileInput.click();
  }

  // ── Save Store Info ──
  saveStoreInfo(): void {
    if (this.saving || !this.storeForm.valid || this.storeId === null) return;

    this.saving = true;
    const formVal = this.storeForm.value;
    this.service.updateStoreInfo(this.storeId, formVal, this.selectedLogoFile || undefined).pipe(takeUntil(this.destroy$)).subscribe({
      next: () => {
        this.saving = false;
        this.selectedLogoFile = null;
        this.toast.success('Company info saved successfully');
      },
      error: (err) => {
        this.saving = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to save company info'));
      }
    });
  }

  // ── Save Shop Info (bulk) ──
  saveShopInfo(): void {
    if (this.saving || this.branchForms.length === 0) return;

    if (!this.branchForms.valid) {
      this.branchForms.markAllAsTouched();
      return;
    }

    this.saving = true;
    const branches = this.branchForms.value.map((b: any) => ({
      id: b.id,
      branchName: b.branchName || null,
      status: b.status || null,
      address: b.address || null,
      state: b.state || null,
      pincode: b.pincode || null,
      invoicePrefix: b.invoicePrefix || null,
      invoiceLastNumber: b.invoiceLastNumber == null ? null : +b.invoiceLastNumber,
      regionalLanguage: b.regionalLanguage || null,
      tableCount: b.tableCount == null ? null : +b.tableCount
    }));

    this.service.updateBranches(branches).pipe(takeUntil(this.destroy$)).subscribe({
      next: () => {
        this.saving = false;
        this.toast.success('Shop info saved successfully');
      },
      error: (err) => {
        this.saving = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to save shop info'));
      }
    });
  }

  // ── Add Shop ──
  openAddShop(): void {
    this.addShopForm.reset({ status: 'Active' });
    this.showAddShop = true;
  }

  closeAddShop(): void {
    this.showAddShop = false;
  }

  submitAddShop(): void {
    if (!this.addShopForm.valid) {
      this.addShopForm.markAllAsTouched();
      return;
    }

    this.addingShop = true;
    const val = this.addShopForm.value;
    const payload = {
      storeId: this.storeId,
      adminId: this.adminId,
      branchName: val.branchName || null,
      status: val.status || 'Active',
      address: val.address || null,
      state: val.state || null,
      pincode: val.pincode || null,
      invoicePrefix: val.invoicePrefix || null,
      invoiceLastNumber: val.invoiceLastNumber != null ? +val.invoiceLastNumber : null,
      regionalLanguage: val.regionalLanguage || null,
      tableCount: val.tableCount == null ? null : +val.tableCount
    };

    this.service.createBranch(payload).pipe(takeUntil(this.destroy$)).subscribe({
      next: (created) => {
        this.addingShop = false;
        this.showAddShop = false;
        // Add to local list
        this.branchForms.push(this.createBranchForm(created));
        this.branchFormGroups = this.branchForms.controls as FormGroup[];
        this.toast.success('Shop added successfully');
      },
      error: (err) => {
        this.addingShop = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to add shop'));
      }
    });
  }

  trackByBranchId(index: number, group: FormGroup): number {
    return group.get('id')?.value ?? index;
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
