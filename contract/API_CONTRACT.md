# User Management System — Authoritative API Contract

**Version:** 1.0  
**Consumers:** ASP.NET Core 8 API and Angular client  
**Status:** Normative. This document supersedes conflicting examples in requirements and design documents.

## 1. Global transport and serialization rules

- All business endpoints are rooted at **`/api/v1`**. The only unversioned backend endpoint is **`GET /api/health`**.
- **No endpoint has a trailing slash.** Clients MUST send the exact paths in this contract; servers MUST not depend on slash redirects.
- Bodies are JSON (`application/json`) using **camelCase** property names. Dates are UTC ISO-8601 timestamps (for example, `2026-07-21T10:00:00Z`).
- IDs are 24-character MongoDB ObjectId strings. `version` is an integer beginning at `1`.
- A successful response is the documented resource body directly; it is not wrapped in `data`. All collection responses use the one wrapper described in §4.
- The API may return `X-Trace-Id`; problem bodies contain `traceId`. Clients may include `X-Correlation-Id` (safe opaque value), which is echoed as the server correlation/trace identifier where supported.
- Unknown JSON properties are rejected with `422`.
- Sensitive plaintext values (`password`, `currentPassword`, `newPassword`, `aadhaarNumber`, `panNumber`, tokens) MUST never be logged, returned in errors, or included in audit metadata. Aadhaar/PAN are encrypted at rest and returned only in masked response fields.

### Client base URL rule (Angular)

The API origin comes only from `VITE_API_URL` and defaults to the empty string:

```ts
const apiOrigin = import.meta.env.VITE_API_URL ?? '';
const apiUrl = (path: string) => `${apiOrigin}/api/v1${path}`;
```

`VITE_API_URL` is an **origin only** when supplied (never `/api`); `/api/v1` is always added by the path builder. Production therefore calls same-origin `/api/v1/...`. A development proxy, not shipped client code, forwards `/api` to the API. Do not embed an absolute host or a development host literal in client source/bundle.

## 2. Authentication, authorization, and client session behavior

### Roles and account states

| Name | Exact literal | Meaning |
|---|---|---|
| Role | `Admin` | May use all administrative user and audit endpoints. |
| Role | `User` | May use only self-service endpoints. |
| User status filter | `active`, `inactive`, `all` | `active` is default; soft deletion sets `isActive` to `false`. |
| Audit status | `success`, `failure` | Only permitted audit outcomes. |

Roles are case-sensitive. JWTs with absent, duplicate, malformed, or other role values receive no elevated access.

### JWT contract

- Protected calls use `Authorization: Bearer <accessToken>`.
- The API issues and validates a real signed JWT (HS256), using the same non-empty configured signing secret, issuer, and audience. Validation requires a valid signature, issuer, audience, expiry, and `sub` claim.
- Access-token claims are `sub` (user ID), `username`, `role` (`Admin` or `User`), `iss`, `aud`, `iat`, and `exp`.
- The Angular client stores the access token under **`ums.accessToken`** and refresh token under **`ums.refreshToken`**. It stores neither credentials nor tokens in URLs, logs, telemetry, error messages, or audit metadata.
- The refresh token is opaque, single-use, and rotated by the server. It is delivered and returned in JSON for this SPA contract and must be protected by browser storage policy; it is never sent as a Bearer token.
- A successful password change revokes all outstanding refresh tokens for that subject. The client clears both token keys and requires sign-in again after the `204` response.
- On a protected-call `401`, the client makes at most one refresh attempt, then clears both keys and routes to login. **Do not run this global 401 flow for `/auth/login`, `/auth/refresh`, or `/auth/logout`;** those endpoints surface their own error state without redirecting.
- `POST /auth/logout` is called when possible, then the client clears both keys regardless of response. Logout is safe to repeat.

### Public routes

`GET /api/health`, `POST /api/v1/auth/login`, `POST /api/v1/auth/refresh`, and `POST /api/v1/auth/logout` are public in the Bearer-policy sense. Refresh/logout authenticate by the submitted refresh token, not a Bearer header. Every other endpoint requires Bearer authentication.

## 3. Common resource schemas

### `User`

Used by create, detail, update, and self-service responses.

```json
{
  "id": "65f0c9a1f2a4b8c9d0e1f234",
  "username": "ravi.kumar",
  "address": "12 MG Road",
  "city": "Bengaluru",
  "country": "IN",
  "aadhaarNumber": "********0123",
  "panNumber": "******34F",
  "education": "BTech",
  "isActive": true,
  "createdAt": "2026-07-21T10:00:00Z",
  "updatedAt": "2026-07-21T10:00:00Z",
  "version": 1
}
```

### `UserSummary`

