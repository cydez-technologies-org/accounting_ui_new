import { Pipe, PipeTransform } from '@angular/core';

const inr = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 2 });

/** 2999 → "₹2,999"; 1234.5 → "₹1,234.5". */
export function rupees(value: number | null | undefined): string {
  return '₹' + inr.format(value ?? 0);
}

@Pipe({ name: 'inr' })
export class InrPipe implements PipeTransform {
  transform(value: number | null | undefined): string {
    return rupees(value);
  }
}

/** "09:00:00" → "9:00 AM". */
export function clockTime(value: string | null | undefined): string {
  if (!value) return '';
  const [h, m] = value.split(':').map(Number);
  const suffix = h >= 12 ? 'PM' : 'AM';
  const hour = h % 12 || 12;
  return `${hour}:${String(m).padStart(2, '0')} ${suffix}`;
}

/** Placeholder art for items without a photo: the first letter on a tinted tile. */
export function initialOf(name: string): string {
  return (name.trim()[0] ?? '?').toUpperCase();
}
