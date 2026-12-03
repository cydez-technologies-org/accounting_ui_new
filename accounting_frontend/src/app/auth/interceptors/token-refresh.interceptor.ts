import { HttpInterceptorFn, HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { AuthService } from '../services/auth.service';
import { catchError, switchMap, throwError } from 'rxjs';
import { Router } from '@angular/router';

let isRefreshing = false;

export const tokenRefreshInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const router = inject(Router);

  return next(req).pipe(
    catchError((error: HttpErrorResponse) => {
      // If 401 error and not already refreshing and not a login/refresh request
      if (error.status === 401 && 
          !isRefreshing && 
          !req.url.includes('/login') && 
          !req.url.includes('/refresh-token')) {
        
        isRefreshing = true;
        
        // Try to refresh the token
        return authService.refreshAccessToken().pipe(
          switchMap((response) => {
            isRefreshing = false;
            // Retry the original request with the new token
            const clonedRequest = req.clone({
              setHeaders: {
                Authorization: `Bearer ${response.accessToken}`
              }
            });
            return next(clonedRequest);
          }),
          catchError((refreshError) => {
            isRefreshing = false;
            // If refresh fails, logout and redirect to login
            authService.logout().subscribe();
            router.navigate(['/login']);
            return throwError(() => refreshError);
          })
        );
      }
      
      return throwError(() => error);
    })
  );
};
