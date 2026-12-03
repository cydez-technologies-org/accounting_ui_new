import { Component, OnInit, inject } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';

interface PrintItem {
  name: string;
  qty: number;
  note?: string;
}

@Component({
  selector: 'app-kot-print',
  standalone: false,
  templateUrl: './kot-print.component.html',
  styleUrls: ['./kot-print.component.scss']
})
export class KotPrintComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  kotNo = '';
  tableNo = '';
  tableName = '';
  date = '';
  items: PrintItem[] = [];
  note = '';

  ngOnInit(): void {
    const state = history.state as {
      kotNo?: string;
      tableNo?: string;
      tableName?: string;
      date?: string;
      items?: PrintItem[];
      note?: string;
    };

    if (!state?.kotNo) {
      this.router.navigate(['/app/kot/tables']);
      return;
    }

    this.kotNo = state.kotNo;
    this.tableNo = state.tableNo || '';
    this.tableName = state.tableName || this.tableNo;
    this.date = state.date || new Date().toLocaleDateString('en-GB');
    this.items = state.items || [];
    this.note = state.note || '';

    // Auto-trigger print after view renders
    setTimeout(() => window.print(), 300);
  }

  printAgain(): void {
    window.print();
  }

  goBack(): void {
    this.router.navigate(['/app/kot/tables']);
  }
}
