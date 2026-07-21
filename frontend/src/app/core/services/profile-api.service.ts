import { Injectable } from '@angular/core';
import { Observable, map, tap } from 'rxjs';
import { ChangePasswordRequest, ResourceResponse, UpdateProfileRequest, User } from '../models/api.models';
import { ApiClientService } from './api-client.service';
import { AuthService } from './auth.service';

@Injectable({ providedIn: 'root' })
export class ProfileApiService {
  constructor(private readonly api: ApiClientService, private readonly auth: AuthService) {}

  get(): Observable<ResourceResponse<User>> {
    return this.api.getResponse<User>('/me').pipe(
      map((response) => ({ body: this.requireBody(response.body), etag: response.headers.get('ETag') }))
    );
  }

  update(request: UpdateProfileRequest, etag: string): Observable<ResourceResponse<User>> {
    return this.api.put<User>('/me', request, etag).pipe(
      map((response) => ({ body: this.requireBody(response.body), etag: response.headers.get('ETag') }))
    );
  }

  changePassword(request: ChangePasswordRequest): Observable<void> {
    return this.api.post<void>('/me/password', request).pipe(tap(() => this.auth.clearSession()));
  }

  private requireBody<T>(body: T | null): T {
    if (body === null) throw new Error('The API returned an empty response body.');
    return body;
  }
}
