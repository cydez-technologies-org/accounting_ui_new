import { ChangeDetectionStrategy, Component, DestroyRef, afterNextRender, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { CartService } from '../../core/cart/cart.service';
import { InrPipe } from '../../core/catalog/format';
import { PayStatus } from '../../core/checkout/checkout.models';
import { CheckoutService } from '../../core/checkout/checkout.service';
import { ShopContextService } from '../../core/shop/shop-context.service';

/** How often to ask while the payment isn't confirmed, and for how long before offering a button instead. */
const ASK_EVERY_MS = 4000;
const ASK_TIMES = 30;
/** How often to look for a change by the shop once paid. */
const REFRESH_MS = 30000;

/** `/order/:reference`: waits until the server confirms the payment, then shows the order and its status. */
@Component({
  selector: 'app-order',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, InrPipe, DatePipe],
  templateUrl: './order.component.html',
  styleUrl: './order.component.scss',
})
export class OrderComponent {
  protected readonly context = inject(ShopContextService);
  private readonly auth = inject(AuthService);
  private readonly cart = inject(CartService);
  private readonly checkout = inject(CheckoutService);
  private readonly router = inject(Router);
  private readonly branchId = this.context.branch()!.branchId;
  private readonly reference = inject(ActivatedRoute).snapshot.paramMap.get('reference') ?? '';

  protected readonly status = signal<PayStatus | null>(null);
  protected readonly error = signal<string | null>(null);
  /** Still asking by itself. */
  protected readonly asking = signal(true);
  private asked = 0;
  private timer: ReturnType<typeof setTimeout> | undefined;

  protected readonly order = computed(() => this.status()?.order ?? null);
  protected readonly isPickup = computed(() => this.order()?.fulfilment === 'Pickup');
  protected readonly headline = computed(() => {
    const shop = this.context.shop()!.storeName;
    switch (this.order()?.status) {
      case 'Pending':
        return { title: 'Waiting for the shop', text: `Your payment is received. ${shop} will accept your order soon.` };
      case 'Confirmed':
        return { title: 'Order accepted', text: `${shop} accepted your order.` };
      case 'Processing':
        return { title: 'Getting your order ready', text: `${shop} is preparing your order.` };
      case 'OutForDelivery':
        return this.isPickup() ? { title: 'Ready to collect', text: 'Your order is ready at the shop.' } : { title: 'On the way', text: 'Your order is on its way to you.' };
      case 'Delivered':
        return { title: this.isPickup() ? 'Collected' : 'Delivered', text: 'Thank you for shopping with us.' };
      case 'Cancelled':
        return { title: 'Order cancelled', text: `${shop} cancelled this order. Please contact the shop about your refund.` };
      default:
        return { title: 'Order received', text: '' };
    }
  });

  constructor() {
    afterNextRender(() => {
      if (!this.auth.signedIn()) {
        void this.router.navigate(['/login'], { queryParams: { next: `/order/${this.reference}` }, replaceUrl: true });
        return;
      }
      this.ask();
    });
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected askAgain(): void {
    this.asked = 0;
    this.error.set(null);
    this.asking.set(true);
    this.ask();
  }

  private ask(): void {
    clearTimeout(this.timer);
    this.checkout.payStatus(this.reference).subscribe({
      next: (s) => {
        this.status.set(s);
        this.error.set(null);
        if (s.status === 'Paid') {
          this.asking.set(false);
          // Only the cart this payment was for; not when an old order is opened later.
          if (this.checkout.pendingPayment(this.branchId) === this.reference) {
            this.cart.clear();
            this.checkout.orderPlaced(this.branchId);
          }
          if (s.order?.status !== 'Delivered' && s.order?.status !== 'Cancelled') this.timer = setTimeout(() => this.ask(), REFRESH_MS);
        } else {
          this.later();
        }
      },
      error: (e: unknown) => {
        if (e instanceof HttpErrorResponse && e.status === 404) {
          this.asking.set(false);
          this.error.set('We could not find this order.');
        } else {
          this.later();
        }
      },
    });
  }

  private later(): void {
    if (++this.asked < ASK_TIMES) this.timer = setTimeout(() => this.ask(), ASK_EVERY_MS);
    else this.asking.set(false);
  }
}
