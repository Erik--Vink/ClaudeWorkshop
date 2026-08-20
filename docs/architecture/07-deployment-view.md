# 7. Deployment View

## Infrastructure Level 1

<!-- Overview of the deployment environment -->

```
[diagram placeholder: deployment diagram showing nodes and artifacts]
```

| Node | Description |
| ---- | ----------- |
| API host | ASP.NET Core Minimal API (.NET 10), serves `/api/*`. Holds the Foundry/Claude API key server-side (never exposed to the browser). Needs a persistent volume/path for the SQLite data file (`icebreaker.db`) — this is stateful, not ephemeral. |
| SPA host | Static hosting for the built Angular SPA. In dev, the Angular dev server proxies `/api` to the API host; in a deployed environment the SPA and API are separate hosts related via CORS (a named policy on the API host). |

## Infrastructure Level 2 (if needed)

<!-- Detailed view of individual deployment nodes -->

## Mapping: Building Blocks to Infrastructure

<!-- Which building blocks run on which infrastructure nodes -->

| Building Block | Infrastructure Node |
| -------------- | ------------------- |
|                |                     |
