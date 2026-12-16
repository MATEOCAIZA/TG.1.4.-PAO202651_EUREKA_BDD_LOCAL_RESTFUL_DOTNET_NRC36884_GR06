using System.Globalization;
using EurekaBank.Mashup;
using Microsoft.Maui.Controls.Shapes;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;
// Android.Widget y Android.Webkit traen tipos con los mismos nombres
using Button = Microsoft.Maui.Controls.Button;
using ScrollView = Microsoft.Maui.Controls.ScrollView;
using WebView = Microsoft.Maui.Controls.WebView;

namespace EurekaMovil;

/// <summary>
/// Pantallas mashup del móvil .NET: conversión, pago QR (cámara o texto), historial y reverso, comercios con su QR y
/// agencias con mapa, GPS y ruta. Diseño "Monstruos" (_MASHUP_COMUN/diseno/LEEME.md).
/// Copia única en _MASHUP_COMUN/maui; cada app pone su ServicioMovil (SOAP o REST).
/// </summary>
public class MashupPage : ContentPage
{
    static readonly Color Fondo = Color.FromArgb("#151420"), Panel = Color.FromArgb("#142C55"), CampoBg = Color.FromArgb("#1D203B"),
        Turquesa = Color.FromArgb("#71D8E7"), Azul = Color.FromArgb("#4092B9"), Violeta = Color.FromArgb("#5B4FC4"),
        Amarillo = Color.FromArgb("#F2C230"), Claro = Color.FromArgb("#EAF7FB"), Rojo = Color.FromArgb("#FF6B7D");

    readonly IServicioMashup servicio;
    readonly ContentView cuerpo = new();
    readonly Label estado = new() { TextColor = Amarillo, FontSize = 14, Margin = new Thickness(14, 2), MinimumHeightRequest = 22 };
    readonly List<Button> pestanas = new();
    int pantalla;

