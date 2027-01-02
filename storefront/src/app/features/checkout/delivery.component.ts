import { ChangeDetectionStrategy, Component, afterNextRender, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { AuthService } from '../../core/auth/auth.service';
import { CartService } from '../../core/cart/cart.service';
import { CatalogService } from '../../core/catalog/catalog.service';
import { InrPipe } from '../../core/catalog/format';
import { CheckoutService } from '../../core/checkout/checkout.service';
import { BuyerAddress, BuyerAddressInput, DeliveryOption, DeliveryOptions, INDIAN_STATES } from '../../core/checkout/checkout.models';
import { ShopContextService } from '../../core/shop/shop-context.service';

type Mode = 'delivery' | 'pickup';

interface AddressForm {
  receiverName: string;
  receiverPhone: string;
  houseFlatFloor: string;
  buildingStreet: string;
  areaLocality: string;
  city: string;
  state: string;
  pincode: string;
  saveAs: string;
  deliveryInstructions: string;
  latitude: number | null;
  longitude: number | null;
}

/**
 * `/checkout`: step 3 of checkout. The shopper picks home delivery (a saved or new address, then the
 * shop's delivery method that covers it) or store pickup. Needs sign-in and a non-empty cart.
 */
@Component({
  selector: 'app-delivery',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, InrPipe],
  templateUrl: './delivery.component.html',
  styleUrl: './delivery.component.scss',
})
export class DeliveryComponent {
  protected readonly cart = inject(CartService);
  protected readonly context = inject(ShopContextService);
  protected readonly auth = inject(AuthService);
  private readonly checkout = inject(CheckoutService);
  private readonly catalog = inject(CatalogService);
  private readonly router = inject(Router);
  private readonly branchId = this.context.branch()!.branchId;

  protected readonly states = INDIAN_STATES;
  protected readonly saveAsChoices = ['Home', 'Work', 'Other'];

  private readonly info = toSignal(this.catalog.branchInfo(this.branchId), { initialValue: null });

  protected readonly ready = signal(false);
  protected readonly loadError = signal<string | null>(null);
  protected readonly mode = signal<Mode>('delivery');

  /** Pickup and "does the shop deliver at all", before an address is chosen. */
  protected readonly base = signal<DeliveryOptions | null>(null);

  protected readonly addresses = signal<BuyerAddress[]>([]);
  protected readonly selectedId = signal<number | null>(null);
  protected readonly selected = computed(() => this.addresses().find((a) => a.id === this.selectedId()) ?? null);

  /** Delivery options for the selected address. */
  protected readonly options = signal<DeliveryOptions | null>(null);
  protected readonly optionsLoading = signal(false);
  protected readonly ruleId = signal<number | null>(null);
  protected readonly rule = computed<DeliveryOption | null>(() => this.options()?.delivery.find((o) => o.ruleId === this.ruleId()) ?? null);

  /** Address form: null when closed, `id` null for a new address. */
  protected readonly editing = signal<{ id: number | null } | null>(null);
  protected form: AddressForm = this.blankForm();
  protected readonly saving = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly tried = signal(false);
  protected readonly locating = signal(false);
  protected readonly locateError = signal<string | null>(null);

  protected readonly pickupOffered = computed(() => !!this.base()?.pickup);
  protected readonly deliveryOffered = computed(() => !!this.base()?.hasDeliveryRules);

  protected readonly fee = computed(() => {
    if (this.mode() === 'pickup') return 0;
    const r = this.rule();
    return r ? r.deliveryCharge + r.handlingFee : null;
  });
  protected readonly total = computed(() => this.cart.total() + (this.fee() ?? 0));
  protected readonly taxRates = computed(() => [...new Set(this.cart.lines().map((l) => l.taxPercent ?? 0).filter((r) => r > 0))].sort((a, b) => a - b));

  /**
   * Set when the shop delivers to this address but the cart is below every option's minimum, so no
   * option can be picked: the lowest minimum, and how much more the shopper has to add.
   */
  protected readonly belowMinimum = computed(() => {
    const delivery = this.options()?.delivery ?? [];
    if (this.mode() !== 'delivery' || this.editing() || !delivery.length || delivery.some((d) => d.meetsMinimum)) return null;
    const minimum = Math.min(...delivery.map((d) => d.minimumOrderAmount));
    return { minimum, more: Math.max(0, minimum - this.cart.subtotal()) };
  });

  /** Everything needed for the next step is chosen. */
  protected readonly complete = computed(() => {
    if (this.mode() === 'pickup') return this.pickupOffered();
    const r = this.rule();
    return !!this.selected() && !!r && r.meetsMinimum && !this.editing();
  });

  constructor() {
    afterNextRender(() => {
      if (!this.auth.signedIn()) {
        void this.router.navigate(['/login'], { queryParams: { next: '/checkout' }, replaceUrl: true });
        return;
      }
      if (!this.cart.lines().length) {
        void this.router.navigate(['/cart'], { replaceUrl: true });
        return;
      }
      this.load();
    });
  }

