import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, map, of, switchMap } from 'rxjs';
import { CatalogItem, Paged } from '../../core/catalog/catalog.models';
import { CatalogService } from '../../core/catalog/catalog.service';
import { ShopContextService } from '../../core/shop/shop-context.service';
import { ProductCardComponent } from '../../shared/product-card.component';

const PAGE_SIZE = 24;

interface Listing {
  status: 'loading' | 'ready' | 'error';
  result: Paged<CatalogItem[]> | null;
}

/** `/shop?category=&q=`: all products of the branch, optionally one category and/or a search. */
@Component({
  selector: 'app-shop',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, ProductCardComponent],
  template: `
    <section class="wrap head">
      <nav aria-label="Breadcrumb" class="crumbs"><a routerLink="/">Home</a><span aria-hidden="true">/</span><span>Products</span></nav>
      <h1 class="sec-title rise">
        @if (q()) {
          Results for <span class="hl">“{{ q() }}”</span>
        } @else if (categoryName()) {
          {{ categoryName() }}
        } @else {
          All <span class="hl">products</span>
        }
      </h1>
      <form class="search rise" role="search" (ngSubmit)="submitSearch()" style="animation-delay: 0.1s">
        <label for="shop-search" class="sr-only">Search products</label>
        <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="#58667c" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="7" /><path d="M20 20l-3.5-3.5" /></svg>
        <input id="shop-search" name="q" [(ngModel)]="draft" placeholder="Search products" autocomplete="off" />
        @if (q()) {
          <button type="button" class="clear" (click)="clearSearch()">Clear</button>
        }
        <button type="submit" class="btn btn-navy btn-sm">Search</button>
      </form>
      @if (categories().length > 1) {
        <div class="chips rise" style="animation-delay: 0.15s" role="list" aria-label="Categories">
          <button type="button" role="listitem" class="chip" [class.on]="!categoryId()" (click)="setCategory(null)">All</button>
          @for (c of categories(); track c.categoryId) {
            <button type="button" role="listitem" class="chip" [class.on]="categoryId() === c.categoryId" (click)="setCategory(c.categoryId)">
              {{ c.categoryName }} <small>{{ c.itemCount }}</small>
            </button>
          }
        </div>
      }
    </section>

    <section class="wrap body">
      @switch (listing().status) {
        @case ('loading') {
          <div class="grid">
            @for (s of [1, 2, 3, 4, 5, 6, 7, 8]; track s) {
              <div class="skeleton" style="height: 340px"></div>
            }
          </div>
        }
        @case ('error') {
          <div class="empty-state"><h2>Couldn't load products</h2><p>Please check your connection and try again.</p></div>
        }
        @default {
          @if (items().length) {
            <p class="count muted">{{ total() }} {{ total() === 1 ? 'product' : 'products' }}</p>
            <div class="grid">
              @for (p of items(); track p.id) {
                <app-product-card [item]="p" />
              }
            </div>
            @if (hasMore()) {
              <div class="more">
                <button type="button" class="btn btn-outline cta" [disabled]="loadingMore()" (click)="loadMore()">
                  {{ loadingMore() ? 'Loading…' : 'Show more' }}
                </button>
              </div>
            }
          } @else {
            <div class="empty-state">
              <h2>No products found</h2>
              <p>
                @if (q()) {
                  Nothing matches “{{ q() }}”. Try a shorter word, or browse all products.
                } @else {
                  There are no products here yet.
                }
              </p>
              @if (q() || categoryId()) {
                <a routerLink="/shop" class="btn btn-navy btn-sm" style="margin-top: 12px">See all products</a>
              }
            </div>
          }
        }
      }
    </section>
  `,
  styles: `
    .head { display: flex; flex-direction: column; gap: 22px; padding-top: 8px; padding-bottom: 32px; }
    .crumbs { display: flex; gap: 8px; font-size: 14px; color: var(--muted); a { color: var(--muted); } }
    .search { display: flex; align-items: center; gap: 10px; max-width: 640px; height: 60px; padding: 0 6px 0 20px; border-radius: 999px; background: #fff; border: 1px solid var(--line); }
    .search input { flex: 1; min-width: 0; border: none; background: transparent; font-size: 16px; outline: none; }
    .clear { border: none; background: none; color: var(--muted); font-weight: 600; cursor: pointer; }
    .count { margin: 0 0 18px; font-size: 14px; }
    .more { display: flex; justify-content: center; margin-top: 40px; }
    .body { padding-bottom: 40px; }
  `,
})
export class ShopComponent {
  private readonly catalog = inject(CatalogService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly branchId = inject(ShopContextService).branch()!.branchId;

  protected readonly categories = toSignal(this.catalog.categories(this.branchId), { initialValue: [] });

  private readonly params = toSignal(this.route.queryParamMap, { requireSync: true });
  protected readonly q = computed(() => (this.params().get('q') ?? '').trim());
  protected readonly categoryId = computed(() => Number(this.params().get('category')) || null);
  protected readonly categoryName = computed(() => this.categories().find((c) => c.categoryId === this.categoryId())?.categoryName ?? '');

  protected draft = this.q();

  /** Pages loaded with "Show more". Declared before `listing`, which resets it. */
  private readonly extra = signal<CatalogItem[]>([]);

  /** First page, reloaded whenever the query string changes. */
  protected readonly listing = toSignal(
    this.route.queryParamMap.pipe(
      switchMap((p) => {
        const q = (p.get('q') ?? '').trim();
        const categoryId = Number(p.get('category')) || null;
        this.extra.set([]);
        this.draft = q;
        return this.fetch(q, categoryId, 1).pipe(
          map((result): Listing => ({ status: 'ready', result })),
          catchError(() => of<Listing>({ status: 'error', result: null })),
        );
      }),
    ),
    { initialValue: { status: 'loading', result: null } as Listing },
  );

  private readonly page = computed(() => 1 + Math.ceil(this.extra().length / PAGE_SIZE));
  protected readonly loadingMore = signal(false);

  protected readonly items = computed(() => [...(this.listing().result?.data ?? []), ...this.extra()]);
  protected readonly total = computed(() => this.listing().result?.totalItems ?? 0);
  protected readonly hasMore = computed(() => this.items().length < this.total());

  protected loadMore(): void {
    this.loadingMore.set(true);
    this.fetch(this.q(), this.categoryId(), this.page() + 1).subscribe({
      next: (r) => {
        this.extra.update((e) => [...e, ...r.data]);
        this.loadingMore.set(false);
      },
      error: () => this.loadingMore.set(false),
    });
  }

  protected setCategory(id: number | null): void {
    void this.router.navigate([], { queryParams: { category: id }, queryParamsHandling: 'merge' });
  }

  protected submitSearch(): void {
    void this.router.navigate([], { queryParams: { q: this.draft.trim() || null }, queryParamsHandling: 'merge' });
  }

  protected clearSearch(): void {
    this.draft = '';
    void this.router.navigate([], { queryParams: { q: null }, queryParamsHandling: 'merge' });
  }

  private fetch(q: string, categoryId: number | null, page: number) {
    return q
      ? this.catalog.search(this.branchId, q, { categoryId, page, pageSize: PAGE_SIZE })
      : this.catalog.items(this.branchId, { categoryId, page, pageSize: PAGE_SIZE });
  }
}
