import { HttpContextToken, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from '../services/auth.service';

const AUTH_RETRIED = new HttpContextToken<boolean>(() => false);
const AUTH_PATH = /\/api\/v1\/auth\/(login|refresh|logout)$/;

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const isAuthRequest = AUTH_PATH.test(request.url);
  const accessToken = auth.getAccessToken();
  const authenticatedRequest = !isAuthRequest && accessToken
    ? request.clone({ setHeaders: { Authorization: `Bearer ${accessToken}` } })
    : request;

  return next(authenticatedRequest).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401 || isAuthRequest || request.context.get(AUTH_RETRIED)) {
        return throwError(() => error);
      }

      return auth.refreshSession().pipe(
        switchMap((freshToken) => {
          const retriedRequest = request.clone({
            context: request.context.set(AUTH_RETRIED, true),
            setHeaders: { Authorization: `Bearer ${freshToken}` }
          });
          return next(retriedRequest);
        }),
        catchError((refreshError: unknown) => {
          auth.clearSession();
          void router.navigate(['/login'], { queryParams: { returnUrl: router.url } });
          return throwError(() => refreshError);
        })
      );
    })
  );
};
