import { Component, EventEmitter, Input, Output } from '@angular/core';

@Component({
  selector: 'app-delete-btn-renderer',
  template: `
    <i class="bi bi-trash" style="font-size:20px;color:#E04646;cursor:pointer;" (click)="onDelete()"></i>
  `
})
export class DeleteBtnRendererComponent {
  @Input() rowIndex!: number;
  @Output() delete: EventEmitter<number> = new EventEmitter<number>();

  onDelete() {
    this.delete.emit(this.rowIndex);
  }
}
