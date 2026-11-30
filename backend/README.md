# eShop Services

Microservicios academicos existentes: `Catalog.API`, `Basket.API` y `Orders.API`. La fase de ordenes se agrego sobre la solucion existente sin reemplazar Catalog ni Basket.

## Arquitectura

```text
React
  |---> Catalog.API
  |---> Basket.API
  v
Orders.API ----> Basket.API
     |
     ----> Catalog.API
     |
     v
MongoDB Atlas o MongoDB compatible
```

`Orders.API` consulta el carrito en Basket, valida los productos contra Catalog, calcula subtotal/impuestos/total en backend y guarda un snapshot historico de la compra en MongoDB.

## Requisitos

- .NET 9 SDK.
- Docker Desktop para ejecucion local con compose.
- Node.js y npm para `eshop-react`.
- MongoDB local o MongoDB Atlas.
- PostgreSQL y Redis si se ejecutan Catalog/Basket fuera de Docker.

## Servicios

Catalog.API:

- ASP.NET Core Minimal API con Carter.
- PostgreSQL mediante Marten.
- Endpoint usado por Orders: `GET /products?pageIndex=1&pageSize=1000`.

Basket.API:

- ASP.NET Core Minimal API con Carter.
- PostgreSQL mediante Marten y Redis como cache distribuida.
- Endpoint usado por Orders: `GET /basket/{userName}`.

Orders.API:

- ASP.NET Core Minimal API con Carter.
- MongoDB Driver.
- Endpoints bajo `/api/orders`.
- Idempotencia con `Idempotency-Key` e indice unico en MongoDB.
- Estados: `Pending`, `Confirmed`, `Cancelled`.

## Flujo De Compra

1. React agrega productos al carrito desde Catalog.
2. React muestra Basket y el boton `Realizar compra`.
3. React genera una `Idempotency-Key` por intento logico.
4. React llama `POST /api/orders` con `customerId` y `basketId`.
5. Orders consulta Basket mediante HTTP.
6. Orders valida que el basket pertenezca al cliente y no este vacio.
7. Orders valida cada `ProductId` contra Catalog.
8. Orders usa nombre y precio actuales de Catalog para calcular la orden.
9. Orders persiste la orden en MongoDB y devuelve `201 Created`.
10. React muestra confirmacion con Order ID, items, subtotal, impuestos y total.
11. React elimina el Basket solo despues de recibir una orden creada o recuperada correctamente.

## Variables De Entorno

Orders.API:

```env
MongoDb__ConnectionString=mongodb+srv://<user>:<password>@<cluster-url>/?retryWrites=true&w=majority
MongoDb__DatabaseName=OrdersDb
MongoDb__OrdersCollectionName=orders
BasketApi__BaseUrl=https://<basket-api-public-url>
BasketApi__TimeoutSeconds=10
CatalogApi__BaseUrl=https://<catalog-api-public-url>
CatalogApi__TimeoutSeconds=10
CatalogApi__ProductLookupPageSize=1000
OrderPricing__TaxRate=0.18
Cors__AllowedOrigins__0=http://localhost:5173
Cors__AllowedOrigins__1=<FRONTEND_URL>
CORS_ALLOWED_ORIGINS=http://localhost:5173,<FRONTEND_URL>
PORT=8080
ORDERS_API_URL=<URL>
FRONTEND_URL=<URL>
```

Frontend React:

```env
VITE_CATALOG_API_URL=https://<catalog-api-public-url>
VITE_BASKET_API_URL=https://<basket-api-public-url>
VITE_ORDERS_API_URL=<ORDERS_API_URL>
```

No guardar credenciales reales, usuarios, passwords ni connection strings privadas en Git. Para MongoDB Atlas, configurar `MongoDb__ConnectionString` en variables de entorno del hosting o en secretos locales no versionados.

## MongoDB Atlas

1. Crear cluster en MongoDB Atlas.
2. Crear usuario de base de datos con permisos sobre `OrdersDb`.
3. Autorizar la IP del proveedor de despliegue o configurar acceso segun las reglas del curso.
4. Configurar `MongoDb__ConnectionString` como variable de entorno.
5. Configurar `MongoDb__DatabaseName=OrdersDb`.
6. Configurar `MongoDb__OrdersCollectionName=orders`.
7. Iniciar Orders.API y verificar `/health`.

Orders.API crea estos indices al iniciar:

