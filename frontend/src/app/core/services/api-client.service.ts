import { HttpClient, HttpHeaders, HttpParams, HttpResponse } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { QueryParams } from '../models/api.models';

@Injectable({ providedIn: 'root' })
export class ApiClientService {
  private readonly apiOrigin = environment.apiOrigin.replace(/\/$/, '');

  constructor(private readonly http: HttpClient) {}

  get<T>(path: string, query?: QueryParams): Observable<T> {
    return this.http.get<T>(this.url(path), { params: this.params(query) });
  }

  getResponse<T>(path: string, query?: QueryParams): Observable<HttpResponse<T>> {
    return this.http.get<T>(this.url(path), { observe: 'response', params: this.params(query) });
  }

  post<T>(path: string, body: unknown): Observable<T> {
    return this.http.post<T>(this.url(path), body);
  }

  put<T>(path: string, body: unknown, etag: string): Observable<HttpResponse<T>> {
    return this.http.put<T>(this.url(path), body, {
      observe: 'response',
      headers: new HttpHeaders({ 'If-Match': etag })
    });
  }

  delete(path: string, etag: string): Observable<void> {
    return this.http.delete<void>(this.url(path), { headers: new HttpHeaders({ 'If-Match': etag }) });
  }

  private url(path: string): string {
    const normalizedPath = path.startsWith('/') ? path : `/${path}`;
    return `${this.apiOrigin}/api/v1${normalizedPath}`;
  }

  private params(query?: QueryParams): HttpParams {
    let params = new HttpParams();

    for (const [key, value] of Object.entries(query ?? {})) {
      if (value !== null && value !== undefined && value !== '') {
        params = params.set(key, String(value));
      }
    }

    return params;
  }
}
