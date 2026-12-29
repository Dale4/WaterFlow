# WaterFlow API

ASP.NET Core 10 Minimal API scaffold, packaged as a Docker image.

## Endpoints

| Method | Path | Description |
| --- | --- | --- |
| GET | `/` | Service status JSON |
| GET | `/hello` | Plain-text greeting |
| GET | `/hello2` | Plain-text greeting (v2) |
| GET | `/health` | Health check |
| GET | `/openapi/v1.json` | OpenAPI document |
| POST | `/auth/login` | Email and password. The host selects the tenant. Returns a 30-minute JWT |
| GET | `/tenant` | Host tenant name and slug. Tenant hosts only |
| GET | `/auth/me` | Caller identity. Accepts a platform token or a tenant token |
| POST | `/auth/change-password` | Signed-in user changes their password |
| POST | `/auth/forgot-password` | Starts a reset. Does not return the token |
| POST | `/auth/reset-password` | Completes a reset with an Identity token |
| POST | `/auth/users` | Tenant Operator creates a user in their tenant |
| POST | `/auth/users/{userId}/password` | Tenant Operator sets a password for a user in their tenant |
| POST | `/tenants` | Platform admin creates a tenant and its first Operator |
| POST | `/tenants/{tenantId}/operators` | Platform admin adds an Operator to an existing tenant |
| POST | `/platform-admins` | Platform admin creates another platform admin |
| DELETE | `/platform-admins/{userId}` | Platform admin removes a platform admin |
| GET | `/documents` | Public list of this subdomain's website documents |
| GET | `/documents/{id}/file` | Public download of one website document for this subdomain. `mode=inline` opens the file in the browser; `mode=attachment` (default) downloads it |
| POST | `/documents` | Operator adds a document for this water company |
| DELETE | `/documents/{id}` | Operator removes a document for this water company |

## Authentication

Accounts are ASP.NET Identity users. Passwords are hashed by Identity and are not stored or returned. After login the API trusts a short-lived JWT instead of the password.

A person belongs to a water system through a `Membership` row. The role on that row is the role in a tenant JWT. Phase 1 roles:

| Role | Access |
| --- | --- |
| Operator | Manage users in that tenant |
| BillingClerk | Write tenant data. Cannot manage users |
| Board | Read that tenant |
| Homeowner | Read that tenant |

`PlatformAdmin` is not a membership. That token has `platform_role` and no `tenant_id`. Sign in on the platform host to get it. Sign in on a tenant host to get a membership token for that water system. The login body is email and password only. The host selects the tenant.

Hosts:

| Host | Use |
| --- | --- |
| `waterflowsys.com` | Platform admin |
| `newave.waterflowsys.com` | New Ave Mutual Water |
| `{slug}.waterflowsys.com` | Other production tenants |
| `dev.waterflowsys.com` | Platform admin in non-prod |
| `{slug}.dev.waterflowsys.com` | Tenants in non-prod |
| `waterflowsys.localhost` | Local platform |
| `{slug}.localhost` | Local tenant, for example `newave.localhost` |

An unknown host returns 404. A JWT is accepted only on the host that issued it. `/health` is allowed on any host so a load balancer can check the task.

Startup does not create a water system. After signing in as the platform admin on the platform host, create the first one with `POST /tenants`. The body is the tenant name (for example `New Ave Mutual Water`), the slug (`newave`), the operator username, and the operator password. The username is stored as both the login name and the email. A duplicate tenant name or slug returns 409.

`POST /tenants/{tenantId}/operators` is the recovery path when that tenant's operator cannot sign in. A new username creates an Operator. An existing username that is not already a member of that tenant gets an Operator membership, and the password is left unchanged. Billing clerks, board members, and homeowners are still created with `POST /auth/users` by a tenant Operator.

Later business tables carry `TenantId` and are filtered to the tenant selected by the host. The JWT `tenant_id` must match that host.

This cutover uses a new empty database. Startup applies the Initial schema, which already includes `Tenant.Slug`. Do not reuse the previous database.

There is no public registration. Do not put the database password or JWT signing key in `appsettings.json`.

