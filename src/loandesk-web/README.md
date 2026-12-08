# LoanDesk web

React + TypeScript single-page app for LoanDesk, built with Vite.

## Run locally

The API must be running on `http://localhost:5148` (`dotnet run --project src/LoanDesk.Api --launch-profile http` from the repository root).

```
npm ci          # install the exact versions in package-lock.json
npm run dev     # http://localhost:5173; requests to /api are forwarded to the API
```

Set `LOANDESK_API_URL` to forward to a different API address.

## Check

```
npm test        # Vitest + Testing Library
npm run lint    # oxlint
npm run build   # type check and production build into dist/
```

## Structure

| Folder | Contents |
|--------|----------|
| `src/api` | `client.ts` (all HTTP calls, token, ProblemDetails to `ApiError`) and the API types |
| `src/auth` | Session (`AuthContext`), roles per page (`roles.ts`) and the route guard (`RequireAuth`) |
| `src/pages` | One component per screen |
| `src/components` | Shared building blocks (layout, form field) |
| `src/utils` | Display formats: Malaysia time (MYT), ringgit, days |

Role checks in the UI only decide what is shown. The API enforces every rule itself.
