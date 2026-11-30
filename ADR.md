# Architecture Decision Records

## ADR-001 — Architecture & Dependency Direction

**Status:** Accepted

### Context

Learniverse is split into `Domain`, `Application`, `Persistence`, `Infrastructure`, and `API`.

The intended dependency direction is:

Application → Domain

Persistence → Application
Persistence → Domain

Infrastructure → Application
Infrastructure → Domain
Infrastructure → Persistence

API → Application
API → Infrastructure

The API is the composition root and currently also references `Persistence` to register its services. This implementation reference does not allow `Application` to depend on `Persistence`.

### Decision

Keep the current Clean Architecture boundaries.

- `Domain` contains entities and domain rules.
- `Application` contains use cases, handlers, validators, DTOs, and abstractions.
- `Persistence` contains EF Core and database-related implementations.
- `Infrastructure` contains technical implementations such as Identity and authentication-related services.
- `API` contains HTTP concerns and application composition.

Application code must depend on abstractions rather than concrete Persistence or EF Core implementations. `Application` must not reference `Persistence` or depend directly on `AppDbContext`.

### Consequences

This keeps Application independent from EF Core and concrete infrastructure implementations. The API may reference implementation projects as needed to compose the application at startup.

---

## ADR-002 — Application Flow & Persistence Abstractions

**Status:** Accepted

### Context

Application use cases use CQRS and MediatR. Database access is hidden behind repository abstractions.

### Decision

Use Commands and Queries through MediatR.

Write operations follow:

Command Handler → Repository → Aggregate / Domain behavior → IUnitOfWork

Read operations follow:

Query Handler → Repository abstraction → DTO projection in the query

Rules:

- Application handlers must not use `AppDbContext` directly.
- Repositories must not expose `IQueryable`.
- Query projections should be performed in the Repository before materialization, and queries should return DTOs rather than tracked domain entities.
- Queries do not use `IUnitOfWork`.
- Commands use `IUnitOfWork` to save changes and, when needed, manage transactions.

`IUnitOfWork` exposes:

- `SaveChangesAsync`
- `BeginTransactionAsync`
- `CommitTransactionAsync`
- `RollbackTransactionAsync`

`AppDbContext` implements `IUnitOfWork`.

### Known Deviation

Some existing query handlers load entities and map them to response DTOs in Application. This is a known deviation from the query projection rule. Do not refactor these handlers as part of unrelated work; discuss the change first.

### Consequences

Handlers remain independent from EF Core and persistence implementation details. Query projection rules also make it clear where database-side filtering and mapping belong.

---

## ADR-003 — DDD Aggregate Boundaries

**Status:** Accepted

### Context

Course content is structured as:

Course → Section → Lesson

`Category` and `Enrollment` are separate aggregates.

### Decision

- `Course` is the aggregate root for course structure.
- `Section` belongs to a `Course`.
- `Lesson` belongs to a `Section`.
- Mutations must use the relevant domain behavior and preserve the owning aggregate's rules; child entities are not treated as unrelated aggregates.
- The domain model intentionally has no parent navigation from `Section` to `Course` or from `Lesson` to `Section`. Queries that need parent data use explicit joins in Repository implementations.
- Child construction is controlled by the owning domain behavior. Child constructors are `internal` where required by the current model.
- Repositories are specific to the project's aggregates; do not introduce a generic repository.

This decision applies to domain mutations. Read operations do not have to traverse the aggregate hierarchy.

### Consequences

Domain rules stay near the entities that own them, while query implementations can use explicit joins without adding parent navigations that weaken the chosen boundaries.

---

## ADR-004 — Persistence, Soft Delete & Auditing

**Status:** Accepted

### Context

The system needs consistent behavior for deletion, query visibility, and auditing.

### Decision

Use soft delete for:

- `Course`
- `Section`
- `Lesson`
- `Category`

`Enrollment` does not use soft delete; its status represents its lifecycle.

EF Core global query filters exclude soft-deleted records from normal queries. Soft-deleted records should be accessed explicitly only when a use case requires it.

Soft deletion follows the domain's cascade rules:

- Deleting a course soft-deletes its sections and lessons.
- Deleting a section also soft-deletes its lessons.

