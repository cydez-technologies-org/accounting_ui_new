import { Component, OnInit } from '@angular/core';
import {
  ReceiptTemplateService,
  ReceiptTemplateDto,
  ReceiptSettingsDto,
  ReceiptDefaultSettings,
  UpdateReceiptSettingsDto,
} from '../../services/receipt-template.service';
import { forkJoin, switchMap } from 'rxjs';
import { ToastService } from '../../../shared/services/toast.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';

@Component({
  selector: 'app-receipt-templates',
  standalone: false,
  templateUrl: './receipt-templates.component.html',
  styleUrl: './receipt-templates.component.scss',
})
export class ReceiptTemplatesComponent implements OnInit {
  // ── Data ─────────────────────────────────────────────────────
  templates: ReceiptTemplateDto[] = [];
  currentSettings: ReceiptSettingsDto | null = null;

  // ── UI state ─────────────────────────────────────────────────
  selectedTemplateId: string = '';
  paperSizeFilter: 'all' | '58mm' | '80mm' = 'all';
  loading = true;
  saving = false;
  showPreview = false;

  // ── Editable copy of settings for the selected template ──────
  editableSettings!: ReceiptDefaultSettings;

  constructor(
    private receiptService: ReceiptTemplateService,
    private toast: ToastService
  ) {}

  ngOnInit(): void {
    this.loadData();
  }

  // ── Data loading ─────────────────────────────────────────────

  loadData(): void {
    this.loading = true;
    forkJoin({
      templates: this.receiptService.getTemplates(),
      settings: this.receiptService.getSettings(),
    }).subscribe({
      next: ({ templates, settings }) => {
        this.currentSettings = settings.data;
        this.templates = this.sortTemplates(templates.data);
        this.selectedTemplateId = this.currentSettings?.templateId ?? this.templates[0]?.id ?? '';
        this.initEditableSettings();
        this.loading = false;
      },
      error: (err) => {
        this.loading = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to load receipt templates.'));
      },
    });
  }

  /** Put the applied template at the top of the list */
  private sortTemplates(list: ReceiptTemplateDto[]): ReceiptTemplateDto[] {
    return [...list].sort((a, b) => {
      if (a.isApplied && !b.isApplied) return -1;
      if (!a.isApplied && b.isApplied) return 1;
      return 0;
    });
  }

  /** Deep-clone the selected template's settings into an editable copy */
  private initEditableSettings(): void {
    const tpl = this.selectedTemplate;
    if (tpl) {
      this.editableSettings = JSON.parse(JSON.stringify(tpl.defaultSettings));
    }
  }

  // ── Getters ──────────────────────────────────────────────────

  get filteredTemplates(): ReceiptTemplateDto[] {
    if (this.paperSizeFilter === 'all') return this.templates;
    return this.templates.filter((t) => t.paperSize === this.paperSizeFilter);
  }

  get selectedTemplate(): ReceiptTemplateDto | undefined {
    return this.templates.find((t) => t.id === this.selectedTemplateId);
  }

  get isCurrentApplied(): boolean {
    return this.currentSettings?.templateId === this.selectedTemplateId;
  }

  // ── Actions ──────────────────────────────────────────────────

  selectTemplate(template: ReceiptTemplateDto): void {
    if (this.selectedTemplateId === template.id) return;
    this.selectedTemplateId = template.id;
    this.initEditableSettings();
  }

  setPaperSizeFilter(size: 'all' | '58mm' | '80mm'): void {
    this.paperSizeFilter = size;
  }

  togglePreview(): void {
    this.showPreview = !this.showPreview;
  }

