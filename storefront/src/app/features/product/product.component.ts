import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, map, of, switchMap } from 'rxjs';
import { CartService } from '../../core/cart/cart.service';
import { CatalogItemDetail, CatalogVariant, DeliveryRule } from '../../core/catalog/catalog.models';
import { CatalogService } from '../../core/catalog/catalog.service';
import { InrPipe, initialOf, variantLabels } from '../../core/catalog/format';
import { ShopContextService } from '../../core/shop/shop-context.service';
import { ProductCardComponent } from '../../shared/product-card.component';

type Load = { status: 'loading' } | { status: 'ready'; item: CatalogItemDetail } | { status: 'missing' };

/** `/p/:id`: one product with photos, options, quantity, delivery options and related items. */
@Component({
  selector: 'app-product',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, InrPipe, ProductCardComponent],
  templateUrl: './product.component.html',
  styleUrl: './product.component.scss',
})
export class ProductComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly catalog = inject(CatalogService);
  private readonly cart = inject(CartService);
  private readonly title = inject(Title);
  protected readonly context = inject(ShopContextService);
  private readonly branchId = this.context.branch()!.branchId;

  protected readonly load = toSignal(
    this.route.paramMap.pipe(
      map((p) => Number(p.get('id'))),
      switchMap((id) =>
        this.catalog.item(id).pipe(
          map((item): Load => ({ status: 'ready', item })),
          catchError(() => of<Load>({ status: 'missing' })),
        ),
      ),
    ),
    { initialValue: { status: 'loading' } as Load },
  );

  protected readonly item = computed(() => {
    const l = this.load();
    return l.status === 'ready' ? l.item : null;
  });

  private readonly allItems = toSignal(this.catalog.allItems(this.branchId).pipe(catchError(() => of([]))), { initialValue: [] });
  protected readonly rules = toSignal(this.catalog.deliveryRules(this.branchId), { initialValue: [] as DeliveryRule[] });

  /** The list entry for this item: gives its category for the breadcrumb and related items. */
  private readonly listEntry = computed(() => this.allItems().find((i) => i.id === this.item()?.id) ?? null);
  protected readonly categoryName = computed(() => this.listEntry()?.categoryName ?? '');
  protected readonly categoryId = computed(() => this.listEntry()?.categoryId ?? null);
  protected readonly related = computed(() => {
    const entry = this.listEntry();
    if (!entry) return [];
    const same = this.allItems().filter((i) => i.id !== entry.id && i.categoryId === entry.categoryId);
    const rest = this.allItems().filter((i) => i.id !== entry.id && i.categoryId !== entry.categoryId);
    return [...same, ...rest].slice(0, 4);
  });

  protected readonly variants = computed(() => this.item()?.variants ?? []);
  /** Variant names a shopper can tell apart (see `variantLabels`). */
  protected readonly labels = computed(() => variantLabels(this.item()?.name ?? '', this.variants()));
  protected readonly variantId = signal<number | null>(null);
  protected readonly variant = computed<CatalogVariant | null>(() => this.variants().find((v) => v.id === this.variantId()) ?? null);

  protected readonly photo = signal(0);
  protected readonly qty = signal(1);
  protected readonly added = signal(false);

  /** Price, MRP and stock of what is selected: the chosen variant, or the item itself. */
  protected readonly price = computed(() => this.variant()?.price ?? this.item()?.price ?? 0);
  protected readonly taxPercent = computed(() => (this.variant() ? this.variant()!.taxPercent : this.item()?.taxPercent) ?? 0);
  protected readonly taxInclusive = computed(() => (this.variant() ? this.variant()!.taxInclusive : this.item()?.taxInclusive) ?? true);
  protected readonly mrp = computed(() => (this.variant() ? this.variant()!.mrp : this.item()?.mrp) ?? null);
  protected readonly stock = computed(() => this.variant()?.stock ?? this.item()?.stock ?? 0);
  protected readonly unit = computed(() => {
    const v = this.variant();
    // The app copies the variant name into its unit label; don't show "Per Medium".
    const own = v?.unitLabel?.trim() && v.unitLabel.trim().toLowerCase() !== v.name.trim().toLowerCase() ? v.unitLabel.trim() : '';
    return own || this.item()?.unitLabel || '';
  });
  protected readonly discount = computed(() => {
    const mrp = this.mrp();
    return mrp && mrp > this.price() ? Math.round((1 - this.price() / mrp) * 100) : 0;
  });
  protected readonly needsVariant = computed(() => this.variants().length > 0 && !this.variant());
  protected readonly inCart = computed(() => {
    const item = this.item();
    return item ? this.cart.qtyOf(item.id, this.variantId()) : 0;
  });

  protected readonly paragraphs = computed(() =>
    (this.item()?.description ?? '').split(/\n\s*\n|\r?\n/).map((p) => p.trim()).filter(Boolean),
  );

  constructor() {
    // New product: reset choices; pick the first in-stock variant; set the tab title.
    effect(() => {
      const item = this.item();
      this.photo.set(0);
      this.qty.set(1);
      this.added.set(false);
      const first = item?.variants.find((v) => v.isAvailable && v.stock > 0) ?? item?.variants[0] ?? null;
      this.variantId.set(first?.id ?? null);
      const shop = this.context.shop();
      if (item && shop) this.title.setTitle(`${item.name} · ${shop.storeName}`);
    });
  }

  protected initial(name: string): string {
    return initialOf(name);
  }

  protected step(delta: number): void {
    const max = Math.max(1, Math.floor(this.stock()));
    this.qty.set(Math.min(max, Math.max(1, this.qty() + delta)));
  }

  protected addToCart(goToCart = false): void {
    const item = this.item();
    if (!item || this.needsVariant() || this.stock() <= 0) return;
    const v = this.variant();
    this.cart.add(
      {
        itemId: item.id,
        variantId: v?.id ?? null,
        name: item.name,
        variantName: v ? (this.labels().get(v.id) ?? v.name) : null,
        price: this.price(),
        mrp: this.mrp(),
        unitLabel: this.unit() || null,
        imageUrl: item.images[0]?.imageUrl ?? null,
        stock: this.stock(),
        taxPercent: (v ? v.taxPercent : item.taxPercent) ?? null,
        taxInclusive: (v ? v.taxInclusive : item.taxInclusive) ?? false,
      },
      this.qty(),
    );
    if (goToCart) {
      void this.router.navigate(['/cart']);
    } else {
      this.added.set(true);
      setTimeout(() => this.added.set(false), 4000);
    }
  }

  protected methodLabel(r: DeliveryRule): string {
    return r.deliveryMethod === 'Courier' ? 'Courier' : 'Local delivery';
  }

  protected coverage(r: DeliveryRule): string {
    if (r.coverageType === 'Radius') return `Around ${r.areaName}`;
    if (r.coverageType === 'State') return r.states.length <= 3 ? `To ${r.states.join(', ')}` : `To ${r.states.length} states`;
    return 'Anywhere in India';
  }
}
