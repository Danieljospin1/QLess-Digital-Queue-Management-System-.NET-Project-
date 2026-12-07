# QLess API & Team Developer Guide

> **Project:** QLess Digital Queue Management System  
> **Repository:** [Danieljospin1/QLess-Digital-Queue-Management-System-.NET-Project-](https://github.com/Danieljospin1/QLess-Digital-Queue-Management-System-.NET-Project-)  
> **Document:** API reference, local setup, database setup, deployment and team workflow  
> **Last reviewed:** 6 December 2026

---

## 1. What QLess does

QLess is a digital queue-management platform. Customers can find an organization, choose a branch and service, join a queue from a phone, and monitor their ticket. Organization administrators configure branches, services, employees and counters. Employees operate the queue assigned to their counter.

The system supports:

- Organization registration and administrator onboarding.
- Customer registration and authentication.
- Authenticator-app multi-factor authentication (MFA) for organization administrators and employees.
- Organization, branch and service discovery.
- Multiple branches per organization.
- A shared organization-level service catalogue.
- Branch service availability based on active counters for that service.
- Multiple counters for a service, each with its own daily queue.
- Customer ticket creation with `REMOTE` or `ONSITE` as the join method.
- Automatic assignment to the shortest eligible open queue at the selected branch.
- FIFO ordering within each counter queue.
- Customer ticket history, status tracking and cancellation while a ticket is still waiting.
- Employee queue start, pause, resume, next-ticket and end operations.
- Administrator management of organization details, branches, services, employees, counters and employee-service assignments.
- Administrator and employee dashboards.
- Real-time queue-display and customer-ticket updates through SignalR.
- Organization-timezone-aware daily queue dates and dashboard reporting.

### Queue and ticket states

Queue states:

- `NOT_STARTED`
- `OPEN`
- `PAUSED`
- `CLOSED`

Ticket states:

- `WAITING`
- `CALLED`
- `SERVED`
- `SKIPPED`
- `CANCELLED`

There is no `SERVING` ticket state in the current queue workflow. A ticket is marked `CALLED` when it is called to the counter. When the employee advances to the next ticket, the previously called ticket is completed as `SERVED`.

---

## 2. Architecture and technology

| Layer | Technology | Responsibility |
|---|---|---|
| Frontend | React + Vite | Customer, employee and administrator user interfaces |
| Backend | ASP.NET Core Web API, .NET 10 | REST endpoints, authentication, authorization and queue business logic |
| Database | Microsoft SQL Server / Azure SQL | Persistent application data |
| Data access | `Microsoft.Data.SqlClient` | Parameterized SQL and database transactions |
| Authentication | JWT + BCrypt + TOTP | Access tokens, password hashing and authenticator MFA |
| Real-time | ASP.NET Core SignalR | Live queue display and customer ticket notifications |
| API documentation | Swagger / OpenAPI | Interactive API testing in Development |
| Backend hosting | Azure App Service | Production API hosting |
| Database hosting | Azure SQL Database | Production database |
| Frontend hosting | Render Static Site | Production React application |
| CI/CD | GitHub Actions | Automated build, tests and deployment |

**Database access rule:** the backend uses direct SQL through `Microsoft.Data.SqlClient`. Entity Framework Core is not used. Keep SQL parameterized; do not build SQL statements by concatenating user input.

### Repository layout

The repository is organized as a monorepo:

```text
QLess-Digital-Queue-Management-System-.NET-Project-/
│
├── backend/
│   ├── QLess.Api/
│   │   ├── Controllers/
│   │   ├── Data/
│   │   ├── DTOs/
│   │   ├── Hubs/
│   │   ├── Services/
│   │   ├── Program.cs
│   │   └── QLess.Api.csproj
│   │
│   ├── QLess.Api.Tests/
│   └── database/
│       └── qlessScript.sql
│
├── frontend/
│   ├── src/
│   ├── public/
│   ├── package.json
│   └── vite.config.js
│
├── .github/
│   └── workflows/
├── .env.example
├── .gitignore
├── QLess.slnx
└── README.md
```

Some individual filenames may change as the team develops the project. Check the actual repository tree before adding a new controller or service.

---

## 3. Production deployment

The API, database and frontend are deployed separately.

| Component | Hosting provider | Address / resource |
|---|---|---|
| API | Azure App Service | `https://qless-api-adbjc7hgcnh0bvch.southafricanorth-01.azurewebsites.net` |
| Database | Azure SQL Database | Server: `qlessdbserver.database.windows.net` |
| Database name | Azure SQL Database | `QLessDB` |
| Frontend | Render Static Site | `https://qless-digital-queue-management-system.onrender.com` |
| SignalR hub | Hosted by the API | `/hubs/queue` |

The production API base URL is:

```text
https://qless-api-adbjc7hgcnh0bvch.southafricanorth-01.azurewebsites.net
```

The production frontend uses the API base URL configured in Render as `VITE_API_BASE_URL`.

### Production configuration

The API receives its production configuration through Azure App Service application settings. Important setting names include:

```text
ConnectionStrings__QLessConnection
Jwt__Key
Jwt__Issuer
Jwt__Audience
Jwt__ExpirationMinutes
ASPNETCORE_ENVIRONMENT
```

The production database connection string and JWT signing key are secrets. They must be obtained from the project maintainer through an approved secure channel. Do not put production credentials in this document, a source file, a screenshot, a commit or a public message.

The API's CORS policy allows the local Vite origin and the deployed Render frontend origin. If the frontend domain changes, update the API CORS configuration as well.

Swagger is enabled in Development. It is not enabled in the production environment by the current application configuration.

---

## 4. Prerequisites for teammates

Install the following before running the project:

1. **Git** – to clone and update the repository.
2. **.NET 10 SDK** – to build and run the API and tests.
3. **Node.js and npm** – use the Node version required by the frontend workflow (Node 22 is used by CI).
4. **SQL Server** – SQL Server LocalDB is suitable for Windows local development. SQL Server Developer Edition or another SQL Server instance can also be used.
5. **SQL Server Management Studio (SSMS)** or Azure Data Studio – to create the local database and execute the SQL script.
6. **Visual Studio 2022** or **Visual Studio Code** – for development.
7. **Postman** or Swagger – for endpoint testing.

Check installed versions:

```powershell
git --version
dotnet --version
node --version
npm --version
```

The backend targets `net10.0`. Install the .NET 10 SDK, not only the runtime.

---

## 5. Clone the repository

Open PowerShell and run:

```powershell
git clone https://github.com/Danieljospin1/QLess-Digital-Queue-Management-System-.NET-Project-.git

cd QLess-Digital-Queue-Management-System-.NET-Project-
```

Check the current branch and working tree:

```powershell
git branch
git status
```

To get the latest changes later:

```powershell
git pull origin main
```

If the team is working on a feature branch, switch to that branch instead of committing directly to `main`.

---

## 6. Set up the database

### 6.1 Database script location

The SQL Server schema script maintained in the repository is:

```text
backend/database/qlessScript.sql
```

This is the database setup script teammates should use. Do not use an old exported schema or an old test-database backup in place of the repository script.

The script creates the QLess tables, constraints, indexes and relationships required by the API. It is a schema setup script, not a substitute for application configuration.

### 6.2 Create a local database

For Windows SQL Server LocalDB, open PowerShell from the repository root.

First, create an empty database if it does not already exist:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -Q "IF DB_ID(N'QLessDB') IS NULL CREATE DATABASE [QLessDB];"
```

Then execute the repository script against that database:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -d "QLessDB" -i "backend/database/qlessScript.sql"
```

Alternatively:

1. Open SSMS.
2. Connect to `(localdb)\MSSQLLocalDB`.
3. Create a database named `QLessDB`.
4. Open `backend/database/qlessScript.sql`.
5. Select `QLessDB` as the query's target database.
6. Execute the script.
7. Refresh the database tree and confirm that the tables were created.

If `sqlcmd` is not available in the terminal, use SSMS.

**Important:** before executing the script, check that it targets the database you intend to initialize. Do not run a script that creates `QLess_TestDB`, points to a developer-specific `.mdf` file, or switches to an unrelated database when your goal is to initialize `QLessDB`. The test database is separate from the local development database.

### 6.3 Production Azure SQL database

The production database is hosted on Azure SQL:

```text
Server:   qlessdbserver.database.windows.net
Database: QLessDB
```

A teammate who has been granted database access can connect using SSMS:

1. Open SSMS.
2. Connect to `qlessdbserver.database.windows.net`.
3. Select the approved authentication method and use the credentials supplied by the maintainer.
4. Select the `QLessDB` database.
5. Open the repository's `backend/database/qlessScript.sql` only when initializing a new/empty database or applying a reviewed schema change.
6. Review the script's database-selection statements before execution.
7. Execute it against the intended database.

Do not execute the initial schema script against the live production database just because you cloned the repository. The production database already contains application data. Schema changes to production must be reviewed and coordinated with the maintainer, backed up where appropriate, and applied deliberately.

For Azure SQL connections, the Azure SQL server firewall must allow the connecting IP address. Access is controlled by the database administrator; cloning the repository does not grant database access.

### 6.4 Database model overview

The main database entities include:

| Table | Purpose |
|---|---|
| `Organizations` | Organization details and timezone |
| `Branches` | Organization locations |
| `Users` | Customer, employee and administrator accounts |
| `Services` | Organization-level service catalogue |
| `EmployeeServices` | Employee-to-service assignments, scoped to organization and branch |
| `Counters` | Branch counter, service and optional assigned employee |
| `Queues` | Daily queue belonging to a counter and service |
| `Tickets` | Customer ticket, queue position, status and join method |
| `MfaEnrollmentSessions` | Temporary MFA enrollment sessions |
| `MfaLoginSessions` | Temporary MFA login challenges |
| `EmployeeOnboardingSessions` | Temporary employee onboarding sessions |

Important relationships:

- One organization can have many branches and services.
- A branch can have many counters.
- Each counter belongs to a branch and a service.
- A queue is created for a counter for its local business date.
- Tickets belong to a queue and service and identify the customer.
- Employees belong to an organization and branch.
- A service is available at a branch when that branch has an active counter for the service.

The exact column definitions, foreign keys, check constraints and indexes are defined in `backend/database/qlessScript.sql`. Treat that script as the database source of truth.

---

## 7. Configure the backend

### 7.1 Create the local environment file

The repository contains `.env.example` at its root. Copy it to `.env`:

```powershell
Copy-Item .env.example .env
```

Edit `.env` and configure a local database connection and a development JWT key.

Example LocalDB connection:

```dotenv
ConnectionStrings__QLessConnection=Server=(localdb)\MSSQLLocalDB;Initial Catalog=QLessDB;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;

Jwt__Key=REPLACE_WITH_A_BASE64_ENCODED_RANDOM_KEY_OF_AT_LEAST_32_BYTES
Jwt__Issuer=QLess.Api
Jwt__Audience=QLess.React
Jwt__ExpirationMinutes=15
```

The JWT key must be Base64-encoded and decode to at least 32 bytes. Generate a different development key for each developer. Never reuse or copy the production JWT key into a local environment.

The application loads the root `.env` file outside the automated `Testing` environment. The test environment intentionally does not load the developer's `.env`.

### 7.2 Configure SQL Server connection

For a local SQL Server instance other than LocalDB, change the connection string to match that instance.

For Azure SQL, the connection string has this general shape:

```text
Server=tcp:qlessdbserver.database.windows.net,1433;
Initial Catalog=QLessDB;
Persist Security Info=False;
User ID=YOUR_DATABASE_USER;
Password=YOUR_DATABASE_PASSWORD;
MultipleActiveResultSets=False;
Encrypt=True;
TrustServerCertificate=False;
Connection Timeout=30;
```

Use the actual approved database credentials. Do not commit the real connection string.

### 7.3 Restore and build

From the repository root:

```powershell
dotnet restore QLess.slnx
dotnet build QLess.slnx
```

If the solution file is not found, confirm that the terminal is in the repository root.

### 7.4 Run the API

Run the HTTPS launch profile:

```powershell
dotnet run --project backend/QLess.Api/QLess.Api.csproj --launch-profile https
```

The launch profile currently uses:

```text
HTTPS: https://localhost:7135
HTTP:  http://localhost:5138
```

Use the matching URL when configuring the frontend. Do not combine the HTTPS scheme with the HTTP port.

When the application is running in Development, Swagger UI is available at:

```text
https://localhost:7135/swagger
```

If the development HTTPS certificate is not trusted, run:

```powershell
dotnet dev-certs https --trust
```

Restart the API after changing `.env`.

---

## 8. Configure and run the frontend

Open a second terminal at the repository root.

```powershell
cd frontend
npm ci
```

Create a local frontend environment file if one is not already present:

```powershell
Copy-Item .env.example .env.local
```

If `frontend/.env.example` does not exist, create `frontend/.env.local` and set the API base URL expected by the frontend API client. For the local HTTPS launch profile:

```dotenv
VITE_API_BASE_URL=https://localhost:7135
```

For the local HTTP launch profile:

```dotenv
VITE_API_BASE_URL=http://localhost:5138
```

The frontend and API URLs must use matching schemes and ports. Restart Vite after changing environment variables.

Start the frontend:

```powershell
npm run dev
```

Vite normally serves the frontend at:

```text
http://localhost:5173
```

The API CORS policy includes this local origin.

To create a production frontend build:

```powershell
npm run build
```

The generated static files are written to `frontend/dist`.

---

## 9. Run automated tests

From the repository root:

```powershell
dotnet test QLess.slnx
```

Or run the backend test project directly:

```powershell
dotnet test backend/QLess.Api.Tests/QLess.Api.Tests.csproj
```

The test project uses xUnit and ASP.NET Core's `WebApplicationFactory`.

The automated test environment is isolated from the developer's `.env`. Tests must use their configured testing database and must not point at the production Azure SQL database.

The CI workflow uses Windows runners because the integration-test setup uses SQL Server LocalDB.

After making a backend change, run:

```powershell
dotnet build QLess.slnx
dotnet test QLess.slnx
```

After making a frontend change, run:

```powershell
cd frontend
npm ci
npm run build
```

---

## 10. Authentication and authorization

### 10.1 Supported roles

| Role | Access |
|---|---|
| `CUSTOMER` | Customer ticket operations |
| `EMPLOYEE` | Employee dashboard and assigned queue operations |
| `ADMIN` | Organization administration and reporting |

A single login endpoint is used for all three roles. The backend determines the role from the account record. The client must not choose a role and expect the server to trust it.

### 10.2 Password and token handling

- Passwords are hashed with BCrypt.
- Successful authentication returns a JWT access token.
- Protected requests send the token in the HTTP `Authorization` header:

```http
Authorization: Bearer YOUR_ACCESS_TOKEN
```

- The access token lifetime is 15 minutes (`900` seconds).
- The token contains identity and authorization information, including role and organization/branch context where applicable.
- Do not store tokens in source code, logs, screenshots or Git commits.

### 10.3 MFA flow

Administrators and employees must complete authenticator-based MFA. Customers can sign in directly when MFA is not enabled for their account.

Typical flow:

1. The user submits email and password to `/api/auth/login`.
2. If MFA is required, the API returns a short-lived `loginChallengeToken`.
3. The client asks the user for the current six-digit authenticator code.
4. The client submits the challenge token and code to `/api/auth/verify-mfa`.
5. On success, the API returns the JWT access token.

MFA enrollment uses `/api/auth/mfa/enroll` and `/api/auth/mfa/verify-enrollment`. The authenticator secret is protected using ASP.NET Core Data Protection.

**Data Protection keys matter:** the API persists Data Protection keys in a `.keys` directory outside the automated test environment. The same persistent key ring must remain available to the application so previously encrypted TOTP secrets can still be decrypted after restarts or deployments. Do not commit `.keys` files. On Azure App Service, ensure the configured key directory is on persistent storage.

---

## 11. REST API reference

### Base URLs

Local development:

```text
https://localhost:7135
```

Production:

```text
https://qless-api-adbjc7hgcnh0bvch.southafricanorth-01.azurewebsites.net
```

Unless stated otherwise, endpoint paths below are appended to the selected base URL. Protected endpoints require a valid JWT.

### 11.1 Health

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/health/database` | Public health check | Checks whether the API can connect to its configured database. |

### 11.2 Organization registration and authentication

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `POST` | `/api/organizations/register` | Public | Registers an organization and its initial administrator. |
| `POST` | `/api/auth/register-customer` | Public | Creates a customer account. The server assigns the `CUSTOMER` role and leaves organization and branch null. |
| `POST` | `/api/auth/login` | Public | Authenticates a customer, employee or administrator. May return a login challenge or employee MFA onboarding response. |
| `POST` | `/api/auth/verify-mfa` | Public challenge endpoint | Verifies the six-digit authenticator code for a login challenge and returns a JWT on success. |
| `POST` | `/api/auth/mfa/enroll` | Enrollment token required | Starts authenticator enrollment for an administrator or employee. |
| `POST` | `/api/auth/mfa/verify-enrollment` | Enrollment token required | Verifies the authenticator code and completes MFA enrollment. |

#### Organization registration request

`POST /api/organizations/register`

The request DTO is `RegisterOrganizationRequest`. It contains organization and administrator information:

```json
{
  "organizationName": "Example Organization",
  "organizationEmail": "office@example.com",
  "organizationPhoneNumber": "+250700000000",
  "organizationAddress": "Kigali, Rwanda",
  "timeZoneId": "Africa/Kigali",
  "adminName": "Organization Administrator",
  "adminEmail": "admin@example.com",
  "adminPassword": "Use-A-Strong-Development-Password",
  "adminPhoneNumber": "+250700000001"
}
```

The operation creates the organization and its first administrator together. The administrator must complete MFA enrollment before normal administrator login.

#### Customer registration request

`POST /api/auth/register-customer`

```json
{
  "fullName": "Sample Customer",
  "email": "customer@example.com",
  "phoneNumber": "+250700000002",
  "password": "Use-A-Strong-Development-Password"
}
```

The server controls the account role and organization/branch values. Do not send a role or organization ID in an attempt to create an administrator or employee account.

#### Login request

`POST /api/auth/login`

```json
{
  "email": "customer@example.com",
  "password": "Use-A-Strong-Development-Password"
}
```

For an MFA-enabled account, the response includes `requiresMfa` and `loginChallengeToken`. For a customer account without MFA, the response includes `accessToken` directly. Employees who have not yet enrolled in MFA receive an onboarding response rather than a normal JWT.

#### MFA login verification request

`POST /api/auth/verify-mfa`

```json
{
  "loginChallengeToken": "TOKEN_RETURNED_BY_LOGIN",
  "code": "123456"
}
```

The code shown is only an example format. Use the current code generated by the user's authenticator app. Login challenges expire after five minutes and are limited to five incorrect attempts.

#### MFA enrollment request

`POST /api/auth/mfa/enroll`

Uses the `MfaEnrollmentRequest` DTO:

```json
{
  "enrollmentToken": "ENROLLMENT_TOKEN",
  "onboardingToken": "OPTIONAL_EMPLOYEE_ONBOARDING_TOKEN"
}
```

For an administrator, use the enrollment token returned during organization registration. For an employee, use the onboarding/enrollment token returned by the administrator or employee login flow, according to the response.

#### MFA enrollment verification request

`POST /api/auth/mfa/verify-enrollment`

```json
{
  "enrollmentToken": "ENROLLMENT_TOKEN",
  "onboardingToken": "OPTIONAL_EMPLOYEE_ONBOARDING_TOKEN",
  "code": "123456"
}
```

The exact response shape and QR/manual-secret presentation should be read from the current MFA controller and its DTOs.

### 11.3 Public organization and queue discovery

Public discovery endpoints allow the customer interface to browse the organization catalogue, branches and services before creating a ticket. Ticket creation itself requires customer authentication.

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/organizations` | Public | Lists organizations available to customers. |
| `GET` | `/api/organizations/{id}` | Public | Returns public details for one organization. |
| `GET` | `/api/organizations/{id}/branches` | Public | Lists active branches belonging to an organization. |
| `GET` | `/api/organizations/{id}/branches/{branchId}/services` | Public | Lists active services actually offered at the selected branch, based on active counters. |
| `GET` | `/api/organizations/{id}/branches/{branchId}/services/{serviceId}/queues` | Public | Returns today's queue information for the selected organization, branch and service, including its counters and queue statistics. |
| `GET` | `/api/queues/{queueId}` | Public | Returns the public status and statistics for one queue for the current organization-local day. |

The organization catalogue routes are implemented by `OrganizationsController`; the two queue routes are implemented by `PublicQueuesController`. Public queue data is restricted to active branches, counters and services. The queue date is calculated using the organization's configured timezone.

### 11.4 Customer ticket endpoints

All endpoints in this section require a `CUSTOMER` JWT. A customer can only read or cancel their own tickets.

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `POST` | `/api/customer/tickets/join` | `CUSTOMER` | Joins an eligible queue and creates a ticket. |
| `PATCH` | `/api/customer/tickets/{ticketId}/cancel` | `CUSTOMER` | Cancels the customer's ticket if it is still `WAITING`. |
| `GET` | `/api/customer/tickets` | `CUSTOMER` | Returns the authenticated customer's ticket history. |
| `GET` | `/api/customer/tickets/{ticketId}` | `CUSTOMER` | Returns one ticket belonging to the authenticated customer. |

#### Join queue request

`POST /api/customer/tickets/join`

The request DTO is `JoinQueueRequest`. The core fields are:

```json
{
  "branchId": 1,
  "serviceId": 1,
  "joinMethod": "REMOTE"
}
```

`joinMethod` must be `REMOTE` or `ONSITE`.

The backend validates the customer, branch, service and active counter availability. It selects the shortest eligible open queue at the chosen branch, assigns the next FIFO position and creates the ticket in a database transaction. The response includes the ticket number, queue position and number of waiting tickets ahead.

A customer cannot have another active (`WAITING` or `CALLED`) ticket for the same service. A duplicate active ticket returns a conflict response.

#### Cancel ticket

`PATCH /api/customer/tickets/{ticketId}/cancel`

No request body is required. A ticket can be cancelled only while it is `WAITING`. A ticket that has already been called, served, skipped or cancelled cannot be cancelled again.

#### Customer ticket reads

- `GET /api/customer/tickets` returns the authenticated customer's tickets.
- `GET /api/customer/tickets/{ticketId}` returns one ticket only if it belongs to the authenticated customer.

The ticket response includes ticket status, join method, queue information, branch, service, counter and waiting-position information.

### 11.5 Administrator endpoints

All endpoints in this section require an `ADMIN` JWT. The API derives the organization ID from the authenticated administrator's token and scopes management operations to that organization.

#### Administrator dashboard

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/admin/dashboard/overview` | `ADMIN` | Returns organization details, summary metrics and service queue statistics. |

The overview includes totals such as services, active services, employees, tickets today, waiting customers, currently called tickets, completed tickets, cancelled tickets and remote/onsite ticket counts. Date boundaries use the organization's timezone.

#### Organization settings

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/admin/organization` | `ADMIN` | Reads the current organization's details. |
| `PUT` | `/api/admin/organization` | `ADMIN` | Updates the current organization's details. |

#### Branch management

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/admin/branches` | `ADMIN` | Lists branches belonging to the administrator's organization. |
| `GET` | `/api/admin/branches/{branchId}` | `ADMIN` | Reads one branch belonging to the organization. |
| `POST` | `/api/admin/branches` | `ADMIN` | Creates a branch. |
| `PUT` | `/api/admin/branches/{branchId}` | `ADMIN` | Updates a branch. |
| `PATCH` | `/api/admin/branches/{branchId}/status` | `ADMIN` | Activates or deactivates a branch. |

Create/update branch request:

```json
{
  "branchName": "City Centre Branch",
  "address": "Kigali, Rwanda",
  "phoneNumber": "+250700000003"
}
```

Branch status request:

```json
{
  "isActive": true
}
```

#### Service management

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `POST` | `/api/admin/services` | `ADMIN` | Creates an organization-level service. |
| `GET` | `/api/admin/services` | `ADMIN` | Lists the organization's services. |
| `GET` | `/api/admin/services/{id}` | `ADMIN` | Reads one service. |
| `PUT` | `/api/admin/services/{id}` | `ADMIN` | Updates a service. |
| `PATCH` | `/api/admin/services/{id}/status` | `ADMIN` | Activates or deactivates a service. |
| `DELETE` | `/api/admin/services/{id}` | `ADMIN` | Deletes a service when it has no dependent records. |

Create/update service request:

```json
{
  "serviceName": "Account Services",
  "description": "Customer account-related services",
  "estimatedDuration": 10
}
```

Service status request:

```json
{
  "isActive": true
}
```

A service with associated queues or tickets cannot be deleted. Deactivate it instead.

#### Employee management

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `POST` | `/api/admin/employees` | `ADMIN` | Creates an employee in a selected branch and returns an MFA enrollment token. |
| `GET` | `/api/admin/employees` | `ADMIN` | Lists employees belonging to the organization. |
| `PUT` | `/api/admin/employees/{employeeId}` | `ADMIN` | Updates employee information. |
| `PATCH` | `/api/admin/employees/{employeeId}/deactivate` | `ADMIN` | Deactivates an employee. |
| `PATCH` | `/api/admin/employees/{employeeId}/activate` | `ADMIN` | Reactivates an employee. |

Create employee request:

```json
{
  "fullName": "Sample Employee",
  "email": "employee@example.com",
  "phoneNumber": "+250700000004",
  "temporaryPassword": "Temporary-Password-123",
  "branchId": 1
}
```

Employee creation returns an enrollment token. Share it only with the intended employee through the approved onboarding process. Employees must complete authenticator MFA enrollment.

The update request uses the `UpdateEmployeeRequest` DTO. The status operations are separate activation/deactivation endpoints.

#### Counter management

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `POST` | `/api/admin/counters` | `ADMIN` | Creates a counter for a branch and service, optionally assigning an employee. |
| `GET` | `/api/admin/counters` | `ADMIN` | Lists the organization's counters. |
| `GET` | `/api/admin/counters/{id}` | `ADMIN` | Reads one counter. |
| `PUT` | `/api/admin/counters/{id}` | `ADMIN` | Updates counter information and employee assignment. |
| `PATCH` | `/api/admin/counters/{id}/status` | `ADMIN` | Activates or deactivates a counter. |
| `DELETE` | `/api/admin/counters/{id}` | `ADMIN` | Deletes a counter only when database relationships permit it; deactivation is preferred. |

Create counter request:

```json
{
  "counterName": "Counter A",
  "counterNumber": 1,
  "serviceId": 1,
  "branchId": 1,
  "assignedStaffId": 1
}
```

`assignedStaffId` may be `null`. Counter activation validates that the branch, service and assigned employee are eligible and active.

#### Employee-service assignment

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/admin/employee-services` | `ADMIN` | Lists employee-service assignments. |
| `GET` | `/api/admin/employees/{employeeId}/services` | `ADMIN` | Lists services assigned to an employee. |
| `POST` | `/api/admin/employees/{employeeId}/services` | `ADMIN` | Assigns a service to an employee. |
| `DELETE` | `/api/admin/employees/{employeeId}/services/{serviceId}` | `ADMIN` | Removes an employee-service assignment. |

The assignment request uses `AssignEmployeeServiceRequest`. Check that DTO for the exact JSON fields before constructing the request.

### 11.6 Employee endpoints

All endpoints in this section require an `EMPLOYEE` JWT. Employee queue operations are restricted to the counter assigned to the authenticated employee.

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/employee/dashboard` | `EMPLOYEE` | Returns employee identity, branch, assigned counter and service information. |
| `GET` | `/api/employee/queue/current` | `EMPLOYEE` | Returns the employee's assigned counter and today's queue information. |
| `POST` | `/api/employee/queue/start` | `EMPLOYEE` | Starts today's queue for the assigned counter, creating it when necessary. |
| `PATCH` | `/api/employee/queue/pause` | `EMPLOYEE` | Pauses an open queue. |
| `PATCH` | `/api/employee/queue/resume` | `EMPLOYEE` | Resumes a paused queue. |
| `POST` | `/api/employee/queue/next` | `EMPLOYEE` | Completes the previously called ticket and calls the next waiting ticket in FIFO order. |
| `PATCH` | `/api/employee/queue/end` | `EMPLOYEE` | Ends the queue for the day. |

Queue operations validate the current queue state. For example, a queue cannot be paused unless it is open, and a paused queue must be resumed before normal queue processing continues.

The `next` operation uses a database transaction and locking to avoid assigning the same waiting ticket to concurrent requests.

#### Employee profile

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/employee/profile` | `EMPLOYEE` | Returns the employee's identity, MFA status, organization, branch, assigned counter and assigned services. |
| `PUT` | `/api/employee/profile` | `EMPLOYEE` | Updates the employee's own full name and phone number. |
| `PATCH` | `/api/employee/profile/password` | `EMPLOYEE` | Changes the employee's password after verifying the current password. |

The employee and organization IDs are taken from the JWT. Email, branch, role, status and counter assignment are managed by the administrator and cannot be changed through these endpoints.

Update profile request (`UpdateEmployeeProfileRequest`):

```json
{
  "fullName": "Sample Employee",
  "phoneNumber": "+250700000004"
}
```

Change password request (`ChangeEmployeePasswordRequest`):

```json
{
  "currentPassword": "Current-Password-123",
  "newPassword": "New-Strong-Password-456"
}
```

The new password must be 12–100 characters and differ from the current password. An incorrect current password returns `400 Bad Request`. A successful change also clears the account's `MustChangePassword` flag. The JWT already issued remains valid until it expires; a profile name change appears in the token after the next sign-in.

---

## 12. SignalR real-time updates

The API exposes a SignalR hub at:

```text
/hubs/queue
```

Full local URL:

```text
https://localhost:7135/hubs/queue
```

Full production URL:

```text
https://qless-api-adbjc7hgcnh0bvch.southafricanorth-01.azurewebsites.net/hubs/queue
```

The hub is used for real-time queue-display updates and customer ticket notifications. Queue/ticket changes are committed to SQL Server before the API broadcasts the update. A notification failure should not undo a database transaction that has already committed.

The JWT bearer configuration accepts the SignalR `access_token` query parameter for requests to `/hubs/queue`. Use the SignalR client's access-token factory to supply the current access token. Do not put long-lived credentials in the URL.

The hub's event names and payload contracts are defined in the hub and broadcaster classes. When implementing a SignalR client, inspect these source files rather than inventing event names:

- `backend/QLess.Api/Hubs/`
- `backend/QLess.Api/Services/QueueDisplayBroadcaster.cs`
- `backend/QLess.Api/Services/CustomerNotificationBroadcaster.cs`

---

## 13. Common HTTP status codes

| Status | Meaning | Typical QLess use |
|---|---|---|
| `200 OK` | Request completed | Read, update or queue action succeeded |
| `201 Created` | Resource created | Customer registration, organization registration or ticket creation |
| `400 Bad Request` | Invalid input | Missing or invalid fields, invalid IDs |
| `401 Unauthorized` | Missing/invalid authentication | Invalid credentials, expired token or invalid MFA challenge |
| `403 Forbidden` | Authenticated but not permitted | Inactive account or insufficient role |
| `404 Not Found` | Resource does not exist or is not visible | Unknown branch, service, queue or ticket |
| `409 Conflict` | Request conflicts with current state | Duplicate active ticket, invalid queue transition or dependent record prevents deletion |
| `500 Internal Server Error` | Unexpected server failure | Unhandled API or database error |

The exact status and response body depend on the endpoint. Read the controller implementation and test the failure path; do not assume every endpoint returns the same error object.

---

## 14. Working agreements for the team

### Before changing code

1. Pull the latest changes.
2. Check the current branch and working tree.
3. Read the relevant controller, DTO, service and SQL schema before editing.
4. Confirm whether the endpoint already exists.
5. Keep request and response DTOs consistent with the actual implementation.
6. Do not invent database columns or assume a queue belongs directly to a service when the current relationship uses a counter.

### Backend conventions

- Keep controllers focused on HTTP input/output and authorization.
- Use DTOs for request and response contracts.
- Use `Microsoft.Data.SqlClient` for SQL access.
- Parameterize all SQL values.
- Use transactions for operations that must be atomic, particularly queue joining and advancing to the next ticket.
- Derive the organization ID and employee/customer ID from trusted JWT claims, not from client-supplied identity fields.
- Apply role authorization to protected controllers.
- Log server exceptions, but never log passwords, JWTs, enrollment tokens, MFA secrets or database connection strings.
- Preserve the existing ticket and queue state rules.

### Frontend conventions

- Use the shared API client rather than creating a separate Axios client for each page.
- Let the backend determine the user's role.
- Send the bearer token for protected endpoints.
- Handle loading, empty, success and error states.
- Do not assume that a successful HTTP response means a SignalR event was received.
- Keep API base URLs in environment configuration, not hardcoded in components.

### Git workflow

Use feature branches:

```powershell
git checkout main
git pull origin main
git checkout -b feature/short-description
```

After making changes:

```powershell
git status
git add .
git commit -m "Describe the change"
git push -u origin feature/short-description
```

Open a Pull Request and request review before merging. Do not commit:

- `.env` or `.env.local`
- Production credentials
- JWT signing keys
- Data Protection key files (`.keys/`)
- `bin/`, `obj/`, `node_modules/` or generated build output
- Local database files or production database backups

---

## 15. CI/CD overview

GitHub Actions runs automated validation for the repository.

The backend pipeline is responsible for restoring, building and testing the .NET solution. It uses a Windows runner for LocalDB-based integration tests and deploys the API to Azure App Service after the required checks succeed.

The frontend pipeline installs npm dependencies and builds the React/Vite application. The Render deployment hook is stored as a GitHub Actions secret; the frontend is deployed to the Render Static Site after the build succeeds.

Required deployment secrets are managed in GitHub repository settings. Do not add secret values to workflow YAML files.

If a pipeline fails:

1. Open the failed GitHub Actions run.
2. Identify whether the failure is restore, build, test, database initialization or deployment.
3. Fix the underlying issue locally.
4. Run the same build/test command locally.
5. Push the fix and confirm that the workflow passes.

---

## 16. Troubleshooting

### API cannot connect to SQL Server

Check:

- SQL Server or LocalDB is running.
- `QLessDB` exists.
- The schema script was executed against the intended database.
- The `.env` file is at the repository root.
- The key is exactly `ConnectionStrings__QLessConnection`.
- The connection string's server, database and authentication mode are correct.
- For Azure SQL, the firewall allows the API host or developer IP as appropriate.

### API starts but JWT configuration fails

Check that these settings exist:

```text
Jwt__Key
Jwt__Issuer
Jwt__Audience
```

The JWT key must be valid Base64 and decode to at least 32 bytes.

### Frontend cannot call the API

Check:

- The API is running.
- `VITE_API_BASE_URL` matches the API's actual scheme and port.
- The API CORS policy includes the frontend origin.
- The browser console and Network tab show the actual request URL and response.
- The frontend was restarted after environment changes.

### HTTPS certificate errors

Run:

```powershell
dotnet dev-certs https --trust
```

Then restart the API and browser.

### MFA stops working after deployment/restart

Check that the API can still access the same persistent ASP.NET Core Data Protection key ring used to encrypt the TOTP secret. Replacing or losing the key ring can make previously stored encrypted TOTP secrets unreadable.

### Queue action returns a conflict

Read the response message and current queue state. Queue transitions are state-dependent. For example, pausing a queue that is not `OPEN` should be rejected.

---

## 17. Useful source locations

| Concern | Source location |
|---|---|
| API startup, middleware, JWT, CORS, SignalR | `backend/QLess.Api/Program.cs` |
| Database connection creation | `backend/QLess.Api/Data/DbConnectionFactory.cs` |
| Authentication | `backend/QLess.Api/Controllers/AuthController.cs` |
| MFA enrollment | `backend/QLess.Api/Controllers/MfaController.cs` |
| Organization registration | `backend/QLess.Api/Controllers/OrganizationsController.cs` |
| Public queue information | `backend/QLess.Api/Controllers/PublicQueuesController.cs` |
| Customer ticket operations | `backend/QLess.Api/Controllers/CustomerTicketsController.cs` |
| Administrator endpoints | `backend/QLess.Api/Controllers/Admin*.cs` |
| Employee dashboard | `backend/QLess.Api/Controllers/EmployeeDashboardController.cs` |
| Employee queue operations | `backend/QLess.Api/Controllers/EmployeeQueuesController.cs` |
| Employee profile | `backend/QLess.Api/Controllers/EmployeeProfileController.cs` |
| JWT creation | `backend/QLess.Api/Services/JwtTokenService.cs` |
| MFA enrollment token/session logic | `backend/QLess.Api/Services/MfaEnrollmentTokenService.cs` |
| Request/response contracts | `backend/QLess.Api/DTOs/` |
| Database schema | `backend/database/qlessScript.sql` |
| Automated tests | `backend/QLess.Api.Tests/` |
| Frontend API integration | `frontend/src/` |
| CI/CD workflows | `.github/workflows/` |

---

## 18. First-day checklist for a new teammate

- [ ] Clone the repository.
- [ ] Install .NET 10 SDK, Node.js/npm and SQL Server tools.
- [ ] Create local `QLessDB`.
- [ ] Execute `backend/database/qlessScript.sql`.
- [ ] Copy `.env.example` to root `.env`.
- [ ] Add a unique local Base64 JWT key.
- [ ] Configure the local SQL connection string.
- [ ] Restore and build `QLess.slnx`.
- [ ] Run the API.
- [ ] Open Swagger in Development.
- [ ] Install frontend dependencies with `npm ci`.
- [ ] Configure the frontend API base URL.
- [ ] Run the frontend.
- [ ] Run backend tests.
- [ ] Confirm the local application can authenticate and reach the database.
- [ ] Create a feature branch before starting assigned work.

---

## 19. Important maintenance note

This document describes the routes and behaviors found in the current QLess codebase and the team's established deployment configuration. When an endpoint, DTO, database column, queue rule, deployment URL or environment variable changes, update this document in the same pull request.

For exact request and response fields, the controller and DTO files in the repository remain authoritative. Swagger is the preferred interactive reference when running the API in Development.
