import { Injectable } from '@angular/core';
import { BehaviorSubject } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class SidebarService {
  private forceCollapsed$ = new BehaviorSubject<boolean>(false);

  /** Observable that layout subscribes to */
  readonly forceCollapsed = this.forceCollapsed$.asObservable();

  /** Request sidebar to collapse (e.g., POS Sales) */
  collapse() {
    this.forceCollapsed$.next(true);
  }

  /** Restore sidebar to its previous state */
  restore() {
    this.forceCollapsed$.next(false);
  }
}
