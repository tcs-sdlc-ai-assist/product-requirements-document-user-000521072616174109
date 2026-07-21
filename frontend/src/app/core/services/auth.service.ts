import { Injectable } from '@angular/core';
import { BehaviorSubject, Observable, catchError, finalize, map, shareReplay, tap, throwError } from 'rxjs';
import { AuthenticatedUser, LoginRequest, LogoutRequest, RefreshTokenRequest, TokenResponse, UserRole } from '../models/api.models';
import { ApiClientService } from './api-client.service';

@Injectable({ providedIn: 'root' })
export class AuthService {
  static readonly accessTokenKey = 'ums.accessToken';
  static readonly refreshTokenKey = 'ums.refreshToken';

  private readonly sessionSubject = new BehaviorSubject<AuthenticatedUser | null>(this.userFromToken());
  private refreshInFlight$: Observable<string> | null = null;
  readonly session$ = this.sessionSubject.asObservable();

  constructor(private readonly api: ApiClientService) {}

  login(request: LoginRequest): Observable<TokenResponse> {
    return this.api.post<TokenResponse>('/auth/login', request).pipe(
      tap((response) => this.storeSession(response)),
      catchError((error: unknown) => throwError(() => error))
    );
  }

  refreshSession(): Observable<string> {
    if (this.refreshInFlight$) return this.refreshInFlight$;

    const refreshToken = this.getRefreshToken();
    if (!refreshToken) return throwError(() => new Error('No refresh token is available.'));

    const request: RefreshTokenRequest = { refreshToken };
    this.refreshInFlight$ = this.api.post<TokenResponse>('/auth/refresh', request).pipe(
      tap((response) => this.storeSession(response)),
      map((response) => response.accessToken),
      catchError((error: unknown) => {
        this.clearSession();
        return throwError(() => error);
      }),
      finalize(() => {
        this.refreshInFlight$ = null;
      }),
      shareReplay({ bufferSize: 1, refCount: false })
    );
    return this.refreshInFlight$;
  }

  logout(): Observable<void> {
    const refreshToken = this.getRefreshToken();
    if (!refreshToken) {
      this.clearSession();
      return new Observable<void>((subscriber) => {
        subscriber.complete();
      });
    }

    const request: LogoutRequest = { refreshToken };
    return this.api.post<void>('/auth/logout', request).pipe(
      catchError(() => new Observable<void>((subscriber) => subscriber.complete())),
      finalize(() => this.clearSession())
    );
  }

  clearSession(): void {
    localStorage.removeItem(AuthService.accessTokenKey);
    localStorage.removeItem(AuthService.refreshTokenKey);
    this.sessionSubject.next(null);
  }

  getAccessToken(): string | null {
    const token = localStorage.getItem(AuthService.accessTokenKey);
    return token && !this.isExpired(token) ? token : null;
  }

  getRefreshToken(): string | null {
    return localStorage.getItem(AuthService.refreshTokenKey);
  }

  isAuthenticated(): boolean {
    return this.getAccessToken() !== null;
  }

  currentUser(): AuthenticatedUser | null {
    return this.sessionSubject.value;
  }

  hasRole(role: UserRole): boolean {
    return this.currentUser()?.role === role;
  }

  isAdmin(): boolean {
    return this.hasRole('Admin');
  }

  private storeSession(response: TokenResponse): void {
    localStorage.setItem(AuthService.accessTokenKey, response.accessToken);
    localStorage.setItem(AuthService.refreshTokenKey, response.refreshToken);
    this.sessionSubject.next(response.user);
  }

  private userFromToken(): AuthenticatedUser | null {
    const token = this.getAccessToken();
    if (!token) return null;

    try {
      const payload = JSON.parse(this.decodePayload(token)) as { sub?: unknown; username?: unknown; role?: unknown };
      if (
        typeof payload.sub !== 'string' ||
        typeof payload.username !== 'string' ||
        (payload.role !== 'Admin' && payload.role !== 'User')
      ) {
        return null;
      }
      return { id: payload.sub, username: payload.username, role: payload.role, isActive: true };
    } catch {
      return null;
    }
  }

  private isExpired(token: string): boolean {
    try {
      const payload = JSON.parse(this.decodePayload(token)) as { exp?: unknown };
      return typeof payload.exp !== 'number' || payload.exp * 1000 <= Date.now();
    } catch {
      return true;
    }
  }

  private decodePayload(token: string): string {
    const encodedPayload = token.split('.')[1];
    if (!encodedPayload) throw new Error('Malformed access token.');
    const base64 = encodedPayload.replace(/-/g, '+').replace(/_/g, '/');
    const padded = base64.padEnd(Math.ceil(base64.length / 4) * 4, '=');
    return decodeURIComponent(
      Array.from(atob(padded), (character) => `%${character.charCodeAt(0).toString(16).padStart(2, '0')}`).join('')
    );
  }
}
