import { Component, OnInit, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { PrinterApiService, PrinterDto, CreatePrinterDto, UpdatePrinterDto } from '../../services/printer-api.service';
import { LocalPrintService, LocalPrinter } from '../../services/local-print.service';
import { CompanySettingsService, BranchDto } from '../../services/company-settings.service';
import { API_BASE_URL } from '../../../shared/constants/api.constants';

interface CategoryOption {
  id: number;
  categoryName: string;
}

@Component({
  selector: 'app-printer-configuration',
  standalone: false,
  templateUrl: './printer-configuration.component.html',
  styleUrl: './printer-configuration.component.scss'
})
export class PrinterConfigurationComponent implements OnInit {

  private readonly http = inject(HttpClient);
  private readonly printerApi = inject(PrinterApiService);
  private readonly localPrint = inject(LocalPrintService);
  private readonly companyService = inject(CompanySettingsService);

  // ── State ──
  branches: BranchDto[] = [];
  selectedBranchId: number | null = null;

  printers: PrinterDto[] = [];
  installedPrinters: LocalPrinter[] = [];

  serviceOnline = false;
  loading = false;
  saving = false;

  errorMessage = '';
  successMessage = '';

  // ── Form state ──
  showForm = false;
  editingPrinter: PrinterDto | null = null;

  form: CreatePrinterDto = this.getEmptyForm();

  paperSizeOptions = ['mm58', 'mm80'];
  connectionTypeOptions = ['usb', 'network', 'bluetooth'];
  printerTypeOptions: { label: string; value: 'isDefault' | 'isKot' | 'isPrintAll' | 'isCash' }[] = [
    { label: 'Default', value: 'isDefault' },
    { label: 'KOT Printer', value: 'isKot' },
    { label: 'Print All', value: 'isPrintAll' },
    { label: 'Cash', value: 'isCash' }
  ];

  // ── Categories ──
  categories: CategoryOption[] = [];

  // ── Local service config ──
  serviceUrl = '';

  ngOnInit(): void {
    this.serviceUrl = this.localPrint.getServiceUrl();
    this.loadBranches();
    this.checkService();
  }

  // ── Service health ──

  checkService(): void {
    this.localPrint.checkHealth().subscribe(online => {
      this.serviceOnline = online;
      if (online) this.loadInstalledPrinters();
    });
  }

  saveServiceUrl(): void {
    this.localPrint.setServiceUrl(this.serviceUrl);
    this.checkService();
    this.successMessage = 'Service URL updated.';
  }

  loadInstalledPrinters(): void {
    this.localPrint.getInstalledPrinters().subscribe(printers => {
      this.installedPrinters = printers;
    });
  }

  // ── Branch & printer list ──

  loadBranches(): void {
    this.companyService.getBranches().subscribe({
      next: (branches) => {
        this.branches = branches;
        if (branches.length > 0) {
          this.selectedBranchId = branches[0].id;
          this.loadPrinters();
          this.loadCategories();
        }
      },
      error: () => this.errorMessage = 'Failed to load branches.'
    });
  }

  onBranchChange(): void {
    this.loadPrinters();
    this.loadCategories();
  }

  loadPrinters(): void {
    if (!this.selectedBranchId) return;
    this.loading = true;
    this.printerApi.getByBranch(this.selectedBranchId).subscribe({
      next: (printers) => {
        this.printers = printers;
        this.loading = false;
      },
      error: () => {
        this.errorMessage = 'Failed to load printers.';
        this.loading = false;
      }
    });
  }

  loadCategories(): void {
    if (!this.selectedBranchId) return;
    const params = new HttpParams().set('branchId', this.selectedBranchId);
    this.http.get<CategoryOption[]>(`${API_BASE_URL}/Pos/categories`, { params }).subscribe({
      next: (cats) => this.categories = cats,
      error: () => this.categories = []
    });
  }

  toggleCategory(catId: number): void {
    const idx = this.form.categoryIds.indexOf(catId);
    if (idx >= 0) {
      this.form.categoryIds.splice(idx, 1);
    } else {
      this.form.categoryIds.push(catId);
    }
  }

  isCategorySelected(catId: number): boolean {
    return this.form.categoryIds.includes(catId);
  }

  // ── CRUD ──

  openAddForm(): void {
    this.clearMessages();
    this.editingPrinter = null;
    this.form = this.getEmptyForm();
    this.form.branchId = this.selectedBranchId ?? 0;
    this.showForm = true;
  }

  openEditForm(printer: PrinterDto): void {
    this.clearMessages();
    this.editingPrinter = printer;
    this.form = {
      name: printer.name,
      address: printer.address,
      connectionType: printer.connectionType,
      paperSize: printer.paperSize,
      autoCut: printer.autoCut,
      printDensity: printer.printDensity,
      branchId: printer.branchId,
      isDefault: printer.isDefault,
      isKot: printer.isKot,
      isPrintAll: printer.isPrintAll,
      isCash: printer.isCash,
      categoryIds: printer.assignedCategories.map(c => c.categoryId)
    };
    this.showForm = true;
  }

  cancelForm(): void {
    this.showForm = false;
    this.editingPrinter = null;
  }

  savePrinter(): void {
    this.clearMessages();
    this.saving = true;

    if (this.editingPrinter) {
      const updateDto: UpdatePrinterDto = { ...this.form };
      this.printerApi.update(this.editingPrinter.id, updateDto).subscribe({
        next: () => {
          this.successMessage = 'Printer updated successfully.';
          this.saving = false;
          this.showForm = false;
          this.editingPrinter = null;
          this.loadPrinters();
        },
        error: (err) => {
          this.errorMessage = err?.error?.message || err?.error || 'Failed to update printer.';
          this.saving = false;
        }
      });
    } else {
      this.printerApi.save(this.form).subscribe({
        next: () => {
          this.successMessage = 'Printer added successfully.';
          this.saving = false;
          this.showForm = false;
          this.loadPrinters();
        },
        error: (err) => {
          this.errorMessage = err?.error?.message || err?.error || 'Failed to add printer.';
          this.saving = false;
        }
      });
    }
  }

  deletePrinter(printer: PrinterDto): void {
    if (!confirm(`Delete printer "${printer.name}"?`)) return;
    this.clearMessages();
    this.printerApi.delete(printer.id).subscribe({
      next: () => {
        this.successMessage = `Printer "${printer.name}" deleted.`;
        this.loadPrinters();
      },
      error: () => this.errorMessage = 'Failed to delete printer.'
    });
  }

  // ── Printer type toggle logic ──
  // Default, KOT, Print All are mutually exclusive.
  // Cash can be combined with any of them.
  onToggleType(field: 'isDefault' | 'isKot' | 'isPrintAll' | 'isCash', value: boolean): void {
    if (field === 'isCash') {
      this.form.isCash = value;
      return;
    }
    // Turning on one of Default/KOT/PrintAll turns off the other two
    if (value) {
      this.form.isDefault = field === 'isDefault';
      this.form.isKot = field === 'isKot';
      this.form.isPrintAll = field === 'isPrintAll';
    } else {
      this.form[field] = false;
    }
    // Clear categories if KOT is off
    if (!this.form.isKot) {
      this.form.categoryIds = [];
    }
  }

  // ── Density slider ──
  onDensityChange(event: Event): void {
    const target = event.target as HTMLInputElement;
    this.form.printDensity = Number.parseInt(target.value, 10);
  }

  // ── Test print via local service ──
  testPrint(printer: PrinterDto): void {
    this.clearMessages();
    if (!this.serviceOnline) {
      this.errorMessage = 'Local Print Service is not running. Test print unavailable.';
      return;
    }

    const base64 = this.localPrint.buildTestPrintBase64({
      paperSize: printer.paperSize,
      autoCut: printer.autoCut,
      printDensity: printer.printDensity
    });

    this.localPrint.printRaw(base64, printer.address).subscribe(result => {
      if (result.success) {
        this.successMessage = `Test print sent to "${printer.name}".`;
      } else {
        this.errorMessage = result.error || 'Test print failed.';
      }
    });
  }

  // ── Helpers ──

  getPrinterTypeBadge(printer: PrinterDto): string {
    const types: string[] = [];
    if (printer.isDefault) types.push('Default');
    if (printer.isKot) types.push('KOT');
    if (printer.isPrintAll) types.push('Print All');
    if (printer.isCash) types.push('Cash');
    return types.join(' · ');
  }

  private getEmptyForm(): CreatePrinterDto {
    return {
      name: '',
      address: '',
      connectionType: 'usb',
      paperSize: 'mm80',
      autoCut: true,
      printDensity: 5,
      branchId: 0,
      isDefault: true,
      isKot: false,
      isPrintAll: false,
      isCash: false,
      categoryIds: []
    };
  }

  private clearMessages(): void {
    this.errorMessage = '';
    this.successMessage = '';
  }
}
