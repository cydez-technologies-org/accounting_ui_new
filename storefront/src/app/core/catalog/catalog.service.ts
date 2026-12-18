import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, map, of, shareReplay } from 'rxjs';
import {
  BranchStoreInfo,
  CatalogGroup,
  CatalogItem,
  CatalogItemDetail,
  DeliveryRule,
  Paged,
  PublicCategory,
} from './catalog.models';

/** Read-only calls to the backend's public (no login) catalog and store endpoints. */
@Injectable({ providedIn: 'root' })
export class CatalogService {
  private readonly http = inject(HttpClient);
  private readonly cache = new Map<string, Observable<unknown>>();

  categories(branchId: number): Observable<PublicCategory[]> {
    return this.cached(`cats:${branchId}`, () =>
      this.http.get<PublicCategory[]>(`/api/OnlineCatalog/public/categories/${branchId}`).pipe(catchError(() => of([]))),
    );
  }

  /** Items of a branch, flattened, each tagged with its category. */
  items(branchId: number, opts: { categoryId?: number | null; page?: number; pageSize?: number } = {}): Observable<Paged<CatalogItem[]>> {
    let params = new HttpParams().set('page', opts.page ?? 1).set('pageSize', opts.pageSize ?? 24);
    if (opts.categoryId) params = params.set('categoryId', opts.categoryId);
    return this.http.get<Paged<CatalogGroup[]>>(`/api/OnlineCatalog/public/items/${branchId}`, { params }).pipe(
      map((res) => ({
        ...res,
        data: res.data.flatMap((g) => g.items.map((i) => ({ ...i, categoryId: g.categoryId, categoryName: g.categoryName }))),
      })),
    );
  }

  /** Up to the first 100 items of the branch, cached for the visit: feeds the home page and "related" lists. */
  allItems(branchId: number): Observable<CatalogItem[]> {
    return this.cached(`all:${branchId}`, () => this.items(branchId, { pageSize: 100 }).pipe(map((r) => r.data)));
  }

  search(branchId: number, q: string, opts: { categoryId?: number | null; page?: number; pageSize?: number } = {}): Observable<Paged<CatalogItem[]>> {
    let params = new HttpParams().set('q', q).set('page', opts.page ?? 1).set('pageSize', opts.pageSize ?? 24);
    if (opts.categoryId) params = params.set('categoryId', opts.categoryId);
    return this.http.get<Paged<CatalogItem[]>>(`/api/OnlineCatalog/public/items/${branchId}/search`, { params });
  }

  item(id: number): Observable<CatalogItemDetail> {
    return this.http.get<CatalogItemDetail>(`/api/OnlineCatalog/public/item/${id}`);
  }

  /** Online-store settings (hours, minimum order, payment) of one branch; null if it isn't listed. */
  branchInfo(branchId: number): Observable<BranchStoreInfo | null> {
    return this.cached(`info:${branchId}`, () =>
      this.http.get<BranchStoreInfo[]>('/api/OnlineStore/public/stores').pipe(
        map((list) => list.find((s) => s.branchId === branchId) ?? null),
        catchError(() => of(null)),
      ),
    );
  }

  deliveryRules(branchId: number): Observable<DeliveryRule[]> {
    return this.cached(`rules:${branchId}`, () =>
      this.http.get<DeliveryRule[]>(`/api/OnlineStore/public/delivery-areas/${branchId}`).pipe(catchError(() => of([]))),
    );
  }

  private cached<T>(key: string, load: () => Observable<T>): Observable<T> {
    let hit = this.cache.get(key) as Observable<T> | undefined;
    if (!hit) {
      hit = load().pipe(shareReplay(1));
      this.cache.set(key, hit);
    }
    return hit;
  }
}