```json
{
  "id": "65f0c9a1f2a4b8c9d0e1f234",
  "username": "ravi.kumar",
  "city": "Bengaluru",
  "country": "IN",
  "education": "BTech",
  "isActive": true,
  "createdAt": "2026-07-21T10:00:00Z",
  "updatedAt": "2026-07-21T10:00:00Z",
  "version": 1
}
```

`aadhaarNumber` and `panNumber` in responses are masked only; they are never full plaintext. Passwords, password hashes, credential references, encryption values/keys, refresh tokens, and internal fields are never returned.

### `AuditLog`

```json
{
  "id": "65f0c9a1f2a4b8c9d0e1f999",
  "userId": "65f0c9a1f2a4b8c9d0e1f234",
  "actorUserId": "65f0c9a1f2a4b8c9d0e1f111",
  "targetUserId": "65f0c9a1f2a4b8c9d0e1f234",
  "action": "USER_UPDATED",
  "status": "success",
  "timestamp": "2026-07-21T10:01:00Z",
  "correlationId": "01J..."
}
```

`userId`, `actorUserId`, and `targetUserId` may be `null` when unavailable. `action` is one of `LOGIN`, `LOGOUT`, `TOKEN_REFRESH`, `USER_CREATED`, `USER_READ`, `USER_UPDATED`, `USER_SOFT_DELETED`, `PROFILE_READ`, `PROFILE_UPDATED`, `PASSWORD_CHANGED`, or `AUDIT_LOG_READ`. No request payload or sensitive identity/credential value is exposed.

## 4. Pagination and query rules

Every list endpoint returns exactly this **1-based** wrapper:

```json
{
  "items": [],
  "total": 0,
  "page": 1,
  "pageSize": 20,
  "totalPages": 0
}
```

- `page`: integer, minimum `1`, default `1`.
- `pageSize`: integer, minimum `1`, maximum **`100`**, default `20`.
- `totalPages`: `ceil(total / pageSize)`; it is `0` when `total` is `0`.
- Requests with invalid query values, including `pageSize > 100`, return `422`.
- The Angular client must initialize list state to `[]`, use a maximum page size of `100`, and treat empty `items` as a normal no-data/filtered-empty state.

## 5. Health endpoint

### `GET /api/health` — public

Returns `200 OK` without requiring database access.

```json
{ "status": "healthy" }
```

## 6. Authentication endpoints

### `POST /api/v1/auth/login` — public

Request:

```json
{ "username": "ravi.kumar", "password": "Str0ng!Password-2026" }
```

Both fields are required. `username` is 3–64 characters; `password` is 12–128 characters. Success (`200 OK`):

```json
{
  "accessToken": "<signed-jwt>",
  "refreshToken": "<opaque-rotating-token>",
  "tokenType": "Bearer",
  "expiresAt": "2026-07-21T11:00:00Z",
  "user": {
    "id": "65f0c9a1f2a4b8c9d0e1f234",
    "username": "ravi.kumar",
    "role": "User",
    "isActive": true
  }
}
```

Invalid credentials or an inactive account returns `401` with code `INVALID_CREDENTIALS`; no token is issued and the response does not identify the failing credential or account state. Successful and failed attempts are audited as `LOGIN`.

### `POST /api/v1/auth/refresh` — public, refresh-token authenticated

Request:

```json
{ "refreshToken": "<opaque-rotating-token>" }
```

Success (`200 OK`) returns the same token response as login, with a newly rotated refresh token. Missing, expired, revoked, reused, or invalid refresh token returns `401` with `INVALID_REFRESH_TOKEN`; the client clears its session. The event is audited as `TOKEN_REFRESH` without recording token content.

### `POST /api/v1/auth/logout` — public, refresh-token authenticated

Request:

```json
{ "refreshToken": "<opaque-rotating-token>" }
```

Returns `204 No Content` for valid, already-revoked, expired, or absent refresh tokens to preserve idempotent client logout. It revokes a valid submitted refresh token and audits `LOGOUT` when a subject is known.

## 7. Administrative user lifecycle endpoints

All endpoints in this section require `Authorization: Bearer <accessToken>` with role `Admin`.

### `POST /api/v1/users`

Request (all fields required):

```json
{
  "username": "ravi.kumar",
  "password": "Str0ng!Password-2026",
  "address": "12 MG Road",
  "city": "Bengaluru",
  "country": "IN",
  "aadhaarNumber": "234567890123",
  "panNumber": "ABCDE1234F",
  "education": "BTech"
}
```

Returns `201 Created`, `Location: /api/v1/users/{id}`, the `User` body, and `ETag: "1"`. The new record is active. It audits `USER_CREATED`.

### `GET /api/v1/users`

Query parameters:

