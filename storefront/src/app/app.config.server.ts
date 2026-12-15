import { ApplicationConfig, mergeApplicationConfig } from '@angular/core';
import { provideServerRendering } from '@angular/platform-server';
import { appConfig } from './app.config';
import { API_BASE_URL } from './core/api/api-base-url';

const serverConfig: ApplicationConfig = {
  providers: [
    provideServerRendering(),
    // During SSR the Node server calls the backend directly, not through the public proxy.
    { provide: API_BASE_URL, useFactory: () => process.env['API_INTERNAL_URL'] || 'http://localhost:5170' },
  ],
};

export const config = mergeApplicationConfig(appConfig, serverConfig);
