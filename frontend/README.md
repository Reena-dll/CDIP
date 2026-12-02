# CDIP Frontend

React + TypeScript + Vite. Three screens: dashboard/upload, import history and import details/errors.

From the CDIP repository root, extract the `frontend` folder, then:

```powershell
cd frontend
npm install
npm run dev
```

Open http://localhost:5173. Start the API on http://localhost:5080 and the Worker separately. Enter the API key configured as `Security:ApiKey` in API User Secrets. The key is held only in page memory; refresh requires sign-in again. No API key in source or Vite environment variables. The API must allow the origin `http://localhost:5173` and `X-Api-Key` header. Use `.env.example` as a template for optional API base URL configuration.

Production build: `npm run build`. Commit `package-lock.json` after successful install. Upload and processing progress are separate; the latter polls the existing API every two seconds until a terminal status. Error export uses authenticated fetch and a browser Blob (the downloaded report occupies browser memory). API key protection is intended for a single-operator demo; HTTPS and real authorization are required for production.
