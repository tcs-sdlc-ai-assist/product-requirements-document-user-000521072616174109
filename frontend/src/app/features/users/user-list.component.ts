import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Subject, catchError, debounceTime, distinctUntilChanged, of, takeUntil, tap } from 'rxjs';
import { PagedResult, UserSearchQuery, UserStatus, UserSummary } from '../../core/models/api.models';
import { AuthService } from '../../core/services/auth.service';
import { UserApiService } from '../../core/services/user-api.service';
import { DataTableColumn, DataTableComponent } from '../../shared/ui/data-table.component';
import { UiComponent } from '../../shared/ui/ui.component';

@Component({
  selector: 'app-user-list',
  standalone: true,
  imports: [CommonModule, FormsModule, DataTableComponent, UiComponent],
  templateUrl: './user-list.component.html',
  styleUrls: ['./user-list.component.css']
})
export class UserListComponent implements OnInit, OnDestroy {
  readonly columns: DataTableColumn<UserSummary>[] = [
    { key: 'username', label: 'Username', sortable: true },
    { key: 'city', label: 'City', sortable: true },
    { key: 'country', label: 'Country', sortable: true },
    { key: 'education', label: 'Education', sortable: true },
    { key: 'isActive', label: 'Status', cell: (user) => user.isActive ? 'Active' : 'Inactive' },
    { key: 'updatedAt', label: 'Updated', cell: (user) => new Date(user.updatedAt).toLocaleDateString() }
  ];
  result: PagedResult<UserSummary> = { items: [], total: 0, page: 1, pageSize: 20, totalPages: 0 };
  query: Required<Pick<UserSearchQuery, 'page' | 'pageSize' | 'status' | 'sortBy' | 'sortOrder'>> & Omit<UserSearchQuery, 'page' | 'pageSize' | 'status' | 'sortBy' | 'sortOrder'> = {
    page: 1, pageSize: 20, search: '', country: '', education: '', status: 'active', sortBy: 'username', sortOrder: 'asc'
  };
  readonly statuses: UserStatus[] = ['active', 'inactive', 'all'];
  loading = false;
  error = '';
  readonly isAdmin = this.auth.isAdmin();
  private readonly searchChanges = new Subject<string>();
  private readonly destroy$ = new Subject<void>();

  constructor(private readonly users: UserApiService, private readonly auth: AuthService, private readonly router: Router) {}

  ngOnInit(): void {
    this.searchChanges.pipe(debounceTime(300), distinctUntilChanged(), takeUntil(this.destroy$)).subscribe((search) => {
      this.query.search = search.trim();
      this.query.page = 1;
      this.load();
    });
    this.load();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  load(): void {
    this.loading = true;
    this.error = '';
    this.users.search(this.cleanQuery()).pipe(
      tap((result) => {
        this.result = { ...result, items: result.items ?? [] };
        if (this.result.totalPages > 0 && this.query.page > this.result.totalPages) {
          this.query.page = this.result.totalPages;
          this.load();
        }
      }),
      catchError((error: unknown) => {
        this.error = this.errorMessage(error);
        this.result = { ...this.result, items: [] };
        return of(null);
      }),
      takeUntil(this.destroy$)
    ).subscribe(() => { this.loading = false; });
  }

  search(value: string): void { this.searchChanges.next(value); }
  applyFilters(): void { this.query.page = 1; this.load(); }
  changePage(page: number): void { this.query.page = Math.max(1, Math.min(page, Math.max(1, this.result.totalPages))); this.load(); }
  setPageSize(value: string): void { this.query.pageSize = Math.max(1, Math.min(100, Number(value) || 20)); this.query.page = 1; this.load(); }
  openUser(user: UserSummary): void { void this.router.navigate(['/app/users', user.id]); }
  createUser(): void { void this.router.navigate(['/app/users/new']); }

  private errorMessage(error: unknown): string {
    if (!(error instanceof HttpErrorResponse)) return 'The user directory could not be loaded. Check your connection and try again.';
    switch (error.status) {
      case 400: return 'The directory request could not be processed. Check the filters and try again.';
      case 404: return 'The requested user records are no longer available. Refresh the directory and try again.';
      case 409: return 'The directory changed while it was loading. Refresh and try again.';
      case 422: return 'One or more directory filters are invalid. Review the filters and try again.';
      case 428: return 'The directory request is missing required preconditions. Refresh and try again.';
      default: return 'The user directory could not be loaded. Check your connection and try again.';
    }
  }

  private cleanQuery(): UserSearchQuery {
    return {
      ...this.query,
      page: Math.max(1, this.query.page),
      pageSize: Math.min(100, Math.max(1, this.query.pageSize)),
      search: this.query.search?.trim() || undefined,
      country: this.query.country?.trim().toUpperCase() || undefined,
      education: this.query.education?.trim() || undefined
    };
  }
}
