import { HttpInterceptorFn, HttpErrorResponse } from '@angular/common/http';
import { catchError, throwError } from 'rxjs';

const NETWORK_ERROR_MESSAGE = 'No internet connection. Please check your network and try again.';

export const networkErrorInterceptor: HttpInterceptorFn = (req, next) => {
  return next(req).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status === 0) {
        const networkError = new HttpErrorResponse({
          error: { message: NETWORK_ERROR_MESSAGE },
          status: 0,
          statusText: NETWORK_ERROR_MESSAGE,
          url: error.url || undefined
        });
        return throwError(() => networkError);
      }
      return throwError(() => error);
    })
  );
};
