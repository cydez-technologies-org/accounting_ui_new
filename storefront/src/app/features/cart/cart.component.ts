import { ChangeDetectionStrategy, Component, afterNextRender, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { catchError, forkJoin, of } from 'rxjs';
import { CartLine, CartService, lineKey } from '../../core/cart/cart.service';
import { CatalogItemDetail } from '../../core/catalog/catalog.models';
import { CatalogService } from '../../core/catalog/catalog.service';
import { InrPipe, initialOf, variantLabels } from '../../core/catalog/format';
import { ShopContextService } from '../../core/shop/shop-context.service';

/** `/cart`: lines with quantities, a note for the shop, and the order summary. */
@Component({
  selector: 'app-cart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, InrPipe],
  templateUrl: './cart.component.html',
  styleUrl: './cart.component.scss',
})
export class CartComponent {
  protected readonly cart = inject(CartService);
  protected readonly context = inject(ShopContextService);
  private readonly catalog = inject(CatalogService);
  private readonly router = inject(Router);
  protected readonly auth = inject(AuthService);
  /** Turn on when the delivery details page (step 3) is built. */
  protected readonly nextStepReady = false;
  private readonly branchId = this.context.branch()!.branchId;

  protected readonly info = toSignal(this.catalog.branchInfo(this.branchId), { initialValue: null });
  protected readonly lines = this.cart.lines;

  /** Keys of lines whose price went up or down since they were added. */
  protected readonly changed = signal<Set<string>>(new Set());
  /** False until the browser has loaded the saved cart. */
  protected readonly ready = signal(false);

  protected readonly minOrder = computed(() => this.info()?.minimumOrderAmount ?? 0);
  protected readonly short = computed(() => Math.max(0, this.minOrder() - this.cart.subtotal()));
  /** The GST % values in the cart, for the label ("GST 5%" or "GST"). */
  protected readonly taxRates = computed(() => [...new Set(this.lines().map((l) => l.taxPercent ?? 0).filter((r) => r > 0))].sort((a, b) => a - b));
  protected readonly blocked = computed(() => this.lines().some((l) => l.stock <= 0 || l.qty > l.stock));

  constructor() {
    afterNextRender(() => {
      this.ready.set(true);
      this.refreshFromShop();
    });
  }

  /** Signed out: sign in first (phone + WhatsApp code), then come back here. */
  protected continue(): void {
    if (this.blocked() || this.short() > 0) return;
    if (!this.auth.signedIn()) {
      void this.router.navigate(['/login'], { queryParams: { next: '/cart' } });
      return;
    }
    // Next: void this.router.navigate(['/checkout']);
  }

  protected key(l: CartLine): string {
    return lineKey(l.itemId, l.variantId);
  }

  /** The unit, unless it only repeats the variant name (the app copies the name into it). */
  protected unitOf(l: CartLine): string | null {
    const unit = l.unitLabel?.trim();
    return unit && unit.toLowerCase() !== l.variantName?.trim().toLowerCase() ? unit : null;
  }

  protected initial(name: string): string {
    return initialOf(name);
  }

  protected setQty(l: CartLine, qty: number): void {
    this.cart.setQty(l.itemId, l.variantId, qty);
  }

  /** Re-read every item so prices and stock match the shop right now. */
  private refreshFromShop(): void {
    const ids = [...new Set(this.lines().map((l) => l.itemId))];
    if (!ids.length) return;
    forkJoin(ids.map((id) => this.catalog.item(id).pipe(catchError(() => of(null))))).subscribe((details) => {
      const byId = new Map<number, CatalogItemDetail | null>(ids.map((id, i) => [id, details[i]]));
      const changed = new Set<string>();
      for (const l of this.lines()) {
        const d = byId.get(l.itemId);
        if (!d) {
          this.cart.refresh(l.itemId, l.variantId, { stock: 0 });
          continue;
        }
        const v = l.variantId ? d.variants.find((x) => x.id === l.variantId) : null;
        if (l.variantId && !v) {
          this.cart.refresh(l.itemId, l.variantId, { stock: 0 });
          continue;
        }
        const price = v ? v.price : d.price;
        const mrp = v ? v.mrp : d.mrp;
        const stock = v ? (v.isAvailable ? v.stock : 0) : d.stock;
        const taxPercent = (v ? v.taxPercent : d.taxPercent) ?? null;
        const taxInclusive = (v ? v.taxInclusive : d.taxInclusive) ?? false;
        if (price !== l.price) changed.add(this.key(l));
        this.cart.refresh(l.itemId, l.variantId, { price, mrp, stock, taxPercent, taxInclusive, name: d.name, variantName: v ? (variantLabels(d.name, d.variants).get(v.id) ?? v.name) : null, imageUrl: d.images[0]?.imageUrl ?? l.imageUrl });
      }
      this.changed.set(changed);
    });
  }
}