  protected setMode(m: Mode): void {
    this.mode.set(m);
    this.saveChoice();
  }

  protected select(a: BuyerAddress): void {
    if (this.selectedId() === a.id) return;
    this.selectedId.set(a.id);
    this.loadOptions();
  }

  protected pickRule(o: DeliveryOption): void {
    this.ruleId.set(o.ruleId);
    this.saveChoice();
  }

  protected hasLocal(o: DeliveryOptions): boolean {
    return o.delivery.some((d) => d.deliveryMethod === 'LocalDelivery');
  }

  protected methodName(m: string): string {
    return m === 'Courier' ? 'Courier' : 'Delivery by the shop';
  }

  protected oneLine(a: BuyerAddress): string {
    return [a.houseFlatFloor, a.buildingStreet, a.areaLocality, a.city, a.state, a.pincode].filter((p) => p && p.trim()).join(', ');
  }

  // ── Address form ────────────────────────────────────

  protected addNew(): void {
    this.form = this.blankForm();
    this.formError.set(null);
    this.tried.set(false);
    this.locateError.set(null);
    this.editing.set({ id: null });
  }

  protected edit(a: BuyerAddress, ev?: Event): void {
    ev?.stopPropagation();
    this.form = {
      receiverName: a.receiverName,
      receiverPhone: a.receiverPhone,
      houseFlatFloor: a.houseFlatFloor,
      buildingStreet: a.buildingStreet ?? '',
      areaLocality: a.areaLocality,
      city: a.city ?? '',
      state: a.state ?? '',
      pincode: a.pincode ?? '',
      saveAs: a.saveAs || 'Home',
      deliveryInstructions: a.deliveryInstructions ?? '',
      latitude: a.latitude,
      longitude: a.longitude,
    };
    this.formError.set(null);
    this.tried.set(false);
    this.locateError.set(null);
    this.editing.set({ id: a.id });
  }

  protected cancelEdit(): void {
    this.editing.set(null);
  }

  protected phoneOk(): boolean {
    return /^[6-9]\d{9}$/.test(tenDigits(this.form.receiverPhone));
  }

  protected pinOk(): boolean {
    return /^[1-9]\d{5}$/.test(this.form.pincode.trim());
  }

  private formValid(): boolean {
    const f = this.form;
    return !!(f.receiverName.trim() && this.phoneOk() && f.houseFlatFloor.trim() && f.areaLocality.trim() && f.city.trim() && f.state && this.pinOk());
  }

  /** Browser location, so the shop's "within N km" delivery rules can be checked. */
  protected useLocation(): void {
    if (typeof navigator === 'undefined' || !navigator.geolocation) {
      this.locateError.set("This browser can't share your location.");
      return;
    }
    this.locating.set(true);
    this.locateError.set(null);
    navigator.geolocation.getCurrentPosition(
      (p) => {
        this.form = { ...this.form, latitude: round6(p.coords.latitude), longitude: round6(p.coords.longitude) };
        this.locating.set(false);
      },
      (e) => {
        this.locating.set(false);
        this.locateError.set(e.code === e.PERMISSION_DENIED ? 'Location is blocked. Allow it in your browser settings and try again.' : "Couldn't get your location. Please try again.");
      },
      { enableHighAccuracy: true, timeout: 15000, maximumAge: 60000 },
    );
  }

  protected clearLocation(): void {
    this.form = { ...this.form, latitude: null, longitude: null };
  }

  protected saveAddress(): void {
    this.tried.set(true);
    if (!this.formValid() || this.saving()) return;
    const f = this.form;
    const editing = this.editing();
    const existing = editing?.id ? this.addresses().find((a) => a.id === editing.id) : null;
    const body: BuyerAddressInput = {
      receiverName: f.receiverName.trim(),
      receiverPhone: tenDigits(f.receiverPhone),
      houseFlatFloor: f.houseFlatFloor.trim(),
      buildingStreet: f.buildingStreet.trim() || null,
      areaLocality: f.areaLocality.trim(),
      city: f.city.trim(),
      state: f.state,
      pincode: f.pincode.trim(),
      latitude: f.latitude,
      longitude: f.longitude,
      saveAs: f.saveAs,
      deliveryInstructions: f.deliveryInstructions.trim() || null,
      isDefault: existing ? existing.isDefault : this.addresses().length === 0,
    };
    this.saving.set(true);
    this.formError.set(null);
    const done = (id: number) => {
      this.saving.set(false);
      this.editing.set(null);
      this.reloadAddresses(id);
    };
    const fail = (e: unknown) => {
      this.saving.set(false);
      this.formError.set(messageOf(e, "Couldn't save the address. Please try again."));
    };
    if (existing) {
      this.checkout.updateAddress(existing.id, body).subscribe({ next: () => done(existing.id), error: fail });
    } else {
      this.checkout.createAddress(body).subscribe({ next: (a) => done(a.id), error: fail });
    }
  }

