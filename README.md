# eShop Offline-First

Proyecto integrador con frontend React y backend .NET para crear y modificar productos sin conexión, conservar los cambios en IndexedDB y sincronizarlos posteriormente.

## Estructura

- `frontend`: aplicación React/Vite, IndexedDB y Service Worker.
- `backend`: Catalog.API, Basket.API y Orders.API con Docker Compose.
- `Documento_Tecnico_Sincronizacion_Offline.docx`: documento técnico de la actividad.

## Ejecución

1. En `backend`, ejecutar `docker compose up --build -d`.
2. En `frontend`, ejecutar `npm install` y `npm run dev`.
3. Para probar la PWA, ejecutar `npm run build` y `npm run preview -- --host localhost`.
4. En Administrar productos, activar Network → Offline, crear o editar, y después recuperar la conexión y presionar Sincronizar.
