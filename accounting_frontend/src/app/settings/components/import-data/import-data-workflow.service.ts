import { Injectable } from '@angular/core';
import * as XLSX from 'xlsx';
import { BehaviorSubject, Observable, timer } from 'rxjs';
import { filter, tap, map, switchMap } from 'rxjs/operators';
import { MasterService, ItemImportResult } from '../../../master/services/master.service';

interface ParsedFileState {
  fileName: string;
  headers: string[];
  rows: Record<string, any>[];
  rowCount: number;
}

export interface ImportProgressState {
  mode: 'idle' | 'parsing' | 'uploading';
  percent: number;
  message?: string;
}

export interface ColumnMapping {
  [target: string]: string | null;
}

@Injectable({ providedIn: 'root' })
export class ImportDataWorkflowService {
  private parsedState: ParsedFileState | null = null;
  private selectedBranchIds: number[] = [];
  private mapping: ColumnMapping = {};
  private pendingMapping: ColumnMapping | null = null;

  private progressSubject = new BehaviorSubject<ImportProgressState>({ mode: 'idle', percent: 0 });
  progress$ = this.progressSubject.asObservable();

  constructor(private masterService: MasterService) {}

  /** Start parsing Excel file and emit simulated progress */
  startParsing(file: File, branchIds: number[]): Observable<ParsedFileState> {
    this.selectedBranchIds = branchIds;
    this.progressSubject.next({ mode: 'parsing', percent: 10, message: 'Reading file...' });

    const startedAt = Date.now();

    return this.parseFile(file).pipe(
      tap((state) => {
        this.parsedState = state;
        this.mapping = this.autoMapHeaders(state.headers);
        this.progressSubject.next({ mode: 'parsing', percent: 70, message: 'Parsing workbook...' });
      }),
      switchMap((state) => {
        const wait = Math.max(0, 3000 - (Date.now() - startedAt));
        return timer(wait).pipe(
          tap(() => this.progressSubject.next({ mode: 'idle', percent: 100, message: 'Parsing complete' })),
          map(() => state)
        );
      })
    );
  }

  getParsedState(): ParsedFileState | null {
    return this.parsedState;
  }

  getBranchIds(): number[] {
    return this.selectedBranchIds;
  }

  getMapping(): ColumnMapping {
    return { ...this.mapping };
  }

  setMapping(mapping: ColumnMapping): void {
    this.mapping = { ...mapping };
  }

  setPendingUpload(mapping: ColumnMapping): void {
    this.pendingMapping = { ...mapping };
  }

  consumePendingUpload(): ColumnMapping | null {
    const m = this.pendingMapping;
    this.pendingMapping = null;
    return m ? { ...m } : null;
  }

  clear(): void {
    this.parsedState = null;
    this.selectedBranchIds = [];
    this.mapping = {};
    this.pendingMapping = null;
    this.progressSubject.next({ mode: 'idle', percent: 0 });
  }

  /** Auto-map headers to known targets */
  autoMapHeaders(headers: string[]): ColumnMapping {
    const targets: Record<string, string[]> = {
      itemName: ['item name', 'itemname', 'name'],
      hsnCode: ['hsn', 'hsncode', 'hsn code'],
      barcode: ['barcode', 'bar code'],
      regionalName: ['regionalname', 'regional name'],
      category: ['category', 'maincategory'],
      manufacturer: ['manufacturer', 'brand'],
      unit: ['unit'],
      rack: ['rack'],
      purchaseRate: ['prate', 'purchase rate', 'buy rate'],
      salesRate: ['srate', 'sales rate', 'sale rate'],
      mrp: ['mrp'],
      quantity: ['quantity', 'qty', 'stock'],
      gst: ['gst', 'gst %', 'tax'],
      purchaseInclusive: ['purchase inclusive', 'purchaseincl'],
      salesInclusive: ['sales inclusive', 'salesincl']
    };

    const normalized = headers.map((h) => h?.toString().trim().toLowerCase());
    const mapping: ColumnMapping = {};

    Object.keys(targets).forEach((target) => {
      const aliases = targets[target];
      const matchIndex = normalized.findIndex((h) => aliases.includes(h));
      mapping[target] = matchIndex >= 0 ? headers[matchIndex] : null;
    });

    return mapping;
  }