- `ux_orders_idempotency_key`: unico sobre `IdempotencyKey`.
- `ix_orders_customer_created_at`: `CustomerId` ascendente y `CreatedAt` descendente.

## Ejecucion Local

Con Docker Compose desde `eshop-services`:

```bash
docker compose up --build
```

Puertos locales:

- Catalog.API: `http://localhost:6002`
- Basket.API: `http://localhost:6001`
- Orders.API: `http://localhost:6003`
- MongoDB local: `mongodb://localhost:27017`

Frontend desde `eshop-react`:

```bash
npm install
npm run dev
```

Build frontend:

```bash
npm run build
```

## Swagger / OpenAPI

Orders.API expone OpenAPI en:

```text
http://localhost:6003/openapi/v1.json
```

Endpoints documentados:

- `POST /api/orders`
- `GET /api/orders`
- `GET /api/orders/{id}`
- `GET /api/orders/{id}/pdf`
- `GET /api/orders/customer/{customerId}`
- `PATCH /api/orders/{id}/status`

El endpoint `POST /api/orders` requiere formalmente el header:

```http
Idempotency-Key: demo-key-1
```

## Endpoints Orders.API

Crear orden:

```http
POST /api/orders
Idempotency-Key: demo-key-1
Content-Type: application/json

{
  "customerId": "scooby",
  "basketId": "scooby",
  "customerName": "Scooby Demo"
}
```

Respuesta nueva: `201 Created` con `Location: /api/orders/{id}`. La orden se crea en estado `Pending`; la confirmacion final se realiza posteriormente con `PATCH /api/orders/{id}/status`.

Reintento con la misma solicitud y la misma key: `200 OK` con la orden existente.

Consultar todas las ordenes:

```http
GET /api/orders
```

Consultar orden:

```http
GET /api/orders/{id}
```

Consultar ordenes por cliente:

```http
GET /api/orders/customer/{customerId}
```

Cambiar estado:

```http
PATCH /api/orders/{id}/status
Content-Type: application/json

{
  "status": "Confirmed"
}
```

Generar comprobante PDF de una orden confirmada:

```http
GET /api/orders/{id}/pdf
```

Respuesta: `200 OK` con `Content-Type: application/pdf` y archivo `orden-{id}.pdf`. Si la orden no existe devuelve `404`. Si la orden sigue `Pending` o esta `Cancelled`, devuelve `409 Conflict`.

## Reglas De Negocio

Order contiene:

- `Id`
- `CustomerId`
- `CustomerName`
- `BasketId`
- `CreatedAt`
- `Status`
- `Items`
- `Subtotal`
- `Tax`
- `Total`
- `IdempotencyKey`

OrderItem contiene:

- `ProductId`
- `ProductName`
- `Quantity`
- `UnitPrice`
- `LineTotal`

Reglas:

- Basket vacio devuelve `400 Bad Request`.
- Producto inexistente en Catalog devuelve `400 Bad Request`.
- Cantidad menor o igual a cero devuelve `400 Bad Request`.
- Precio negativo devuelve `400 Bad Request`.
- `LineTotal = Quantity * UnitPrice`.
- `Tax = round(Subtotal * OrderPricing__TaxRate, 2)`.
- `Total = Subtotal + Tax`.
- La orden conserva el precio usado al momento de compra como snapshot historico.
- `CustomerName` es un snapshot descriptivo para mostrar y buscar ordenes; `CustomerId` sigue siendo el identificador.
- El PDF se genera bajo demanda en Orders.API usando exclusivamente la orden persistida en MongoDB. React solo solicita el archivo por `Order ID`.

Estados:

- `Pending`
- `Confirmed`
- `Cancelled`

Transiciones permitidas:

- `Pending` a `Confirmed`
- `Pending` a `Cancelled`

Transiciones invalidas devuelven `409 Conflict`.

## Errores

Formato de error de Orders.API:

```json
{
  "code": "basket_empty",
  "message": "El carrito no contiene productos."
}
```

Codigos principales:

- `400 Bad Request`: request invalido, basket vacio, producto inexistente, cantidad invalida, precio invalido o `Idempotency-Key` ausente/invalida.
- `404 Not Found`: orden inexistente o basket inexistente si Basket.API lo reporta asi.
- `409 Conflict`: conflicto de idempotencia o transicion de estado invalida.
- `503 Service Unavailable`: Basket.API o Catalog.API no disponibles.
- `500 Internal Server Error`: error de persistencia MongoDB o error inesperado, sin stack trace ni detalles internos.

