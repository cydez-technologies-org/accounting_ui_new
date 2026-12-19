import { ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, signal, viewChild } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { filter, of, switchMap } from 'rxjs';
import { AuthService } from './core/auth/auth.service';
import { CartService } from './core/cart/cart.service';
import { CatalogService } from './core/catalog/catalog.service';
import { clockTime } from './core/catalog/format';
import { ShopContextService } from './core/shop/shop-context.service';

@Component({
  selector: 'app-root',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, FormsModule],
  templateUrl: './app.component.html',
  styleUrl: './app.component.scss',
})
export class AppComponent {
  protected readonly context = inject(ShopContextService);
  private readonly catalog = inject(CatalogService);
  private readonly router = inject(Router);
  protected readonly cart = inject(CartService);
  protected readonly auth = inject(AuthService);
  protected readonly accountOpen = signal(false);

  protected readonly state = this.context.state;
  protected readonly shop = this.context.shop;
  protected readonly branch = this.context.branch;
  protected readonly host = this.context.host;

  protected readonly info = toSignal(
    toObservable(this.branch).pipe(switchMap((b) => (b ? this.catalog.branchInfo(b.branchId) : of(null)))),
    { initialValue: null },
  );

  protected readonly hours = computed(() => {
    const i = this.info();
    return i?.storeOpenTime && i.storeCloseTime ? `${clockTime(i.storeOpenTime)} – ${clockTime(i.storeCloseTime)}` : '';
  });

  protected readonly otherBranches = computed(() => {
    const shop = this.shop();
    return shop ? shop.branches.filter((b) => b.branchId !== shop.branch?.branchId) : [];
  });

  protected readonly branchMenuOpen = signal(false);
  protected readonly searchOpen = signal(false);
  protected readonly bump = signal(false);
  protected query = '';

  private readonly searchInput = viewChild<ElementRef<HTMLInputElement>>('searchInput');

  constructor() {
    // Close menus when the page changes.
    this.router.events.pipe(filter((e) => e instanceof NavigationEnd)).subscribe(() => {
      this.branchMenuOpen.set(false);
      this.searchOpen.set(false);
      this.accountOpen.set(false);
    });

    // Small bounce on the cart badge whenever something is added.
    let first = true;
    effect(() => {
      this.cart.addedTick();
      if (first) {
        first = false;
        return;
      }
      this.bump.set(false);
      setTimeout(() => this.bump.set(true));
    });

    effect(() => {
      if (this.searchOpen()) setTimeout(() => this.searchInput()?.nativeElement.focus());
    });
  }

  /** Come back to this page after signing in from the header. */
  protected currentUrl(): string {
    const url = this.router.url;
    return url.startsWith('/login') ? '/' : url;
  }

  protected signOut(): void {
    this.auth.signOut();
    this.accountOpen.set(false);
  }

  protected firstName(): string {
    return (this.auth.session()?.fullName ?? '').trim().split(/\s+/)[0] || 'Account';
  }

  protected search(): void {
    const q = this.query.trim();
    void this.router.navigate(['/shop'], { queryParams: q ? { q } : {} });
  }
}
