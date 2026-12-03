import { Component, OnInit, OnDestroy, HostListener, ElementRef, ViewChild } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import {
  GeneralSettingsService,
  GeneralSettingsDto,
  CreateUpdateGeneralSettingsDto
} from '../../services/general-settings.service';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import { ToastService } from '../../../shared/services/toast.service';
import { ModuleService } from '../../../shared/services/module.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';

interface OrderType {
  id: number;
  name: string;
  isActive: boolean;
  sortOrder: number;
}

@Component({
  selector: 'app-general-settings',
  standalone: false,
  templateUrl: './general-settings.component.html',
  styleUrl: './general-settings.component.scss'
})
export class GeneralSettingsComponent implements OnInit, OnDestroy {
  private destroy$ = new Subject<void>();

  branches: GeneralSettingsDto[] = [];
  loading = false;
  saving = false;
  selectedBranchIndex = 0;

  // ── Time Picker ──
  hours: number = 12;
  minutes: number = 0;
  period: 'AM' | 'PM' = 'AM';
  hourOptions: number[] = Array.from({ length: 12 }, (_, i) => i + 1);
  minuteOptions: number[] = Array.from({ length: 60 }, (_, i) => i);
  timePickerOpen = false;

  @ViewChild('timePickerRef') timePickerRef!: ElementRef;

  // ── Order Types ──
  orderTypes: OrderType[] = [];
  orderTypesLoading = false;
  newOrderTypeName = '';
  addingOrderType = false;
  showAddOrderType = false;

  constructor(
    private service: GeneralSettingsService,
    private http: HttpClient,
    private toast: ToastService,
    private moduleService: ModuleService
  ) {}

  get isKotModule(): boolean {
    return this.moduleService.isKotModule();
  }

  ngOnInit(): void {
    this.loadSettings();
    if (this.isKotModule) {
      this.loadOrderTypes();
    }
  }

