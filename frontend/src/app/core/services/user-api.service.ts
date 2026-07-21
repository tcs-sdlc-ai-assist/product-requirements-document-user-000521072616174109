import { Injectable } from '@angular/core';
import { Observable, map } from 'rxjs';
import {
  CreateUserRequest,
  PagedResult,
  QueryParams,
  ResourceResponse,
  UpdateUserRequest,
  User,
  UserSearchQuery,
  UserSummary
} from '../models/api.models';
import { ApiClientService } from './api-client.service';

@Injectable({ providedIn: 'root' })
export class UserApiService {
  constructor(private readonly api: ApiClientService) {}

  create(request: CreateUserRequest): Observable<ResourceResponse<User>> {
    return this.api.post<User>('/users', request).pipe(map((body) => ({ body, etag: null })));
  }

  search(query: UserSearchQuery = {}): Observable<PagedResult<UserSummary>> {
    return this.api.get<PagedResult<UserSummary>>('/users', this.toSearchParams(query));
  }

  getById(id: string): Observable<ResourceResponse<User>> {
    return this.api.getResponse<User>(`/users/${encodeURIComponent(id)}`).pipe(
      map((response) => ({ body: this.requireBody(response.body), etag: response.headers.get('ETag') }))
    );
  }

  update(id: string, request: UpdateUserRequest, etag: string): Observable<ResourceResponse<User>> {
    return this.api.put<User>(`/users/${encodeURIComponent(id)}`, request, etag).pipe(
      map((response) => ({ body: this.requireBody(response.body), etag: response.headers.get('ETag') }))
    );
  }

  softDelete(id: string, etag: string): Observable<void> {
    return this.api.delete(`/users/${encodeURIComponent(id)}`, etag);
  }

  private toSearchParams(query: UserSearchQuery): QueryParams {
    return {
      page: Math.max(1, query.page ?? 1),
      pageSize: Math.min(100, Math.max(1, query.pageSize ?? 20)),
      search: query.search,
      country: query.country,
      education: query.education,
      status: query.status,
      sortBy: query.sortBy,
      sortOrder: query.sortOrder
    };
  }

  private requireBody<T>(body: T | null): T {
    if (body === null) throw new Error('The API returned an empty response body.');
    return body;
  }
}