    public MashupPage(Empleado emp)
    {
        servicio = ServicioMovil.Crear(emp.Id);
        var color = Color.FromArgb(Mashups.Color(servicio.Nodo));
        NavigationPage.SetHasNavigationBar(this, false);
        BackgroundColor = Fondo;

        var cabecera = new Grid { HeightRequest = 150 };
        cabecera.Add(new Image { Source = "sulley_banner.jpg", Aspect = Aspect.AspectFill });
        cabecera.Add(new Border
        {
            Content = new Label { Text = "■ " + servicio.Nodo, TextColor = color, FontFamily = "monospace", FontAttributes = FontAttributes.Bold, FontSize = 17 },
            BackgroundColor = Color.FromArgb("#E6151420"), Stroke = color, StrokeThickness = 1, Padding = new Thickness(10, 4), Margin = 10,
            StrokeShape = new RoundRectangle { CornerRadius = 6 }, HorizontalOptions = LayoutOptions.End, VerticalOptions = LayoutOptions.End,
        });

        var barra = new HorizontalStackLayout { Spacing = 8, Padding = new Thickness(8, 6) };
        string[] nombres = { "Conversión", "Pagar QR", "Historial", "Comercios", "Agencias" };
        for (int i = 0; i < nombres.Length; i++)
        {
            int n = i;
            var b = Boton(nombres[i], () => Abrir(n));
            pestanas.Add(b);
            barra.Add(b);
        }

        var raiz = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto), new RowDefinition(4), new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star),
            },
        };
        raiz.Add(cabecera, 0, 0);
        raiz.Add(new BoxView { Color = color }, 0, 1);
        raiz.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = barra }, 0, 2);
        raiz.Add(estado, 0, 3);
        raiz.Add(cuerpo, 0, 4);
        Content = raiz;
        Abrir(0);
    }

    void Abrir(int n)
    {
        pantalla = n;
        for (int i = 0; i < pestanas.Count; i++) pestanas[i].BackgroundColor = i == n ? Violeta : Azul;
        estado.Text = "";
        switch (n)
        {
            case 0: Conversion(); break;
            case 1: PagarQr(); break;
            case 2: Historial(); break;
            case 3: Comercios(); break;
            default: Agencias(); break;
        }
    }

    // ── Piezas ──────────────────────────────────────────────────────────

    static Button Boton(string t, Action alPulsar)
    {
        var b = new Button { Text = t, BackgroundColor = Azul, TextColor = Colors.White, BorderColor = Turquesa, BorderWidth = 1, CornerRadius = 6, FontAttributes = FontAttributes.Bold };
        b.Clicked += (_, _) => alPulsar();
        return b;
    }

    static Label Texto(string t, double tam, Color color) => new() { Text = t, FontSize = tam, TextColor = color };

    static Border Tarjeta(params View[] vistas)
    {
        var pila = new VerticalStackLayout { Spacing = 8 };
        foreach (var v in vistas) pila.Add(v);
        return new Border { Content = pila, BackgroundColor = Panel, Stroke = Violeta, Padding = 12, StrokeShape = new RoundRectangle { CornerRadius = 6 } };
    }

    static View Campo(string etiqueta, out Entry entrada, Keyboard? teclado = null, bool clave = false)
    {
        entrada = new Entry { Keyboard = teclado ?? Keyboard.Plain, IsPassword = clave, TextColor = Turquesa, BackgroundColor = Colors.Transparent, FontFamily = "monospace" };
        SemanticProperties.SetDescription(entrada, etiqueta);
        return new VerticalStackLayout
        {
            Children =
            {
                Texto(etiqueta, 13, Claro),
                new Border { Content = entrada, BackgroundColor = CampoBg, Stroke = Violeta, Padding = new Thickness(8, 0), StrokeShape = new RoundRectangle { CornerRadius = 6 } },
            },
        };
    }

    static Picker Monedas(string etiqueta, int elegida)
    {
        var p = new Picker { ItemsSource = MashupApis.Divisas, SelectedIndex = elegida, TextColor = Turquesa, BackgroundColor = CampoBg };
        SemanticProperties.SetDescription(p, etiqueta);
        return p;
    }

    VerticalStackLayout Pagina(params View[] vistas)
    {
        var pila = new VerticalStackLayout { Padding = 14, Spacing = 10 };
        foreach (var v in vistas) pila.Add(v);
        cuerpo.Content = new ScrollView { Content = pila };
        return pila;
    }

    void Aviso(bool ok, string m) { estado.TextColor = ok ? Turquesa : Rojo; estado.Text = m; }

    /// <summary>Llama al servidor fuera del hilo de la pantalla; descarta la respuesta si ya se cambió de pestaña.</summary>
    async Task<bool> EnFondo<T>(Func<T> tarea, Action<T> listo)
    {
        int desde = pantalla;
        estado.TextColor = Amarillo;
        estado.Text = "Consultando…";
        try
        {
            var r = await Task.Run(tarea);
            if (desde != pantalla) return true;
            estado.Text = "";
            listo(r);
            return true;
        }
        catch (Exception e)
        {
            if (desde == pantalla) Aviso(false, "No se pudo completar: " + e.Message);
            return false;
        }
    }

    // ── Conversión ──────────────────────────────────────────────────────

    void Conversion()
    {
        var lista = new VerticalStackLayout { Spacing = 8 };
        var campoMonto = Campo("Monto (ej. 10,50)", out var monto, Keyboard.Telephone); // teclado con coma y punto
        Picker de = Monedas("De", 0), a = Monedas("A", 1);
        var resultado = Texto("", 20, Turquesa);
        async void ConvertirMonto()
        {
            string m = monto.Text ?? "", o = (string)de.SelectedItem, d = (string)a.SelectedItem;
            resultado.Text = "";
            await EnFondo(() => MashupApis.Convertir(m, o, d), r => resultado.Text = r);
        }
        var libre = Tarjeta(campoMonto, Texto("De", 13, Claro), de, Texto("A", 13, Claro), a, Boton("Convertir monto", ConvertirMonto),
            Boton("⇄ Invertir monedas", () =>
            {
                (de.SelectedIndex, a.SelectedIndex) = (a.SelectedIndex, de.SelectedIndex);
                resultado.Text = "";
                if (!string.IsNullOrWhiteSpace(monto.Text)) ConvertirMonto();
            }), resultado);
        var campo = Campo("o el saldo de una cuenta", out var cuenta, Keyboard.Numeric);
        Pagina(libre, Tarjeta(campo, Boton("Convertir saldo", async () =>
        {
            var c = (cuenta.Text ?? "").Trim();
            await EnFondo(() => Convertir(c), lineas =>
            {
                lista.Clear();
                for (int i = 0; i < lineas.Count; i++) lista.Add(Texto(lineas[i], i == 0 ? 20 : 15, i == 0 ? Turquesa : Claro));
                Aviso(true, "Tasas de referencia de Frankfurter (BCE).");
            });
        })), Tarjeta(lista));
    }

    List<string> Convertir(string cuenta)
    {
        decimal saldo = servicio.Saldo(cuenta);
        var lineas = new List<string> { "Saldo: " + MashupApis.Formatear(saldo, "USD") };
        foreach (var d in MashupApis.Monedas)
        {
            try
            {
                var t = MashupApis.ObtenerTasa("USD", d);
                lineas.Add($"{d}   {saldo * (decimal)t.Valor:N2}\n1 USD = {t.Valor.ToString("0.00000", CultureInfo.InvariantCulture)} {d}{(t.DeRespaldo ? "  (última conocida)" : "")}");
            }
            catch (IOException) { lineas.Add(d + "   Frankfurter no respondió"); }
        }
        return lineas;
    }

    // ── Pagar con QR ────────────────────────────────────────────────────

    void PagarQr()
    {
        Comercio? elegido = null;
        var campoQr = Campo("o pegue el contenido del QR", out var contenido);
        var campoCuenta = Campo("Cuenta de origen", out var cuenta, Keyboard.Numeric);
        var campoImporte = Campo("Importe USD (ej. 10,50)", out var importe, Keyboard.Telephone); // teclado con coma y punto
        var nombre = Texto("Comercio: —", 15, Amarillo);
        var comprobante = Texto("", 15, Claro);
        Button? pagar = null;
        pagar = Boton("Pagar", async () =>
        {
            if (elegido == null) { Aviso(false, "Primero consulte un QR válido."); return; }
            decimal imp;
            try { imp = MashupApis.LeerImporte(importe.Text); }
            catch (ArgumentException e) { Aviso(false, e.Message); return; }
            var com = elegido;
            var origen = (cuenta.Text ?? "").Trim();
            if (!await DisplayAlertAsync("Confirmar pago", $"¿Pagar {MashupApis.Formatear(imp, "USD")} a {com.Nombre} desde la cuenta {origen}?", "Pagar", "Cancelar")) return;
            var clave = MashupApis.NuevaClave();
            pagar!.IsEnabled = false;
            // La misma clave en cada reintento: el servidor no cobra dos veces
            while (!await EnFondo(() => servicio.Pagar(origen, com.ContenidoQr, imp, clave), r =>
            {
                Aviso(r.Exito, r.Mensaje);
                if (r.Exito)
                    comprobante.Text = $"COMPROBANTE DE PAGO QR\nReferencia: {r.Referencia}\nComercio: {com.Nombre}\nCuenta: {origen}\nImporte: {MashupApis.Formatear(imp, "USD")}\nSaldo nuevo: {MashupApis.Formatear(r.Saldo, "USD")}";
            }))
            {
                if (await DisplayAlertAsync("Sin respuesta del servidor", "¿Reintentar el mismo pago? No se cobrará dos veces.", "Reintentar", "No")) continue;
                Aviso(false, "Pago no confirmado: revise el historial antes de volver a pagar.");
                break;
            }
            pagar.IsEnabled = true;
        });
        Pagina(
            Tarjeta(Boton("Escanear con la cámara", async () =>
            {
                if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted) { Aviso(false, "Sin permiso de cámara: pegue el contenido del QR."); return; }
                await Navigation.PushModalAsync(new LectorPage(t => { contenido.Text = t; Aviso(true, "QR leído: pulse Consultar comercio."); }));
            }), campoQr, Boton("Consultar comercio", async () =>
            {
                var texto = contenido.Text ?? "";
                await EnFondo(() => servicio.ConsultarQR(texto), c =>
                {
                    elegido = c.Exito ? c : null;
                    nombre.Text = c.Exito ? $"Comercio: {c.Nombre}\nRUC {c.Ruc} · cuenta {c.Cuenta}" : "Comercio: —";
                    Aviso(c.Exito, c.Exito ? "Comercio verificado." : c.Mensaje);
                });
            }), nombre),
            Tarjeta(campoCuenta, campoImporte, pagar, comprobante));
    }

    // ── Historial y reverso ─────────────────────────────────────────────

    void Historial()
    {
        var lista = new VerticalStackLayout { Spacing = 10 };
        var campo = Campo("Cuenta (cliente o comercio)", out var cuenta, Keyboard.Numeric);
        Pagina(Tarjeta(campo, Boton("Buscar pagos", async () => await CargarHistorial(lista, (cuenta.Text ?? "").Trim(), null))), lista);
    }

    Task CargarHistorial(VerticalStackLayout lista, string cuenta, string? mensaje) => EnFondo(() => servicio.Historial(cuenta), pagos =>
    {
        lista.Clear();
        foreach (var x in pagos)
        {
            var vistas = new List<View>
            {
                Texto($"{x.Comercio}   {x.Importe:N2} USD", 16, Turquesa),
                Texto($"{x.Referencia}\n{x.Fecha.Replace('T', ' ').Split('.')[0]} · desde {x.CuentaOrigen}\n{x.Estado}", 13, Claro),
            };
            if (x.Estado == "COMPLETADO") vistas.Add(Boton("Reversar", () => FormularioReverso(lista, cuenta, x.Referencia)));
            lista.Add(Tarjeta(vistas.ToArray()));
        }
        if (mensaje != null) Aviso(true, mensaje);
        else if (pagos.Count == 0) Aviso(false, "No hay pagos QR de esa cuenta.");
    });

    void FormularioReverso(VerticalStackLayout lista, string cuenta, string referencia)
    {
        var campoUsuario = Campo("Empleado que autoriza", out var usuario);
        var campoClave = Campo("Clave", out var clave, clave: true);
        lista.Clear();
        lista.Add(Tarjeta(Texto("Reversar " + referencia, 16, Turquesa), campoUsuario, campoClave,
            Boton("Confirmar reverso", async () =>
            {
                string u = (usuario.Text ?? "").Trim(), k = clave.Text ?? "";
                EurekaBank.Mashup.Resultado? r = null;
                await EnFondo(() => servicio.Reversar(referencia, u, k), x => r = x);
                if (r == null) return;
                if (r.Exito) await CargarHistorial(lista, cuenta, r.Mensaje);
                else Aviso(false, r.Mensaje);
            }),
            Boton("Cancelar", async () => await CargarHistorial(lista, cuenta, null))));
    }

    // ── Comercios ───────────────────────────────────────────────────────

    void Comercios()
    {
        var lista = new VerticalStackLayout { Spacing = 10 };
        var cNombre = Campo("Nombre del comercio", out var nombre);
        var cRuc = Campo("RUC (13 dígitos)", out var ruc, Keyboard.Numeric);
        var cCuenta = Campo("Cuenta receptora", out var cuenta, Keyboard.Numeric);
        Pagina(lista, Tarjeta(Texto("Nuevo comercio", 17, Turquesa), cNombre, cRuc, cCuenta, Boton("Registrar comercio", async () =>
        {
            string n = nombre.Text ?? "", r = ruc.Text ?? "", c = (cuenta.Text ?? "").Trim();
            Comercio? alta = null;
            await EnFondo(() => servicio.RegistrarComercio(n, r, c), x => alta = x);
            if (alta == null) return;
            if (alta.Exito) await CargarComercios(lista, "Comercio registrado.");
            else Aviso(false, alta.Mensaje);
        })));
        _ = CargarComercios(lista, null);
    }

    Task CargarComercios(VerticalStackLayout lista, string? mensaje) => EnFondo(() => servicio.Comercios(), l =>
    {
        lista.Clear();
        foreach (var c in l)
        {
            var qr = new BarcodeGeneratorView
            {
                Format = BarcodeFormat.QrCode, Value = c.ContenidoQr, ForegroundColor = Colors.Black, BackgroundColor = Colors.White,
                WidthRequest = 200, HeightRequest = 200, HorizontalOptions = LayoutOptions.Start,
            };
            SemanticProperties.SetDescription(qr, "Código QR de " + c.Nombre);
            lista.Add(Tarjeta(Texto(c.Nombre, 17, Turquesa), Texto($"RUC {c.Ruc} · cuenta {c.Cuenta}", 13, Claro), qr, Texto(c.ContenidoQr, 12, Amarillo)));
        }
        if (mensaje != null) Aviso(true, mensaje);
    });

    // ── Agencias, GPS y ruta ────────────────────────────────────────────

    async void Agencias()
    {
        cuerpo.Content = null;
        List<Agencia>? lista = null;
        await EnFondo(() => servicio.Agencias(), l => lista = l);
        if (lista == null) return;
        string origen = "", sinGps = "";
        try
        {
            if (await Permissions.RequestAsync<Permissions.LocationWhenInUse>() == PermissionStatus.Granted)
            {
                Aviso(true, "Buscando su ubicación…");
                var u = await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(10)))
                        ?? await Geolocation.Default.GetLastKnownLocationAsync();
                if (u != null) origen = string.Format(CultureInfo.InvariantCulture, "window.ORIGEN=[{0:F6},{1:F6}];", u.Latitude, u.Longitude);
                else sinGps = "No se obtuvo la ubicación: active el GPS para ver la ruta.";
            }
            else sinGps = "Sin permiso de ubicación no se puede calcular la ruta.";
        }
        catch (Exception e) when (e is FeatureNotEnabledException || e is FeatureNotSupportedException) { sinGps = "Active el GPS para ver la ruta."; }
        if (pantalla != 4) return;

        using var lector = new StreamReader(await FileSystem.OpenAppPackageFileAsync("mapa.html"));
        var html = await lector.ReadToEndAsync();
        var datos = $"<script>window.NODO='{servicio.Nodo}';window.AGENCIAS={Mashups.Json(lista)};{origen}</script>\n";
        if (pantalla != 4) return;
        // BaseUrl https: OpenStreetMap bloquea las teselas de las páginas que no envían Referer
        cuerpo.Content = new WebView
        {
            Source = new HtmlWebViewSource
            {
                BaseUrl = "https://eurekabank.example/",
                Html = html.Replace("<script src=\"https://unpkg.com/leaflet", datos + "<script src=\"https://unpkg.com/leaflet"),
            },
        };
        if (sinGps != "") Aviso(false, sinGps); else estado.Text = "";
    }
}

