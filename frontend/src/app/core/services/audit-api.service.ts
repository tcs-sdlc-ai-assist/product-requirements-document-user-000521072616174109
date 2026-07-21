import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import type { AuditLog, AuditLogQuery, AuditSortOrder, PagedResult } from '../models/api.models';
import { ApiClientService } from './api-client.service';

@Injectable({ providedIn: 'root' })
export class AuditApiService {
  constructor(private readonly api: ApiClientService) {}

  search(query: AuditLogQuery = {}): Observable<PagedResult<AuditLog>> {
    const sortOrder: AuditSortOrder = query.sortOrder ?? 'desc';
    return this.api.get<PagedResult<AuditLog>>('/audit-logs', {
      ...query,
      sortOrder,
      page: Math.max(1, query.page ?? 1),
      pageSize: Math.min(100, Math.max(1, query.pageSize ?? 20))
    });
  }
}
