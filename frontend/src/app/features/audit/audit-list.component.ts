import { DatePipe, NgFor, NgIf } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Subject, takeUntil } from 'rxjs';
import type { AuditAction, AuditLog, AuditLogQuery, AuditSortOrder, AuditStatus, PagedResult } from '../../core/models/api.models';
import { AuditApiService } from '../../core/services/audit-api.service';
import { AuthService } from '../../core/services/auth.service';
import { UiComponent } from '../../shared/ui/ui.component';

@Component({
  selector: 'app-audit-list',
  standalone: true,
  imports: [DatePipe, NgFor, NgIf, ReactiveFormsModule, UiComponent],
  templateUrl: './audit-list.component.html',
  styleUrls: ['./audit-list.component.css']
})
export class AuditListComponent implements OnInit, OnDestroy {
  readonly actions: AuditAction[] = ['LOGIN', 'LOGOUT', 'TOKEN_REFRESH', 'USER_CREATED', 'USER_READ', 'USER_UPDATED', 'USER_SOFT_DELETED', 'PROFILE_READ', 'PROFILE_UPDATED', 'PASSWORD_CHANGED', 'AUDIT_LOG_READ'];
  readonly filters = new FormGroup({
    action: new FormControl<AuditAction | ''>(''),
    status: new FormControl<AuditStatus | ''>(''),
    from: new FormControl(''),
    to: new FormControl(''),
    sortOrder: new FormControl<AuditSortOrder>('desc', { nonNullable: true }),
    pageSize: new FormControl(20, { nonNullable: true })
  });
  readonly pageSizeOptions = [10, 20, 50, 100];
  result: PagedResult<AuditLog> = { items: [], total: 0, page: 1, pageSize: 20, totalPages: 0 };
  loading = false;
  error = '';
  isAdmin = false;
  private readonly destroyed$ = new Subject<void>();

  constructor(private readonly auditApi: AuditApiService, private readonly auth: AuthService) {}

  ngOnInit(): void {
    this.auth.session$.pipe(takeUntil(this.destroyed$)).subscribe((user) => { this.isAdmin = user?.role === 'Admin'; });
    this.search(1);
  }

  ngOnDestroy(): void { this.destroyed$.next(); this.destroyed$.complete(); }

  applyFilters(): void { this.search(1); }
  resetFilters(): void { this.filters.reset({ action: '', status: '', from: '', to: '', sortOrder: 'desc', pageSize: 20 }); this.search(1); }
  previous(): void { if (this.result.page > 1) this.search(this.result.page - 1); }
  next(): void { if (this.result.page < this.result.totalPages) this.search(this.result.page + 1); }
  updatePageSize(): void { this.search(1); }

  search(page: number): void {
    if (!this.isAdmin && this.auth.currentUser() !== null) { this.error = 'Audit records are available to administrators only.'; return; }
    const value = this.filters.getRawValue();
    const pageSize = Math.min(100, Math.max(1, Number(value.pageSize) || 20));
    const query: AuditLogQuery = { page, pageSize, sortOrder: value.sortOrder };
    if (value.action) query.action = value.action;
    if (value.status) query.status = value.status;
    if (value.from) query.from = `${value.from}T00:00:00.000Z`;
    if (value.to) query.to = `${value.to}T23:59:59.999Z`;
    this.loading = true;
    this.error = '';
    this.auditApi.search(query).subscribe({
      next: (result) => { this.result = { ...result, items: result.items ?? [] }; this.loading = false; },
      error: (error: unknown) => { this.error = this.errorMessage(error); this.result = { items: [], total: 0, page, pageSize, totalPages: 0 }; this.loading = false; }
    });
  }

  statusTone(status: AuditStatus): 'success' | 'error' { return status === 'success' ? 'success' : 'error'; }
  maskedId(value: string | null): string { return value ? `••••${value.slice(-6)}` : 'Not available'; }
  rangeStart(): number { return this.result.total === 0 ? 0 : (this.result.page - 1) * this.result.pageSize + 1; }
  rangeEnd(): number { return Math.min(this.result.page * this.result.pageSize, this.result.total); }

  private errorMessage(error: unknown): string {
    if (!(error instanceof HttpErrorResponse)) return 'We could not load audit records. Please try again.';
    switch (error.status) {
      case 400: return 'The audit-log request could not be processed. Check the filters and try again.';
      case 403: return 'Audit records are available to administrators only.';
      case 404: return 'The requested audit records are no longer available. Refresh the filters and try again.';
      case 409: return 'The audit-log query conflicted with the current data. Refresh and try again.';
      case 422: return 'One or more audit filters are invalid. Review the dates and selected values.';
      case 428: return 'The audit-log request is missing required preconditions. Refresh and try again.';
      default: return 'We could not load audit records. Please try again.';
    }
  }
}
