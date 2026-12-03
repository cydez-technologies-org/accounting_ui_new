import { Component, TemplateRef, ViewChild } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { ReceiptNoteService, CreateReceiptNote } from '../../services/receipt-note.service';
import { MasterService, VendorDto, ItemDto } from '../../../master/services/master.service';
import { HttpClient } from '@angular/common/http';
import { API_BASE_URL } from '../../../shared/constants/api.constants';
import { ColDef } from 'ag-grid-community';
import { OnInit, AfterViewInit } from '@angular/core';

@Component({
  selector: 'app-receipt-note',
  standalone: false,
  templateUrl: './receipt-note.component.html',
  styleUrl: './receipt-note.component.scss'
})
export class ReceiptNoteComponent implements OnInit, AfterViewInit {
      onGridReady(params: any) {
        this.gridApi = params.api;
      }
    // Delete an item from the table
    deleteItem(index: number) {
      this.rowData.splice(index, 1);
      this.rowData = [...this.rowData];
      // Refresh ag-Grid if available
      if (this.gridApi) {
        this.gridApi.setRowData(this.rowData);
      }
    }
    gridApi: any;
  confirmationData: any = null;
  showModal = false;
  @ViewChild('receiptNoteModal') receiptNoteModal!: TemplateRef<any>;
  @ViewChild('addOrderItemDialog') addOrderItemDialog!: TemplateRef<any>;
  vendors: VendorDto[] = [];
  vendorId: number = 0;
  rnNumber: string = '';
  date: string = '';
  reference: string = '';
  receiptNotes: any[] = [];
  items: ItemDto[] = [];
  rowData: any[] = [];
    // Add Item method
    addItem() {
      this.rowData = [
        ...this.rowData,
        {
          id: this.rowData.length + 1,
          item: '', // User can type item name
          stock: 0,
          qty: 0
        }
      ];
    }

  defaultColDef: ColDef = {
    sortable: false,
    resizable: false,
    cellStyle: {
      display: 'flex',
      alignItems: 'center',
      fontSize: '14px'
    }
  };

  constructor(
    private receiptNoteService: ReceiptNoteService,
    private masterService: MasterService,
    private http: HttpClient
  ) {}

  ngOnInit(): void {
    this.loadVendors();
    this.getAllReceiptNotes();
    this.generateRNNumber();
    this.date = new Date().toISOString().substring(0, 10);
    // Do not auto-load items for the first vendor
    this.items = [];
    this.rowData = [];
  }

  loadVendors() {
    this.masterService.getVendors().subscribe(vendors => {
      this.vendors = vendors;
      // Do not auto-select or auto-load items for any vendor
      this.vendorId = 0;
    });
  }

  onVendorChange() {
    // Do not auto-load items on vendor change; wait for Apply
    this.items = [];
    this.rowData = [];
  }

  loadItemsForVendor() {
    if (!this.vendorId) {
      this.items = [];
      this.rowData = [];
      return;
    }
    this.masterService.getItems(1, 100).subscribe((res: any) => {
      const items = res.data || [];
      this.items = items;
      this.rowData = items.map((item: any) => ({
        id: item.id,
        item: item.itemName,
        stock: item.stock,
        qty: 0
      }));
    });
  }

  generateRNNumber() {
    this.http.get<any>(`${API_BASE_URL}/ReceiptNote/generate-rn-number`).subscribe(res => {
      this.rnNumber = res.rnNumber;
    });
  }

  applyVendorItems() {
    this.loadItemsForVendor();
  }

  createReceiptNote() {
    // Save all typed items (with item name, stock, and qty)
    const items = this.rowData
      .filter(row => row.qty > 0 && row.item)
      .map(row => ({
        itemName: row.item,
        stock: row.stock,
        receiptQty: row.qty
      }));
    const dto: any = {
      rnNumber: this.rnNumber,
      vendorId: this.vendorId,
      date: this.date,
      reference: this.reference,
      items
    };
    this.receiptNoteService.createReceiptNote(dto).subscribe({
      next: (note) => {
        this.confirmationData = note;
        this.showModal = true;
        this.rowData = [];
        this.rnNumber = '';
        this.date = new Date().toISOString().substring(0, 10);
        this.reference = '';
        this.getAllReceiptNotes();
        this.generateRNNumber();
        this.loadItemsForVendor();
      },
      error: () => alert('Failed to create receipt note')
    });
  }

  closeModal() {
    this.showModal = false;
    this.confirmationData = null;
  }

  getAllReceiptNotes() {
    this.receiptNoteService.getAllReceiptNotes().subscribe(notes => {
      this.receiptNotes = notes;
    });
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
      editable: true,
      cellRenderer: (params: any) => `
        <input type="text" value="${params.value || ''}" style="width:100%;padding:10px 14px;background:#F7F7F7;border-radius:10px;color:#444;border:1px solid #eee;" 
          oninput="this.dispatchEvent(new CustomEvent('itemInput', { detail: { value: this.value, rowIndex: ${params.rowIndex} }, bubbles: true }))" />
      `
    },
    {
      headerName: 'CURRENT STOCK',
      field: 'stock',
      width: 170,
      editable: true,
      cellRenderer: (params: any) => `
        <input type="number" value="${params.value || 0}" style="width:70px;height:38px;border-radius:8px;border:1px solid #ddd;text-align:center;background:#F1F1F1;color:#666;" 
          oninput="this.dispatchEvent(new CustomEvent('stockInput', { detail: { value: this.value, rowIndex: ${params.rowIndex} }, bubbles: true }))" />
      `
    },
    {
      headerName: 'RECEIPT QTY',
      field: 'qty',
      width: 160,
      editable: true,
      cellRenderer: (params: any) => `
        <input type="number" value="${params.value || 0}" style="width:70px;height:38px;border-radius:8px;border:1px solid #ddd;text-align:center;background:#fff;" 
          oninput="this.dispatchEvent(new CustomEvent('qtyInput', { detail: { value: this.value, rowIndex: ${params.rowIndex} }, bubbles: true }))" />
      `
    },
    {
      headerName: '',
      width: 70,
      cellRenderer: (params: any) => `
        <i class="bi bi-trash" style="font-size:20px; color:#E04646; cursor:pointer;" onclick="window.deleteReceiptNoteItem && window.deleteReceiptNoteItem(${params.node.rowIndex})"></i>
      `
    }
  ];
        // Listen for custom input events from ag-grid cells
        ngAfterViewInit(): void {
              // Expose deleteItem to window for use in cellRenderer
              (window as any).deleteReceiptNoteItem = (index: number) => {
                this.deleteItem(index);
              };
        // gridApi will be set via onGridReady
          document.addEventListener('itemInput', (e: any) => {
            const { value, rowIndex } = e.detail;
            if (this.rowData[rowIndex]) {
              this.rowData[rowIndex].item = value;
            }
          });
          document.addEventListener('stockInput', (e: any) => {
            const { value, rowIndex } = e.detail;
            if (this.rowData[rowIndex]) {
              this.rowData[rowIndex].stock = Number(value);
            }
          });
          document.addEventListener('qtyInput', (e: any) => {
            const { value, rowIndex } = e.detail;
            if (this.rowData[rowIndex]) {
              this.rowData[rowIndex].qty = Number(value);
            }
          });
        }


  
}