  applyTemplate(): void {
    if (this.saving || !this.editableSettings) return;
    this.saving = true;

    const dto: UpdateReceiptSettingsDto = {
      templateId: this.selectedTemplateId,
      paperSize: this.selectedTemplate?.paperSize,
      defaultSettings: {
        showLogo: this.editableSettings.showLogo,
        showQrCode: this.editableSettings.showQrCode,
        showBarcode: this.editableSettings.showBarcode,
        showMrp: this.editableSettings.showMrp,
        showSavings: this.editableSettings.showSavings,
        showTaxBreakdown: this.editableSettings.showTaxBreakdown,
        showAmountInWords: this.editableSettings.showAmountInWords,
        showCashReceived: this.editableSettings.showCashReceived,
        showBalanceGiven: this.editableSettings.showBalanceGiven,
        header: { ...this.editableSettings.header },
        footer: { ...this.editableSettings.footer },
        itemColumns: { ...this.editableSettings.itemColumns },
      },
    };

    this.receiptService.updateSettings(dto).pipe(
      switchMap((res) => {
        this.currentSettings = res.data;
        return this.receiptService.getTemplates();
      })
    ).subscribe({
      next: (tplRes) => {
        this.templates = this.sortTemplates(tplRes.data);
        this.initEditableSettings();
        this.saving = false;
      },
      error: (err) => {
        this.saving = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to save template settings.'));
      },
    });
  }

  // ── Display-option helpers (for the toggle chips) ────────────

  get displayOptions(): { key: string; label: string; icon: string; value: boolean }[] {
    if (!this.editableSettings) return [];
    return [
      { key: 'showLogo', label: 'Logo', icon: 'image', value: this.editableSettings.showLogo },
      { key: 'showQrCode', label: 'QR Code', icon: 'qr_code_2', value: this.editableSettings.showQrCode },
      { key: 'showBarcode', label: 'Barcode', icon: 'barcode', value: this.editableSettings.showBarcode },
      { key: 'showSavings', label: 'Savings', icon: 'savings', value: this.editableSettings.showSavings },
      { key: 'showAmountInWords', label: 'Amount in Words', icon: 'text_fields', value: this.editableSettings.showAmountInWords },
      { key: 'showCashReceived', label: 'Cash Received', icon: 'payments', value: this.editableSettings.showCashReceived },
      { key: 'showBalanceGiven', label: 'Balance Given', icon: 'account_balance_wallet', value: this.editableSettings.showBalanceGiven },
      { key: 'showTaxBreakdown', label: 'Tax', icon: 'receipt_long', value: this.editableSettings.showTaxBreakdown },
    ];
  }

  get itemColumnOptions(): { key: string; label: string; icon: string; value: boolean }[] {
    if (!this.editableSettings) return [];
    return [
      { key: 'showHsn', label: 'HSN', icon: 'tag', value: this.editableSettings.itemColumns.showHsn },
      { key: 'showMrp', label: 'MRP', icon: 'sell', value: this.editableSettings.itemColumns.showMrp },
      { key: 'showRate', label: 'Rate', icon: 'currency_rupee', value: this.editableSettings.itemColumns.showRate },
      { key: 'showTotal', label: 'Total', icon: 'calculate', value: this.editableSettings.itemColumns.showTotal !== false },
    ];
  }

  toggleDisplayOption(key: string): void {
    (this.editableSettings as any)[key] = !(this.editableSettings as any)[key];
  }

  toggleItemColumn(key: string): void {
    (this.editableSettings.itemColumns as any)[key] = !(this.editableSettings.itemColumns as any)[key];
  }

  toggleReturnPolicy(): void {
    this.editableSettings.footer.showReturnPolicy = !this.editableSettings.footer.showReturnPolicy;
  }

  // ── Quick feature badges shown on collapsed template cards ───

  getTemplateBadges(template: ReceiptTemplateDto): { label: string; active: boolean }[] {
    const s = template.defaultSettings;
    return [
      { label: 'Logo', active: s.showLogo },
      { label: 'QR Code', active: s.showQrCode },
      { label: 'Barcode', active: s.showBarcode },
      { label: 'Tax', active: s.showTaxBreakdown },
    ];
  }
}
