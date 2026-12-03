import { Injectable } from '@angular/core';
import { BehaviorSubject, Observable } from 'rxjs';

export type ToastType = 'success' | 'error' | 'warning' | 'info' | 'confirm';

export interface Toast {
  id: number;
  message: string;
  type: ToastType;
  duration: number;
  onConfirm?: () => void;
  onCancel?: () => void;
}

@Injectable({
  providedIn: 'root'
})
export class ToastService {
  private toasts: Toast[] = [];
  private toastsSubject = new BehaviorSubject<Toast[]>([]);
  private idCounter = 0;

  get toasts$(): Observable<Toast[]> {
    return this.toastsSubject.asObservable();
  }

  /**
   * Show a success toast (for add, update, delete operations)
   */
  success(message: string, duration: number = 3000): void {
    this.show(message, 'success', duration);
  }

  /**
   * Show an error toast
   */
  error(message: string, duration: number = 4000): void {
    this.show(message, 'error', duration);
  }

  /**
   * Show a warning toast
   */
  warning(message: string, duration: number = 3500): void {
    this.show(message, 'warning', duration);
  }

  /**
   * Show an info toast
   */
  info(message: string, duration: number = 3000): void {
    this.show(message, 'info', duration);
  }

  /**
   * Show a confirmation toast with Yes/No buttons
   */
  confirm(message: string, onConfirm: () => void, onCancel?: () => void): void {
    // Remove any existing confirm toasts
    this.toasts = this.toasts.filter(t => t.type !== 'confirm');

    const toast: Toast = {
      id: ++this.idCounter,
      message,
      type: 'confirm',
      duration: 0,
      onConfirm: () => {
        this.remove(toast.id);
        onConfirm();
      },
      onCancel: () => {
        this.remove(toast.id);
        onCancel?.();
      }
    };

    this.toasts.push(toast);
    this.toastsSubject.next([...this.toasts]);
  }

  /**
   * Show a toast notification (deduplicates identical messages)
   */
  private show(message: string, type: ToastType, duration: number): void {
    // Prevent duplicate toasts with the same message and type
    const existing = this.toasts.find(t => t.message === message && t.type === type);
    if (existing) return;

    const toast: Toast = {
      id: ++this.idCounter,
      message,
      type,
      duration
    };

    this.toasts.push(toast);
    this.toastsSubject.next([...this.toasts]);

    // Auto-remove after duration
    if (duration > 0) {
      setTimeout(() => this.remove(toast.id), duration);
    }
  }

  /**
   * Remove a toast by ID
   */
  remove(id: number): void {
    this.toasts = this.toasts.filter(t => t.id !== id);
    this.toastsSubject.next([...this.toasts]);
  }

  /**
   * Clear all toasts
   */
  clearAll(): void {
    this.toasts = [];
    this.toastsSubject.next([]);
  }
}
