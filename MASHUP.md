# Mashup EurekaBank (REST · .NET)

Conversión de saldos (Frankfurter), pagos con QR y agencias con mapa y rutas (Leaflet, OpenStreetMap, OSRM).

## Servidor
Web API 2. API nueva en `api/mashup`: agencias, qr, pagos, pagos/{cuenta}, pagos/{referencia}/reverso, comercios.

## Base de datos
Ejecute `BD_SQLSERVER_EurekaBank.sql` y luego `BD_SQLSERVER_Mashup.sql`.
Copie `conexion.config.ejemplo` como `conexion.config` junto a `Web.config` del servidor y ajuste la cadena (no se sube a git).

## Clientes
Las opciones nuevas están en los clientes **web, consola y escritorio**. Cada pantalla indica `REST · .NET`.
Las aplicaciones **móviles todavía no** tienen el mashup.

QR de prueba: `EUREKABANK|PAY|a3f15d8e-9a21-4e72-8d51-3c7f6b2a91d0`
