import { Component, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, FormArray, Validators } from '@angular/forms';
import { MasterService, LedgerDto } from '../../../master/services/master.service';
import { ReceiptVoucherService, CreateReceiptVoucherDto } from '../services/receipt-voucher.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';

interface BranchDto {
  id: number;
  branchName: string;
}

@Component({
  selector: 'app-receipt-voucher',
  standalone: false,
  templateUrl: './receipt-voucher.component.html',
  styleUrl: './receipt-voucher.component.scss'
})
export class ReceiptVoucherComponent implements OnInit {
  receiptForm!: FormGroup;
  branches: BranchDto[] = [];
  ledgers: LedgerDto[] = [];
  filteredLedgers: LedgerDto[] = [];
  accountGroups: string[] = ['all', 'vendor', 'customer'];
  selectedAccountGroup = 'all';
  selectedPaymentMethod = 'Cash';
  ledgerFilterType = 'all';
  saving = false;

  constructor(
    private fb: FormBuilder,
    private masterService: MasterService,
    private receiptVoucherService: ReceiptVoucherService,
    private toast: ToastService
  ) {}

  ngOnInit(): void {
    this.initForm();
    this.loadBranches();
  }

  private initForm(): void {
    this.receiptForm = this.fb.group({
      branchId: [null, Validators.required],
      voucherDate: [this.todayDate(), Validators.required],
      remarks: [''],
      entries: this.fb.array([this.createEntry()])
    });
  }

  get entries(): FormArray {
    return this.receiptForm.get('entries') as FormArray;
  }

  createEntry(): FormGroup {
    return this.fb.group({
      ledgerId: [null, Validators.required],
      narration: [''],
      amount: [0, [Validators.required, Validators.min(0.01)]]
    });
  }

  addEntry(): void {
    this.entries.push(this.createEntry());
  }

  removeEntry(index: number): void {
    if (this.entries.length > 1) {
      this.entries.removeAt(index);
    }
  }

  get totalAmount(): number {
    return this.entries.controls.reduce((sum, entry) => {
      return sum + (Number(entry.get('amount')?.value) || 0);
    }, 0);
  }

  selectPaymentMethod(method: string): void {
    this.selectedPaymentMethod = method;
  }

  onBranchChange(): void {
    this.loadFilteredLedgers();
  }

  filterByAccountGroup(group: string): void {
    this.selectedAccountGroup = group;
    this.ledgerFilterType = group;
    this.loadFilteredLedgers();
  }

  private loadBranches(): void {
    this.masterService.getBranches().subscribe({
      next: (data) => {
        this.branches = data.branches || (Array.isArray(data) ? data : [data]);
      },
      error: (err) => {
        console.error('Error loading branches', err);
        this.toast.error(getApiErrorMessage(err, 'Failed to load branches.'));
      }
    });
  }

  private loadFilteredLedgers(): void {
    const branchId = Number(this.receiptForm.get('branchId')?.value);
    if (!branchId) {
      this.ledgers = [];
      this.filteredLedgers = [];
      return;
    }

    this.masterService.filterLedgers(branchId, this.ledgerFilterType).subscribe({
      next: (ledgers) => {
        this.ledgers = ledgers;
        this.filteredLedgers = ledgers;
        // Reset entry ledger selections that are no longer valid
        const validIds = new Set(ledgers.map(l => l.id));
        this.entries.controls.forEach(entry => {
          if (entry.get('ledgerId')?.value && !validIds.has(entry.get('ledgerId')?.value)) {
            entry.get('ledgerId')?.setValue(null);
          }
        });
      },
      error: (err) => {
        console.error('Error loading ledgers', err);
        this.toast.error(getApiErrorMessage(err, 'Failed to load ledgers.'));
      }
    });
  }

  saveReceipt(): void {
    if (this.receiptForm.invalid || this.saving) return;
    this.saving = true;

    const formValue = this.receiptForm.value;
    const payload: CreateReceiptVoucherDto = {
      branchId: formValue.branchId,
      voucherDate: new Date(formValue.voucherDate).toISOString(),
      paymentMethod: this.selectedPaymentMethod,
      transactionType: 'Credit',
      remarks: formValue.remarks || undefined,
      entries: formValue.entries
    };

    this.receiptVoucherService.createReceiptVoucher(payload).subscribe({
      next: () => {
        this.toast.success('Receipt Voucher saved successfully!');
        this.resetForm();
        this.saving = false;
      },
      error: (err) => {
        console.error('Error saving receipt voucher', err);
        this.toast.error(getApiErrorMessage(err, 'Failed to save receipt voucher.'));
        this.saving = false;
      }
    });
  }

  private resetForm(): void {
    this.receiptForm.reset();
    this.receiptForm.patchValue({ voucherDate: this.todayDate() });
    this.entries.clear();
    this.entries.push(this.createEntry());
    this.selectedPaymentMethod = 'Cash';
    this.selectedAccountGroup = 'all';
    this.ledgerFilterType = 'all';
    this.ledgers = [];
    this.filteredLedgers = [];
  }

  private todayDate(): string {
    const d = new Date();
    return d.toISOString().substring(0, 10);
  }
}
