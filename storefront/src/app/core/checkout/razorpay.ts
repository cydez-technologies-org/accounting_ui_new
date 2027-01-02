import { PayStart } from './checkout.models';

interface RazorpayWindow {
  open(): void;
}
type RazorpayConstructor = new (options: Record<string, unknown>) => RazorpayWindow;

const SCRIPT = 'https://checkout.razorpay.com/v1/checkout.js';

function load(): Promise<RazorpayConstructor> {
  const get = () => (window as unknown as { Razorpay?: RazorpayConstructor }).Razorpay;
  const ready = get();
  if (ready) return Promise.resolve(ready);
  return new Promise((resolve, reject) => {
    const s = document.createElement('script');
    s.src = SCRIPT;
    s.onload = () => {
      const r = get();
      if (r) resolve(r);
      else reject(new Error('Razorpay did not load'));
    };
    s.onerror = () => {
      s.remove();
      reject(new Error('Razorpay did not load'));
    };
    document.head.appendChild(s);
  });
}

/**
 * Opens Razorpay's payment window (UPI, card, net banking). Resolves when it closes: 'paid' when Razorpay
 * says so, 'closed' when the shopper closed it. Either way the server decides whether the money arrived.
 * Rejects when the window couldn't be loaded.
 */
export async function openRazorpay(p: PayStart): Promise<'paid' | 'closed'> {
  const Razorpay = await load();
  return new Promise((resolve) => {
    new Razorpay({
      key: p.keyId,
      order_id: p.razorpayOrderId,
      amount: p.amountPaise,
      currency: p.currency,
      name: p.shopName,
      description: 'Online order',
      prefill: { name: p.customerName ?? '', contact: p.customerPhone ? `+91${p.customerPhone}` : '' },
      theme: { color: '#2563eb' },
      handler: () => resolve('paid'),
      modal: { ondismiss: () => resolve('closed'), confirm_close: true },
    }).open();
  });
}
