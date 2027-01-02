import { inject } from '@angular/core';
import { CanMatchFn, Routes } from '@angular/router';
import { ShopContextService } from './core/shop/shop-context.service';

/** Shopping pages exist only on a branch site; the store site has just the branch chooser. */
const branchSite: CanMatchFn = () => inject(ShopContextService).branch() !== null;

export const routes: Routes = [
  { path: '', loadComponent: () => import('./features/home/home.component').then((m) => m.HomeComponent) },
  { path: 'shop', canMatch: [branchSite], loadComponent: () => import('./features/shop/shop.component').then((m) => m.ShopComponent) },
  { path: 'p/:id', canMatch: [branchSite], loadComponent: () => import('./features/product/product.component').then((m) => m.ProductComponent) },
  { path: 'cart', canMatch: [branchSite], loadComponent: () => import('./features/cart/cart.component').then((m) => m.CartComponent) },
  { path: 'login', canMatch: [branchSite], loadComponent: () => import('./features/login/login.component').then((m) => m.LoginComponent) },
  { path: 'checkout', canMatch: [branchSite], loadComponent: () => import('./features/checkout/delivery.component').then((m) => m.DeliveryComponent) },
  { path: 'checkout/review', canMatch: [branchSite], loadComponent: () => import('./features/checkout/review.component').then((m) => m.ReviewComponent) },
  { path: 'order/:reference', canMatch: [branchSite], loadComponent: () => import('./features/order/order.component').then((m) => m.OrderComponent) },
  { path: '**', redirectTo: '' },
];
