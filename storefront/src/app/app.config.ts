import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, inject, provideAppInitializer, provideZoneChangeDetection } from '@angular/core';
import { provideClientHydration, withEventReplay } from '@angular/platform-browser';
import { provideRouter, withInMemoryScrolling, withRouterConfig } from '@angular/router';

import { routes } from './app.routes';
import { apiBaseUrlInterceptor } from './core/api/api-base-url';
import { buyerAuthInterceptor } from './core/auth/auth.service';
import { ShopContextService } from './core/shop/shop-context.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(
      routes,
      withInMemoryScrolling({ scrollPositionRestoration: 'enabled' }),
      // Clicking a link to the page you're on (e.g. "How it works" twice) still scrolls to the section.
      withRouterConfig({ onSameUrlNavigation: 'reload' }),
    ),
    provideClientHydration(withEventReplay()),
    provideHttpClient(withFetch(), withInterceptors([buyerAuthInterceptor, apiBaseUrlInterceptor])),
    // Resolve which shop this host belongs to before the first render.
    provideAppInitializer(() => inject(ShopContextService).load()),
  ],
};
