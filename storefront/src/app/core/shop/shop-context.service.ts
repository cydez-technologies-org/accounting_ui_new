import { DOCUMENT } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, InjectionToken, TransferState, computed, inject, makeStateKey, signal } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';
import { firstValueFrom } from 'rxjs';
import { BranchStoreInfo } from '../catalog/catalog.models';
import { environment } from '../../../environments/environment';
import { currentHost } from './current-host';
import { ResolvedShop, ShopBranch, ShopContextState } from './shop.models';

/**
 * Development only: branch to show when the API can't resolve web addresses (e.g. production before the
 * website-address release). Server: `DEV_BRANCH_ID` env var (see scripts/serve-remote-api.mjs).
 * Any page: `?branchId=<id>`. Ignored in production builds.
 */
export const DEV_BRANCH_ID = new InjectionToken<number | null>('DEV_BRANCH_ID', { providedIn: 'root', factory: () => null });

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
  private readonly document = inject(DOCUMENT);

  readonly host = currentHost();
  private readonly devBranchId = this.pickDevBranch();

  /** Development only: online branches to choose from when the address isn't a known shop. */
  readonly devChoices = signal<{ branchId: number; label: string }[]>([]);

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
      const shop = this.devBranchId ? await this.shopFromBranchList(this.devBranchId) : await this.resolve();
      this.stateSignal.set({ status: 'ready', shop });
      this.setPageMeta(shop);
    } catch (error) {
      const notFound = error instanceof HttpErrorResponse ? error.status === 404 : error instanceof NotFound;
      this.stateSignal.set(notFound ? { status: 'not-found', host: this.host } : { status: 'error', host: this.host });
      if (notFound && !environment.production) await this.loadDevChoices();
    }
  }

  private resolve(): Promise<ResolvedShop> {
    return firstValueFrom(this.http.get<ResolvedShop>('/api/OnlineStore/public/resolve', { params: { host: this.host } }));
  }

  /** Builds the shop from the public store list, for APIs without the address lookup (development only). */
  private async shopFromBranchList(branchId: number): Promise<ResolvedShop> {
    const list = await firstValueFrom(this.http.get<(BranchStoreInfo & { logo: string | null; storeDescription: string | null })[]>('/api/OnlineStore/public/stores'));
    const mine = list.find((s) => s.branchId === branchId);
    if (!mine) throw new NotFound();
    const toBranch = (s: BranchStoreInfo): ShopBranch => ({ branchId: s.branchId, branchName: s.branchName, city: s.city, subdomain: '' });
    return {
      storeId: mine.storeId,
      storeName: mine.storeName,
      logoUrl: mine.logo,
      description: mine.storeDescription || null,
      bannerImageUrl: null,
      contactPhone: null,
      branch: toBranch(mine),
      branches: list.filter((s) => s.storeId === mine.storeId).map(toBranch),
    };
  }

  private async loadDevChoices(): Promise<void> {
    try {
      const list = await firstValueFrom(this.http.get<BranchStoreInfo[]>('/api/OnlineStore/public/stores'));
      this.devChoices.set(list.map((s) => ({ branchId: s.branchId, label: `${s.storeName} – ${s.branchName}` })));
    } catch {
      /* nothing to offer */
    }
  }

  private pickDevBranch(): number | null {
    if (environment.production) return null;
    // The server's choice travels to the browser in the page, so reloads without ?branchId keep the branch.
    const state = inject(TransferState);
    const key = makeStateKey<number | null>('devBranchId');
    const fromQuery = Number(new URLSearchParams(this.document.location.search).get('branchId'));
    const chosen = fromQuery || state.get(key, null) || inject(DEV_BRANCH_ID) || null;
    state.set(key, chosen);
    return chosen;
  }

  /** Link to a branch's own site. In development it stays on localhost and switches with `?host=`. */
  branchUrl(branch: ShopBranch): string {
    if (environment.production) return `https://${branch.subdomain}.${environment.baseDomain}/`;
    return branch.subdomain ? `/?host=${encodeURIComponent(branch.subdomain)}` : `/?branchId=${branch.branchId}`;
  }

  private setPageMeta(shop: ResolvedShop): void {
    const name = shop.branch ? `${shop.storeName} – ${shop.branch.branchName}` : shop.storeName;
    this.title.setTitle(name);
    if (shop.description) {
      this.meta.updateTag({ name: 'description', content: shop.description });
    }
    if (shop.logoUrl) this.setIcon(shop.logoUrl);
  }

  /** Browser tab icon: the shop's logo (index.html keeps the Interface 360 icon as the fallback). */
  private setIcon(url: string): void {
    const head = this.document.head;
    for (const rel of ['icon', 'apple-touch-icon']) {
      let link = head.querySelector<HTMLLinkElement>(`link[rel="${rel}"]`);
      if (!link) {
        link = this.document.createElement('link');
        link.rel = rel;
        head.appendChild(link);
      }
      link.removeAttribute('type');
      link.href = url;
    }
  }
}

class NotFound extends Error {}