  /** Build payload for API */
  buildPayload(mapping: ColumnMapping): { branchIds: number[]; items: any[] } {
    if (!this.parsedState) throw new Error('No parsed data available');
    this.mapping = mapping;

    const items = this.parsedState.rows
      .map((row) => this.mapRow(row, mapping))
      .filter((item) => item.itemName); // require itemName

    return {
      branchIds: this.selectedBranchIds,
      items
    };
  }

  /** Upload mapped data with progress updates */
  uploadMapped(mapping: ColumnMapping): Observable<ItemImportResult> {
    const payload = this.buildPayload(mapping);
    this.progressSubject.next({ mode: 'uploading', percent: 5, message: 'Starting upload...' });

    const startedAt = Date.now();

    return this.masterService
      .bulkImportItemsMappedWithProgress(payload)
      .pipe(
        tap((progress) => {
          if ('percent' in progress) {
            this.progressSubject.next({ mode: 'uploading', percent: progress.percent, message: progress.message });
          }
        }),
        filter((p) => !!p.result),
        switchMap((p) => {
          const wait = Math.max(0, 3000 - (Date.now() - startedAt));
          return timer(wait).pipe(
            tap(() => this.progressSubject.next({ mode: 'idle', percent: 100, message: 'Upload complete' })),
            map(() => p.result as ItemImportResult)
          );
        })
      );
  }

  /** Internal: parse Excel sheet into headers + rows */
  private parseFile(file: File): Observable<ParsedFileState> {
    return new Observable<ParsedFileState>((observer) => {
      const reader = new FileReader();
      reader.onload = (e) => {
        try {
          this.progressSubject.next({ mode: 'parsing', percent: 40, message: 'Parsing workbook...' });
          const data = new Uint8Array(e.target?.result as ArrayBuffer);
          const workbook = XLSX.read(data, { type: 'array' });
          const sheet = workbook.Sheets[workbook.SheetNames[0]];
          const rows2d: any[][] = XLSX.utils.sheet_to_json(sheet, { header: 1, defval: '' });
          if (!rows2d.length) throw new Error('File is empty');
          const headers = rows2d[0].map((h: any) => String(h || '').trim());
          const rows = rows2d.slice(1).map((row) => {
            const obj: Record<string, any> = {};
            headers.forEach((h, idx) => (obj[h] = row[idx]));
            return obj;
          });

          observer.next({
            fileName: file.name,
            headers,
            rows,
            rowCount: rows.length
          });
          observer.complete();
        } catch (err) {
          observer.error(err);
        }
      };
      reader.onerror = (err) => observer.error(err);
      reader.readAsArrayBuffer(file);
    });
  }

  /** Map a single row to API item shape */
  private mapRow(row: Record<string, any>, mapping: ColumnMapping) {
    const get = (key: string) => {
      const header = mapping[key];
      if (!header) return '';
      const val = row[header];
      return val === undefined || val === null ? '' : val;
    };

    const num = (key: string) => {
      const v = get(key);
      const n = parseFloat(v);
      return isNaN(n) ? 0 : n;
    };

    const bool = (key: string) => {
      const v = String(get(key)).toLowerCase();
      return ['true', '1', 'yes', 'y'].includes(v);
    };

    return {
      itemName: String(get('itemName')).trim(),
      hsnCode: String(get('hsnCode')).trim(),
      barcode: String(get('barcode')).trim(),
      regionalName: String(get('regionalName')).trim(),
      category: String(get('category')).trim(),
      manufacturer: String(get('manufacturer')).trim(),
      unit: String(get('unit')).trim(),
      rack: String(get('rack')).trim(),
      purchaseRate: num('purchaseRate'),
      salesRate: num('salesRate'),
      mrp: num('mrp'),
      quantity: num('quantity'),
      gst: num('gst'),
      purchaseInclusive: bool('purchaseInclusive'),
      salesInclusive: bool('salesInclusive')
    };
  }
}
