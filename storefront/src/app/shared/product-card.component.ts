import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { CartService } from '../core/cart/cart.service';
import { CatalogItem } from '../core/catalog/catalog.models';
import { InrPipe, initialOf } from '../core/catalog/format';

/**
 * Product tile used on every listing. Items with variants open the product page to choose one;
 * others are added straight from the tile and then show a quantity stepper.
 */
@Component({
  selector: 'app-product-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, InrPipe],
  template: `
    @let p = item();
    <article class="pcard lift zoom rv">
      <a class="pcard-img" [routerLink]="['/p', p.id]" [attr.aria-label]="p.name">
        @if (p.imageUrl) {
          <img [src]="p.imageUrl" [alt]="p.name" loading="lazy" />
        } @else {
          <span class="ph d" aria-hidden="true">{{ initial() }}</span>
        }
        @if (p.discountPercent) {
          <span class="pcard-off">{{ p.discountPercent }}% off</span>
        }
        @if (out()) {
          <span class="pcard-out">Out of stock</span>
        }
      </a>
      <div class="pcard-body">
        @if (p.categoryName) {
          <div class="eyebrow">{{ p.categoryName }}</div>
        }
        <a class="pcard-name" [routerLink]="['/p', p.id]">{{ p.name }}</a>
        @if (p.unitLabel) {
          <div class="pcard-unit">{{ p.unitLabel }}</div>
        }
      </div>
      <div class="pcard-foot">
        <div class="prices">
          @if (p.hasVariants && p.price <= 0) {
            <span class="price see">See options</span>
          } @else {
            <span class="price">@if (p.hasVariants) {<small class="from">From </small>}{{ p.price | inr }}</span>
          }
          @if (p.mrp && p.mrp > p.price) {
            <span class="mrp">{{ p.mrp | inr }}</span>
          }
        </div>
        @if (qty() > 0) {
          <div class="stepper" role="group" [attr.aria-label]="'Quantity of ' + p.name">
            <button type="button" aria-label="One less" (click)="change(-1)">−</button>
            <span aria-live="polite">{{ qty() }}</span>
            <button type="button" aria-label="One more" [disabled]="qty() >= p.stock" (click)="change(1)">+</button>
          </div>
        } @else {
          <button type="button" class="add-btn cta" [disabled]="out()" (click)="add()" [attr.aria-label]="(p.hasVariants ? 'Choose options for ' : 'Add ') + p.name">
            @if (p.hasVariants) {
              Choose
            } @else {
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="#8fd3ff" stroke-width="3" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14" /></svg>Add
            }
          </button>
        }
      </div>
    </article>
  `,
  styles: `
    :host { display: block; }
    .pcard { height: 100%; }
    .see { font-size: 16px; }
    .from { font-size: 13px; font-weight: 600; color: var(--muted); }
    .prices { display: flex; align-items: baseline; gap: 8px; flex-wrap: wrap; }
    .ph {
      display: flex; width: 100%; height: 100%; align-items: center; justify-content: center;
      font-size: 72px; font-weight: 800; color: var(--blue); background: var(--soft);
    }
  `,
})
export class ProductCardComponent {
  private readonly cart = inject(CartService);
  private readonly router = inject(Router);

  readonly item = input.required<CatalogItem>();

  protected readonly out = computed(() => this.item().stock <= 0);
  protected readonly qty = computed(() => (this.item().hasVariants ? 0 : this.cart.qtyOf(this.item().id)));
  protected readonly initial = computed(() => initialOf(this.item().name));

  protected add(): void {
    const p = this.item();
    if (p.hasVariants) {
      void this.router.navigate(['/p', p.id]);
      return;
    }
    this.cart.add({
      itemId: p.id,
      variantId: null,
      name: p.name,
      variantName: null,
      price: p.price,
      mrp: p.mrp,
      unitLabel: p.unitLabel,
      imageUrl: p.imageUrl,
      stock: p.stock,
      taxPercent: p.taxPercent ?? null,
      taxInclusive: p.taxInclusive ?? false,
    });
  }

  protected change(delta: number): void {
    const p = this.item();
    this.cart.setQty(p.id, null, this.qty() + delta);
  }
}
