# User Management System

A full-stack user management application with an Angular frontend, ASP.NET Core 8 API, and MongoDB persistence. It supports JWT-authenticated self-service profiles, administrator-managed user records, and audit-log review.

## Architecture

- `frontend/` — independently built Angular client.
- `backend/` — independently built ASP.NET Core 8 Web API.
- `contract/API_CONTRACT.md` — authoritative API, pagination, authentication, and error contract.
- MongoDB — users, refresh-token/session data, and audit records.

Business endpoints use `/api/v1` with no trailing slash. The unauthenticated liveness endpoint is `GET /api/health`. Production clients call the API on the same origin; the frontend must not bake a development API host into its bundle.

## Prerequisites

- Node.js 20 or later
- .NET SDK 8.0 or later
- Docker Desktop (for the composed environment)
- A running MongoDB instance when running the API outside Docker

## Environment configuration

Environment files are owned by the tier that consumes them. Do **not** create a root `.env` or root `.env.example`.

- `frontend/.env.example` documents frontend build-time settings, including `VITE_API_URL`. Its normal production value is empty so requests remain same-origin.
- `backend/.env.example` documents API settings, including MongoDB and JWT/KMS configuration. Copy it to `backend/.env` only for local development and keep real secrets out of source control.
- Mongo connection and database name are configured separately. `MONGODB_URI` contains the server/credentials only, while `MONGODB_DB` is the database name. In Compose, the backend uses the Mongo service DNS name: `mongodb://mongo:27017`, never `localhost`.

## Run independently (development)

Start MongoDB locally or use only the `mongo` Compose service in a separate terminal:

```bash
docker compose up mongo
```

Start the API from the backend project:

```bash
cd backend
dotnet run
```

Start the Angular client from the frontend project in another terminal:

```bash
cd frontend
npm install
npm start
```

The frontend development proxy forwards `/api` requests to the API. The client API origin defaults to an empty string, and `/api/v1` is supplied by the shared request-path contract.

## Run with Docker Compose

Build and run all three services:

```bash
docker compose up --build
```

Open `http://localhost:4200`. Compose exposes the API directly on port `8080`; check its liveness response at:

```bash
curl http://localhost:8080/api/health
```

Stop the stack while retaining Mongo data:

```bash
docker compose down
```

Remove the named development database volume as well:

```bash
docker compose down -v
```

## Seeded development account

With backend seeding enabled, the API creates the contract-defined development user idempotently on startup:

| Username | Password | Role |
|---|---|---|
| `ravi.kumar` | `Str0ng!Password-2026` | `User` |

Use these credentials only for local development. They exactly match the normative login example in `contract/API_CONTRACT.md`; do not publish, log, or reuse them outside development. Administrative access requires an active account with the exact `Admin` role.

## API contract highlights

- Login: `POST /api/v1/auth/login` with `username` and `password`.
- Authentication: `Authorization: Bearer <accessToken>`; the client stores tokens only under `ums.accessToken` and `ums.refreshToken`.
- Lists return the 1-based `{ items, total, page, pageSize, totalPages }` wrapper. `pageSize` is capped at 100.
- Sensitive Aadhaar and PAN values are encrypted at rest and returned only in masked form. Passwords, tokens, hashes, and plaintext identifiers must never be logged.

Read `contract/API_CONTRACT.md` before changing either tier so route paths, payload casing, roles, status codes, and pagination stay synchronized.

## License

This repository is **private and proprietary**. No license or permission to use, copy, modify, or distribute its contents is granted.
