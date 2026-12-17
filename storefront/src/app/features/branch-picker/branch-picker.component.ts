import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ShopContextService } from '../../core/shop/shop-context.service';

/**
 * Store site (`kumarbakery.interface360.in`): the store's branches, each linking to its own site.
 * Stock, prices and delivery are per branch, so shopping happens on a branch site.
 */
@Component({
  selector: 'app-branch-picker',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (shop(); as shop) {
      <section class="wrap picker">
        <span class="pill pill-soft rise">{{ shop.storeName }}</span>
        <h1 class="sec-title rise" style="animation-delay: 0.1s">Choose your <span class="hl">nearest branch</span></h1>
        <p class="lead rise" style="animation-delay: 0.15s">Each branch has its own stock, prices and delivery area. Pick the one closest to you to start shopping.</p>
        @if (shop.branches.length) {
          <div class="list">
            @for (branch of shop.branches; track branch.branchId; let i = $index) {
              <a class="branch lift rise" [href]="context.branchUrl(branch)" [style.animation-delay]="0.2 + i * 0.06 + 's'">
                <span class="ico" aria-hidden="true">
                  <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="#0b1b3a" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 21s-7-6.2-7-11.5A7 7 0 0 1 19 9.5C19 14.8 12 21 12 21z" /><circle cx="12" cy="9.5" r="2.5" /></svg>
                </span>
                <span class="names">
                  <span class="d name">{{ branch.branchName }}</span>
                  @if (branch.city) {
                    <span class="city">{{ branch.city }}</span>
                  }
                </span>
                <span class="go" aria-hidden="true">→</span>
              </a>
            }
          </div>
        } @else {
          <div class="empty-state"><h2>Not taking online orders yet</h2><p>{{ shop.storeName }} will open its online store soon.</p></div>
        }
      </section>
    }
  `,
  styles: `
    .picker { max-width: 760px; display: flex; flex-direction: column; align-items: flex-start; gap: 20px; padding-top: 48px; padding-bottom: 48px; }
    .lead { margin: 0 0 12px; font-size: 18px; line-height: 1.6; color: var(--muted); }
    .list { width: 100%; display: grid; gap: 14px; }
    .branch { display: flex; align-items: center; gap: 18px; padding: 20px 24px; border-radius: 26px; background: #fff; box-shadow: var(--shadow); }
    .ico { width: 52px; height: 52px; flex: none; border-radius: 18px; background: var(--sky); display: flex; align-items: center; justify-content: center; }
    .names { flex: 1; display: flex; flex-direction: column; }
    .name { font-size: 22px; font-weight: 700; }
    .city { font-size: 14px; color: var(--muted); }
    .go { width: 46px; height: 46px; border-radius: 999px; background: var(--navy); color: #fff; display: flex; align-items: center; justify-content: center; font-size: 20px; }
  `,
})
export class BranchPickerComponent {
  protected readonly context = inject(ShopContextService);
  protected readonly shop = this.context.shop;
}
