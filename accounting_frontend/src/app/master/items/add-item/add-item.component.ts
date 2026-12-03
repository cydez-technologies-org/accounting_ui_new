import { ChangeDetectorRef, Component, OnInit, OnDestroy, TemplateRef, ViewChild, inject } from '@angular/core';
import { FormArray, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { MatDialog, MatDialogRef } from '@angular/material/dialog';
import { Observable, Subscription, finalize, debounceTime, distinctUntilChanged, switchMap, of, catchError } from 'rxjs';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { SERVER_BASE_URL } from '../../../shared/constants/api.constants';
import { TransliterationService } from '../../../shared/services/transliteration.service';
import { ToastService } from '../../../shared/services/toast.service';
import { GeneralSettingsService, GeneralSettingsDto } from '../../../settings/services/general-settings.service';
import {
  MasterService,
  ItemDto,
  CategoryDto,
  CreateCategoryDto,
  ItemClass,
  VariantType,
  VariantInputDto,
  ManufacturerDto
} from '../../services/master.service';

@Component({
  selector: 'app-add-item',
  standalone: false,
  templateUrl: './add-item.component.html',
  styleUrls: ['./add-item.component.scss']
})
export class AddItemComponent implements OnInit, OnDestroy {
  private readonly fb = inject(FormBuilder);
  private readonly masterService = inject(MasterService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly dialog = inject(MatDialog);
  private readonly transliterationService = inject(TransliterationService);
  private readonly generalSettingsService = inject(GeneralSettingsService);
  private readonly toast = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);
  private autoTranslitSub?: Subscription;
  private branchChangeSub?: Subscription;
  private salesRateSub?: Subscription;
  private mrpSub?: Subscription;
  private variantSubs: Subscription[] = [];

  @ViewChild('quickAddCategoryDialog') quickAddCategoryDialog!: TemplateRef<unknown>;
  @ViewChild('transliterationDialog') transliterationDialog!: TemplateRef<unknown>;
  @ViewChild('permissionDeniedDialog') permissionDeniedDialog!: TemplateRef<unknown>;
  @ViewChild('branchSelectorDialog') branchSelectorDialog!: TemplateRef<unknown>;

  // Enums exposed to template
  readonly VariantType = VariantType;
  readonly ItemClass = ItemClass;

  readonly itemClasses = [
    { value: ItemClass.General, label: 'General' },
    { value: ItemClass.Raw, label: 'Raw' },
    { value: ItemClass.Service, label: 'Service' }
  ];

  readonly variantTypes = [
    { value: VariantType.None, label: 'None', description: 'Single stock on item' },
    { value: VariantType.Qty, label: 'Qty', description: 'Shared parent stock' },
    { value: VariantType.Feature, label: 'Feature', description: 'Separate stock per variant' }
  ];

  readonly taxOptions = [0.0, 0.25, 3.0, 5.0, 12.0, 18.0, 28.0,40.0];

  // Form
  readonly itemForm = this.fb.nonNullable.group({
    branchId: ['', Validators.required],
    itemName: ['', [Validators.required, Validators.maxLength(200)]],
    categoryId: [null as number | null, Validators.required],

    // Variant type
    variantType: [VariantType.None],
    baseUnit: [''],
    hasVariants: [false],

    // Pricing
    purchaseRate: [0, Validators.min(0)],
    salesRate: [0, Validators.min(0)],
    mrp: [0, Validators.min(0)],
    stock: [0],
    tax: [0, Validators.min(0)],

    // GST
    salesInclusive: [true],
    purchaseInclusive: [true],

    // Additional details
    itemClass: [ItemClass.General, Validators.required],
    manufacturerId: [null as number | null],
    hsnCode: ['', Validators.pattern(/^[0-9]*$/)],
    regionalName: [''],
    unit: [''],
    netWeight: [''],
    rack: [''],

    // Barcode & Image
    barcode: [''],

    // Status
    isActive: [true],
    serialNumberAvailable: [false]
  });

  // Variants FormArray (separate from main form for cleaner management)
  variants: FormGroup[] = [];

  // Dropdown data
  categories: CategoryDto[] = [];
  branches: any[] = [];
  manufacturers: ManufacturerDto[] = [];

  // Quick add category
  categoryForm = this.fb.group({
    categoryName: ['', [Validators.required, Validators.maxLength(200)]]
  });
  private categoryDialogRef: MatDialogRef<unknown> | null = null;
  private branchDialogRef: MatDialogRef<unknown> | null = null;
  isSavingCategory = false;
  categoryFormError = '';

  // Multi-branch selection
  selectedBranchIds: number[] = [];
  allBranchesSelected = false;
  tempSelectedBranchIds: number[] = [];
  tempAllBranches = false;

  // Per-branch regional names (branchId -> regional name)
  regionalNamesMap: { [branchId: number]: string } = {};
  transliterationTargetBranchId: number | null = null;

  // Transliteration
  private transliterationDialogRef: MatDialogRef<unknown> | null = null;
  transliterationSuggestions: string[] = [];
  isTranslating = false;
  transliterateSourceText = '';
  private cachedTranslitName = '';  // tracks which item name the cached suggestions are for
  private isPreloading = false;     // background fetch in progress

  // General settings
  private generalSettings: GeneralSettingsDto[] = [];
  deniedAction = '';

  // State
  isSaving = false;
  formError = '';
  selectedFile: File | null = null;
  existingImageUrl: string | null = null;
  editingItemId: number | null = null;
  editingItemCode: string | null = null;
  editingBranchId: number | null = null;
  editingBranchLanguage: string | null = null;
  additionalDetailsOpen = false;
  barcodeImageOpen = false;

  // Page title
  get pageTitle(): string {
    return this.editingItemId ? 'Edit Item' : 'Add Item';
  }

  get isEditing(): boolean {
    return this.editingItemId !== null;
  }

  get branchDisplayText(): string {
    if (this.selectedBranchIds.length === 0) return 'Select Branch';
    if (this.allBranchesSelected) return 'All Branches';
    const names = this.branches
      .filter((b: any) => this.selectedBranchIds.includes(b.id))
      .map((b: any) => b.branchName);
    return names.length <= 2 ? names.join(', ') : `${names.length} Branches`;
  }

  get selectedVariantType(): VariantType {
    return this.itemForm.controls.variantType.value;
  }

  get showVariants(): boolean {
    return this.selectedVariantType !== VariantType.None && this.itemForm.controls.hasVariants.value;
  }

  /** The currently selected branch object */
  private get selectedBranch(): any | null {
    // In edit mode, use the stored branch ID from the loaded item
    const branchId = this.isEditing ? this.editingBranchId : this.itemForm.controls.branchId.value;
    if (!branchId) {
      return this.branches.length === 1 ? this.branches[0] : null;
    }
    return this.branches.find((b: any) => b.id == branchId) || null;
  }

  /** Regional language of the currently selected branch */
  get selectedBranchRegionalLanguage(): string | null {
    if (this.isEditing && this.editingBranchLanguage) {
      return this.editingBranchLanguage;
    }
    return this.selectedBranch?.regionalLanguage || null;
  }

  /** Label for Regional Name: "Regional Name (Language)" */
  get regionalNameLabel(): string {
    const lang = this.selectedBranchRegionalLanguage;
    if (lang && lang !== 'English') {
      return `Regional Name (${lang})`;
    }
    return 'Regional Name';
  }

  /** Placeholder for Regional Name input */
  get regionalNamePlaceholder(): string {
    const lang = this.selectedBranchRegionalLanguage;
    if (lang && lang !== 'English') {
      return `Enter regional name in ${lang}`;
    }
    return 'Regional name';
  }

  /** Whether the translate button should be enabled */
  get canTransliterate(): boolean {
    const itemName = this.itemForm.controls.itemName.value?.trim();
    return !!itemName && this.transliterationService.isSupported(this.selectedBranchRegionalLanguage);
  }

  /** Get branches that have a regional language configured (for multi-branch regional name inputs) */
  get regionalBranches(): any[] {
    if (this.isEditing) return [];
    return this.branches.filter((b: any) =>
      this.selectedBranchIds.includes(b.id) && b.regionalLanguage && b.regionalLanguage !== 'English'
    );
  }

  /** Whether to show single regional name field (edit mode or single branch) vs multi-branch */
  get showSingleRegionalName(): boolean {
    return this.isEditing || this.regionalBranches.length <= 1;
  }

  getBranchRegionalLanguage(branchId: number): string | null {
    const branch = this.branches.find((b: any) => b.id === branchId);
    return branch?.regionalLanguage || null;
  }

  getBranchName(branchId: number): string {
    const branch = this.branches.find((b: any) => b.id === branchId);
    return branch?.branchName || '';
  }

  canTransliterateForBranch(branchId: number): boolean {
    const itemName = this.itemForm.controls.itemName.value?.trim();
    const lang = this.getBranchRegionalLanguage(branchId);
    return !!itemName && this.transliterationService.isSupported(lang);
  }

  ngOnInit(): void {
    this.loadCategories();
    this.loadBranches();
    this.loadManufacturers();
    this.loadGeneralSettings();
    this.setupSalesRateWatcher();
    this.setupMrpWatcher();
    this.setupAutoTransliteration();

    // Check if editing
    const id = this.route.snapshot.paramMap.get('id');
    if (id) {
      this.editingItemId = +id;
      // Read branchId passed from items list via router state
      const navState = this.router.getCurrentNavigation()?.extras?.state || history.state;
      if (navState?.branchId) {
        this.editingBranchId = +navState.branchId;
      }
      this.itemForm.controls.branchId.clearValidators();
      this.itemForm.controls.branchId.updateValueAndValidity();
      this.loadItemForEdit(this.editingItemId);
    }
  }

  ngOnDestroy(): void {
    this.autoTranslitSub?.unsubscribe();
    this.branchChangeSub?.unsubscribe();
    this.salesRateSub?.unsubscribe();
    this.mrpSub?.unsubscribe();
    this.variantSubs.forEach(s => s.unsubscribe());
  }

  /** Pre-load transliteration suggestions in background as user types (does NOT auto-fill regional name) */
  private setupAutoTransliteration(): void {
    // Watch itemName changes — pre-load suggestions in background
    this.autoTranslitSub = this.itemForm.controls.itemName.valueChanges.pipe(
      debounceTime(500),
      distinctUntilChanged(),
      switchMap(name => {
        this.isPreloading = true;
        return this.transliterateText(name);
      })
    ).subscribe(suggestions => {
      this.transliterationSuggestions = suggestions;
      this.cachedTranslitName = this.itemForm.controls.itemName.value?.trim() || '';
      this.isPreloading = false;
    });

    // Re-fetch when branch changes (language may change)
    this.branchChangeSub = this.itemForm.controls.branchId.valueChanges.pipe(
      debounceTime(300),
      switchMap(() => {
        this.isPreloading = true;
        return this.transliterateText(this.itemForm.controls.itemName.value);
      })
    ).subscribe(suggestions => {
      this.transliterationSuggestions = suggestions;
      this.cachedTranslitName = this.itemForm.controls.itemName.value?.trim() || '';
      this.isPreloading = false;
    });
  }

  private transliterateText(text: string): Observable<string[]> {
    const lang = this.selectedBranchRegionalLanguage;
    if (!text?.trim() || !lang || !this.transliterationService.isSupported(lang)) {
      return of([] as string[]);
    }
    return this.transliterationService.transliterate(text.trim(), lang).pipe(
      catchError(() => of([] as string[]))
    );
  }

  /** Pre-load transliteration for a given item name (used on edit when regionalName is empty) */
  private preloadTransliteration(itemName: string): void {
    const language = this.selectedBranchRegionalLanguage;
    if (!itemName?.trim() || !language || !this.transliterationService.isSupported(language)) return;

    this.isPreloading = true;
    this.transliterationService.transliterate(itemName.trim(), language).subscribe({
      next: (suggestions) => {
        this.transliterationSuggestions = suggestions;
        this.cachedTranslitName = itemName.trim();
        this.isPreloading = false;
      },
      error: () => {
        this.isPreloading = false;
      }
    });
  }

  // --- Variant Management ---

  onVariantTypeChange(): void {
    const vt = this.selectedVariantType;
    if (vt === VariantType.None) {
      this.itemForm.controls.hasVariants.setValue(false);
      this.variants = [];
    } else {
      this.itemForm.controls.hasVariants.setValue(true);
      if (this.variants.length === 0) {
        this.addVariant();
      }
    }
  }

  onHasVariantsChange(): void {
    if (this.itemForm.controls.hasVariants.value && this.variants.length === 0) {
      this.addVariant();
    }
  }

  addVariant(): void {
    const vt = this.selectedVariantType;
    const initialPrice = Math.round((1 * (this.itemForm.controls.salesRate.value || 0)) * 100) / 100;
    const initialMrp = Math.round((1 * (this.itemForm.controls.mrp.value || 0)) * 100) / 100;
    const group = this.fb.group({
      name: ['', Validators.required],
      multiplier: [1, [Validators.required, Validators.min(0.001)]],
      price: [initialPrice],
      mrp: [initialMrp],
      saleRate: [0],
      purchaseRate: [0],
      stock: [0],
      barcode: [''],
      sortOrder: [this.variants.length]
    });
    this.variants.push(group);
    this.setupVariantPriceAutoCalc(group);
  }

  /** Setup auto-calculation of price = multiplier * parent salesRate and mrp = multiplier * parent mrp for Qty variants */
  private setupVariantPriceAutoCalc(group: FormGroup): void {
    const sub = group.controls['multiplier'].valueChanges.subscribe(multiplier => {
      if (this.selectedVariantType === VariantType.Qty) {
        const salesRate = this.itemForm.controls.salesRate.value || 0;
        const price = Math.round((multiplier || 0) * salesRate * 100) / 100;
        group.controls['price'].setValue(price, { emitEvent: false });

        const parentMrp = this.itemForm.controls.mrp.value || 0;
        const mrp = Math.round((multiplier || 0) * parentMrp * 100) / 100;
        group.controls['mrp'].setValue(mrp, { emitEvent: false });
      }
    });
    this.variantSubs.push(sub);
  }

  /** Setup salesRate watcher to update all Qty variant prices */
  private setupSalesRateWatcher(): void {
    this.salesRateSub = this.itemForm.controls.salesRate.valueChanges.subscribe(salesRate => {
      if (this.selectedVariantType === VariantType.Qty) {
        this.variants.forEach(v => {
          const multiplier = v.controls['multiplier'].value || 0;
          const price = Math.round(multiplier * (salesRate || 0) * 100) / 100;
          v.controls['price'].setValue(price, { emitEvent: false });
        });
      }
    });
  }

  /** Setup MRP watcher to update all Qty variant MRPs */
  private setupMrpWatcher(): void {
    this.mrpSub = this.itemForm.controls.mrp.valueChanges.subscribe(mrp => {
      if (this.selectedVariantType === VariantType.Qty) {
        this.variants.forEach(v => {
          const multiplier = v.controls['multiplier'].value || 0;
          const variantMrp = Math.round(multiplier * (mrp || 0) * 100) / 100;
          v.controls['mrp'].setValue(variantMrp, { emitEvent: false });
        });
      }
    });
  }

  removeVariant(index: number): void {
    this.variants.splice(index, 1);
    // Update sort orders
    this.variants.forEach((v, i) => v.controls['sortOrder'].setValue(i));
  }

  getVariantCalculatedPrice(index: number): number {
    const v = this.variants[index];
    if (!v) return 0;
    const multiplier = v.controls['multiplier'].value || 1;
    const saleRate = v.controls['saleRate'].value || 0;
    return Math.round(multiplier * saleRate * 100) / 100;
  }

  getVariantSharedStock(index: number): number {
    const v = this.variants[index];
    if (!v) return 0;
    const parentStock = this.itemForm.controls.stock.value || 0;
    const multiplier = v.controls['multiplier'].value || 1;
    if (multiplier === 0) return 0;
    return Math.round((parentStock / multiplier) * 100) / 100;
  }

  // --- Branch Selector ---

  openBranchSelector(): void {
    this.tempSelectedBranchIds = [...this.selectedBranchIds];
    this.tempAllBranches = this.allBranchesSelected;
    this.branchDialogRef = this.dialog.open(this.branchSelectorDialog, {
      width: '400px',
      disableClose: true
    });
  }

  closeBranchSelector(): void {
    this.branchDialogRef?.close();
    this.branchDialogRef = null;
  }

  toggleAllBranches(): void {
    this.tempAllBranches = !this.tempAllBranches;
    this.tempSelectedBranchIds = this.tempAllBranches
      ? this.branches.map((b: any) => b.id)
      : [];
  }

  toggleBranch(branchId: number): void {
    const idx = this.tempSelectedBranchIds.indexOf(branchId);
    if (idx > -1) {
      this.tempSelectedBranchIds.splice(idx, 1);
    } else {
      this.tempSelectedBranchIds.push(branchId);
    }
    this.tempAllBranches = this.tempSelectedBranchIds.length === this.branches.length;
  }

  isBranchTempSelected(branchId: number): boolean {
    return this.tempSelectedBranchIds.includes(branchId);
  }

  confirmBranchSelection(): void {
    this.selectedBranchIds = [...this.tempSelectedBranchIds];
    this.allBranchesSelected = this.tempAllBranches;
    // Update branchId form control for settings/transliteration
    if (this.selectedBranchIds.length > 0) {
      this.itemForm.controls.branchId.setValue(this.selectedBranchIds[0].toString());
    } else {
      this.itemForm.controls.branchId.setValue('');
    }
    // Rebuild regional names map: preserve existing values, add new branches, remove deselected
    const newMap: { [branchId: number]: string } = {};
    for (const id of this.selectedBranchIds) {
      newMap[id] = this.regionalNamesMap[id] ?? '';
    }
    this.regionalNamesMap = newMap;
    this.closeBranchSelector();
  }

  // --- Sections Toggle ---

  toggleAdditionalDetails(): void {
    this.additionalDetailsOpen = !this.additionalDetailsOpen;
    this.cdr.detectChanges();
  }

  toggleBarcodeImage(): void {
    this.barcodeImageOpen = !this.barcodeImageOpen;
    this.cdr.detectChanges();
  }

  // --- File ---

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      this.selectedFile = input.files[0];
      this.existingImageUrl = null;
      this.cdr.detectChanges();
    }
  }

  removeFile(): void {
    this.selectedFile = null;
    this.existingImageUrl = null;
  }

  // --- Quick Add Category ---

  openQuickAddCategory(): void {
    this.categoryForm.reset();
    this.categoryFormError = '';
    this.isSavingCategory = false;
    this.categoryDialogRef = this.dialog.open(this.quickAddCategoryDialog, {
      width: '400px',
      disableClose: true
    });
  }

  closeQuickAddCategory(): void {
    this.categoryDialogRef?.close();
    this.categoryDialogRef = null;
  }

  // --- Transliteration ---

  openTransliterate(): void {
    const itemName = this.itemForm.controls.itemName.value?.trim();
    const language = this.selectedBranchRegionalLanguage;
    if (!itemName || !language) return;

    this.transliterateSourceText = itemName;

    // Check if we already have cached suggestions for the current item name
    const hasCachedSuggestions = this.cachedTranslitName === itemName
      && this.transliterationSuggestions.length > 0
      && !this.isPreloading;

    if (hasCachedSuggestions) {
      // Show cached suggestions instantly — no loading spinner
      this.isTranslating = false;
    } else {
      // Need to fetch (cache miss or still loading)
      this.transliterationSuggestions = [];
      this.isTranslating = true;
    }

    this.transliterationTargetBranchId = null; // single-field transliteration
    this.transliterationDialogRef = this.dialog.open(this.transliterationDialog, {
      width: '420px',
      panelClass: 'transliterate-dialog-panel',
      disableClose: false
    });

    if (!hasCachedSuggestions) {
      this.transliterationService.transliterate(itemName, language).subscribe({
        next: (suggestions) => {
          this.transliterationSuggestions = suggestions;
          this.cachedTranslitName = itemName;
          this.isTranslating = false;
        },
        error: () => {
          this.transliterationSuggestions = [];
          this.isTranslating = false;
        }
      });
    }
  }

  selectTransliteration(text: string): void {
    if (this.transliterationTargetBranchId !== null) {
      this.regionalNamesMap[this.transliterationTargetBranchId] = text;
    } else {
      this.itemForm.controls.regionalName.setValue(text);
    }
    this.closeTransliterate();
  }

  openTransliterateForBranch(branchId: number): void {
    const itemName = this.itemForm.controls.itemName.value?.trim();
    const language = this.getBranchRegionalLanguage(branchId);
    if (!itemName || !language) return;

    this.transliterationTargetBranchId = branchId;
    this.transliterateSourceText = itemName;
    this.transliterationSuggestions = [];
    this.isTranslating = true;

    this.transliterationDialogRef = this.dialog.open(this.transliterationDialog, {
      width: '420px',
      panelClass: 'transliterate-dialog-panel',
      disableClose: false
    });

    this.transliterationService.transliterate(itemName, language).subscribe({
      next: (suggestions) => {
        this.transliterationSuggestions = suggestions;
        this.isTranslating = false;
      },
      error: () => {
        this.transliterationSuggestions = [];
        this.isTranslating = false;
      }
    });
  }

  closeTransliterate(): void {
    this.transliterationDialogRef?.close();
    this.transliterationDialogRef = null;
  }

  submitQuickCategory(): void {
    if (this.categoryForm.invalid) {
      this.categoryForm.markAllAsTouched();
      return;
    }
    this.isSavingCategory = true;
    this.categoryFormError = '';
    const payload: CreateCategoryDto = { categoryName: this.categoryForm.controls.categoryName.value! };
    this.masterService.createCategory(payload).subscribe({
      next: (newCategory) => {
        this.isSavingCategory = false;
        this.categories = [...this.categories, newCategory];
        this.itemForm.controls.categoryId.setValue(newCategory.id);
        this.toast.success('Category added successfully');
        this.closeQuickAddCategory();
      },
      error: (err) => {
        this.isSavingCategory = false;
        this.toast.error(getApiErrorMessage(err, 'Unable to add category.'));
      }
    });
  }

  // --- Navigation ---

  goBack(): void {
    this.router.navigate(['/app/master/items']);
  }

  // --- Data Loading ---

  private loadCategories(): void {
    this.masterService.getCategories().subscribe({
      next: categories => {
        this.categories = categories.filter(c => c.id !== 0);
        // Auto-select 'Default' category when adding a new item
        if (!this.isEditing && !this.itemForm.controls.categoryId.value) {
          const defaultCat = categories.find(c => c.categoryName.toLowerCase() === 'default');
          if (defaultCat) {
            this.itemForm.controls.categoryId.setValue(defaultCat.id);
          }
        }
      },
      error: () => {}
    });
  }

  get showBranchField(): boolean {
    return !this.isEditing && this.branches.length > 1;
  }

  private loadBranches(): void {
    this.masterService.getBranches().subscribe({
      next: (response) => {
        this.branches = response.branches || response.branch || [];
        // Auto-select the first branch (only for new items, not edit)
        if (this.branches.length >= 1 && !this.isEditing) {
          this.selectedBranchIds = [this.branches[0].id];
          this.allBranchesSelected = false;
          this.itemForm.controls.branchId.setValue(this.branches[0].id.toString());
        }
        // In edit mode: resolve branch language now that branches are loaded
        this.resolveEditingBranchLanguage();
      },
      error: () => {}
    });
  }

  private loadManufacturers(): void {
    this.masterService.getManufacturers().subscribe({
      next: (response) => {
        this.manufacturers = response || [];
        // Auto-select default manufacturer when adding a new item
        if (!this.isEditing && !this.itemForm.controls.manufacturerId.value && this.manufacturers.length > 0) {
          const defaultMfr = this.manufacturers.find(m => m.name?.toLowerCase() === 'default');
          if (defaultMfr) {
            this.itemForm.controls.manufacturerId.setValue(defaultMfr.id);
          }
        }
      },
      error: () => {}
    });
  }

  private loadGeneralSettings(): void {
    this.generalSettingsService.getAll().subscribe({
      next: (settings) => {
        this.generalSettings = settings;
      },
      error: () => {}
    });
  }

  get isVariantTypeAllowed(): boolean {
    const branchId = this.itemForm.controls.branchId.value;
    if (!branchId) return true;
    const settings = this.generalSettings.find(s => s.branchId === +branchId);
    return settings ? settings.showVariantType : true;
  }

  onVariantChipClick(vtValue: VariantType): void {
    if (vtValue !== VariantType.None && !this.isVariantTypeAllowed) {
      this.showPermissionDenied('Variant Types');
      return;
    }
    this.itemForm.controls.variantType.setValue(vtValue);
    this.onVariantTypeChange();
  }

  private showPermissionDenied(action: string): void {
    this.deniedAction = action;
    this.dialog.open(this.permissionDeniedDialog, {
      panelClass: 'permission-denied-dialog-panel'
    });
  }

  closePermissionDialog(): void {
    this.dialog.closeAll();
  }

  /** Resolve the regional language for the editing branch (called from both loadBranches and loadItemForEdit) */
  private resolveEditingBranchLanguage(): void {
    if (this.branches.length === 0) return;
    // If no branchId available yet, fall back to the only branch for single-branch stores
    if (!this.editingBranchId && this.branches.length === 1) {
      this.editingBranchId = this.branches[0].id;
    }
    if (!this.editingBranchId) return;
    const branch = this.branches.find((b: any) => b.id == this.editingBranchId);
    if (branch?.regionalLanguage) {
      this.editingBranchLanguage = branch.regionalLanguage;
    }
  }

  private loadItemForEdit(id: number): void {
    this.masterService.getItemWithVariants(id).subscribe({
      next: (item) => {
        this.editingItemCode = item.itemCode;
        // Use branchId from API if available, otherwise keep the one from router state
        if (item.branchId) {
          this.editingBranchId = item.branchId;
        }
        this.resolveEditingBranchLanguage();
        const variantTypeValue = this.parseVariantType(item.variantType);

        this.itemForm.reset({
          branchId: item.branchId?.toString() ?? '',
          itemName: item.itemName,
          categoryId: item.categoryId,
          variantType: variantTypeValue,
          baseUnit: item.baseUnit ?? '',
          hasVariants: item.hasVariants ?? false,
          purchaseRate: item.purchaseRate ?? 0,
          salesRate: item.salesRate ?? 0,
          mrp: item.mrp ?? 0,
          stock: item.stock ?? 0,
          tax: item.tax ?? 0,
          salesInclusive: item.salesInclusive ?? true,
          purchaseInclusive: item.purchaseInclusive ?? true,
          itemClass: item.itemClass,
          manufacturerId: item.manufacturerId ?? null,
          hsnCode: item.hsnCode ?? '',
          regionalName: item.regionalName ?? '',
          unit: item.unit ?? '',
          netWeight: item.netWeight?.toString() ?? '',
          rack: item.rack ?? '',
          barcode: item.barcode ?? '',
          isActive: item.isActive ?? true,
          serialNumberAvailable: item.serialNumberAvailable ?? false
        });

        // Set existing image URL for preview
        if (item.imageUrl) {
          this.existingImageUrl = `${SERVER_BASE_URL}${item.imageUrl}`;
        }

        // If manufacturerId is null (old item), default to "Default" manufacturer
        if (!item.manufacturerId && this.manufacturers.length > 0) {
          const defaultMfr = this.manufacturers.find(m => m.name?.toLowerCase() === 'default');
          if (defaultMfr) {
            this.itemForm.controls.manufacturerId.setValue(defaultMfr.id);
          }
        }

        // Pre-load transliteration if regionalName is empty
        if (!item.regionalName && item.itemName) {
          this.preloadTransliteration(item.itemName);
        }

        // Load variants
        if (item.variants && item.variants.length > 0) {
          this.variants = item.variants.map((v, i) => {
            const group = this.fb.group({
              name: [v.name, Validators.required],
              multiplier: [v.multiplier, [Validators.required, Validators.min(0.001)]],
              price: [v.price ?? 0],
              mrp: [v.mrp ?? 0],
              saleRate: [v.saleRate ?? 0],
              purchaseRate: [v.purchaseRate ?? 0],
              stock: [v.stock ?? 0],
              barcode: [v.barcode ?? ''],
              sortOrder: [v.sortOrder ?? i]
            });
            this.setupVariantPriceAutoCalc(group);
            return group;
          });
        }
      },
      error: (err) => {
        this.formError = getApiErrorMessage(err, 'Unable to load item for editing.');
      }
    });
  }

  private parseVariantType(value: string | number | null | undefined): VariantType {
    if (value === null || value === undefined) return VariantType.None;
    // Handle numeric values (API returns 0, 1, 2)
    if (typeof value === 'number') {
      if (value === VariantType.Qty) return VariantType.Qty;
      if (value === VariantType.Feature) return VariantType.Feature;
      return VariantType.None;
    }
    // Handle string values
    const lower = value.toLowerCase();
    if (lower === 'qty' || value === '1') return VariantType.Qty;
    if (lower === 'feature' || value === '2') return VariantType.Feature;
    return VariantType.None;
  }

  // --- Submit ---

  submitItem(): void {
    if (this.itemForm.invalid) {
      this.itemForm.markAllAsTouched();
      // Auto-expand Additional Details if any of its controls are invalid
      const additionalDetailControls = ['itemClass', 'manufacturerId', 'unit', 'netWeight', 'rack', 'regionalName'];
      const hasAdditionalDetailError = additionalDetailControls.some(
        (ctrl) => this.itemForm.get(ctrl)?.invalid
      );
      if (hasAdditionalDetailError) {
        this.additionalDetailsOpen = true;
      }
      // Show a visible error summary so the user knows what to fix
      const invalidCtrl = Object.keys(this.itemForm.controls).find(
        (k) => this.itemForm.get(k)?.invalid
      );
      const fieldLabels: Record<string, string> = {
        itemName: 'Item Name', categoryId: 'Category', hsnCode: 'HSN Code',
        itemClass: 'Item Class', purchaseRate: 'Purchase Rate', salesRate: 'Sales Rate',
        mrp: 'MRP', stock: 'Stock', tax: 'Tax'
      };
      const label = invalidCtrl ? (fieldLabels[invalidCtrl] ?? invalidCtrl) : 'some fields';
      this.formError = `Please fix the error in "${label}" before saving.`;
      return;
    }

    // Validate branch selection for new items
    if (!this.isEditing && this.selectedBranchIds.length === 0) {
      this.toast.error('Please select at least one branch.');
      return;
    }

    // Validate variants if they exist
    if (this.showVariants) {
      const allValid = this.variants.every(v => v.valid);
      if (!allValid) {
        this.variants.forEach(v => v.markAllAsTouched());
        this.formError = 'Please fill in all variant names.';
        return;
      }
    }

    this.isSaving = true;
    this.formError = '';
    const raw = this.itemForm.getRawValue();

    const formData = new FormData();

    // Branch / ItemCode
    if (this.editingItemId === null) {
      this.selectedBranchIds.forEach(id => {
        formData.append('BranchIds', id.toString());
      });
    } else {
      formData.append('itemCode', this.editingItemCode!);
    }

    // Core fields
    formData.append('itemName', raw.itemName);
    formData.append('categoryId', raw.categoryId!.toString());
    formData.append('itemClass', raw.itemClass.toString());
    formData.append('purchaseRate', raw.purchaseRate.toString());
    formData.append('salesRate', raw.salesRate.toString());
    formData.append('mrp', raw.mrp.toString());
    formData.append('stock', raw.stock.toString());
    formData.append('tax', raw.tax.toString());

    // GST
    formData.append('salesInclusive', raw.salesInclusive.toString());
    formData.append('purchaseInclusive', raw.purchaseInclusive.toString());

    // Variant fields
    formData.append('variantType', raw.variantType.toString());
    formData.append('baseUnit', raw.baseUnit || '');
    formData.append('hasVariants', raw.hasVariants.toString());

    // Variants as JSON strings
    if (this.showVariants && this.variants.length > 0) {
      this.variants.forEach(v => {
        const variantData: VariantInputDto = {
          name: v.controls['name'].value,
          multiplier: v.controls['multiplier'].value,
          price: v.controls['price'].value,
          mrp: v.controls['mrp'].value,
          saleRate: v.controls['saleRate'].value,
          purchaseRate: v.controls['purchaseRate'].value,
          stock: v.controls['stock'].value,
          barcode: v.controls['barcode'].value || undefined,
          sortOrder: v.controls['sortOrder'].value
        };
        formData.append('Variants', JSON.stringify(variantData));
      });
    }

    // Additional details
    formData.append('hsnCode', raw.hsnCode || '');
    // Regional names: per-branch for create, single for edit
    if (this.isEditing) {
      if (raw.regionalName) {
        formData.append('RegionalNames', raw.regionalName);
      }
    } else {
      // Send one RegionalNames entry per BranchId (positional mapping)
      this.selectedBranchIds.forEach(id => {
        formData.append('RegionalNames', this.regionalNamesMap[id] || '');
      });
    }
    if (raw.manufacturerId) {
      formData.append('manufacturerId', raw.manufacturerId.toString());
    }
    formData.append('unit', raw.unit || '');
    formData.append('netWeight', raw.netWeight || '');
    formData.append('rack', raw.rack || '');

    // Status
    formData.append('isActive', raw.isActive.toString());
    formData.append('serialNumberAvailable', raw.serialNumberAvailable.toString());

    // Barcode & Image
    formData.append('barcode', raw.barcode || '');
    if (this.selectedFile) {
      formData.append('image', this.selectedFile);
    }

    const request$: Observable<unknown> = this.isEditing
      ? this.masterService.updateItem(this.editingItemId!, formData)
      : this.masterService.createItem(formData);

    request$
      .pipe(finalize(() => (this.isSaving = false)))
      .subscribe({
        next: () => {
          this.router.navigate(['/app/master/items'], {
            state: { successMessage: this.isEditing ? 'Item updated successfully.' : 'Item added successfully.' }
          });
        },
        error: (err: unknown) => {
          const errorMessage = this.formatItemError(
            err,
            this.isEditing ? 'Unable to update item.' : 'Unable to add item.'
          );
          this.toast.error(errorMessage);
        }
      });
  }

  private formatItemError(err: unknown, fallback: string): string {
    // Handle backend validation errors with user-friendly messages
    const raw = err as any;
    
    // Handle 409 Conflict (duplicate item/barcode)
    if (raw?.status === 409 || raw?.status === 400) {
      // Try to extract message from various response formats
      const errorBody = raw?.error;
      if (typeof errorBody === 'string') {
        return errorBody;
      }
      if (errorBody?.error) {
        return errorBody.error;
      }
      if (errorBody?.message) {
        return errorBody.message;
      }
      if (errorBody?.Message) {
        return errorBody.Message;
      }
      if (errorBody?.title) {
        return errorBody.title;
      }
      // For 409, provide a specific fallback
      if (raw?.status === 409) {
        return 'An item with this name already exists.';
      }
    }
    
    const errors = raw?.error?.errors;
    if (errors && typeof errors === 'object') {
      const fieldMessages: Record<string, string> = {
        NetWeight: 'Net Weight should contain numbers only.',
        SalesRate: 'Sales Rate should contain numbers only.',
        PurchaseRate: 'Purchase Rate should contain numbers only.',
        MRP: 'MRP should contain numbers only.',
        Stock: 'Stock should contain numbers only.',
        Tax: 'Tax should contain numbers only.',
        ItemName: 'Item Name is required and must be within 200 characters.',
        CategoryId: 'Please select a category.',
        Barcode: 'Barcode must be within 100 characters.',
        HSNCode: 'HSN Code must be within 20 characters.',
      };
      const firstKey = Object.keys(errors)[0];
      if (firstKey && fieldMessages[firstKey]) {
        return fieldMessages[firstKey];
      }
    }
    
    // Try to extract message from error body before falling back
    const errorBody = raw?.error;
    if (typeof errorBody === 'string' && !errorBody.startsWith('Http failure')) {
      return errorBody;
    }
    if (errorBody?.error) {
      return errorBody.error;
    }
    if (errorBody?.message) {
      return errorBody.message;
    }
    if (errorBody?.Message) {
      return errorBody.Message;
    }
    
    return getApiErrorMessage(err, fallback);
  }
}