  protected deleteAddress(): void {
    const id = this.editing()?.id;
    if (!id || this.saving()) return;
    this.saving.set(true);
    this.checkout.deleteAddress(id).subscribe({
      next: () => {
        this.saving.set(false);
        this.editing.set(null);
        if (this.selectedId() === id) this.selectedId.set(null);
        this.reloadAddresses(null);
      },
      error: (e) => {
        this.saving.set(false);
        this.formError.set(messageOf(e, "Couldn't remove the address."));
      },
    });
  }

  // ── Next step ───────────────────────────────────────

  protected continue(): void {
    if (!this.complete()) return;
    this.saveChoice();
    void this.router.navigate(['/checkout/review']);
  }

  // ── Loading ─────────────────────────────────────────

  private load(): void {
    const saved = this.checkout.choice(this.branchId);
    this.checkout.deliveryOptions(this.branchId, { subtotal: this.cart.subtotal() }).subscribe({
      next: (o) => {
        this.base.set(o);
        if (!o.hasDeliveryRules && o.pickup) this.mode.set('pickup');
        else if (saved?.mode === 'pickup' && o.pickup) this.mode.set('pickup');
        this.reloadAddresses(saved?.mode === 'delivery' ? saved.addressId : null, saved?.mode === 'delivery' ? saved.ruleId : null);
      },
      error: (e) => {
        this.loadError.set(messageOf(e, "Couldn't load the shop's delivery options. Please refresh the page."));
        this.ready.set(true);
      },
    });
  }

  private reloadAddresses(selectId: number | null, ruleId: number | null = null): void {
    this.checkout.addresses().subscribe({
      next: (list) => {
        this.addresses.set(list);
        const pick = list.find((a) => a.id === selectId) ?? list.find((a) => a.id === this.selectedId()) ?? list.find((a) => a.isDefault) ?? list[0] ?? null;
        this.selectedId.set(pick?.id ?? null);
        if (!list.length && this.mode() === 'delivery' && this.deliveryOffered()) this.addNew();
        this.ready.set(true);
        if (pick) this.loadOptions(ruleId);
        else this.options.set(null);
      },
      error: (e) => {
        this.loadError.set(messageOf(e, "Couldn't load your saved addresses. Please refresh the page."));
        this.ready.set(true);
      },
    });
  }

  private loadOptions(preferRuleId: number | null = null): void {
    const a = this.selected();
    if (!a) return;
    this.optionsLoading.set(true);
    this.options.set(null);
    this.ruleId.set(null);
    this.checkout.deliveryOptions(this.branchId, { state: a.state, lat: a.latitude, lng: a.longitude, subtotal: this.cart.subtotal() }).subscribe({
      next: (o) => {
        if (this.selectedId() !== a.id) return;
        this.options.set(o);
        const usable = o.delivery.filter((d) => d.meetsMinimum);
        const keep = usable.find((d) => d.ruleId === preferRuleId) ?? usable[0] ?? null;
        this.ruleId.set(keep?.ruleId ?? null);
        this.optionsLoading.set(false);
        this.saveChoice();
      },
      error: () => {
        this.optionsLoading.set(false);
        this.options.set({ delivery: [], pickup: null, needsLocation: false, hasDeliveryRules: true });
      },
    });
  }

  private saveChoice(): void {
    if (this.mode() === 'pickup') {
      this.checkout.saveChoice(this.branchId, { mode: 'pickup' });
      return;
    }
    const a = this.selected();
    const r = this.rule();
    if (a && r) this.checkout.saveChoice(this.branchId, { mode: 'delivery', addressId: a.id, ruleId: r.ruleId, method: r.deliveryMethod, fee: r.deliveryCharge + r.handlingFee, timeText: r.deliveryTimeText });
  }

  private blankForm(): AddressForm {
    const s = this.auth.session();
    return {
      receiverName: s?.fullName ?? '',
      receiverPhone: s?.mobileNumber ?? '',
      houseFlatFloor: '',
      buildingStreet: '',
      areaLocality: '',
      city: '',
      state: this.info()?.state && INDIAN_STATES.includes(this.info()!.state!) ? this.info()!.state! : '',
      pincode: '',
      saveAs: 'Home',
      deliveryInstructions: '',
      latitude: null,
      longitude: null,
    };
  }
}

/** "+91 98470 12345", "098470…" or "9847012345" → "9847012345". */
function tenDigits(phone: string): string {
  const d = phone.replace(/\D/g, '');
  if (d.length === 12 && d.startsWith('91')) return d.slice(2);
  if (d.length === 11 && d.startsWith('0')) return d.slice(1);
  return d;
}

function round6(n: number): number {
  return Math.round(n * 1e6) / 1e6;
}

/** The backend's `message`, a validation error, or the fallback. */
function messageOf(e: unknown, fallback: string): string {
  if (e instanceof HttpErrorResponse) {
    const body = e.error;
    if (body && typeof body.message === 'string') return body.message;
    if (body && typeof body.Message === 'string') return body.Message;
    if (body?.errors) {
      const first = Object.values(body.errors as Record<string, string[]>).flat()[0];
      if (first) return first;
    }
  }
  return fallback;
}
