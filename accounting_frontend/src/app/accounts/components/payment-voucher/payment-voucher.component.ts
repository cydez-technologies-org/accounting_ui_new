import { Component, OnDestroy, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { Subject, takeUntil } from 'rxjs';

import { MasterService, LedgerDto } from '../../../master/services/master.service';
import {
  PaymentVoucherService,
  CreatePaymentVoucherDto,
  CreatePaymentVoucherEntryDto
} from '../services/payment-voucher.service';
import { ToastService } from '../../../shared/services/toast.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';

interface BranchDto {
  id: number;
  branchName: string;
}

interface PaymentEntry {
  id: number;
  ledgerId: number | null;
  narration: string;
  amount: number;
}

@Component({
  selector: 'app-payment-voucher',
  standalone: false,
  templateUrl: './payment-voucher.component.html',
  styleUrl: './payment-voucher.component.scss'
})
export class PaymentVoucherComponent implements OnInit, OnDestroy {
  voucherForm!: FormGroup;
  branches: BranchDto[] = [];
  ledgers: LedgerDto[] = [];
  entries: PaymentEntry[] = [];
  paymentMethod = 'Cash';
  ledgerFilterType = 'all';
  isSaving = false;

  private nextEntryId = 1;
  private readonly destroy$ = new Subject<void>();

  constructor(
    private readonly fb: FormBuilder,
    private readonly masterService: MasterService,
    private readonly paymentVoucherService: PaymentVoucherService,
    private readonly toast: ToastService
  ) {}

  ngOnInit(): void {
    this.initForm();
    this.loadLookups();
    this.addEntry(); // start with one entry
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private initForm(): void {
    this.voucherForm = this.fb.group({
      branchId: [null, Validators.required],
      voucherDate: [this.getTodayDateString(), Validators.required],
      remarks: ['']
    });
  }

  private getTodayDateString(): string {
    const now = new Date();
    return now.toISOString().split('T')[0];
  }

  private loadLookups(): void {
    this.masterService
      .getBranches()
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (response) => {
          this.branches = response.branches || response.branch || [];
        },
        error: (err) => {
          this.toast.error(getApiErrorMessage(err, 'Failed to load branches.'));
        }
      });
  }

  selectPaymentMethod(method: string): void {
    this.paymentMethod = method;
  }

  onBranchChange(): void {
    this.loadFilteredLedgers();
  }

  onLedgerFilterChange(): void {
    this.loadFilteredLedgers();
  }

  private loadFilteredLedgers(): void {
    const branchId = Number(this.voucherForm.get('branchId')?.value);
    if (!branchId) {
      this.ledgers = [];
      return;
    }

    this.masterService
      .filterLedgers(branchId, this.ledgerFilterType)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (ledgers) => {
          this.ledgers = ledgers;
          // Reset entry ledger selections that are no longer valid
          const validIds = new Set(ledgers.map(l => l.id));
          this.entries.forEach(e => {
            if (e.ledgerId && !validIds.has(e.ledgerId)) {
              e.ledgerId = null;
            }
          });
        },
        error: (err) => {
          this.toast.error(getApiErrorMessage(err, 'Failed to load ledgers.'));
        }
      });
  }

  addEntry(): void {
    this.entries.push({
      id: this.nextEntryId++,
      ledgerId: null,
      narration: '',
      amount: 0
    });
  }

  removeEntry(entryId: number): void {
    if (this.entries.length > 1) {
      this.entries = this.entries.filter(e => e.id !== entryId);
    }
  }

  get totalAmount(): number {
    return this.entries.reduce((sum, e) => sum + (e.amount || 0), 0);
  }

  savePayment(): void {
    if (this.voucherForm.invalid) {
      this.voucherForm.markAllAsTouched();
      return;
    }

    const validEntries = this.entries.filter(e => e.ledgerId && e.amount > 0);
    if (validEntries.length === 0) {
      return;
    }

    const formVal = this.voucherForm.value;
    const entryDtos: CreatePaymentVoucherEntryDto[] = validEntries.map(e => ({
      ledgerId: e.ledgerId!,
      narration: e.narration || null,
      amount: e.amount
    }));

    const payload: CreatePaymentVoucherDto = {
      branchId: Number(formVal.branchId),
      voucherDate: formVal.voucherDate,
      paymentMethod: this.paymentMethod,
      transactionType: 'Debit',
      remarks: formVal.remarks || null,
      entries: entryDtos
    };

    this.isSaving = true;
    this.paymentVoucherService
      .create(payload)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: () => {
          this.isSaving = false;
          this.toast.success('Payment voucher saved successfully');
          this.resetForm();
        },
        error: (err: unknown) => {
          this.isSaving = false;
          this.toast.error(getApiErrorMessage(err, 'Unable to save payment voucher.'));
        }
      });
  }

  private resetForm(): void {
    this.voucherForm.reset({
      branchId: null,
      voucherDate: this.getTodayDateString(),
      remarks: ''
    });
    this.paymentMethod = 'Cash';
    this.ledgerFilterType = 'all';
    this.ledgers = [];
    this.entries = [];
    this.nextEntryId = 1;
    this.addEntry();
  }
}
