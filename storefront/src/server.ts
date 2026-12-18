import { APP_BASE_HREF } from '@angular/common';
import { CommonEngine, isMainModule } from '@angular/ssr/node';
import express from 'express';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import bootstrap from './main.server';

const serverDistFolder = dirname(fileURLToPath(import.meta.url));
const browserDistFolder = resolve(serverDistFolder, '../browser');
const indexHtml = join(serverDistFolder, 'index.server.html');

const app = express();
app.disable('x-powered-by');

/**
 * Hosts allowed to be server-rendered (SSRF protection). Every shop site is a subdomain of
 * interface360.in. Set `NG_ALLOWED_HOSTS` (comma-separated) to replace this list at deploy
 * time, e.g. to add verified custom domains.
 */
const commonEngine = new CommonEngine({ allowedHosts: ['*.interface360.in', 'localhost'] });

/**
 * Serve static files (scripts, styles, images) from /browser.
 * `index: false`: pages are always rendered per host, never served as a shared static index.
 */
app.get(
  '**',
  express.static(browserDistFolder, {
    maxAge: '1y',
    index: false,
  }),
);

/**
 * Handle all other requests by rendering the Angular application.
 */
app.get('**', (req, res, next) => {
  const { protocol, originalUrl, baseUrl, headers } = req;

  commonEngine
    .render({
      bootstrap,
      documentFilePath: indexHtml,
      url: `${protocol}://${headers.host}${originalUrl}`,
      publicPath: browserDistFolder,
      providers: [{ provide: APP_BASE_HREF, useValue: baseUrl }],
    })
    .then((html) => res.send(html))
    .catch((err: unknown) => {
      // A host outside the allow list is a bad request, not a server fault: answer plainly, no stack trace.
      if (err instanceof Error && err.message.includes('is not allowed')) {
        res.status(400).type('text/plain').send('Unknown host');
        return;
      }
      next(err);
    });
});

/**
 * Start the server if this module is the main entry point.
 * The server listens on the port defined by the `PORT` environment variable, or defaults to 4000.
 */
if (isMainModule(import.meta.url)) {
  const port = process.env['PORT'] || 4000;
  app.listen(port, () => {
    console.log(`Node Express server listening on http://localhost:${port}`);
  });
}

export default app;