| Parameter | Values/default |
|---|---|
| `page`, `pageSize` | §4 values |
| `search` | Optional 1–100 characters. Case-insensitive username/city prefix match; full valid Aadhaar/PAN is exact blind-index match. |
| `country` | Optional ISO-3166 alpha-2 code. |
| `education` | Optional 1–100 character exact normalized value. |
| `status` | `active` (default), `inactive`, or `all`. |
| `sortBy` | `username` (default), `city`, `country`, `education`, or `createdAt`. |
| `sortOrder` | `asc` (default) or `desc`. |

Returns `200 OK` and `PagedResult<UserSummary>`. A deterministic ID tie-breaker is applied server-side. It audits `USER_READ` without duplicating audit entries for each returned row.

### `GET /api/v1/users/{id}`

Returns `200 OK`, the `User` body, and `ETag: "{version}"`. Inactive users are returned only when explicitly requested by an Admin through the list `status` filter; direct detail for an inactive user returns `404 USER_NOT_FOUND`.

### `PUT /api/v1/users/{id}`

Requires `If-Match: "<current-version>"`. The header is the sole concurrency value; clients must not put `version` in the body.

```json
{
  "address": "14 MG Road",
  "city": "Bengaluru",
  "country": "IN",
  "aadhaarNumber": "234567890123",
  "panNumber": "ABCDE1234F",
  "education": "MTech",
  "isActive": true,
  "password": "OptionalNew!Password-2026"
}
```

`password` is optional; every other shown property is required. `username`, `id`, role, timestamps, and any non-contract property are immutable/rejected. Success returns `200 OK`, updated `User`, and `ETag: "{newVersion}"`; it audits `USER_UPDATED`.

### `DELETE /api/v1/users/{id}`

Requires `If-Match: "<current-version>"`. It never physically deletes. It atomically changes `isActive` to `false`, updates timestamp/version, and audits `USER_SOFT_DELETED`.

Returns `204 No Content`. Repeating delete of an existing inactive record also returns `204` (idempotent). A physically absent ID returns `404 USER_NOT_FOUND`.

## 8. Self-service endpoints

All endpoints in this section require a valid Bearer token for an active account. The target user is always JWT `sub`; no path/body user ID is accepted. Both `Admin` and `User` may use these endpoints for their own records.

### `GET /api/v1/me`

Returns `200 OK`, the complete `User` body for the authenticated subject, and `ETag: "{version}"`. An inactive/missing subject returns `404 USER_NOT_FOUND`. Audited as `PROFILE_READ`.

### `PUT /api/v1/me`

Requires `If-Match: "<current-version>"`.

```json
{
  "address": "99 Residency Road",
  "city": "Bengaluru",
  "country": "IN",
  "aadhaarNumber": "234567890123",
  "panNumber": "ABCDE1234F",
  "education": "MTech"
}
```

All fields are required. `username`, `id`, role, `isActive`, timestamps, password, and version are immutable/rejected. Success returns `200 OK`, updated `User`, and `ETag: "{newVersion}"`; audited as `PROFILE_UPDATED`.

### `POST /api/v1/me/password`

```json
{
  "currentPassword": "Old!Password-2025",
  "newPassword": "New!Password-2026",
  "confirmPassword": "New!Password-2026"
}
```

All fields are required. Success returns `204 No Content`, revokes refresh sessions, and audits `PASSWORD_CHANGED`. An incorrect current password returns `401 INVALID_CREDENTIALS`. A new-password policy or confirmation failure returns `422 VALIDATION_ERROR`; reuse of the current password returns `409 PASSWORD_REUSE`.

## 9. Audit-log endpoint

### `GET /api/v1/audit-logs` — Admin only

Query parameters: `page`, `pageSize` (§4); optional `action` (one §3 action literal), `status` (`success` or `failure`), `userId` (ObjectId), `from` and `to` (UTC ISO-8601 timestamps), and `sortOrder` (`asc` or `desc`, default `desc`).

Returns `200 OK` and `PagedResult<AuditLog>`. An empty log collection returns a successful wrapper with `items: []`. Viewing is audited as `AUDIT_LOG_READ`; denied attempts are recorded as failure when an actor can be determined.

## 10. ETag and optimistic concurrency

- User detail/create/update/self-update responses include a strong version ETag formatted exactly as quoted decimal (`ETag: "3"`).
- `PUT /users/{id}`, `DELETE /users/{id}`, and `PUT /me` require exactly one `If-Match` header containing the quoted ETag obtained from a prior response.
- Missing, malformed, wildcard, or multiple `If-Match` values return `428 PRECONDITION_REQUIRED`.
- A syntactically valid but stale version returns `409 CONCURRENCY_CONFLICT`; clients MUST reload and ask the user to reconcile rather than blindly retrying.

