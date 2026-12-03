import { Component, OnInit } from '@angular/core';
import { ReportsService, DayEndReportResponse, CloseDayEndRequest } from '../../services/reports.service';
import { MasterService, LedgerDto } from '../../../master/services/master.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';

@Component({
  selector: 'app-day-end-report',
  standalone: false,
  templateUrl: './day-end-report.component.html',
  styleUrls: ['./day-end-report.component.scss']
})
export class DayEndReportComponent implements OnInit {
  selectedDate = '';
  selectedBranchId?: number;
  branches: any[] = [];
  
  isLoading = false;
  isClosing = false;
  error = '';
  
  reportData: DayEndReportResponse | null = null;

  // Close Day Form
  showCloseDayForm = false;
  formSubmitted = false;
  ledgers: LedgerDto[] = [];
  filteredLedgers: LedgerDto[] = [];
  ledgerSearchTerm = '';
  showLedgerDropdown = false;
  selectedLedger: LedgerDto | null = null;
  nextDayOpeningBalance: number | null = null;
  transferAmount = 0;
  closeDayNotes = '';

  constructor(
    private reportsService: ReportsService,
    private masterService: MasterService,
    private toast: ToastService
  ) { }

  ngOnInit(): void {
    const today = new Date();
    this.selectedDate = today.toISOString().split('T')[0];
    this.loadBranches();
  }

  loadBranches(): void {
    this.masterService.getBranches().subscribe({
      next: (response) => {
        this.branches = response.branches || response.branch || [];
        if (this.branches.length > 0) {
          this.selectedBranchId = this.branches[0].id;
          this.loadReport();
        }
      },
      error: (err) => console.error('Error loading branches:', err)
    });
  }

  loadReport(): void {
    if (!this.selectedDate) return;
    
    this.isLoading = true;
    this.error = '';
    
    this.reportsService.getDayEndReport(this.selectedDate, this.selectedBranchId).subscribe({
      next: (data) => {
        this.reportData = data;
        this.isLoading = false;
      },
      error: (err) => {
        this.error = getApiErrorMessage(err, 'Unable to load day end report.');
        this.toast.error(this.error);
        this.isLoading = false;
        console.error('Error loading day end report:', err);
      }
    });
  }

  onDateChange(): void {
    this.loadReport();
  }

  onBranchChange(): void {
    this.loadReport();
  }

  closeDayEnd(): void {
    if (!this.reportData?.canCloseDayEnd || !this.selectedBranchId) return;
    this.formSubmitted = true;
    if (!this.selectedLedger || this.nextDayOpeningBalance === null || this.nextDayOpeningBalance < 0) {
      return;
    }

    const confirmed = confirm('Are you sure you want to close the day? This action cannot be undone.');
    if (!confirmed) return;

    this.isClosing = true;
    this.error = '';
    
    const payload: CloseDayEndRequest = {
      closingDate: this.selectedDate,
      branchId: this.selectedBranchId,
      transferLedgerId: this.selectedLedger.id,
      nextDayOpeningBalance: this.nextDayOpeningBalance,
      notes: this.closeDayNotes
    };

    this.reportsService.closeDayEnd(payload).subscribe({
      next: () => {
        this.isClosing = false;
        this.showCloseDayForm = false;
        this.loadReport();
        this.toast.success('Day closed successfully!');
      },
      error: (err) => {
        this.isClosing = false;
        this.error = getApiErrorMessage(err, 'Unable to close day. Please try again.');
        this.toast.error(this.error);
        console.error('Error closing day:', err);
      }
    });
  }

  openCloseDayForm(): void {
    if (!this.reportData?.canCloseDayEnd || !this.selectedBranchId) return;

    this.selectedLedger = null;
    this.ledgerSearchTerm = '';
    this.nextDayOpeningBalance = null;
    this.closeDayNotes = '';
    this.formSubmitted = false;
    this.transferAmount = this.reportData.cashFlowSummary.netCashOnHand;
    this.showLedgerDropdown = false;

    this.masterService.getLedgers().subscribe({
      next: (ledgers) => {
        this.ledgers = ledgers;
        this.filteredLedgers = ledgers;
        this.showCloseDayForm = true;
      },
      error: (err) => {
        this.toast.error('Unable to load ledgers.');
        console.error('Error loading ledgers:', err);
      }
    });
  }

  cancelCloseDayForm(): void {
    this.showCloseDayForm = false;
  }

  onLedgerSearch(): void {
    const term = this.ledgerSearchTerm.toLowerCase().trim();
    this.filteredLedgers = term
      ? this.ledgers.filter(l => l.title.toLowerCase().includes(term))
      : this.ledgers;
    this.showLedgerDropdown = true;
  }

  selectLedger(ledger: LedgerDto): void {
    this.selectedLedger = ledger;
    this.ledgerSearchTerm = ledger.title;
    this.showLedgerDropdown = false;
  }

  onLedgerInputFocus(): void {
    this.filteredLedgers = this.ledgerSearchTerm
      ? this.ledgers.filter(l => l.title.toLowerCase().includes(this.ledgerSearchTerm.toLowerCase().trim()))
      : this.ledgers;
    this.showLedgerDropdown = true;
  }

  onLedgerInputBlur(): void {
    // Delay to allow click on dropdown item
    setTimeout(() => { this.showLedgerDropdown = false; }, 200);
  }

  onOpeningBalanceChange(): void {
    if (!this.reportData) return;
    const netCash = this.reportData.cashFlowSummary.netCashOnHand;
    const balance = this.nextDayOpeningBalance ?? 0;
    this.transferAmount = netCash >= 0 ? netCash - balance : 0;
  }

  formatCurrency(value: number): string {
    return new Intl.NumberFormat('en-IN', {
      style: 'currency',
      currency: 'INR',
      minimumFractionDigits: 2
    }).format(value);
  }

  formatDate(dateString: string): string {
    const date = new Date(dateString);
    return date.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' });
  }

  formatTime(time: string): string {
    const [hourStr, minute] = time.split(':');
    let hour = parseInt(hourStr, 10);
    const ampm = hour >= 12 ? 'PM' : 'AM';
    hour = hour % 12 || 12;
    return `${hour.toString().padStart(2, '0')}:${minute} ${ampm}`;
  }
}