Unique indexes on soft-deletable entities must account for soft-deleted rows, using filtered indexes where appropriate.

Global query filters apply to each `DbSet`, including queries involving joins. Code that reaches a parent through a child must handle the parent being unavailable, including when it has been soft-deleted.

Audit timestamps are handled centrally in `AppDbContext.SaveChangesAsync`:

- New entities receive `CreatedAtUtc`.
- Modified entities retain `CreatedAtUtc` and receive an updated `UpdatedAtUtc`.
- Handlers must not set these timestamps manually.

Course status `Archived` is distinct from soft deletion; its access behavior is documented in ADR-006.

### Consequences

Deletion and auditing behavior stay consistent. Query filters must be considered when joining related data, and soft deletion must not be confused with archiving.

---

## ADR-005 — Identity, Registration & Authentication

### Context

Learniverse uses ASP.NET Core Identity for user and role management. The API uses JWT Bearer authentication.

### Decision

`ApplicationUser` extends `IdentityUser`.

`AppDbContext` inherits from:

`IdentityDbContext<ApplicationUser>`

Application use cases access Identity operations through the application-level `IIdentityService` abstraction. Its concrete implementation is handled in Infrastructure.

Self-registration creates a user and assigns the `Student` role. User creation and initial role assignment are handled in one transaction.

### Current Implementation

The current roles are:

- `Student`
- `Instructor`
- `Admin`

Login accepts an email address or username and uses ASP.NET Core Identity sign-in checks, including lockout handling.

Identity currently requires unique email addresses. Passwords must be at least 8 characters and contain an uppercase letter, a lowercase letter, a digit, and a non-alphanumeric character. Lockout is enabled for new users after 5 failed attempts for 15 minutes.

The API issues JWT Bearer access tokens containing the user ID as the subject and the user's roles. Tokens are signed with HMAC-SHA256 and use configured issuer, audience, and expiration values.

The API validates the token signature, issuer, audience, and lifetime. JWT options are validated at application startup.

### Consequences

Application use cases remain independent from ASP.NET Core Identity implementation types.

Authentication and role claims are available to API authorization and current-user services.

Refresh-token issuance and rotation are implemented as documented in ADR-010.

---

## ADR-006 — Course Visibility & Content Access

### Context

Course status, ownership, and enrollment determine who can view course metadata, sections, and lessons. Course visibility is separate from course modification authorization.

### Decision

A course owner is identified by matching the current user's ID with `Course.InstructorId`. The owner does not need the `Instructor` role for course visibility.

For course metadata and sections:

| Course status | Who can view |
|---|---|
| `Published` | Everyone, including anonymous users |
| `Archived` | Admin, owner, or a student with an `Active` or `Completed` enrollment |
| `Draft` | Admin or owner |

Full course lesson endpoints require authentication.

| Course status | Who can access all lessons |
|---|---|
| `Published` | Admin, owner, or a student with an `Active` or `Completed` enrollment |
| `Archived` | Admin, owner, or a student with an `Active` or `Completed` enrollment |
| `Draft` | Admin or owner; enrollment does not grant access |

For a `Published` course, an authenticated user who can view the course but is not enrolled receives `403 Forbidden` when requesting all course lessons.

For an `Archived` or `Draft` course, authenticated users who are not allowed to view its lessons receive `404 Not Found`.

Preview lesson metadata remains public for preview lessons in `Published` courses through the existing public lesson endpoints. Preview access does not make the rest of a course's lessons public.

Course modification authorization is separate from visibility. Modification endpoints require the `Instructor` or `Admin` role and use `ICourseAuthorizationService` to check whether the caller is an Admin or the course owner.

### Consequences

Students with `Active` or `Completed` enrollments retain access to `Archived` courses. `Draft` courses and other hidden courses remain protected. Course visibility and course modification remain separate authorization decisions.

---

## Current Implementation — Enrollment & Payment

Paymob is the selected payment provider and is integrated behind the `IPaymentGateway` abstraction. Starting a payment creates a payment attempt for a published paid course. A verified server-side Paymob notification, rather than a browser redirect, confirms payment and triggers enrollment provisioning. Duplicate notifications are handled without provisioning the enrollment more than once. A cancelled enrollment is reactivated when a later successful payment is confirmed.

