import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, of, catchError, map, timeout } from 'rxjs';

export interface LocalPrinter {
  name: string;
  isDefault: boolean;
}

export interface PrintResult {
  success: boolean;
  printer?: string;
  error?: string;
}

const LOCAL_SERVICE_URL_KEY = 'billex.localPrintServiceUrl';
const DEFAULT_SERVICE_URL = 'http://localhost:7700';

@Injectable({ providedIn: 'root' })
export class LocalPrintService {

  constructor(private readonly http: HttpClient) {}

  /** Get the configured local service URL */
  getServiceUrl(): string {
    return localStorage.getItem(LOCAL_SERVICE_URL_KEY) || DEFAULT_SERVICE_URL;
  }

  /** Save a custom service URL */
  setServiceUrl(url: string): void {
    localStorage.setItem(LOCAL_SERVICE_URL_KEY, url);
  }

  /** Check if the local print service is running */
  checkHealth(): Observable<boolean> {
    return this.http.get<{ status: string }>(`${this.getServiceUrl()}/health`).pipe(
      timeout(3000),
      map(res => res.status === 'running'),
      catchError(() => of(false))
    );
  }

  /** List printers installed on the client machine */
  getInstalledPrinters(): Observable<LocalPrinter[]> {
    return this.http.get<LocalPrinter[]>(`${this.getServiceUrl()}/printers`).pipe(
      timeout(5000),
      catchError(() => of([]))
    );
  }

  /** Print HTML content to a specific printer (converted to plain text by the service) */
  printHtml(content: string, printerName?: string): Observable<PrintResult> {
    return this.http.post<PrintResult>(`${this.getServiceUrl()}/print`, {
      content,
      printerName: printerName || null,
      printMode: 'text'
    }).pipe(
      timeout(15000),
      catchError(err => of({
        success: false,
        error: err?.error?.error || err?.message || 'Local print service unreachable'
      }))
    );
  }

  /** Send raw ESC/POS data (base64 encoded) to a printer */
  printRaw(base64Data: string, printerName?: string): Observable<PrintResult> {
    return this.http.post<PrintResult>(`${this.getServiceUrl()}/print/raw`, {
      data: base64Data,
      printerName: printerName || null
    }).pipe(
      timeout(15000),
      catchError(err => of({
        success: false,
        error: err?.error?.error || err?.message || 'Local print service unreachable'
      }))
    );
  }

  /** Build ESC/POS test print bytes and return as base64 */
  buildTestPrintBase64(settings: { paperSize: string; autoCut: boolean; printDensity: number }): string {
    const cmds: number[] = [];

    // ESC @ — Initialize printer
    cmds.push(0x1B, 0x40);

    // GS | n — Set print density
    cmds.push(0x1D, 0x7C, settings.printDensity);

    // ESC a 1 — Center alignment
    cmds.push(0x1B, 0x61, 0x01);

    // Title
    const title = '*** TEST PRINT ***\n';
    for (let i = 0; i < title.length; i++) cmds.push(title.charCodeAt(i));

    // ESC a 0 — Left alignment
    cmds.push(0x1B, 0x61, 0x00);

    const info = `Paper: ${settings.paperSize}\nDensity: ${settings.printDensity}\nAuto-cut: ${settings.autoCut ? 'Yes' : 'No'}\n`;
    for (let i = 0; i < info.length; i++) cmds.push(info.charCodeAt(i));

    const separator = '--------------------------------\n';
    for (let i = 0; i < separator.length; i++) cmds.push(separator.charCodeAt(i));

    const msg = 'Billex Local Print Service OK\n\n\n';
    for (let i = 0; i < msg.length; i++) cmds.push(msg.charCodeAt(i));

    // Auto-cut
    if (settings.autoCut) {
      cmds.push(0x1D, 0x56, 0x00); // GS V 0 — Full cut
    }

    // Convert to base64
    const uint8 = new Uint8Array(cmds);
    let binary = '';
    uint8.forEach(b => binary += String.fromCharCode(b));
    return btoa(binary);
  }
}
