# ResourceFlow

ResourceFlow is a full-stack CRM/ERP-style application for managing inventory resources, customers, counterparties, and orders.

## Technology

- ASP.NET Core 10 minimal API and C# 14
- Entity Framework Core 10 with explicit migrations
- PostgreSQL 18
- Keycloak 26 with OpenID Connect, authorization code flow, and PKCE
- React 19, TypeScript 6, Vite 8
- Bootstrap 5.3 and Bootstrap Icons
- Docker Compose

## Start the complete application

Requirements: Docker Desktop.

```powershell
docker compose up --build -d
docker compose ps
```

Open the following services:

| Service | URL |
| --- | --- |
| Web application | <http://localhost:5173> |
| API health / OpenAPI document | <http://localhost:5080/health> / <http://localhost:5080/openapi/v1.json> |
| Keycloak administration | <http://localhost:8080/admin> |
| PostgreSQL | `localhost:5432` |

The development realm import creates these application users:

| Username | Password | Realm role | Access |
| --- | --- | --- | --- |
| `admin` | `admin` | `admin` | Full master-data management and all order operations |
| `user` | `user` | `user` | Read master data and create/manage their own orders |

The Keycloak administration account is also `admin` / `admin`. These credentials are development-only and must be replaced outside a local environment. Two-factor authentication is not configured.

## Role behavior

- Both roles can view resources, customers, counterparties, and orders.
- Administrators can create, edit, archive, and restore master data; view all orders; and perform any valid order transition.
- Users can create orders and view, edit, confirm, or complete only orders they own.
- API authorization is enforced server-side. Hiding UI controls is only a usability feature, not the security boundary.

## Business behavior

- Resources include SKU, type, category, unit, pricing, tax, quantity, reorder threshold, barcode, warehouse location, and active state.
- Customers and counterparties include business identity, contact, address, tax, payment, credit, and status fields.
- Orders use immutable line-price snapshots and calculate subtotal, tax, and total on the server.
- Draft orders do not affect inventory.
- Confirming an order validates availability and creates reservation stock movements.
- Cancelling a confirmed order releases reservations.
- Completing an order consumes its reservation without deducting inventory twice.
- Completed and cancelled orders remain immutable history.
- Optimistic concurrency tokens protect updates from lost writes.

## Database migrations

The API applies pending migrations automatically only when `Database__ApplyMigrations=true`. Docker Compose enables this for local development. Production deployment should execute migrations as a separate, controlled release step before starting the new API version.

Use the helper script from the repository root:

```powershell
# Install/update the local dotnet-ef tool and create a migration
.\scripts\migrations.ps1 add AddFeatureName

# Apply pending migrations
.\scripts\migrations.ps1 update

# Fail when the model differs from the committed migrations
.\scripts\migrations.ps1 check
```

An idempotent deployment script is generated at `deployment/migrations.sql`. Regenerate it after adding a migration:

```powershell
.\scripts\migrations.ps1 script
```

Never edit an already-applied migration. Add a new forward migration, review its SQL, test it against a production-like backup, and prepare a backup/restore plan for destructive schema changes.

## Local development

Start infrastructure:

```powershell
docker compose up database keycloak -d
```

Start the API:

```powershell
dotnet run --project src/ResourceOrderManager.Api --urls http://localhost:5080
```

Start the frontend in another terminal:

```powershell
cd src/resource-order-manager-web
npm install
npm run dev
```

The frontend build-time defaults point to the Docker ports. Override `VITE_API_URL`, `VITE_KEYCLOAK_URL`, `VITE_KEYCLOAK_REALM`, and `VITE_KEYCLOAK_CLIENT_ID` when using different addresses.

## Verification

```powershell
dotnet restore ResourceOrderManager.slnx
dotnet test ResourceOrderManager.slnx --no-restore
npm install --prefix src/resource-order-manager-web
npm run build --prefix src/resource-order-manager-web
npm audit --prefix src/resource-order-manager-web
dotnet list ResourceOrderManager.slnx package --vulnerable --include-transitive
docker compose config --quiet
```

## Architecture

The API separates domain entities, application services, infrastructure, security, contracts, and HTTP endpoints. Order lifecycle and inventory invariants live in the application layer, while endpoint modules handle transport and authorization concerns. The frontend centralizes authentication and API access and uses feature-oriented pages with reusable Bootstrap components.

The design intentionally stays modular without adding speculative abstractions. Domain rules have unit tests, persistence uses PostgreSQL-specific EF configuration, and Keycloak remains the identity source rather than duplicating credentials in the application database.

## Production checklist

- Replace every development password and store secrets in a managed secret store.
- Use HTTPS for the web application, API, and Keycloak; require HTTPS metadata.
- Run Keycloak in production mode with a separate database/schema and reviewed realm configuration.
- Restrict CORS and public ports to the deployed origins and trusted networks.
- Disable automatic API migrations and run reviewed migrations in the deployment pipeline.
- Back up PostgreSQL and periodically test restoration.
- Add centralized logs, metrics, tracing, health monitoring, rate limiting, and an audit retention policy.
- Pin and routinely update container images and application dependencies.
