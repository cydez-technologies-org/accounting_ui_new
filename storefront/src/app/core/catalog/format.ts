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

/**
 * Names a shopper can tell apart. A variant keeps its own name unless that name is empty,
 * the same as the item's, or shared with another variant (shops sometimes save every
 * variant as the item name); then it uses its unit label when that is unique, else "Option N".
 */
export function variantLabels(itemName: string, variants: { id: number; name: string; unitLabel: string | null }[]): Map<number, string> {
  const norm = (s: string | null | undefined) => (s ?? '').trim().toLowerCase();
  const count = (key: (v: (typeof variants)[number]) => string) => {
    const m = new Map<string, number>();
    for (const v of variants) m.set(key(v), (m.get(key(v)) ?? 0) + 1);
    return m;
  };
  const names = count((v) => norm(v.name));
  const units = count((v) => norm(v.unitLabel));
  return new Map(
    variants.map((v, i) => {
      const n = norm(v.name);
      if (n && n !== norm(itemName) && names.get(n) === 1) return [v.id, v.name.trim()];
      const u = norm(v.unitLabel);
      if (u && units.get(u) === 1) return [v.id, v.unitLabel!.trim()];
      return [v.id, `Option ${i + 1}`];
    }),
  );
}
