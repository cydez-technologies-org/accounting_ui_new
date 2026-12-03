import { Component, TemplateRef, ViewChild, OnInit, NgZone } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Router } from '@angular/router';
import { ColDef } from 'ag-grid-community';
import { MasterService, CustomerDto } from '../../../master/services/master.service';
import { PosService, PosItem } from '../../../services/pos.service';
import { SalesReturnsService } from './sales-returns.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error.util';
import { ToastService } from '../../../shared/services/toast.service';

@Component({
  selector: 'app-sales-return',
  standalone: false,
  templateUrl: './sales-return.component.html',
  styleUrl: './sales-return.component.scss'
})
export class SalesReturnComponent implements OnInit {
    itemsList: PosItem[] = [];

    processReturn() {
      // Validation
      if (this.rowData.length === 0) {
        alert('Please add at least one item to return.');
        return;
      }
      if (!this.originalInvoice) {
        alert('Please enter an invoice number.');
        return;
      }
      if (!this.refundMethod) {
        alert('Please select a refund method.');
        return;
      }
      // Check all items have a reason selected
      const missingReason = this.rowData.some(item => !item.reason || item.reason === '');
      if (missingReason) {
        alert('Please select a reason for all return items.');
        return;
      }

      // Map refund method string to number
      const refundMethodMap: { [key: string]: number } = {
        'Cash Refund': 1,
        'Bank Transfer': 2,
        'Credit Note': 3
      };

      // Build request body
      const salesReturnRequest = {
        returnDate: new Date().toISOString(),
        billNo: this.originalInvoice,
        refundMethod: refundMethodMap[this.refundMethod] || 1,
        remarks: this.remarks || '',
        items: this.rowData.map(item => ({
          itemId: item.itemId,  // Use stored itemId from invoice
          quantity: item.qty,
          rate: item.rate,
          tax: 0,
          reason: item.reason || '',
          remarks: ''
        }))
      };

      this.salesReturnsService.addSalesReturn(salesReturnRequest).subscribe({
        next: (response) => {
          console.log('Sales return processed:', response);
          alert('Sales return processed successfully!');
          // Navigate back to the sales returns list
          this.router.navigate(['/app/sales/sales-return']);
        },
        error: (error) => {
          console.error('Error processing sales return:', error);
          this.toast.error(getApiErrorMessage(error, 'Failed to process sales return. Please try again.'));
        }
      });
    }
  addEmptyRow() {
    const newItem = {
      id: this.rowData.length + 1,
      item: '',
      qty: 0,
      rate: 0,
      reason: '',
      amount: 0
    };
    this.rowData = [...this.rowData, newItem];
  }
          // Delete item by index
          deleteItemByIndex(index: number): void {
            this.rowData = this.rowData.filter((_, i) => i !== index);
            // Re-index the id field after deletion
            this.rowData = this.rowData.map((item, idx) => ({ ...item, id: idx + 1 }));
          }

          onCellClicked(event: any): void {
            // Check if the clicked cell is the delete icon column
            if (event.colDef && event.colDef.headerName === '' && event.event?.target?.classList.contains('bi-trash')) {
              this.deleteItemByIndex(event.rowIndex);
            }
          }
        customers: CustomerDto[] = [];
      // Filter form fields
      selectedCustomer: string = '';
      originalInvoice: string = '';
      returnDate: string = '';
      refundMethod: string = '';
      remarks: string = '';

      // Inject SalesReturnsService (to be used for API call)

  constructor(
    public dialog: MatDialog,
    private masterService: MasterService,
    private posService: PosService,
    private salesReturnsService: SalesReturnsService,
    private ngZone: NgZone,
    private router: Router,
    private toast: ToastService
  ) {}

  ngOnInit(): void {
    this.masterService.getCustomers().subscribe(customers => {
      this.customers = customers;
    });
    // Load all items for mapping names to IDs
    this.posService.getItems().subscribe(items => {
      this.itemsList = items;
    });
  }

      applyFilter() {
        // Fetch sale by invoice number and populate return table
        if (!this.originalInvoice) {
          alert('Please enter an invoice number.');
          return;
        }
        this.salesReturnsService.getitembyinvoice(this.originalInvoice).subscribe({
          next: (sale) => {
            this.selectedCustomer = sale.customerId ? sale.customerId.toString() : '';
            this.rowData = sale.items.map((item: any, idx: number) => ({
              id: idx + 1,
              itemId: item.itemId,  // Store actual itemId from API
              item: item.itemName,
              qty: item.quantity,
              originalQty: item.quantity,  // Track max returnable quantity
              rate: item.rate,
              reason: '',
              amount: item.quantity * item.rate
            }));
          },
          error: (err) => {
            this.toast.error(getApiErrorMessage(err, 'Could not find sale for this invoice number.'));
            this.rowData = [];
          }
        });
      }
    addReturnItem() {
      if (!this.popupItem || !this.popupQty || !this.popupRate || !this.popupReason || !this.popupAmount) {
        // Optionally show validation error
        return;
      }
      const newItem = {
        id: this.rowData.length + 1,
        item: this.popupItem,
        qty: this.popupQty,
        rate: this.popupRate,
        reason: this.popupReason,
        amount: this.popupAmount
      };
      this.rowData = [...this.rowData, newItem];
      this.closeDialog();
    }
   @ViewChild('addReturnItemsDialog') addReturnItemsDialog!: TemplateRef<any>;
  // Form fields for popup
  popupItem: string = '';
  popupQty: number | null = null;
  popupRate: number | null = null;
  popupReason: string = '';
  popupAmount: number | null = null;