Local User Secrets on `src/WaterFlow.Api`:

```bash
dotnet user-secrets --project src/WaterFlow.Api set "ConnectionStrings:WaterFlow" "Host=localhost;Port=5432;Database=waterflow;Username=YOUR_USER;Password=YOUR_PASSWORD"
dotnet user-secrets --project src/WaterFlow.Api set "Jwt:SigningKey" "YOUR_SIGNING_KEY_AT_LEAST_32_CHARACTERS"
dotnet user-secrets --project src/WaterFlow.Api set "Jwt:Issuer" "WaterFlow"
dotnet user-secrets --project src/WaterFlow.Api set "Jwt:Audience" "WaterFlow"
```

Optional platform admin, created on startup when both values are set and no platform admin exists yet. This account has no tenant. On Fargate the deploy script sets `Seed__OperatorEmail` and `Seed__OperatorPassword` from `-SeedOperatorEmail` and `-SeedOperatorPassword`, or from `AWS_OPERATOR_EMAIL` and `AWS_OPERATOR_PASSWORD` in `http/.env`. Sign in as that account and call `POST /platform-admins` with the replacement email and password. Then `DELETE /platform-admins/{userId}` removes the seed. Startup does not put that seed back while another platform admin remains. Deleting the last platform admin returns 409. If every platform admin is removed, the next startup creates the seed again. An existing username that is not already a platform admin gets the role and keeps their current password. A removed admin who has no tenant membership is deleted. A removed admin who still belongs to a tenant keeps that membership.

```bash
dotnet user-secrets --project src/WaterFlow.Api set "Seed:OperatorEmail" "admin@example.com"
dotnet user-secrets --project src/WaterFlow.Api set "Seed:OperatorPassword" "YOUR_PASSWORD"
```

Production reads `DB_HOST`, `DB_PORT`, `DB_NAME`, `DB_USER`, and `DB_PASSWORD` (already set on the Fargate task). Also set `JWT_SIGNING_KEY`, `JWT_ISSUER`, and `JWT_AUDIENCE` on the task before deploying an image that includes login. Do not commit those values.

## Run locally

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project src/WaterFlow.Api
```

The HTTP profile listens on `http://localhost:5080`.

```bash
curl http://localhost:5080/hello
curl http://localhost:5080/health
curl -H "Host: newave.localhost" http://localhost:5080/tenant
```

`localhost` is the platform host. Tenant API calls must send the tenant host, for example `Host: newave.localhost`.

## Web

The login app lives in [web/](web/). It is a separate Vite project and is not part of the API image. Local sign-in does not use S3 or CloudFront.

On a tenant host the public pages are Home, About Us, Services, Documents, and Contact Us. Each subdomain, and therefore each water company, has its own documents. `newave.waterflowsys.com` lists New Ave files only. Another `{slug}.waterflowsys.com` host lists that company's files only. Documents are grouped into Board Meeting Minutes, Board Meeting Agendas, Annual Shareholders' Meeting, Water Quality, Special Projects, Bylaws & Company Info, and Notices. Minutes, agendas, annual meeting files, and water-quality reports are listed by year, newest first. Anyone on that host can open and download those files. An Operator signed in to that water system can add or remove them from the operations console. Staff reach the console from the Staff Login link in the public footer. Files are stored with the tenant record, up to 20 MB each.

Start the API first, then the web app:

```bash
npm install --prefix web
npm run dev --prefix web
```

The dev server listens on port 5173 and accepts `*.localhost`. Open the platform at `http://waterflowsys.localhost:5173` and New Ave at `http://newave.localhost:5173`. The browser calls `/api` on that server. Vite forwards those requests to `http://localhost:5080`, strips the `/api` prefix, and keeps the original Host, so `POST /api/auth/login` on `newave.localhost` reaches `POST /auth/login` for that tenant. Leave `VITE_API_BASE_URL` unset locally. It defaults to `/api`.

Sign in with email and password. The address selects the tenant. The app stores the JWT in `sessionStorage` and loads `GET /auth/me`. Log out clears that session. A refresh keeps the session until the token is missing or `/auth/me` returns 401.

