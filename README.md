# MAVIO Flow

Independent Angular 21, .NET 10 and PostgreSQL demonstration by MAVIO Infotech. Demo workspaces are fictional, isolated, resettable and expire after 12 hours.

## Run and verify

Copy .env.example to .env and set the local database password. Run `docker compose up --build` and open http://127.0.0.1:5091/. Build Angular with `npm ci && npm run build` in Client. Build .NET with `dotnet build Server/API`. Run domain tests with `dotnet run --project Tests/Unit` and integration/browser tests with `npx playwright test` from Client. Set PRODUCT_BASE_URL to target another environment.

## Architecture and API

Domain applies business invariants, Application owns repository contracts, Infrastructure persists independently versioned workspaces in PostgreSQL, and API owns HTTP, authentication and authorization. Updates use optimistic concurrency checks and retry against the latest aggregate, so independent browser sessions and concurrent writes remain isolated. The signed demo cookie never grants staff permissions. The optional staff console is disabled in the public deployment.

See the SQL schema in Database and the OpenAPI description at /openapi/v1.json. Swagger UI is at /docs. The Render Blueprint uses one free Singapore Docker service, container-local PostgreSQL on a private Unix socket, and /health/ready. Data resets on restart or deployment. The Blueprint requests deployment after successful CI checks with a connected Git provider.

## Demo limits

Records and actions are capped to keep disposable workspaces small. This product demonstrates workflows over fictional records. It is designed for the public demo, with no external data integration or durable business records.
Approval roles are simulated within each workspace. Escalation is triggered by checking overdue work, and notifications stay in the app.

## Continuous deployment

Render tracks the main branch and deploys after GitHub Actions checks pass.