  defaultColDef: ColDef = {
    sortable: false,
    resizable: false,
    cellStyle: {
      display: "flex",
      alignItems: "center",
      fontSize: "14px"
    }
  };

  rowData: any[] = [];

  refundReasons = [
    'Damaged',
    'Expired',
    'Wrong Item Sent',
    'Wrong item delivered',
    'Bad taste',
    'Quantity missing',
    'Late delivery',
    'Customer Return',
    'Other'
  ];

  get totalRefund() {
    return this.rowData.reduce((t, r) => t + (r.amount || 0), 0);
  }

  // Check if process return button should be enabled
  get canProcessReturn(): boolean {
    if (this.rowData.length === 0) return false;
    if (!this.refundMethod) return false;
    // Check all items have a valid reason selected
    return this.rowData.every(item => item.reason && item.reason !== '');
  }

  columnDefs: ColDef[] = [
    {
      headerName: "#",
      field: "id",
      width: 70,
      cellStyle: { justifyContent: "center" }
    },
    {
      headerName: "ITEM",
      field: "item",
      flex: 2,
      cellRenderer: (params: any) => {
        return `<span style="font-weight:500;">${params.value || ''}</span>`;
      }
    },
    {
      headerName: "QTY",
      field: "qty",
      width: 120,
      cellRenderer: (params: any) => {
        const input = document.createElement('input');
        input.type = 'number';
        input.value = params.value;
        input.min = '0';
        const maxQty = params.data.originalQty || 0;
        input.max = maxQty.toString();
        input.title = `Max returnable: ${maxQty}`;
        input.style.width = '60px';
        input.style.height = '38px';
        input.style.borderRadius = '8px';
        input.style.border = '1px solid #ddd';
        input.style.textAlign = 'center';
        input.style.background = '#fff';
        input.addEventListener('change', (event: any) => {
          let newQty = Number(event.target.value);
          if (newQty < 0) newQty = 0;
          if (newQty > maxQty) {
            this.ngZone.run(() => {
              this.toast.error(`Quantity cannot exceed the original sold quantity (${maxQty}).`);
            });
            newQty = maxQty;
          }
          input.value = newQty.toString();
          params.node.setDataValue('qty', newQty);
          // Recalculate amount
          const rate = params.data.rate || 0;
          const newAmount = newQty * rate;
          params.node.setDataValue('amount', newAmount);
          // Update rowData inside ngZone to trigger change detection
          this.ngZone.run(() => {
            const rowIndex = params.node.rowIndex;
            this.rowData[rowIndex].qty = newQty;
            this.rowData[rowIndex].amount = newAmount;
            this.rowData = [...this.rowData];
          });
        });
        return input;
      }
    },
    {
      headerName: "RATE",
      field: "rate",
      width: 140,
      cellRenderer: (params: any) => {
        return `<span style="font-weight:500;">₹${params.value || 0}</span>`;
      }
    },
    {
      headerName: "REASON",
      field: "reason",
      flex: 2,
      cellRenderer: (params: any) => {
        // Render a dropdown and update the rowData on change
        const select = document.createElement('select');
        select.style.width = '100%';
        select.style.height = '38px';
        select.style.borderRadius = '8px';
        select.style.border = '1px solid #ddd';
        select.style.padding = '0 8px';
        select.style.background = '#fff';
        
        // Add default option
        const defaultOption = document.createElement('option');
        defaultOption.value = '';
        defaultOption.text = 'Select reason for return';
        defaultOption.disabled = true;
        if (!params.value || params.value === '') defaultOption.selected = true;
        select.appendChild(defaultOption);
        
        this.refundReasons.forEach((r: string) => {
          const option = document.createElement('option');
          option.value = r;
          option.text = r;
          if (r === params.value) option.selected = true;
          select.appendChild(option);
        });
        select.addEventListener('change', (event: any) => {
          params.node.setDataValue('reason', event.target.value);
          // Update rowData inside ngZone to trigger change detection
          this.ngZone.run(() => {
            const rowIndex = params.node.rowIndex;
            this.rowData[rowIndex].reason = event.target.value;
            this.rowData = [...this.rowData];
          });
        });
        return select;
      }
    },
    {
      headerName: "AMOUNT",
      field: "amount",
      width: 150,
      cellRenderer: (p: { value: { toLocaleString: () => any; }; }) =>
        `<span style="color:#007BFF;font-weight:600;">₹${p.value.toLocaleString()}</span>`
    },
    {
      headerName: '',
      width: 70,
      cellRenderer: (params: any) => {
        return `<i class='bi bi-trash' style='font-size:20px;color:#E04646;cursor:pointer;' data-row-index='${params.rowIndex}'></i>`;
      }
    }
  ];

  // ...existing code...


  openDialog(): void {
    // Reset popup fields
    this.popupItem = '';
    this.popupQty = null;
    this.popupRate = null;
    this.popupReason = '';
    this.popupAmount = null;
    this.dialog.open(this.addReturnItemsDialog, {
      panelClass: 'custom-student-dialog-filter',
    });
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }
}
