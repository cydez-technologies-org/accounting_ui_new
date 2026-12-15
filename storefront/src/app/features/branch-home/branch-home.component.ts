import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ShopContextService } from '../../core/shop/shop-context.service';

/** Branch site (`kumarbakery-thrissur.interface360.in`). Product listing comes next; this is the landing shell. */
@Component({
  selector: 'app-branch-home',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (shop(); as shop) {
      @if (shop.bannerImageUrl) {
        <img class="banner" [src]="shop.bannerImageUrl" [alt]="shop.storeName" />
      }
      <section class="intro">
        @if (shop.description) {
          <p>{{ shop.description }}</p>
        }
        @if (shop.contactPhone) {
          <p class="contact">Call <a [href]="'tel:' + shop.contactPhone">{{ shop.contactPhone }}</a></p>
        }
      </section>
      <section class="products">
        <p class="placeholder">Products will appear here.</p>
      </section>
    }
  `,
  styles: `
    .banner { display: block; width: 100%; max-height: 240px; object-fit: cover; }
    .intro, .products { max-width: 960px; margin: 0 auto; padding: 16px; }
    .contact, .placeholder { color: var(--muted); }
    .contact a { color: var(--accent); }
  `,
})
export class BranchHomeComponent {
  protected readonly shop = inject(ShopContextService).shop;
}
