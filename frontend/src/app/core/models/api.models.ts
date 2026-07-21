export type UserRole = 'Admin' | 'User';
export type UserStatus = 'active' | 'inactive' | 'all';
export type SortOrder = 'asc' | 'desc';
export type AuditSortOrder = 'asc' | 'desc';
export type AuditStatus = 'success' | 'failure';
export type QueryParamValue = string | number | boolean;
export type QueryParams = Readonly<Record<string, QueryParamValue | null | undefined>>;
export type AuditAction =
  | 'LOGIN'
  | 'LOGOUT'
  | 'TOKEN_REFRESH'
  | 'USER_CREATED'
  | 'USER_READ'
  | 'USER_UPDATED'
  | 'USER_SOFT_DELETED'
  | 'PROFILE_READ'
  | 'PROFILE_UPDATED'
  | 'PASSWORD_CHANGED'
  | 'AUDIT_LOG_READ';

export interface PagedResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface User {
  id: string;
  username: string;
  address: string;
  city: string;
  country: string;
  aadhaarNumber: string;
  panNumber: string;
  education: string;
  isActive: boolean;
  createdAt: string;
  updatedAt: string;
  version: number;
}

export interface UserSummary {
  id: string;
  username: string;
  city: string;
  country: string;
  education: string;
  isActive: boolean;
  createdAt: string;
  updatedAt: string;
  version: number;
}

export interface AuthenticatedUser {
  id: string;
  username: string;
  role: UserRole;
  isActive: boolean;
}

export interface LoginRequest {
  username: string;
  password: string;
}

export interface RefreshTokenRequest {
  refreshToken: string;
}

export interface LogoutRequest {
  refreshToken: string;
}

export interface TokenResponse {
  accessToken: string;
  refreshToken: string;
  tokenType: 'Bearer';
  expiresAt: string;
  user: AuthenticatedUser;
}

export interface CreateUserRequest {
  username: string;
  password: string;
  address: string;
  city: string;
  country: string;
  aadhaarNumber: string;
  panNumber: string;
  education: string;
}

export interface UpdateUserRequest {
  address: string;
  city: string;
  country: string;
  aadhaarNumber: string;
  panNumber: string;
  education: string;
  isActive: boolean;
  password?: string;
}

export interface UpdateProfileRequest {
  address: string;
  city: string;
  country: string;
  aadhaarNumber: string;
  panNumber: string;
  education: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  confirmPassword: string;
}

export interface UserSearchQuery {
  page?: number;
  pageSize?: number;
  search?: string;
  country?: string;
  education?: string;
  status?: UserStatus;
  sortBy?: 'username' | 'city' | 'country' | 'education' | 'createdAt';
  sortOrder?: SortOrder;
}

export interface AuditLog {
  id: string;
  userId: string | null;
  actorUserId: string | null;
  targetUserId: string | null;
  action: AuditAction;
  status: AuditStatus;
  timestamp: string;
  correlationId: string | null;
}

export interface AuditLogQuery {
  page?: number;
  pageSize?: number;
  action?: AuditAction;
  status?: AuditStatus;
  userId?: string;
  from?: string;
  to?: string;
  sortOrder?: SortOrder;
}

export interface ApiProblem {
  type: string;
  title: string;
  status: number;
  code: string;
  detail: string;
  traceId: string;
  errors?: Record<string, string[]>;
}

export interface ResourceResponse<T> {
  body: T;
  etag: string | null;
}
