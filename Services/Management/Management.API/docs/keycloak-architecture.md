# Keycloak topology — Management.API & microservices

This document describes how **Shopping.Web**, **YARP**, **backend APIs**, and **Keycloak** interact for authentication and for Management.API’s admin operations.

## High-level flow

```text
+-----------------+        login (auth code + PKCE)           +-----------------+
|  Blazor         |  ----------------------------------->     |  Keycloak realm |
|  (spa-client    |  <----------------------------------      |  ECommerce      |
|   public)       |        access_token                       |                 |
+-----------------+                                           +-----------------+
        |                                                              ^
        |  Bearer <JWT>                                               | client_credentials
        v                                                               | (Admin REST API)
+---------------------------------------------------------------+      |
|  YARP gateway        /api/management, /basket-service, …       |      |
+---------------------------------------------------------------+      |
        |                                                              |
        v                                                              |
+-----------------+   +-----------------+   +-----------------+   +-----------------+
| Catalog.API     |   | Basket.API      |   | Ordering.API    |   | Management.API  |
| validates JWT   |   | validates JWT   |   | validates JWT   |   | validates JWT   |
| aud=sso-client  |   | aud=sso-client  |   | aud=sso-client  |   | aud=sso-client  |
+-----------------+   +-----------------+   +-----------------+   +-----------------+
                                                                          |
                                                            uses confidential client
                                                                          v
                                                            +---------------------------+
                                                            | Keycloak Admin REST API   |
                                                            +---------------------------+
```

## Mermaid (renders in GitHub / VS Code MD preview)

```mermaid
flowchart TB
    subgraph KC["Keycloak realm ECommerce"]
        SPA["spa-client (public)\nBrowser login"]
        SSO["sso-client (confidential)\nSecret server-side only"]
        ADMIN["Admin REST API\n/admin/realms/ECommerce/..."]
    end

    BW["Shopping.Web\nBlazor Server"]

    YARP["YARP Gateway"]

    subgraph APIs["Backend APIs"]
        CAT["Catalog.API"]
        BAS["Basket.API"]
        ORD["Ordering.API"]
        MGT["Management.API"]
    end

    BW -->|"OIDC auth code + PKCE"| SPA
    SPA -->|"access_token (must include aud sso-client)"| BW

    BW -->|"Bearer JWT"| YARP
    YARP --> CAT & BAS & ORD & MGT

    MGT -->|"client_credentials\nsso-client + secret"| SSO
    SSO --> ADMIN
```

## Clients

| Client       | Type          | Used by                         | Purpose |
|-------------|---------------|----------------------------------|---------|
| **spa-client** | Public      | Shopping.Web (interactive OIDC) | End-user login in the browser; PKCE; no secret on the client. |
| **sso-client** | Confidential | Backend JWT validation audience; Management.API service account | APIs validate `aud` contains `sso-client`; Management.API uses **client credentials** + secret for Admin REST calls only on the server. |

Secrets must **never** be shipped to the Blazor browser — only `Management.API` (and other backends if they call Admin API) load `Keycloak:Admin:ClientSecret` / `Keycloak:Credentials:Secret` from user-secrets or environment variables.

## Required Keycloak configuration

### 1. `sso-client` (confidential + service account)

1. **Client authentication** = On  
2. **Service accounts roles** = On (needed for Admin REST via client credentials).  
3. Save → **Credentials** tab → copy **Client secret** → bind to app configuration (user-secrets / env).  
4. **Service account roles**: assign **realm-management** client roles such as `manage-users`, `view-users`, `query-users`, `view-realm`.

### 2. `spa-client` — audience on access tokens

Backend APIs validate JWT **audience** `sso-client`. Tokens issued only to `account` will fail with invalid audience.

On **spa-client**:

1. **Client scopes** → dedicated scope (e.g. `spa-client-dedicated`) → **Mappers** → **Audience**.  
2. **Included Client Audience**: `sso-client`  
3. **Add to access token**: On  

After a fresh login, the access token should include `aud` containing `sso-client`.

## Configuration sections (this solution)

- **`Keycloak`** — realm URLs, `Resource` (often `sso-client` on APIs for role mapping path `resource_access`), confidential flags.  
- **`Keycloak:Api`** — JWT bearer: `Audience` (`sso-client`), `RequireHttpsMetadata`, `MapRolesFromClaims`.  
- **`Keycloak:Admin`** — Management.API only: `ClientId` / `ClientSecret` for client-credentials token against Admin REST.

See each API’s `appsettings.json` and Aspire-provided overrides for environment-specific values.

## Related paths

- Public registration: `POST /users/register` (anonymous).  
- Admin-only examples: `GET /users`, `GET /roles` (require `Admin` realm role in JWT).  
- Gateway prefix through YARP: `/api/management/{**catch-all}` → strips prefix and forwards to Management.API routes such as `/users/register`.

## Aspire / IDE: “Don’t know how to launch project … Management.API.csproj”

If the dashboard shows **500 Internal Server Error** and:

```text
Either the project type is not supported or the project is not loaded in the solution.
```