## 11. Validation rules

- `username`: required on create only; trimmed/lowercased; 3–64 chars; `^[A-Za-z0-9._-]+$`; globally unique even after soft deletion.
- Passwords: 12–128 chars with uppercase, lowercase, digit, and non-alphanumeric characters; common passwords and username-containing passwords are rejected. The API hashes only with bcrypt.
- `address`: 1–250 chars; `city`: 1–100 chars; `education`: 1–100 chars; leading/trailing whitespace is trimmed.
- `country`: ISO-3166 alpha-2 uppercase code.
- `aadhaarNumber`: exactly 12 digits. `panNumber`: `^[A-Z]{5}[0-9]{4}[A-Z]$`, normalized uppercase.
- Request bodies are at most 32 KB. Validation failures are atomic; no partial user/profile/password mutation is persisted.

## 12. Error contract and status semantics

All non-empty error bodies use RFC 7807-compatible JSON:

```json
{
  "type": "https://api.example.com/problems/validation",
  "title": "Validation failed",
  "status": 422,
  "code": "VALIDATION_ERROR",
  "detail": "One or more fields are invalid.",
  "traceId": "01J...",
  "errors": {
    "panNumber": ["PAN format is invalid."]
  }
}
```

`errors` is included only for safe field validation errors. `detail` is safe for end users. No error includes secrets, tokens, hashes, plaintext identifiers, stack traces, database diagnostics, or authorization internals.

| Status | Code(s) | Required meaning |
|---|---|---|
| `400` | `MALFORMED_REQUEST`, `INVALID_ID` | Malformed JSON/header/ID or unsupported media type. |
| `401` | `UNAUTHENTICATED`, `INVALID_CREDENTIALS`, `INVALID_REFRESH_TOKEN` | Missing/invalid/expired JWT, invalid login/current password, or invalid refresh token. Bad login is always `401`. |
| `403` | `FORBIDDEN` | Valid identity lacks the required role/resource permission. |
| `404` | `USER_NOT_FOUND`, `AUDIT_LOG_NOT_FOUND` | Requested resource is absent or intentionally undisclosed. |
| `409` | `USERNAME_NOT_UNIQUE`, `CONCURRENCY_CONFLICT`, `PASSWORD_REUSE` | Conflict; no mutation occurred. |
| `422` | `VALIDATION_ERROR`, `IMMUTABLE_FIELD` | Semantically invalid body/query, field rules, unsupported query value, or immutable field. |
| `428` | `PRECONDITION_REQUIRED` | Required `If-Match` header is missing/malformed. |
| `429` | `RATE_LIMITED` | Rate limit exceeded; may include `Retry-After`. |
| `500` | `INTERNAL_ERROR` | Unexpected safe operational failure. |
| `503` | `DEPENDENCY_UNAVAILABLE` | MongoDB/KMS/dependency unavailable; no plaintext fallback. |

## 13. Authorization matrix and audit obligations

| Endpoint group | Public | `User` | `Admin` | Audit action |
|---|---:|---:|---:|---|
| Health | Yes | Yes | Yes | None |
| Login / refresh / logout | Yes | Yes | Yes | `LOGIN`, `TOKEN_REFRESH`, `LOGOUT` |
| Admin users | No | No | Yes | `USER_CREATED`, `USER_READ`, `USER_UPDATED`, `USER_SOFT_DELETED` |
| Self service `/me` | No | Own record | Own record | `PROFILE_READ`, `PROFILE_UPDATED`, `PASSWORD_CHANGED` |
| Audit logs | No | No | Yes | `AUDIT_LOG_READ` |

The system records success/failure events for auditable operations with `status` exactly `success` or `failure`, UTC timestamp, available actor/target IDs, action, and correlation ID. Audit failure follows the durable outbox policy: a user mutation is not reported successful if its mandatory audit outbox record cannot be committed in the same transaction.

## 14. Implementation checklist for both tiers

1. Backend route declarations, DTOs, JSON naming policy, role policies, validation, RFC 7807 error mapping, ETag/If-Match behavior, and Mongo document mapping MUST match this file exactly.
2. Angular typed interfaces must mirror every response/request property and casing shown here. Collection services must consume `items`, `total`, `page`, `pageSize`, and `totalPages`.
3. Angular sends only the documented request keys, uses `page`/`pageSize` (never `skip`/`limit`), never exceeds `100`, and omits trailing slashes.
4. Angular stores/sends tokens only as defined in §2, skips auth endpoints in global-401 redirect logic, and handles `401`, `403`, `409`, `422`, `428`, and `429` according to §12.
5. API and client must not add legacy aliases such as `/login`, `/logs`, `/profile`, `/users/`, or `/api/v1/.../` with trailing slash.