/// <summary>Lector de QR a pantalla completa; devuelve el primer código leído y se cierra.</summary>
public class LectorPage : ContentPage
{
    int leido;

    public LectorPage(Action<string> alLeer)
    {
        BackgroundColor = Colors.Black;
        var camara = new CameraBarcodeReaderView
        {
            Options = new BarcodeReaderOptions { Formats = BarcodeFormat.QrCode, AutoRotate = true, Multiple = false },
            IsDetecting = true,
        };
        camara.BarcodesDetected += (_, e) =>
        {
            var texto = e.Results?.FirstOrDefault()?.Value;
            if (string.IsNullOrEmpty(texto) || Interlocked.Exchange(ref leido, 1) == 1) return; // la cámara avisa varias veces
            Dispatcher.Dispatch(async () =>
            {
                camara.IsDetecting = false;
                await Navigation.PopModalAsync();
                alLeer(texto);
            });
        };
        var cancelar = new Button { Text = "Cancelar", Margin = 20, BackgroundColor = Color.FromArgb("#4092B9"), TextColor = Colors.White, VerticalOptions = LayoutOptions.End };
        cancelar.Clicked += async (_, _) => { if (Interlocked.Exchange(ref leido, 1) == 0) await Navigation.PopModalAsync(); };
        Content = new Grid
        {
            Children =
            {
                camara,
                new Label { Text = "Apunte al QR del comercio", TextColor = Colors.White, FontSize = 18, Margin = 30, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Start },
                cancelar,
            },
        };
    }
}
