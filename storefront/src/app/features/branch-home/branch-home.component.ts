import { ChangeDetectionStrategy, Component, DestroyRef, afterNextRender, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink } from '@angular/router';
import { catchError, filter, of, startWith } from 'rxjs';
import { CatalogItem } from '../../core/catalog/catalog.models';
import { CatalogService } from '../../core/catalog/catalog.service';
import { ShopContextService } from '../../core/shop/shop-context.service';
import { ProductCardComponent } from '../../shared/product-card.component';

interface CategoryTile {
  categoryId: number;
  categoryName: string;
  itemCount: number;
  imageUrl: string | null;
}

const TILE_COLOURS = ['#e7f0ff', '#eaf2ff', '#eef2f8', '#dce6f5'];

/** Home page of a branch site: hero, categories, deals, popular items and how ordering works. */
@Component({
  selector: 'app-branch-home',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, ProductCardComponent],
  templateUrl: './branch-home.component.html',
  styleUrl: './branch-home.component.scss',
})
export class BranchHomeComponent {
  private readonly context = inject(ShopContextService);
  private readonly catalog = inject(CatalogService);

  protected readonly shop = this.context.shop;
  protected readonly branch = this.context.branch;
  private readonly branchId = this.branch()!.branchId;

  private readonly info = toSignal(this.catalog.branchInfo(this.branchId), { initialValue: null });
  private readonly rules = toSignal(this.catalog.deliveryRules(this.branchId), { initialValue: [] });
  private readonly categories = toSignal(this.catalog.categories(this.branchId), { initialValue: [] });

  /** null while loading. One page of up to 100 items drives every section of the home page. */
  protected readonly items = toSignal(
    this.catalog.allItems(this.branchId).pipe(
      catchError(() => of([] as CatalogItem[])),
    ),
    { initialValue: null },
  );

  protected readonly heroImage = computed(() => this.shop()?.bannerImageUrl || '/images/hero-shop.jpg');

  protected readonly deliveryText = computed(() => {
    const rules = this.rules();
    const local = rules.find((r) => r.deliveryMethod === 'LocalDelivery' && r.coverageType === 'Radius');
    if (local?.deliveryTimeText) return `Arrives in ${local.deliveryTimeText}`;
    if (rules[0]?.deliveryTimeText) return `Arrives in ${rules[0].deliveryTimeText}`;
    const mins = this.info()?.estimatedDeliveryMinutes;
    return mins ? `In about ${mins} minutes` : 'Delivery or pickup';
  });

  protected readonly tiles = computed<CategoryTile[]>(() => {
    const items = this.items() ?? [];
    return this.categories().map((c) => ({
      ...c,
      imageUrl: items.find((i) => i.categoryId === c.categoryId && i.imageUrl)?.imageUrl ?? null,
    }));
  });

  protected readonly deals = computed(() =>
    (this.items() ?? [])
      .filter((i) => (i.discountPercent ?? 0) > 0 && i.stock > 0)
      .sort((a, b) => (b.discountPercent ?? 0) - (a.discountPercent ?? 0))
      .slice(0, 8),
  );

  protected readonly tab = signal<number | null>(null);
  protected readonly popular = computed(() => {
    const tab = this.tab();
    return (this.items() ?? []).filter((i) => tab === null || i.categoryId === tab).slice(0, 12);
  });

  constructor() {
    // Jump to #categories / #how. Done here rather than by the router so it also works
    // on first load, when coming from another page, and with the desktop zoom.
    const router = inject(Router);
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => {
      router.events.pipe(filter((e) => e instanceof NavigationEnd), startWith(null), takeUntilDestroyed(destroyRef)).subscribe(() => {
        const id = router.parseUrl(router.url).fragment;
        if (!id) return;
        const go = (behavior: ScrollBehavior) => document.getElementById(id)?.scrollIntoView({ behavior, block: 'start' });
        setTimeout(() => go('smooth'), 50);
        // Arriving from another page, the router's own scroll-to-top can cut the smooth scroll short: finish it.
        setTimeout(() => {
          const top = document.getElementById(id)?.getBoundingClientRect().top ?? 0;
          if (Math.abs(top) > 8) go('auto');
        }, 900);
      });
    });
  }

  protected tileColour(i: number): string {
    return TILE_COLOURS[i % TILE_COLOURS.length];
  }
}