  private onSettingsLoaded(): void {
    this.syncTimePickerFromBranch();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadSettings(): void {
    this.loading = true;
    this.service.getAll().pipe(takeUntil(this.destroy$)).subscribe({
      next: (data) => {
        this.branches = data;
        this.loading = false;
        this.onSettingsLoaded();
      },
      error: (err) => {
        this.loading = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to load settings.'));
      }
    });
  }

  get selectedBranch(): GeneralSettingsDto | null {
    return this.branches[this.selectedBranchIndex] ?? null;
  }

  selectBranch(index: number): void {
    this.selectedBranchIndex = index;
    this.syncTimePickerFromBranch();
  }

  toggleSetting(field: keyof GeneralSettingsDto): void {
    const branch = this.selectedBranch;
    if (!branch) return;
    (branch as any)[field] = !(branch as any)[field];
  }

  toggleCashSettings(): void {
    const branch = this.selectedBranch;
    if (!branch) return;
    const newValue = !branch.showCashReceived;
    branch.showCashReceived = newValue;
    branch.showCashBalance = newValue;
  }

  /** Sync the time picker fields from the selected branch's 24h shopOpeningTime */
  private syncTimePickerFromBranch(): void {
    const branch = this.selectedBranch;
    if (!branch || !branch.shopOpeningTime) {
      this.hours = 12;
      this.minutes = 0;
      this.period = 'AM';
      return;
    }
    const parts = branch.shopOpeningTime.split(':');
    let h = parseInt(parts[0], 10);
    const m = parseInt(parts[1], 10);
    this.period = h >= 12 ? 'PM' : 'AM';
    if (h === 0) {
      this.hours = 12;
    } else if (h > 12) {
      this.hours = h - 12;
    } else {
      this.hours = h;
    }
    this.minutes = isNaN(m) ? 0 : m;
  }

  /** Convert 12h picker fields to 24h string and store on the branch */
  onTimePicked(): void {
    const branch = this.selectedBranch;
    if (!branch) return;
    let h = this.hours;
    if (this.period === 'AM' && h === 12) {
      h = 0;
    } else if (this.period === 'PM' && h !== 12) {
      h = h + 12;
    }
    const hh = h.toString().padStart(2, '0');
    const mm = this.minutes.toString().padStart(2, '0');
    branch.shopOpeningTime = `${hh}:${mm}`;
  }

  /** Format a number with leading zero for display */
  padZero(n: number): string {
    return n.toString().padStart(2, '0');
  }

  get formattedTime(): string {
    return `${this.padZero(this.hours)}:${this.padZero(this.minutes)} ${this.period}`;
  }

  toggleTimePicker(): void {
    this.timePickerOpen = !this.timePickerOpen;
    if (this.timePickerOpen) {
      setTimeout(() => this.scrollToSelected(), 0);
    }
  }

  selectHour(h: number): void {
    this.hours = h;
    this.onTimePicked();
  }

  selectMinute(m: number): void {
    this.minutes = m;
    this.onTimePicked();
  }

  selectPeriod(p: 'AM' | 'PM'): void {
    this.period = p;
    this.onTimePicked();
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (this.timePickerOpen && this.timePickerRef && !this.timePickerRef.nativeElement.contains(event.target)) {
      this.timePickerOpen = false;
    }
  }

  private scrollToSelected(): void {
    const panel = this.timePickerRef?.nativeElement?.querySelector('.tp-dropdown');
    if (!panel) return;
    panel.querySelectorAll('.tp-column').forEach((col: Element) => {
      const active = col.querySelector('.tp-option.active') as HTMLElement;
      if (active) {
        col.scrollTop = active.offsetTop - col.clientHeight / 2 + active.clientHeight / 2;
      }
    });
  }

  // ── Order Type Methods ──

  loadOrderTypes(): void {
    this.orderTypesLoading = true;
    this.http.get<OrderType[]>(`${API_BASE_URL}/OrderType`).pipe(takeUntil(this.destroy$)).subscribe({
      next: (data) => {
        this.orderTypes = data.sort((a, b) => a.sortOrder - b.sortOrder);
        this.orderTypesLoading = false;
      },
      error: (err) => {
        this.orderTypesLoading = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to load order types.'));
      }
    });
  }

  toggleOrderType(ot: OrderType): void {
    const updated = { name: ot.name, isActive: !ot.isActive, sortOrder: ot.sortOrder };
    this.http.put(`${API_BASE_URL}/OrderType/${ot.id}`, updated).pipe(takeUntil(this.destroy$)).subscribe({
      next: () => {
        ot.isActive = !ot.isActive;
        this.toast.success(`${ot.name} ${ot.isActive ? 'enabled' : 'disabled'}.`);
      },
      error: (err) => {
        this.toast.error(getApiErrorMessage(err, `Failed to update ${ot.name}.`));
      }
    });
  }

  addOrderType(): void {
    const name = this.newOrderTypeName.trim();
    if (!name || this.addingOrderType) return;
    this.addingOrderType = true;

    const maxSort = this.orderTypes.reduce((max, ot) => Math.max(max, ot.sortOrder), 0);
    const payload = { name, isActive: true, sortOrder: maxSort + 1 };

    this.http.post<OrderType>(`${API_BASE_URL}/OrderType`, payload).pipe(takeUntil(this.destroy$)).subscribe({
      next: (created) => {
        this.orderTypes.push(created);
        this.newOrderTypeName = '';
        this.showAddOrderType = false;
        this.addingOrderType = false;
        this.toast.success(`Order type "${name}" added.`);
      },
      error: (err) => {
        this.addingOrderType = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to add order type.'));
      }
    });
  }

  deleteOrderType(ot: OrderType): void {
    if (!confirm(`Are you sure you want to delete "${ot.name}"?`)) return;
    this.http.delete(`${API_BASE_URL}/OrderType/${ot.id}`).pipe(takeUntil(this.destroy$)).subscribe({
      next: () => {
        this.orderTypes = this.orderTypes.filter(o => o.id !== ot.id);
        this.toast.success(`"${ot.name}" deleted.`);
      },
      error: (err) => {
        this.toast.error(getApiErrorMessage(err, `Failed to delete "${ot.name}".`));
      }
    });
  }

  saveSettings(): void {
    if (this.saving) return;
    this.saving = true;

    const payload: CreateUpdateGeneralSettingsDto[] = this.branches.map(b => ({
      branchId: b.branchId,
      switchToRegionalLanguage: b.switchToRegionalLanguage,
      negativeStockEntry: b.negativeStockEntry,
      showCashReceived: b.showCashReceived,
      showCashBalance: b.showCashBalance,
      receiptPreview: b.receiptPreview,
      printPreviewScreen: b.printPreviewScreen,
      showVariantType: b.showVariantType,
      enableTakeawayUpdate: b.enableTakeawayUpdate,
      shopOpeningTime: b.shopOpeningTime
    }));

    this.service.save(payload).pipe(takeUntil(this.destroy$)).subscribe({
      next: (data) => {
        this.branches = data;
        this.saving = false;
        this.toast.success('Settings saved successfully!');
      },
      error: (err) => {
        this.saving = false;
        this.toast.error(getApiErrorMessage(err, 'Failed to save settings.'));
      }
    });
  }
}
