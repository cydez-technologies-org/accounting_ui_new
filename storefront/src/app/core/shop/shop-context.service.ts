import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';
import { currentHost } from './current-host';
import { ResolvedShop, ShopBranch, ShopContextState } from './shop.models';

/**
 * Which shop (store, and branch when the host is a branch site) this page belongs to.
 * Loaded once by the app initializer, on the server and again in the browser
 * (the second call is served from the SSR transfer cache, not the network).
 */
@Injectable({ providedIn: 'root' })
export class ShopContextService {
  private readonly http = inject(HttpClient);
  private readonly title = inject(Title);
  private readonly meta = inject(Meta);

  readonly host = currentHost();

  private readonly stateSignal = signal<ShopContextState>({ status: 'loading' });
  readonly state = this.stateSignal.asReadonly();

  readonly shop = computed(() => {
    const state = this.stateSignal();
    return state.status === 'ready' ? state.shop : null;
  });

  /** The branch this site serves; null on the store's branch-picker site. */
  readonly branch = computed(() => this.shop()?.branch ?? null);

  async load(): Promise<void> {
    try {
      const shop = await firstValueFrom(
        this.http.get<ResolvedShop>('/api/OnlineStore/public/resolve', { params: { host: this.host } }),
      );
      this.stateSignal.set({ status: 'ready', shop });
      this.setPageMeta(shop);
    } catch (error) {
      const notFound = error instanceof HttpErrorResponse && error.status === 404;
      this.stateSignal.set(notFound ? { status: 'not-found', host: this.host } : { status: 'error', host: this.host });
    }
  }

  /** Link to a branch's own site. In development it stays on localhost and switches with `?host=`. */
  branchUrl(branch: ShopBranch): string {
    return environment.production
      ? `https://${branch.subdomain}.${environment.baseDomain}/`
      : `/?host=${encodeURIComponent(branch.subdomain)}`;
  }

  private setPageMeta(shop: ResolvedShop): void {
    const name = shop.branch ? `${shop.storeName} – ${shop.branch.branchName}` : shop.storeName;
    this.title.setTitle(name);
    if (shop.description) {
      this.meta.updateTag({ name: 'description', content: shop.description });
    }
  }
}
