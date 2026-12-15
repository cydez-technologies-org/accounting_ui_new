import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ShopContextService } from '../../core/shop/shop-context.service';

/** Store site (`kumarbakery.interface360.in`): lists the store's branches, each linking to its own site. */
@Component({
  selector: 'app-branch-picker',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (shop(); as shop) {
      <section class="picker">
        <h1>Choose your store</h1>
        @if (shop.branches.length) {
          <ul>
            @for (branch of shop.branches; track branch.branchId) {
              <li>
                <a [href]="context.branchUrl(branch)">
                  <span class="name">{{ branch.branchName }}</span>
                  @if (branch.city) {
                    <span class="city">{{ branch.city }}</span>
                  }
                </a>
              </li>
            }
          </ul>
        } @else {
          <p class="empty">{{ shop.storeName }} isn't taking online orders yet.</p>
        }
      </section>
    }
  `,
  styles: `
    .picker { max-width: 640px; margin: 0 auto; padding: 24px 16px; }
    h1 { font-size: 1.25rem; margin: 0 0 16px; }
    ul { list-style: none; margin: 0; padding: 0; display: grid; gap: 12px; }
    a {
      display: flex; justify-content: space-between; align-items: center; gap: 12px;
      padding: 16px; border: 1px solid var(--border); border-radius: 12px;
      color: inherit; text-decoration: none; background: var(--surface);
    }
    a:hover, a:focus-visible { border-color: var(--accent); }
    .name { font-weight: 600; }
    .city, .empty { color: var(--muted); }
  `,
})
export class BranchPickerComponent {
  protected readonly context = inject(ShopContextService);
  protected readonly shop = this.context.shop;
}
