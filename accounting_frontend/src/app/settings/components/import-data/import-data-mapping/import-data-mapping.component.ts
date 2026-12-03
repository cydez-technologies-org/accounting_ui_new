import { Component, OnInit, TemplateRef, ViewChild, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, FormControl } from '@angular/forms';
import { Router } from '@angular/router';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { ImportDataWorkflowService, ColumnMapping, ImportProgressState } from '../import-data-workflow.service';
import { ToastService } from '../../../../shared/services/toast.service';

interface MappingField {
  key: string;
  label: string;
  required?: boolean;
  icon?: string;
}

@Component({
  selector: 'app-import-data-mapping',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, MatDialogModule],
  templateUrl: './import-data-mapping.component.html',
  styleUrls: ['./import-data-mapping.component.scss']
})
export class ImportDataMappingComponent implements OnInit {
  @ViewChild('uploadDialog') uploadDialog!: TemplateRef<any>;

  mappingForm!: FormGroup;
  detectedHeaders: string[] = [];
  fileName = '';
  rowCount = 0;
  fields: MappingField[] = [
    { key: 'itemName', label: 'Item Name', required: true, icon: '[Item]' },
    { key: 'hsnCode', label: 'HSN Code', icon: '[HSN]' },
    { key: 'barcode', label: 'Barcode', icon: '[Code]' },
    { key: 'regionalName', label: 'Regional Name', icon: '[Lang]' },
    { key: 'category', label: 'Category', icon: '[Cat]' },
    { key: 'manufacturer', label: 'Manufacturer', icon: '[Mfr]' },
    { key: 'unit', label: 'Unit', icon: '[Unit]' },
    { key: 'rack', label: 'Rack', icon: '[Rack]' },
    { key: 'purchaseRate', label: 'Purchase Rate', icon: '[PR]' },
    { key: 'salesRate', label: 'Sales Rate', icon: '[SR]' },
    { key: 'mrp', label: 'MRP', icon: '[MRP]' },
    { key: 'quantity', label: 'Quantity (Stock)', icon: '[Qty]' },
    { key: 'gst', label: 'GST %', icon: '[GST]' },
    { key: 'purchaseInclusive', label: 'Purchase Inclusive', icon: '[Incl]' },
    { key: 'salesInclusive', label: 'Sales Inclusive', icon: '[Incl]' }
  ];

  progressState: ImportProgressState = { mode: 'idle', percent: 0 };
  private uploadDialogRef: any;
  errorMessage = '';

  constructor(
    private fb: FormBuilder,
    private router: Router,
    private workflow: ImportDataWorkflowService,
    private dialog: MatDialog,
    private toast: ToastService = inject(ToastService)
  ) {}

  ngOnInit(): void {
    const parsed = this.workflow.getParsedState();
    if (!parsed) {
      this.toast.error('No file to map. Please start the import again.');
      this.router.navigate(['/app/settings/import-data']);
      return;
    }

    this.fileName = parsed.fileName;
    this.rowCount = parsed.rowCount;
    this.detectedHeaders = parsed.headers;

    const savedMapping = this.workflow.getMapping();
    const controls: Record<string, any> = {};
    this.fields.forEach((f) => (controls[f.key] = [savedMapping[f.key] || null]));
    this.mappingForm = this.fb.group(controls);

    this.workflow.progress$.subscribe((p) => (this.progressState = p));
  }

  get mappedCount(): number {
    return this.fields.filter((f) => this.mappingForm.get(f.key)?.value).length;
  }

  control(key: string): FormControl<string | null> {
    return this.mappingForm.get(key) as FormControl<string | null>;
  }

  onCancel(): void {
    this.workflow.clear();
    this.router.navigate(['/app/settings/import-data']);
  }

  onUpload(): void {
    this.errorMessage = '';
    const mapping = this.mappingForm.value as ColumnMapping;
    if (!mapping['itemName']) {
      this.errorMessage = 'Item Name is required.';
      this.toast.error('Please map Item Name before uploading.');
      return;
    }

    const ok = confirm(`Upload ${this.rowCount.toLocaleString()} items to the server?`);
    if (!ok) return;

    // Defer upload to import-data page so popup shows there
    this.workflow.setPendingUpload(mapping);
    this.router.navigate(['/app/settings/import-data']);
  }
}
