// Define the type for delivery items
interface DeliveryItem {
  id: number;
  item: string;
  stock: number;
  qty: number;
}
import { Component, TemplateRef, ViewChild, OnInit } from '@angular/core';
import { FormBuilder, FormGroup } from '@angular/forms';
import { MasterService, CustomerDto } from '../../../master/services/master.service';
import { DeliveryNoteService } from '../../services/delivery-note.service';
import { MatDialog } from '@angular/material/dialog';
import { ColDef } from 'ag-grid-community';

@Component({
  selector: 'app-delivery-note',
  standalone: false,
  templateUrl: './delivery-note.component.html',
  styleUrl: './delivery-note.component.scss'
})
export class DeliveryNoteComponent implements OnInit {
      isSubmitting = false;
    // Form fields for header
    customers: CustomerDto[] = [];
    selectedCustomerId: number | null = null;
    dnNumber: string = '';
    dnDate: string = '';
    reference: string = '';
  @ViewChild('addOrderItemDialog') addOrderItemDialog!: TemplateRef<any>;
defaultColDef: ColDef = {
    sortable: false,
    resizable: false,
    cellStyle: {
      display: 'flex',
      alignItems: 'center',
      fontSize: '14px'
    }
  };

  rowData: DeliveryItem[] = [];

  // Popup form fields
  addItemForm = {
    item: '',
    stock: null as number | null,
    qty: null as number | null
  };

  itemsList: any[] = [];
  availableStocks: number[] = [];
  deliveryQtyOptions: number[] = [];


  // Fetch items for stock/qty dropdowns, filtered by selected customer
  fetchItems() {
    if (!this.selectedCustomerId) {
      this.itemsList = [];
      return;
    }
    this.deliveryNoteService.getAllPurchasedItemsByCustomer(this.selectedCustomerId).subscribe(items => {
      this.itemsList = items || [];
    });
  }

  onItemInputChange() {
    const selected = this.itemsList.find(i => i.itemName === this.addItemForm.item);
    if (selected) {
      this.availableStocks = [selected.stock];
      this.deliveryQtyOptions = Array.from({length: selected.stock}, (_, i) => i + 1);
      this.addItemForm.stock = selected.stock;
      this.addItemForm.qty = 1;
    } else {
      this.availableStocks = [];
      this.deliveryQtyOptions = [];
      this.addItemForm.stock = null;
      this.addItemForm.qty = null;
    }
  }
  onItemChange() {
    const selected = this.itemsList.find(i => i.itemName === this.addItemForm.item);
    if (selected) {
      this.availableStocks = [selected.stock];
      // Delivery quantity options: 1 to available stock
      this.deliveryQtyOptions = Array.from({length: selected.stock}, (_, i) => i + 1);
      this.addItemForm.stock = selected.stock;
      this.addItemForm.qty = 1;
    } else {
      this.availableStocks = [];
      this.deliveryQtyOptions = [];
      this.addItemForm.stock = null;
      this.addItemForm.qty = null;
    }
  }

  get nextId() {
    return this.rowData.length > 0 ? Math.max(...this.rowData.map(x => x.id)) + 1 : 1;
  }

  columnDefs: ColDef[] = [
    {
      headerName: '#',
      field: 'id',
      width: 60,
      cellStyle: { justifyContent: 'center' }
    },

    {
      headerName: 'ITEM',
      field: 'item',
      flex: 2,
      cellRenderer: (p: { value: any; }) => `
        <div style="
          width:100%;
          padding:10px 14px;
          background:#F7F7F7;
          border-radius:10px;
          color:#444;
        ">
          ${p.value}
        </div>
      `
    },

    {
      headerName: 'AVAILABLE STOCK',
      field: 'stock',
      width: 170,
      cellRenderer: (p: { value: any; }) => `
        <div style="
          width:70px;
          height:38px;
          background:#F1F1F1;
          border-radius:8px;
          display:flex;
          align-items:center;
          justify-content:center;
          color:#666;
        ">
          ${p.value}
        </div>
      `
    },

    {
      headerName: 'DELIVERY QTY',
      field: 'qty',
      width: 160,
      cellRenderer: (p: { value: any; }) => `
        <input
          value="${p.value}"
          style="
            width:70px;
            height:38px;
            border-radius:8px;
            border:1px solid #ddd;
            text-align:center;
            background:#fff;
        " />
      `
    },

    {
      headerName: '',
      width: 70,
      cellRenderer: () => `
        <i class="bi bi-trash"
           style="font-size:20px; color:#E04646; cursor:pointer;">
        </i>
      `
    }
  ];

  constructor(
    public dialog: MatDialog,
    private masterService: MasterService,
    private deliveryNoteService: DeliveryNoteService
  ) { }

  ngOnInit(): void {
    this.masterService.getCustomers().subscribe(data => {
      this.customers = data;
    });
  }

  onApplyCustomer(): void {
    if (!this.selectedCustomerId) return;
    this.deliveryNoteService.getAllPurchasedItemsByCustomer(this.selectedCustomerId).subscribe(items => {
      console.log('API items response:', items);
      if (!items || items.length === 0) {
        this.rowData = [];
        alert('No purchased items found for this customer.');
        return;
      }
      // Map API items to ag-Grid row format, fallback to 0/1 if missing
      const mapped = items.map((item: any, idx: number) => ({
        id: this.nextId + idx,
        item: item.itemName || item.name || 'Unknown',
        stock: item.stock ?? item.availableStock ?? 0,
        qty: item.quantity ?? item.qty ?? 1
      }));
      this.rowData = mapped;
      this.fetchItems();
    }, error => {
      alert('Failed to fetch purchased items for this customer.');
      this.rowData = [];
    });
  }


  openDialog(): void {
    // Reset form fields
    this.addItemForm = { item: '', stock: null, qty: null };
    this.availableStocks = [];
    this.deliveryQtyOptions = [];
    this.fetchItems();
    this.dialog.open(this.addOrderItemDialog, {
      panelClass: 'custom-student-dialog-filter',
    });
  }

  closeDialog(): void {
    this.dialog.closeAll();
  }

  addDeliveryItem(): void {
    if (!this.addItemForm.item || this.addItemForm.stock == null || this.addItemForm.qty == null) return;
    this.rowData = [
      ...this.rowData,
      {
        id: this.nextId,
        item: this.addItemForm.item,
        stock: this.addItemForm.stock,
        qty: this.addItemForm.qty
      }
    ];
    this.closeDialog();
  }

  createDeliveryNote(): void {
    if (!this.selectedCustomerId || !this.dnDate || this.rowData.length === 0) {
      alert('Please fill all required fields and add at least one item.');
      return;
    }
    this.isSubmitting = true;
    const items = this.rowData.map(row => {
      const itemObj = this.itemsList.find(i => i.itemName === row.item);
      return {
        itemId: itemObj ? itemObj.id : null,
        quantity: row.qty
      };
    }).filter(i => i.itemId != null);
    const payload = {
      customerId: this.selectedCustomerId,
      date: this.dnDate,
      remarks: this.reference,
      items
    };
    this.deliveryNoteService.createDeliveryNote(payload).subscribe({
      next: () => {
        alert('Delivery Note created successfully.');
        this.rowData = [];
        this.dnNumber = '';
        this.dnDate = '';
        this.reference = '';
        this.isSubmitting = false;
      },
      error: (err) => {
        alert('Failed to create Delivery Note.');
        this.isSubmitting = false;
      }
    });
  }
}