Deploy is a separate step. After wildcard DNS and TLS exist, build with `VITE_API_BASE_URL=/api`, upload the `web/dist` files to a private S3 bucket, and serve them with CloudFront on `waterflowsys.com` and `*.waterflowsys.com`. Send `/api/*` on every host to the load balancer. This repository does not create that bucket, distribution, certificate, or DNS. `ASPNETCORE_PATHBASE=/waterflow` remains available only if a transitional load balancer still needs the old path prefix.

## Tests

```bash
dotnet test WaterFlow.slnx
```

See [docs/testing.md](docs/testing.md) for the unit vs integration split and what each test covers.

## Docker

Build and run the image:

```bash
docker build -t waterflow-api .
docker run --rm -p 8080:8080 waterflow-api
```

Then:

```bash
curl http://localhost:8080/hello
curl http://localhost:8080/health
```

## CI / ECR

GitHub Actions runs [`.github/workflows/build-and-push-ecr.yml`](.github/workflows/build-and-push-ecr.yml) on pull requests, merges to `main`, and manual `workflow_dispatch`.

The pipeline always **builds**, then **tests**. The image is pushed only if both succeed.

- **Pull requests:** `dotnet build` then `dotnet test --no-build`
- **Merge to `main` (and manual runs on `main`):** the same build and test, then a `linux/amd64` image is pushed to ECR

Image:

`{AWS_ACCOUNT_ID}.dkr.ecr.{AWS_REGION}.amazonaws.com/waterflow/dataservices`

Tags: git SHA and `latest`.

Set these repository variables under **Settings → Secrets and variables → Actions → Variables** before the first push to ECR:

| Variable | Purpose |
| --- | --- |
| `AWS_ROLE_ARN` | IAM role trusted by GitHub OIDC for this repo |
| `AWS_REGION` | Region of the ECR repository |
| `AWS_ACCOUNT_ID` | Account ID used to form the ECR registry URL |

The role must allow ECR push to `waterflow/dataservices` (`ecr:GetAuthorizationToken` plus `PutImage` and layer-upload actions on that repository). GitHub does not update Fargate.

## Deploy to Fargate

After the image is in ECR, and after the app-platform env exists, point the service at `:latest`:

```powershell
.\scripts\deploy-to-fargate.ps1
.\scripts\deploy-to-fargate.ps1 -Env test
```

Destroy the current system and deploy against a new empty database. The target public hosts are `waterflowsys.com`, `*.waterflowsys.com`, and `*.dev.waterflowsys.com`. Wildcard DNS and TLS live in the app-platform stack.

Until that stack serves those hosts, a transitional ALB may still use the `/waterflow` path prefix:

```powershell
curl http://app-plat-dev-926912358.us-west-1.elb.amazonaws.com/waterflow/hello
curl http://app-plat-dev-926912358.us-west-1.elb.amazonaws.com/waterflow/health
```

That URL works only while `ASPNETCORE_PATHBASE=/waterflow` is set. The ALB host must still be a recognized platform or tenant host, or the request returns 404. `/health` is exempt.

Run this with your AWS CLI user (not GitHub). Use it when a new image has been pushed, and again after you destroy and recreate the env. CloudFormation comes up on nginx and does not set the platform seed. `.\scripts\deploy-to-fargate.ps1` registers a new task revision, writes `Seed__OperatorEmail` and `Seed__OperatorPassword`, and updates the service to that revision.

The script keeps the existing ALB target on port 80 (that cannot be changed on a live service) and runs the container as root so Kestrel can bind `:80`. The aspnet image otherwise exits with `Permission denied`.

Before deploying a build that includes login, add `JWT_SIGNING_KEY`, `JWT_ISSUER`, and `JWT_AUDIENCE` to the Fargate task definition. The deploy script keeps those values. It replaces only the image and the two seed variables.

Requires AWS CLI credentials that can describe/update the ECS service, register a task definition, `iam:PassRole` the task roles, and attach `AmazonECSTaskExecutionRolePolicy` to the task execution role (so Fargate can pull from private ECR).
