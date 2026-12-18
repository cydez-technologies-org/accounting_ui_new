import { ApplicationConfig, mergeApplicationConfig } from '@angular/core';
import { provideServerRendering } from '@angular/platform-server';
import { appConfig } from './app.config';
import { API_BASE_URL } from './core/api/api-base-url';
import { DEV_BRANCH_ID } from './core/shop/shop-context.service';

const serverConfig: ApplicationConfig = {
  providers: [
    provideServerRendering(),
    // During SSR the Node server calls the backend directly, not through the public proxy.
    { provide: API_BASE_URL, useFactory: () => process.env['API_INTERNAL_URL'] || 'http://localhost:5170' },
    // Development only (ignored in production builds): branch to show without an address lookup.
    { provide: DEV_BRANCH_ID, useFactory: () => Number(process.env['DEV_BRANCH_ID']) || null },
  ],
};

export const config = mergeApplicationConfig(appConfig, serverConfig);
