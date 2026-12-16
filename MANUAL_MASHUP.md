# Manual del mashup EurekaBank · REST · .NET

Guía para instalar y usar las opciones nuevas del proyecto:

- **Conversión** de un monto entre 7 monedas, sin cuenta, o del saldo de una cuenta (Frankfurter).
- **Pago con QR** a un comercio, con comprobante, historial y reverso.
- **Comercios** con su código QR.
- **Agencias** en el mapa, con tres tipos de ruta (OpenStreetMap, Valhalla y OSRM).

Están en los cuatro clientes: web, consola, escritorio y móvil. Cada pantalla muestra la etiqueta **REST · .NET** en color
violeta, para no confundir esta versión con las otras tres. Se necesita internet para las tasas, el mapa y las rutas.

## 1. Base de datos

Necesita SQL Server (sirve Express). Ejecute **en este orden**, en SSMS o por consola:

```
sqlcmd -S localhost -E -C -f 65001 -i BD_SQLSERVER_EurekaBank.sql
sqlcmd -S localhost -E -C -f 65001 -d EurekaBank -i BD_SQLSERVER_Mashup.sql
```

El primero crea la base `EurekaBank` con el usuario `MONSTER` y **borra la que ya exista con ese nombre**. El segundo agrega
agencias, comercios, códigos QR y pagos.

**Conexión.** En la carpeta del servidor (donde está `Web.config`), copie `conexion.config.ejemplo` como `conexion.config` y
ajuste la cadena si su SQL Server no es `localhost` con autenticación de Windows. Sin ese archivo el servidor no arranca. No se
sube a git porque puede llevar su clave.

## 2. Servidor

Necesita Visual Studio con la carga "Desarrollo de ASP.NET y web". Abra el proyecto de `04. SERVIDOR`, deje que restaure los
paquetes NuGet y ejecútelo. También puede levantarlo con IIS Express, que deja el puerto fijo en 8085:

```
"C:\Program Files\IIS Express\iisexpress.exe" /path:"RUTA COMPLETA DE LA CARPETA DEL Web.config" /port:8085
```

Compruebe que responde: <http://localhost:8085/api/mashup/agencias>

## 3. Clientes

| Cliente | Cómo abrirlo |
|---|---|
| Web | Proyecto de `04. WEB` en Visual Studio. Opciones en la barra superior |
| Consola | Proyecto de `04. CLICON` en Visual Studio. Opciones 5 a 8 |
| Escritorio | Proyecto de `04. CLIESC` en Visual Studio. Botón **Mashup · REST .NET**. ZXing y WebView2 ya vienen en `Mashup/lib/` |
| Móvil | Vea la sección 4 |

El mapa del escritorio usa WebView2 Runtime, que Windows 11 ya trae.

**Para entrar:** usuario `MONSTER`, clave `MONSTER69`.

**Si el servidor está en otra computadora,** cambie la dirección en cada cliente:

| Cliente | Dónde |
|---|---|
| Web, consola y escritorio | `ApiBaseUrl` en `Web.config` o `App.config` |
| Móvil | Se escribe en la pantalla de inicio |

## 4. Aplicación móvil (Android)

Es una app .NET MAUI: necesita .NET 10 y la carga `maui-android`. Ábrala en Visual Studio y ejecútela, o por consola desde la
carpeta del proyecto de `04. CLIMOV`:

```
dotnet build -f net10.0-android -p:EmbedAssembliesIntoApk=true
adb install -r bin\Debug\net10.0-android\NOMBRE-Signed.apk
```

Al entrar, escriba el servidor en **SERVIDOR (IP:PUERTO)**. Según cómo conecte el celular:

| Conexión | Qué escribir |
|---|---|
| Cable USB | `localhost:8085`, después de ejecutar `adb reverse tcp:8085 tcp:8085` en la computadora |
| Misma red Wi-Fi | `IP-DE-LA-COMPUTADORA:8085` (véala con `ipconfig`). El firewall de Windows debe permitir ese puerto |
| Emulador | `10.0.2.2:8085` |

Por Wi-Fi, IIS Express solo acepta `localhost` si no se configura. El cable USB con `adb reverse` evita ese problema.

Ya dentro, pulse **CONVERSIÓN · PAGO QR · AGENCIAS**. La app pide permiso de cámara para leer el QR y de ubicación para la ruta.

## 5. Cómo se usa

**Datos de prueba**
- Cuenta para pagar: `00100001`
- Comercio: Supermercado Los Andes, cuenta `99000001`
- QR: `EUREKABANK|PAY|a3f15d8e-9a21-4e72-8d51-3c7f6b2a91d0`

**Pagar con QR**
1. En *Pagar QR*, lea el código: con la cámara en web y móvil, desde una imagen en web y escritorio, o pegando el texto.
   El QR se ve en *Comercios*.
2. Consulte el comercio y compruebe el nombre.
3. Escriba la cuenta y el importe. Vale `10,50` o `10.50`; el máximo es 10 000 USD.
4. Confirme. Aparece el comprobante y queda un movimiento en las dos cuentas.

Si se corta la conexión, use **Reintentar**: el servidor reconoce la operación y no cobra dos veces.

**Reversar un pago:** en *Historial*, busque la cuenta, elija el pago y autorice con usuario y clave de empleado. Solo se puede
una vez, y el comercio debe tener saldo.

**Ver una ruta:** en *Agencias*, elija una y después el tipo de ruta:

| Tipo | Qué es |
|---|---|
| Más rápida | La de menor tiempo |
| Normal | La que recomienda el servicio de mapas |
| Más corta | La de menos kilómetros, aunque tarde más |

En trayectos cortos dos tipos pueden coincidir. En consola y escritorio se escribe la ubicación (por ejemplo `-0,3149` y
`-78,4453`, en la ESPE); en web y móvil se usa el GPS. Los tiempos son estimados.

## 6. Problemas frecuentes

| Qué pasa | Qué hacer |
|---|---|
| "Failed to connect" o "timeout" | El servidor está apagado, la IP no es correcta o el firewall bloquea el puerto 8085 |
| No acepta `MONSTER` | La base no se creó con `BD_SQLSERVER_EurekaBank.sql` |
| No hay agencias o el QR no existe | Falta ejecutar `BD_SQLSERVER_Mashup.sql` |
| La cámara o el GPS no funcionan en la web | El navegador solo los permite en `localhost` o con HTTPS. Suba una imagen o pegue el texto |
| Solo aparece la ruta "Más rápida" | El servicio de rutas gratuito no respondió. Elija la agencia otra vez |
| Las tasas no cargan | Frankfurter no respondió. El resto sigue funcionando |

## 7. Para quien toque el código

Base `api/mashup`: `GET agencias`, `GET qr?contenido=`, `POST pagos`, `GET pagos/{cuenta}`, `POST pagos/{referencia}/reverso`, `GET` y `POST comercios`.

- Las reglas del pago están en los procedimientos de `BD_SQLSERVER_Mashup.sql`: bloquea las dos cuentas, valida el saldo y guarda todo en una sola transacción.
- Los archivos de las carpetas `Mashup` son iguales en las otras versiones. Si cambia uno, cámbielo también en los demás repositorios.
- **Es un proyecto académico:** los servicios no piden autenticación, salvo para el reverso. No los deje abiertos en una red pública.
- La imagen de la cabecera es de Pixar y se usa solo con fines académicos.
