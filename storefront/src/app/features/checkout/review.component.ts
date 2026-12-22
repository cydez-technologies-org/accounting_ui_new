import { ChangeDetectionStrategy, Component, afterNextRender, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { CartService, lineKey } from '../../core/cart/cart.service';
import { InrPipe, initialOf } from '../../core/catalog/format';
import { CheckoutService } from '../../core/checkout/checkout.service';
import { BuyerAddress, CheckoutQuote, QuoteLine } from '../../core/checkout/checkout.models';
import { ShopContextService } from '../../core/shop/shop-context.service';

/**
 * `/checkout/review`: step 4. The server prices the cart with the chosen delivery or pickup
 * (`POST /api/StorefrontCheckout/quote`) and the shopper checks everything before ordering.
 * Placing the order waits for the payment decision (`orderingOpen`).
 */
@Component({
  selector: 'app-review',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, InrPipe],
  templateUrl: './review.component.html',
  styleUrl: './review.component.scss',
})
export class ReviewComponent {
  protected readonly cart = inject(CartService);
  protected readonly context = inject(ShopContextService);
  private readonly auth = inject(AuthService);
  private readonly checkout = inject(CheckoutService);
  private readonly router = inject(Router);
  private readonly branchId = this.context.branch()!.branchId;

  /** Turn on once payment for online orders is decided and the place-order endpoint exists. */
  protected readonly orderingOpen = false;

  protected readonly quote = signal<CheckoutQuote | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected note = '';

  protected readonly isPickup = computed(() => this.quote()?.fulfilment === 'Pickup');
  protected readonly fee = computed(() => {
    const q = this.quote();
    return q ? q.deliveryFee + q.handlingFee : 0;
  });
  /** Lines the shopper must fix in the cart (out of stock, no longer sold…). */
  protected readonly badLines = computed(() => this.quote()?.lines.filter((l) => l.problem) ?? []);
  protected readonly taxRates = computed(() => [...new Set((this.quote()?.lines ?? []).filter((l) => !l.problem && l.taxPercent > 0).map((l) => l.taxPercent))].sort((a, b) => a - b));

  constructor() {
    afterNextRender(() => {
      if (!this.auth.signedIn()) {
        void this.router.navigate(['/login'], { queryParams: { next: '/checkout/review' }, replaceUrl: true });
        return;
      }
      if (!this.cart.lines().length) {
        void this.router.navigate(['/cart'], { replaceUrl: true });
        return;
      }
      if (!this.checkout.choice(this.branchId)) {
        void this.router.navigate(['/checkout'], { replaceUrl: true });
        return;
      }
      this.note = this.checkout.note(this.branchId);
      this.load();
    });
  }

  protected load(): void {
    const choice = this.checkout.choice(this.branchId);
    if (!choice) return;
    this.loading.set(true);
    this.error.set(null);
    this.checkout
      .quote({
        branchId: this.branchId,
        fulfilment: choice.mode === 'pickup' ? 'Pickup' : 'Delivery',
        addressId: choice.mode === 'delivery' ? choice.addressId : null,
        deliveryAreaId: choice.mode === 'delivery' ? choice.ruleId : null,
        lines: this.cart.lines().map((l) => ({ catalogItemId: l.itemId, variantId: l.variantId, quantity: l.qty })),
      })
      .subscribe({
        next: (q) => {
          this.quote.set(q);
          this.loading.set(false);
          this.syncCart(q);
        },
        error: (e: unknown) => {
          this.loading.set(false);
          this.error.set(e instanceof HttpErrorResponse && typeof e.error?.message === 'string' ? e.error.message : "Couldn't check your order with the shop. Please try again.");
        },
      });
  }

  protected saveNote(): void {
    this.checkout.saveNote(this.branchId, this.note.trim());
  }

  protected placeOrder(): void {
    if (!this.orderingOpen || !this.quote()?.isValid) return;
    this.saveNote();
    // Next: POST the order, then go to its status page.
  }

  /** The website's own label for the variant ("Option 2" when the shop named every variant the same). */
  protected variantOf(l: QuoteLine): string | null {
    const mine = this.cart.lines().find((c) => lineKey(c.itemId, c.variantId) === lineKey(l.catalogItemId, l.variantId));
    return mine?.variantName ?? l.variantLabel;
  }

  protected unitOf(l: QuoteLine): string | null {
    const unit = l.unitLabel?.trim();
    const variant = this.variantOf(l)?.trim().toLowerCase();
    return unit && unit.toLowerCase() !== variant && unit.toLowerCase() !== l.variantLabel?.trim().toLowerCase() ? unit : null;
  }

  protected initial(name: string): string {
    return initialOf(name);
  }

  protected oneLine(a: BuyerAddress): string {
    return [a.houseFlatFloor, a.buildingStreet, a.areaLocality, a.city, a.state, a.pincode].filter((p) => p && p.trim()).join(', ');
  }

  protected methodName(m: string | null): string {
    return m === 'Courier' ? 'Courier' : 'Delivery by the shop';
  }

  /**
   * Keep the browser cart in step with the shop's current prices and stock. Lines whose price or stock
   * the server couldn't work out (choose an option, no price yet) are left as they are; the review shows
   * what to fix. An item no longer sold online is marked out of stock so the cart asks to remove it.
   */
  private syncCart(q: CheckoutQuote): void {
    for (const l of q.lines) {
      switch (l.problemCode) {
        case 'Unavailable':
          this.cart.refresh(l.catalogItemId, l.variantId, { stock: 0 });
          break;
        case 'ChooseOption':
        case 'NoPrice':
          break;
        default:
          this.cart.refresh(l.catalogItemId, l.variantId, { price: l.unitPrice, mrp: l.mrp, stock: l.stock, taxPercent: l.taxPercent, taxInclusive: l.taxInclusive });
      }
    }
  }
}