Concurrent persistence conflicts while processing a verified notification, including payment row-version conflicts and duplicate enrollment insertion, are rolled back and returned as retryable webhook responses (`503 Service Unavailable`). Paymob's retry behavior for these responses must be confirmed before production.

Administrators can request a full refund through Paymob. Refund status is tracked locally and reconciled against the provider before the payment and related enrollment are updated. The payment, enrollment, webhook, and refund flows have been exercised in Paymob Test Mode.

## Pending Decisions — Enrollment & Payment

The following product or policy decisions remain open:

- Free courses are not currently supported. The payment-start flow rejects courses that do not require payment, and no free-enrollment flow exists. Whether free courses will be supported in the future remains undecided.
- Whether a `Completed` enrollment may be cancelled outside the refund flow. The current domain method permits cancellation, but the product policy is not documented.
- How soft-deleting a course should affect active or paid enrollments. Soft deletion remains separate from archiving.

---

## ADR-007 — Password Reset & Email Delivery

**Status:** Accepted

### Context

The API needs a password recovery flow that does not reveal whether an email address belongs to an account. The solution must fit the existing Clean Architecture boundaries and support a future frontend, while the project currently remains backend-only.

### Decision

- Use ASP.NET Core Identity's Data Protection token provider to generate and validate password-reset tokens through `IIdentityService`. Set their lifespan to one hour.
- Expose anonymous `POST /api/auth/forgot-password` and `POST /api/auth/reset-password` endpoints. Apply Rate Limiting to both endpoints, and return the same response from the forgot-password endpoint whether or not the email belongs to an account.
- Build reset links from the configured `PasswordReset:ResetPasswordUrl`, never from request host data. Put the email and Base64Url-encoded token in the URL fragment.
- Keep the generic `IEmailSender` abstraction in Application. Use `LoggingEmailSender` in Development and send through Resend's HTTP API in other environments.
- Do not write the reset token or link to logs.

### Consequences

- Reset tokens are Data Protection tokens and are not persisted as application records; this flow requires no database migration.
- A frontend page must read the URL fragment and submit the email, token, and new password to the reset endpoint. Production email delivery requires valid Resend configuration and a verified sending domain.
- Access JWTs issued before a password reset remain valid until their configured expiration; password reset does not revoke them.

---

## ADR-008 — Server-side Course Pagination

**Status:** Accepted

### Context

The course-list endpoint previously returned all visible courses in one response. The API needs to limit each response while preserving the existing course-visibility rules.

### Decision

- Apply server-side pagination to `GET /api/courses`.
- Use one-based `pageNumber` and `pageSize` query parameters. Default to page `1` and page size `10`; accept page sizes from `1` through `50`.
- Apply the existing visibility filters before counting and paging results in the database.
- Order results by course title and then course ID to keep page ordering deterministic.
- Return a paged response containing `items`, `pageNumber`, `pageSize`, `totalCount`, and `totalPages`.
- Pagination is enabled for the course list only; other list endpoints remain unchanged until separately designed.

### Consequences

- The response shape of `GET /api/courses` is now a paged object rather than a bare list, so API consumers must read the `items` field and pagination metadata.
- The repository performs counting and page selection in the database instead of loading all visible courses into application memory.

---

## ADR-009 — Email Confirmation

**Status:** Accepted

### Context

New accounts should prove ownership of their email address before signing in. The API currently has no frontend, so the confirmation link must target a URL supplied through configuration and consumed by a future frontend.

### Decision

- Generate and verify email-confirmation tokens through ASP.NET Core Identity. Use a dedicated Data Protection token provider with a 24-hour lifespan; keep the default provider lifespan at one hour for password-reset tokens.
- Send a confirmation message after registration and expose anonymous `POST /api/auth/confirm-email` and `POST /api/auth/resend-confirmation` endpoints.
- Require confirmed email for sign-in. The bootstrap administrator remains confirmed by the existing seeding flow.
- Return a generic response from the resend endpoint whether the address is unknown, already confirmed, or eligible for another message.
- Apply IP-based Rate Limiting to both endpoints. Do not write confirmation tokens or links to logs.
- Build links from the configured `EmailConfirmation:ConfirmationUrl`, never from request host data. Put the escaped email and Base64Url-encoded token in the URL fragment.
- Keep email delivery behind the Application `IEmailSender` abstraction. Use `LoggingEmailSender` in Development and Resend's HTTP API outside Development.

