import { Component, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ToastService, Toast } from '../../services/toast.service';
import { Observable } from 'rxjs';

@Component({
  selector: 'app-toast',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="toast-container">
      @for (toast of toasts$ | async; track toast.id) {
        <div class="app-toast" [ngClass]="'toast-' + toast.type">
          <i class="bi" [ngClass]="getIcon(toast.type)"></i>
          <span class="toast-message">{{ toast.message }}</span>
          <div class="toast-actions" *ngIf="toast.type === 'confirm'">
            <button class="toast-btn toast-btn-yes" (click)="toast.onConfirm?.()">Yes</button>
            <button class="toast-btn toast-btn-no" (click)="toast.onCancel?.()">No</button>
          </div>
          <button class="toast-close" *ngIf="toast.type !== 'confirm'" (click)="dismiss(toast.id)">
            <i class="bi bi-x"></i>
          </button>
        </div>
      }
    </div>
  `
})
export class ToastComponent {
  private readonly toastService = inject(ToastService);

  toasts$: Observable<Toast[]> = this.toastService.toasts$;

  dismiss(id: number): void {
    this.toastService.remove(id);
  }

  getIcon(type: string): string {
    switch (type) {
      case 'success': return 'bi-check-circle-fill';
      case 'error': return 'bi-x-circle-fill';
      case 'warning': return 'bi-exclamation-triangle-fill';
      case 'info': return 'bi-info-circle-fill';
      case 'confirm': return 'bi-question-circle-fill';
      default: return 'bi-info-circle-fill';
    }
  }
}
