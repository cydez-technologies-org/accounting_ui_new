import { Injectable } from '@angular/core';
import * as XLSX from 'xlsx';
import { saveAs } from 'file-saver';

export interface ExportColumn {
  header: string;
  field: string;
  formatter?: (value: any, row: any) => string | number;
}

export interface ExportOptions {
  fileName: string;
  sheetName?: string;
  columns?: ExportColumn[];
  title?: string;
  dateFormat?: string;
}

@Injectable({
  providedIn: 'root'
})
export class ExportService {

  /**
   * Export data to Excel (.xlsx) format
   * @param data Array of objects to export
   * @param options Export configuration options
   */
  exportToExcel(data: any[], options: ExportOptions): void {
    if (!data || data.length === 0) {
      console.warn('No data to export');
      return;
    }

    const sheetName = options.sheetName || 'Report';
    const fileName = this.sanitizeFileName(options.fileName);

    let worksheetData: any[];

    if (options.columns && options.columns.length > 0) {
      // Use custom columns
      worksheetData = this.formatDataWithColumns(data, options.columns);
    } else {
      // Use raw data
      worksheetData = data;
    }

    const worksheet = XLSX.utils.json_to_sheet(worksheetData);

    // Auto-size columns
    this.autoSizeColumns(worksheet, worksheetData);

    const workbook = XLSX.utils.book_new();
    XLSX.utils.book_append_sheet(workbook, worksheet, sheetName);

    const excelBuffer = XLSX.write(workbook, { bookType: 'xlsx', type: 'array' });
    const blob = new Blob([excelBuffer], {
      type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'
    });

    saveAs(blob, `${fileName}.xlsx`);
  }

  /**
   * Export data to CSV format
   * @param data Array of objects to export
   * @param options Export configuration options
   */
  exportToCsv(data: any[], options: ExportOptions): void {
    if (!data || data.length === 0) {
      console.warn('No data to export');
      return;
    }

    const fileName = this.sanitizeFileName(options.fileName);

    let worksheetData: any[];

    if (options.columns && options.columns.length > 0) {
      worksheetData = this.formatDataWithColumns(data, options.columns);
    } else {
      worksheetData = data;
    }

    const worksheet = XLSX.utils.json_to_sheet(worksheetData);
    const csvOutput = XLSX.utils.sheet_to_csv(worksheet);

    const blob = new Blob([csvOutput], { type: 'text/csv;charset=utf-8' });
    saveAs(blob, `${fileName}.csv`);
  }

  /**
   * Format data using custom column definitions
   */
  private formatDataWithColumns(data: any[], columns: ExportColumn[]): any[] {
    return data.map(row => {
      const formattedRow: any = {};
      columns.forEach(col => {
        if (col.formatter) {
          formattedRow[col.header] = col.formatter(row[col.field], row);
        } else {
          formattedRow[col.header] = row[col.field] ?? '';
        }
      });
      return formattedRow;
    });
  }

  /**
   * Auto-size columns based on content width
   */
  private autoSizeColumns(worksheet: XLSX.WorkSheet, data: any[]): void {
    if (!data || data.length === 0) return;

    const objectMaxLength: number[] = [];
    const headers = Object.keys(data[0]);

    // Get max length for each column
    headers.forEach((header, idx) => {
      objectMaxLength[idx] = header.length;
    });

    data.forEach(row => {
      headers.forEach((header, idx) => {
        const cellValue = row[header];
        const cellLength = cellValue ? String(cellValue).length : 0;
        objectMaxLength[idx] = Math.max(objectMaxLength[idx], cellLength);
      });
    });

    // Set column widths (max 50 characters)
    worksheet['!cols'] = objectMaxLength.map(width => ({
      wch: Math.min(width + 2, 50)
    }));
  }

  /**
   * Sanitize file name to remove invalid characters
   */
  private sanitizeFileName(fileName: string): string {
    return fileName.replace(/[<>:"/\\|?*]/g, '_');
  }

  /**
   * Format date for export
   */
  formatDate(date: string | Date, format: string = 'dd-MMM-yyyy'): string {
    if (!date) return '';
    const d = new Date(date);
    if (isNaN(d.getTime())) return '';

    const day = d.getDate().toString().padStart(2, '0');
    const monthNames = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
    const month = monthNames[d.getMonth()];
    const year = d.getFullYear();

    return `${day}-${month}-${year}`;
  }

  /**
   * Format currency for export
   */
  formatCurrency(value: number | null | undefined): string {
    if (value === null || value === undefined) return '₹0.00';
    return `₹${value.toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
  }

  /**
   * Format number for export
   */
  formatNumber(value: number | null | undefined, decimals: number = 2): string {
    if (value === null || value === undefined) return '0';
    return value.toLocaleString('en-IN', { minimumFractionDigits: decimals, maximumFractionDigits: decimals });
  }
}