## Evidencias de evaluación

Antes de iniciar, tener Catalog.API, Basket.API, Orders.API y MongoDB ejecutandose. Si se usa despliegue, reemplazar `ORDERS_API_URL=<URL>` por la URL publica real.

Preparacion recomendada:

1. Crear o verificar productos en Catalog desde React o API.
2. Agregar productos al basket del cliente `scooby` desde React.
3. Confirmar que `GET http://localhost:6001/basket/scooby` devuelve items.

P1 creacion valida, esperado `201 Created` y documento persistido:

```bash
curl -i -X POST http://localhost:6003/api/orders -H "Content-Type: application/json" -H "Idempotency-Key: demo-p1" -d "{\"customerId\":\"scooby\",\"basketId\":\"scooby\"}"
```

Guardar el `id` devuelto como `ORDER_ID`.

P2 consultar orden existente, esperado `200 OK`:

```bash
curl -i http://localhost:6003/api/orders/<ORDER_ID>
```

P3 basket vacio, esperado `400 Bad Request`:

```bash
curl -i -X POST http://localhost:6003/api/orders -H "Content-Type: application/json" -H "Idempotency-Key: demo-p3" -d "{\"customerId\":\"usuario-sin-items\",\"basketId\":\"usuario-sin-items\"}"
```

P4 repetir `Idempotency-Key`, esperado `200 OK` y mismo `id`, sin segunda orden:

```bash
curl -i -X POST http://localhost:6003/api/orders -H "Content-Type: application/json" -H "Idempotency-Key: demo-p1" -d "{\"customerId\":\"scooby\",\"basketId\":\"scooby\"}"
```

Verificar en MongoDB que solo exista un documento con `IdempotencyKey = demo-p1`.

P5 `Pending` a `Confirmed`, esperado `200 OK`:

```bash
curl -i -X PATCH http://localhost:6003/api/orders/<ORDER_ID>/status -H "Content-Type: application/json" -d "{\"status\":\"Confirmed\"}"
```

P6 transicion invalida, esperado `409 Conflict`:

```bash
curl -i -X PATCH http://localhost:6003/api/orders/<ORDER_ID>/status -H "Content-Type: application/json" -d "{\"status\":\"Cancelled\"}"
```

P7 MongoDB no disponible, esperado `500 Internal Server Error` controlado y sin stack trace:

1. Detener MongoDB local o quitar temporalmente la variable `MongoDb__ConnectionString` valida en un entorno de prueba.
2. Ejecutar una consulta o creacion contra Orders.API.
3. Verificar respuesta con `code = mongodb_persistence_error` o `unexpected_error`, sin connection string, credenciales ni stack trace.

P8 flujo React, esperado compra y confirmacion visibles:

1. Configurar `VITE_CATALOG_API_URL`, `VITE_BASKET_API_URL` y `VITE_ORDERS_API_URL`.
2. Ejecutar `npm run dev` o abrir la URL publicada de Netlify.
3. Entrar a `/products` y agregar productos al carrito.
4. Entrar a `/basket` y presionar `Realizar compra`.
5. Confirmar la compra.
6. Ver pantalla de confirmacion con Order ID, subtotal, impuestos y total.
7. Entrar a `/orders` y verificar que aparece en el historial.

## Publicacion

Orders.API puede publicarse usando el Dockerfile:

```text
src/Orders/Orders.API/Dockerfile
```

Variables obligatorias en produccion:

- `MongoDb__ConnectionString`
- `MongoDb__DatabaseName`
- `MongoDb__OrdersCollectionName`
- `BasketApi__BaseUrl`
- `CatalogApi__BaseUrl`
- `OrderPricing__TaxRate`
- `Cors__AllowedOrigins__0=<FRONTEND_URL>`
- `PORT` si el proveedor lo requiere

URLs a completar para entrega:

- `ORDERS_API_URL=<URL>`
- `FRONTEND_URL=<URL>`

No inventar URLs en la documentacion ni en codigo. Completar estos valores solo cuando existan despliegues reales.

## Pruebas Automatizadas

Desde `eshop-services`:

```bash
dotnet test src/Orders/Orders.Tests/Orders.Tests.csproj
```

Las pruebas automatizadas cubren calculos de dominio, transiciones, creacion de orden desde snapshot de Catalog, basket vacio, producto inexistente, reintento idempotente y error controlado de MongoDB.
