# Railway Deployment Notes

Do not store real secrets in this document, GitHub, or application settings files. Configure production values only in the hosting provider environment variables.

Do not write production URLs directly in code.

## Catalog.API

Dockerfile:

```text
src/Catalog.API/Dockerfile
```

Health check:

```text
/health
```

Required variables:

```text
PORT=<PROVIDED_BY_RAILWAY>
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__Database=<NEON_CATALOG_CONNECTION>
Cors__AllowedOrigins__0=<NETLIFY_ORIGIN>
```

## Basket.API

Dockerfile:

```text
src/Basket/Basket.API/Dockerfile
```

Health check:

```text
/health
```

Required variables:

```text
PORT=<PROVIDED_BY_RAILWAY>
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__Database=<NEON_BASKET_CONNECTION>
ConnectionStrings__Redis=<UPSTASH_TCP_CONNECTION>
Cors__AllowedOrigins__0=<NETLIFY_ORIGIN>
```

Basket.API uses PostgreSQL through Marten and Redis through StackExchange.Redis distributed cache.

## Neon PostgreSQL Format

```text
Host=<HOST>;Port=5432;Database=<DATABASE>;Username=<USER>;Password=<PASSWORD>;SSL Mode=Require;
```

Use `CatalogDb` for Catalog.API and `BasketDb` for Basket.API. Do not add `Trust Server Certificate=true` unless a verified TLS error requires it.

## Upstash Redis TCP Format

```text
<HOST>:<PORT>,password=<PASSWORD>,ssl=True,abortConnect=False
```

Use the Upstash TCP endpoint, not the REST URL or REST token.

## CORS

Use the deployed Netlify origin without a trailing slash:

```text
Cors__AllowedOrigins__0=https://<SITE>.netlify.app
```

Do not use `AllowAnyOrigin`.
