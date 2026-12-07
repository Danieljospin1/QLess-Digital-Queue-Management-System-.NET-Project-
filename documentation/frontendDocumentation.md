# QLess Frontend Documentation

This document explains the React frontend structure and how to run the frontend locally during development.

## 1. Frontend overview

The QLess frontend is a single-page application built with:

- **React** for the user interface.
- **Vite** for the development server and frontend build.
- **React Router** for navigation between pages.
- **Axios** for communicating with the ASP.NET Core Web API.
- **SignalR** for real-time queue updates.
- **CSS** for page, component, and responsive styling.

The frontend supports three main application roles:

- **Customer** — browse organizations, branches and services; view queue information; join queues; and track active and previous tickets.
- **Employee** — manage an assigned counter's queue and call the next customer.
- **Administrator** — manage the organization's branches, services, employees and counters, and monitor queues.

## 2. Frontend codebase structure

The frontend application is located in the repository's `frontend/` directory.

```text
frontend/
├── public/
│   └── favicon.svg
├── src/
│   ├── api/
│   │   └── api.js
│   ├── assets/
│   ├── component/
│   │   ├── Admin/
│   │   ├── Customer/
│   │   └── Employee/
│   ├── context/
│   ├── layouts/
│   ├── pages/
│   │   ├── admin/
│   │   ├── customer/
│   │   └── employee/
│   ├── routes/
│   ├── services/
│   │   ├── admin/
│   │   ├── customer/
│   │   └── employee/
│   ├── App.css
│   ├── App.jsx
│   ├── index.css
│   └── main.jsx
├── .env.example             # If included in the repository
├── index.html
├── package.json
├── package-lock.json
└── vite.config.js
```

The tree shows the main organization and examples of role-specific folders. Some subfolders may contain additional files as the application develops.

### Folder and file responsibilities

| Path | Responsibility |
|---|---|
| `public/` | Static files served directly by Vite, such as the favicon. |
| `src/api/` | Shared API client configuration, including the Axios instance and authentication-token handling. |
| `src/assets/` | Images, icons and other assets imported by React components. |
| `src/component/` | Reusable interface components, organized by application role where appropriate. |
| `src/context/` | Shared React context, including authentication state and user information. |
| `src/layouts/` | Shared page layouts, such as the customer, employee and administrator layouts. |
| `src/pages/` | Route-level screens for the different application roles. |
| `src/routes/` | Route guards and role-based access control for frontend navigation. |
| `src/services/` | Functions that call backend endpoints or manage frontend integrations, organized by feature or role. |
| `src/App.jsx` | Main application component and route configuration. |
| `src/App.css` | Application-level styling. |
| `src/index.css` | Global styles and base styling rules. |
| `src/main.jsx` | React application entry point. |
| `index.html` | HTML document used by Vite to load the React application. |
| `vite.config.js` | Vite configuration, including local development proxy settings. |
| `package.json` | Frontend dependencies and npm scripts. |
| `package-lock.json` | Locked dependency versions for repeatable installation. |

### Typical frontend request flow

1. A user opens a page through the route configuration in `App.jsx`.
2. A route guard checks whether the user is authenticated and has the required role.
3. The page calls a feature service in `src/services/`.
4. The service sends the HTTP request through the shared Axios client in `src/api/api.js`.
5. The Axios client attaches the JWT access token when one is available.
6. The ASP.NET Core API processes the request and returns a response.
7. React updates the page using the returned data.

For live queue updates, the frontend connects to the backend SignalR hub at `/hubs/queue`. The shared queue hub service manages the connection and relevant pages subscribe to the events they need.

## 3. Prerequisites

Install the following software before running the frontend:

- **Node.js**, including npm. Use a current supported LTS release.
- **Git**, if you need to clone the repository.
- A code editor such as **Visual Studio Code** or **Visual Studio**.
- The QLess backend API, when testing features that require backend data.

Check that Node.js and npm are installed by opening a terminal and running:

```bash
node --version
npm --version
```

If either command is not recognized, install Node.js and reopen the terminal.

## 4. Get the project

If the repository has not already been cloned:

```bash
git clone https://github.com/Danieljospin1/QLess-Digital-Queue-Management-System-.NET-Project-.git
```

Open the cloned repository in your editor.

The repository contains both the backend and frontend. The frontend commands below must be run from the `frontend/` directory.

## 5. Install frontend dependencies

Open a terminal in the repository and move into the frontend directory:

```bash
cd frontend
```

Install the dependencies defined in `package-lock.json`:

```bash
npm install
```

For a clean installation in an environment such as CI, use:

```bash
npm ci
```

Do not delete or manually edit `package-lock.json` just to resolve an installation issue. Check the dependency error first.

## 6. Configure the backend API address

The Vite development server proxies API and SignalR requests to the backend.

The local Vite configuration is set up to use:

- Backend HTTP address: `http://localhost:5138`
- Frontend development address: `http://localhost:5173`
- API proxy prefix: `/api`
- SignalR proxy prefix: `/hubs`

When running the backend with the matching HTTP launch profile, the frontend can use the proxy without hardcoding the backend address into each service.

If the backend is running on a different address or port, update the target in `vite.config.js` or configure the environment variable supported by that file:

```env
VITE_API_BASE_URL=http://localhost:5138
```

Use the exact variable name and behavior in the current `vite.config.js`. Do not put database credentials, JWT signing keys, or other backend secrets in frontend environment variables. Vite variables prefixed with `VITE_` are exposed to browser code.

If the project uses a `.env` file locally, keep it out of source control unless it contains only safe example values. Share required variable names through `.env.example`, not real secrets.

## 7. Run the frontend locally

Start the Vite development server from the `frontend/` directory:

```bash
npm run dev
```

Vite normally prints a local URL similar to:

```text
http://localhost:5173/
```

Open that address in your browser.

Keep the terminal running while using the application. Vite watches the source files and refreshes the browser when frontend code changes.

### Run the full application

For features that require backend data, run both applications:

1. Start the ASP.NET Core QLess API using its development HTTP profile on `http://localhost:5138`.
2. Open a second terminal in the `frontend/` directory.
3. Run `npm run dev`.
4. Open `http://localhost:5173/` in the browser.

The frontend development server proxies `/api` requests and `/hubs` WebSocket requests to the backend. If the API is not running, pages that load backend data will show request errors even though the frontend development server itself may still start.

## 8. Other frontend commands

The exact scripts are defined in `package.json`. Common Vite scripts include:

```bash
npm run dev
npm run build
npm run preview
```

- `npm run dev` starts the local development server.
- `npm run build` creates the production frontend build, usually in `dist/`.
- `npm run preview` serves the production build locally for verification.

Run a script only if it is present in the project's `package.json`.

## 9. Authentication and local browser storage

After successful login, the frontend stores the authenticated session information in browser `sessionStorage`:

- `qless_access_token` — JWT access token.
- `qless_user` — serialized user information used by the frontend.

The shared Axios client reads the access token and adds it to protected API requests as a Bearer token.

Do not copy access tokens into source code, commit them to Git, or share them in screenshots or support messages. Signing keys and database connection strings belong in backend configuration, not in the React application.

## 10. Troubleshooting

### The frontend does not start

- Confirm that the terminal is inside `frontend/`.
- Run `node --version` and `npm --version`.
- Run `npm install`.
- Read the first error reported by Vite or npm; do not assume every startup error is a dependency issue.

### The page loads, but API requests fail

- Confirm that the ASP.NET Core API is running.
- Confirm that the backend is listening on the port configured in `vite.config.js`.
- Open the browser Developer Tools and inspect the Network tab.
- Check the failed request URL and response status.
- Confirm that the request uses the expected `/api` path.

### API requests return 401 Unauthorized

- Confirm that the user has logged in successfully.
- In browser Developer Tools, inspect the failed request's Request Headers.
- Confirm that an `Authorization: Bearer ...` header is present.
- Do not share the actual token. If necessary, clear the application's session storage and sign in again.

A 401 response generally means the request was not accepted as authenticated. A 403 response generally means the user is authenticated but is not allowed to perform that operation.

### SignalR live updates do not work

- Confirm that the backend is running.
- Confirm that the Vite proxy includes the `/hubs` WebSocket route.
- Check the browser Console and Network tabs for failed WebSocket or negotiation requests.
- Confirm that the user is authenticated when connecting to a customer-specific hub feature.
- Check that the frontend event name matches the event sent by the backend.

### Changes do not appear in the browser

- Save the changed file.
- Check the Vite terminal for compilation errors.
- Refresh the browser.
- If an old favicon remains visible, perform a hard refresh because browsers cache favicons.

## 11. Production build

Before deployment, create and verify a production build:

```bash
npm run build
```

Vite writes the generated static files to the `dist/` directory by default. The deployment platform should publish the contents of that directory.

Do not manually edit generated files in `dist/`; make changes in `src/`, `public/`, or the frontend configuration and rebuild.

## 12. Development guidelines

- Keep API calls in the relevant service files rather than duplicating Axios requests across pages.
- Reuse the shared Axios client so authentication headers and API configuration remain consistent.
- Keep role-specific pages and components organized by feature or role.
- Use route guards for frontend navigation, but rely on backend authorization for actual security.
- Keep real secrets out of frontend source code and Vite-exposed environment variables.
- Use the existing design system and shared styles where possible.
- Test API-dependent pages with the backend running.
- Check both browser Console and Network tabs when debugging frontend/API integration.

---

**Frontend development URL:** `http://localhost:5173/`  
**Expected local backend HTTP URL:** `http://localhost:5138`  
**Frontend directory:** `frontend/`
