import { Injectable } from '@angular/core';
import { BehaviorSubject } from 'rxjs';

export interface PrinterDevice {
  id: string;
  name: string;
  device?: any;
  server?: any;
  characteristic?: any;
}

export interface PrinterSettings {
  paperSize: string;
  autoCutPaper: boolean;
  printDensity: number;
}

const PRINTER_SETTINGS_KEY = 'printer_settings';
const PRINTER_SERVICE_UUID = '000018f0-0000-1000-8000-00805f9b34fb';
const PRINTER_CHARACTERISTIC_UUID = '00002af1-0000-1000-8000-00805f9b34fb';

@Injectable({
  providedIn: 'root'
})
export class PrinterService {

  private connectedDevice$ = new BehaviorSubject<PrinterDevice | null>(null);
  private connectionStatus$ = new BehaviorSubject<'connected' | 'disconnected'>('disconnected');
  private discoveredDevices$ = new BehaviorSubject<PrinterDevice[]>([]);
  private scanning$ = new BehaviorSubject<boolean>(false);

  connectedDevice = this.connectedDevice$.asObservable();
  connectionStatus = this.connectionStatus$.asObservable();
  discoveredDevices = this.discoveredDevices$.asObservable();
  scanning = this.scanning$.asObservable();

  constructor() {}

  /** Check if Web Bluetooth is supported */
  isBluetoothSupported(): boolean {
    return !!(navigator as any).bluetooth;
  }

  /** Scan for Bluetooth printers */
  async scanForPrinters(): Promise<void> {
    if (!this.isBluetoothSupported()) {
      throw new Error('Web Bluetooth is not supported in this browser. Please use Chrome or Edge.');
    }

    this.scanning$.next(true);

    try {
      const device: any = await (navigator as any).bluetooth.requestDevice({
        filters: [
          { services: [PRINTER_SERVICE_UUID] }
        ],
        optionalServices: [PRINTER_SERVICE_UUID],
        acceptAllDevices: false
      });

      if (device) {
        const printerDevice: PrinterDevice = {
          id: device.id,
          name: device.name || 'Unknown Printer',
          device: device
        };

        const existing = this.discoveredDevices$.value;
        const alreadyExists = existing.find(d => d.id === device.id);
        if (!alreadyExists) {
          this.discoveredDevices$.next([...existing, printerDevice]);
        }
      }
    } catch (error: any) {
      if (error.name !== 'NotFoundError') {
        throw error;
      }
    } finally {
      this.scanning$.next(false);
    }
  }

  /** Scan with acceptAllDevices (broader scan) */
  async scanAllDevices(): Promise<void> {
    if (!this.isBluetoothSupported()) {
      throw new Error('Web Bluetooth is not supported in this browser. Please use Chrome or Edge.');
    }

    this.scanning$.next(true);

    try {
      const device: any = await (navigator as any).bluetooth.requestDevice({
        acceptAllDevices: true,
        optionalServices: [PRINTER_SERVICE_UUID]
      });

      if (device) {
        const printerDevice: PrinterDevice = {
          id: device.id,
          name: device.name || 'Unknown Printer',
          device: device
        };

        const existing = this.discoveredDevices$.value;
        const alreadyExists = existing.find(d => d.id === device.id);
        if (!alreadyExists) {
          this.discoveredDevices$.next([...existing, printerDevice]);
        }
      }
    } catch (error: any) {
      if (error.name !== 'NotFoundError') {
        throw error;
      }
    } finally {
      this.scanning$.next(false);
    }
  }

  /** Connect to a discovered printer */
  async connectToPrinter(printerDevice: PrinterDevice): Promise<void> {
    if (!printerDevice.device) {
      throw new Error('No device reference available.');
    }

    try {
      const server = await printerDevice.device.gatt?.connect();
      if (server) {
        printerDevice.server = server;

        try {
          const service = await server.getPrimaryService(PRINTER_SERVICE_UUID);
          const characteristic = await service.getCharacteristic(PRINTER_CHARACTERISTIC_UUID);
          printerDevice.characteristic = characteristic;
        } catch {
          // Service/characteristic not found — still connected at GATT level
        }

        this.connectedDevice$.next(printerDevice);
        this.connectionStatus$.next('connected');

        // Listen for disconnection
        printerDevice.device.addEventListener('gattserverdisconnected', () => {
          this.connectionStatus$.next('disconnected');
          this.connectedDevice$.next(null);
        });
      }
    } catch (error) {
      this.connectionStatus$.next('disconnected');
      throw error;
    }
  }

  /** Disconnect from the current printer */
  disconnect(): void {
    const device = this.connectedDevice$.value;
    if (device?.device?.gatt?.connected) {
      device.device.gatt.disconnect();
    }
    this.connectedDevice$.next(null);
    this.connectionStatus$.next('disconnected');
  }

  /** Send raw data to the printer */
  async sendData(data: Uint8Array): Promise<void> {
    const device = this.connectedDevice$.value;
    if (!device?.characteristic) {
      throw new Error('No printer characteristic available. Printer may not support direct data writing.');
    }

    // Send in chunks (BLE has a max packet size of ~20 bytes)
    const chunkSize = 20;
    for (let i = 0; i < data.length; i += chunkSize) {
      const chunk = data.slice(i, i + chunkSize);
      await device.characteristic.writeValue(chunk);
    }
  }

  /** Send a test print */
  async testPrint(): Promise<void> {
    const settings = this.getSettings();
    const encoder = new TextEncoder();

    // ESC/POS commands
    const commands: number[] = [];

    // Initialize printer
    commands.push(0x1B, 0x40);

    // Set print density
    commands.push(0x1D, 0x7C, settings.printDensity);

    // Print test text
    const testText = '--- Test Print ---\n';
    const dateText = `Date: ${new Date().toLocaleString()}\n`;
    const settingsText = `Paper: ${settings.paperSize}\nDensity: ${settings.printDensity}\nAuto Cut: ${settings.autoCutPaper ? 'Yes' : 'No'}\n`;
    const separator = '========================\n';

    const fullText = separator + testText + dateText + settingsText + separator + '\n\n\n';
    const textBytes = encoder.encode(fullText);

    commands.push(...Array.from(textBytes));

    // Auto cut if enabled
    if (settings.autoCutPaper) {
      commands.push(0x1D, 0x56, 0x00);
    }

    await this.sendData(new Uint8Array(commands));
  }

  /** Get printer settings from localStorage */
  getSettings(): PrinterSettings {
    const stored = localStorage.getItem(PRINTER_SETTINGS_KEY);
    if (stored) {
      return JSON.parse(stored);
    }
    return this.getDefaultSettings();
  }

  /** Save printer settings to localStorage */
  saveSettings(settings: PrinterSettings): void {
    localStorage.setItem(PRINTER_SETTINGS_KEY, JSON.stringify(settings));
  }

  /** Get default settings */
  getDefaultSettings(): PrinterSettings {
    return {
      paperSize: '80mm',
      autoCutPaper: true,
      printDensity: 5
    };
  }

  /** Remove a discovered device from the list */
  removeDiscoveredDevice(deviceId: string): void {
    const devices = this.discoveredDevices$.value.filter(d => d.id !== deviceId);
    this.discoveredDevices$.next(devices);
  }

  /** Clear all discovered devices */
  clearDiscoveredDevices(): void {
    this.discoveredDevices$.next([]);
  }
}