### Consequences

- Email confirmation uses the existing Identity email-confirmed field and requires no database migration.
- Users must open a frontend confirmation page that reads the URL fragment and submits the email and token to the API. That frontend page does not exist yet.
- Production startup requires a valid HTTPS `EmailConfirmation:ConfirmationUrl` and valid Resend configuration. The sending domain must be verified with the provider before real delivery.
- Development logging intentionally does not expose the confirmation token or link, so local manual confirmation requires a safe debugging or test mechanism.

---

## ADR-010 — Refresh Tokens

**Status:** Accepted

### Context

The API issues short-lived JWT access tokens. Clients need a way to renew an authenticated session without resubmitting credentials, while the server must support token rotation, logout, and revocation after a password reset.

### Decision

- Issue a cryptographically random opaque refresh token after successful login. Store only its SHA-256 hash in a `RefreshTokens` table linked to the Identity user.
- Support multiple device sessions by assigning each login a separate token family. Rotate the refresh token on every successful refresh and invalidate the token that was presented.
- Set a 7-day inactivity expiration and a 30-day absolute session lifetime. Rotation does not extend the session beyond its absolute expiration.
- Detect reuse of a revoked token, revoke all active refresh tokens for that user, and return an authentication failure. Use optimistic concurrency through a SQL Server `rowversion` column to prevent concurrent refresh requests from both succeeding.
- Retain expired or revoked refresh-token records for 30 days before cleanup. Run cleanup every six hours in a hosted service and delete eligible records from the database.
- Send the refresh token only in the `__Host-LearniverseRefreshToken` cookie with `HttpOnly`, `Secure`, `SameSite=Strict`, and `Path=/`. Keep the access token in the login/refresh JSON response.
- Expose anonymous `POST /api/auth/refresh` and `POST /api/auth/logout` endpoints because refresh and logout are authorized by the cookie. Apply IP-based Rate Limiting to both.
- Revoke a user's active refresh tokens in the same transaction as a successful password reset. Logout revokes the presented refresh token and clears its cookie.

### Consequences

- A database migration creates the refresh-token table. The API applies pending migrations at startup.
- Refresh tokens are not exposed to browser JavaScript. A future browser client must send the cookie with requests; a frontend hosted on a different site may require revisiting the cookie, CORS, and CSRF policy.
- Logout and password reset revoke refresh tokens, but already-issued access JWTs remain usable until their configured expiration (currently 60 minutes).
- Reusing a rotated token revokes all active refresh-token sessions for that user, requiring the user to sign in again on each device.

---

## ADR-011 — Logging, Metrics & Distributed Tracing

**Status:** Accepted

### Context

The API needs structured application logs and operational telemetry that can help diagnose requests and observe application and dependency behavior. The hosting platform and telemetry backend have not yet been selected.

### Decision

- Use Serilog as the API logging provider, writing structured logs to the console and routing the existing `ILogger` messages through Serilog.
- Add one HTTP request summary log with method, path, status code, and elapsed time. Do not capture request or response bodies, headers, cookies, passwords, tokens, or payment data.
- Use OpenTelemetry instrumentation for incoming ASP.NET Core requests, outgoing `HttpClient` calls, SQL Client operations, and .NET runtime metrics.
- In Development, export traces and metrics to the console for local inspection.
- Export traces and metrics through OTLP when `OpenTelemetry:Otlp:Endpoint` is configured. Do not assume a collector URL or hosting provider in application code.
- Do not capture SQL query parameters.

### Consequences

- The API can emit logs locally and provide traces and metrics to a compatible OTLP collector when one is configured.
- Production telemetry collection requires selecting and operating an OTLP-compatible collector or backend and supplying its endpoint through environment configuration.
- Console exporters are intended for local development; production deployments should configure an OTLP destination rather than rely on console output for telemetry retention.
