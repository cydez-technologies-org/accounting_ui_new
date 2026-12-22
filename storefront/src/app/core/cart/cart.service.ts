import { isPlatformBrowser } from '@angular/common';
import { Injectable, PLATFORM_ID, afterNextRender, computed, effect, inject, signal } from '@angular/core';
import { ShopContextService } from '../shop/shop-context.service';

/** One line in the cart. Prices are a snapshot; the cart page refreshes them from the shop. */
export interface CartLine {
  itemId: number;
  variantId: number | null;
  name: string;
  variantName: string | null;
  price: number;
  mrp: number | null;
  unitLabel: string | null;
  imageUrl: string | null;
  stock: number;
  /** GST %; null when the shop's API didn't say (older version). */
  taxPercent: number | null;
  /** True when price already includes GST, false when GST is added on top. */
  taxInclusive: boolean;
  qty: number;
}

export type CartLineInput = Omit<CartLine, 'qty'>;

function round2(n: number): number {
  return Math.round(n * 100) / 100;
}

export function lineKey(itemId: number, variantId: number | null): string {
  return `${itemId}:${variantId ?? 0}`;
}

/**
 * The visitor's cart for the branch this site serves, kept in localStorage
 * (one cart per branch, because stock and prices are per branch).
 * Empty during SSR and until the first browser render, so hydration sees the same page the server sent.
 */
@Injectable({ providedIn: 'root' })
export class CartService {
  private readonly browser = isPlatformBrowser(inject(PLATFORM_ID));
  private readonly branchId = inject(ShopContextService).branch()?.branchId ?? null;
  private readonly storageKey = this.branchId ? `i360-cart:${this.branchId}` : null;

  private readonly linesSignal = signal<CartLine[]>([]);
  private loaded = false;
  readonly lines = this.linesSignal.asReadonly();

  readonly count = computed(() => this.linesSignal().reduce((n, l) => n + l.qty, 0));
  readonly subtotal = computed(() => this.linesSignal().reduce((s, l) => s + l.price * l.qty, 0));
  readonly savings = computed(() =>
    this.linesSignal().reduce((s, l) => s + (l.mrp && l.mrp > l.price ? (l.mrp - l.price) * l.qty : 0), 0),
  );
  /** Sum at MRP (price when an item has no higher MRP). */
  readonly mrpTotal = computed(() => this.subtotal() + this.savings());
  /** GST already inside the prices. */
  readonly taxIncluded = computed(() =>
    round2(this.linesSignal().reduce((s, l) => {
      const amount = l.price * l.qty;
      return s + (l.taxInclusive && l.taxPercent ? amount - amount / (1 + l.taxPercent / 100) : 0);
    }, 0)),
  );
  /** GST added on top of the prices (items whose rate is before tax). */
  readonly taxAdded = computed(() =>
    round2(this.linesSignal().reduce((s, l) => s + (!l.taxInclusive && l.taxPercent ? (l.price * l.qty * l.taxPercent) / 100 : 0), 0)),
  );
  /** False when some line has no tax information (API not updated yet). */
  readonly taxKnown = computed(() => this.linesSignal().every((l) => l.taxPercent !== null && l.taxPercent !== undefined));
  /** What the customer pays for the items, before delivery. */
  readonly total = computed(() => round2(this.subtotal() + this.taxAdded()));

  /** Bumped on every add, so the header can play a small animation. */
  readonly addedTick = signal(0);

  constructor() {
    afterNextRender(() => {
      this.linesSignal.set(this.read());
      this.loaded = true;
    });
    effect(() => {
      const lines = this.linesSignal();
      if (this.loaded && this.storageKey) {
        try {
          localStorage.setItem(this.storageKey, JSON.stringify(lines));
        } catch {
          /* storage full or blocked: the cart still works for this visit */
        }
      }
    });
  }

  qtyOf(itemId: number, variantId: number | null = null): number {
    return this.linesSignal().find((l) => lineKey(l.itemId, l.variantId) === lineKey(itemId, variantId))?.qty ?? 0;
  }

  add(input: CartLineInput, qty = 1): void {
    const key = lineKey(input.itemId, input.variantId);
    this.linesSignal.update((lines) => {
      const existing = lines.find((l) => lineKey(l.itemId, l.variantId) === key);
      if (existing) {
        return lines.map((l) => (l === existing ? { ...l, ...input, qty: this.clamp(l.qty + qty, input.stock) } : l));
      }
      return [...lines, { ...input, qty: this.clamp(qty, input.stock) }];
    });
    this.addedTick.update((n) => n + 1);
  }

  setQty(itemId: number, variantId: number | null, qty: number): void {
    const key = lineKey(itemId, variantId);
    this.linesSignal.update((lines) =>
      qty <= 0
        ? lines.filter((l) => lineKey(l.itemId, l.variantId) !== key)
        : lines.map((l) => (lineKey(l.itemId, l.variantId) === key ? { ...l, qty: this.clamp(qty, l.stock) } : l)),
    );
  }

  remove(itemId: number, variantId: number | null): void {
    this.setQty(itemId, variantId, 0);
  }

  /** Replace a line's price and stock with the shop's current values (keeps the quantity). */
  refresh(itemId: number, variantId: number | null, patch: Partial<Pick<CartLine, 'price' | 'mrp' | 'stock' | 'name' | 'variantName' | 'imageUrl' | 'taxPercent' | 'taxInclusive'>>): void {
    const key = lineKey(itemId, variantId);
    this.linesSignal.update((lines) => lines.map((l) => (lineKey(l.itemId, l.variantId) === key ? { ...l, ...patch } : l)));
  }

  clear(): void {
    this.linesSignal.set([]);
  }

  private clamp(qty: number, stock: number): number {
    return Math.max(1, stock > 0 ? Math.min(qty, Math.floor(stock)) : qty);
  }

  private read(): CartLine[] {
    if (!this.browser || !this.storageKey) return [];
    try {
      const raw = JSON.parse(localStorage.getItem(this.storageKey) ?? '[]');
      return Array.isArray(raw) ? raw.filter((l) => typeof l?.itemId === 'number' && l.qty > 0).map((l) => ({ taxPercent: null, taxInclusive: false, ...l })) : [];
    } catch {
      return [];
    }
  }
}
