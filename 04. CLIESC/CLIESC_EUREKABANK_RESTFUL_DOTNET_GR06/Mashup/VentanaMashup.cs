using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using ZXing;
using ZXing.QrCode;

namespace EurekaBank.Mashup
{
    /// <summary>
    /// Ventana mashup de los clientes WinForms: conversión, pago QR, historial y reverso, comercios y agencias con
    /// mapa (WebView2). Diseño "Monstruos" (_MASHUP_COMUN/diseno/LEEME.md). Copia única en _MASHUP_COMUN/winforms.
    /// </summary>
    public sealed class VentanaMashup : Form
    {
        static readonly Color Fondo = C("#151420"), Panel_ = C("#142c55"), Campo = C("#1d203b"), Turquesa = C("#71d8e7"),
            Azul = C("#4092b9"), Violeta = C("#5b4fc4"), Amarillo = C("#f2c230"), Texto = C("#eaf7fb"), Rojo = C("#ff6b7d");
        static Color C(string hex) => ColorTranslator.FromHtml(hex);

        readonly IServicioMashup _s;
        readonly string _usuario;

        public VentanaMashup(IServicioMashup servicio, string usuario)
        {
            _s = servicio;
            _usuario = usuario;
            Text = "[" + servicio.Nodo + "] EurekaBank · Mashup";
            ClientSize = new Size(1000, 680);
            MinimumSize = new Size(900, 600);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Fondo;
            Font = new Font("Segoe UI", 10f);
            AutoScaleMode = AutoScaleMode.Dpi;

            var tabs = new TabControl { Dock = DockStyle.Fill };
            tabs.TabPages.Add(Conversion());
            tabs.TabPages.Add(PagarQr());
            tabs.TabPages.Add(Historial());
            tabs.TabPages.Add(Comercios());
            tabs.TabPages.Add(Agencias());
            Controls.Add(tabs);
            Controls.Add(Cabecera());
        }

        Control Cabecera()
        {
            var color = C(Mashups.Color(_s.Nodo));
            var cab = new Panel { Dock = DockStyle.Top, Height = 110, BackColor = Fondo };
            var ruta = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Mashup", "sulley-banner.jpg");
            int x = 10;
            if (File.Exists(ruta))
            {
                var img = Image.FromFile(ruta);
                var foto = new PictureBox { Image = img, SizeMode = PictureBoxSizeMode.Zoom, Left = 0, Top = 0, Height = 106, Width = img.Width * 106 / img.Height };
                cab.Controls.Add(foto);
                x = foto.Width + 12;
            }
            cab.Controls.Add(new Label { Text = "EUREKABANK · MASHUP  —  usuario " + _usuario, ForeColor = Color.White, Font = new Font("Segoe UI", 14f, FontStyle.Bold), AutoSize = true, Left = x, Top = 25 });
            cab.Controls.Add(new Label { Text = "■ " + _s.Nodo, ForeColor = color, Font = new Font("Consolas", 16f, FontStyle.Bold), AutoSize = true, Left = x, Top = 62 });
            cab.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 4, BackColor = color });
            return cab;
        }

        // ── Piezas ───────────────────────────────────────────────────────────────
        static TabPage Pagina(string titulo) => new TabPage(titulo) { BackColor = Panel_, Padding = new Padding(8) };
        static Label Etiqueta(string t) => new Label { Text = t, ForeColor = Texto, AutoSize = true, Margin = new Padding(6, 8, 3, 0) };
        static TextBox Caja(int ancho) => new TextBox { Width = ancho, BackColor = Campo, ForeColor = Turquesa, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 10.5f) };
        static Button Boton(string t)
        {
            var b = new Button { Text = t, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Azul, ForeColor = Color.White, Padding = new Padding(6, 1, 6, 1), UseVisualStyleBackColor = false };
            b.FlatAppearance.BorderColor = Turquesa;
            return b;
        }
        static FlowLayoutPanel Fila(params Control[] c)
        {
            var f = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
            f.Controls.AddRange(c);
            return f;
        }
        static DataGridView Tabla(params string[] columnas)
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Campo, GridColor = Violeta, BorderStyle = BorderStyle.None, EnableHeadersVisualStyles = false
            };
            g.DefaultCellStyle = new DataGridViewCellStyle { BackColor = Campo, ForeColor = Texto, SelectionBackColor = Violeta, SelectionForeColor = Color.White };
            g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Panel_, ForeColor = Turquesa };
            foreach (var c in columnas) g.Columns.Add(c, c);
            return g;
        }
        static Label Estado() => new Label { Dock = DockStyle.Bottom, Height = 26, ForeColor = Amarillo, Text = " " };
        static void Mensaje(Label l, bool ok, string m) { l.ForeColor = ok ? Turquesa : Rojo; l.Text = m; }

        /// <summary>Llama al servidor fuera del hilo de la interfaz y muestra el error en el estado.</summary>
        async Task Fondo_<T>(Label estado, Func<T> tarea, Action<T> listo)
        {
            estado.ForeColor = Amarillo;
            estado.Text = "Consultando…";
            try
            {
                var r = await Task.Run(tarea);
                estado.Text = " ";
                listo(r);
            }
            catch (Exception e) { Mensaje(estado, false, "No se pudo completar: " + e.Message); }
        }

        static ComboBox Monedas(int elegida)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, BackColor = Campo, ForeColor = Turquesa, FlatStyle = FlatStyle.Flat };
            c.Items.AddRange(MashupApis.Divisas);
            c.SelectedIndex = elegida;
            return c;
        }

        // ── Conversión ───────────────────────────────────────────────────────────
        TabPage Conversion()
        {
            var p = Pagina("Conversión");
            var cuenta = Caja(100);
            var convertir = Boton("Convertir");
            var saldo = new Label { ForeColor = Turquesa, AutoSize = true, Font = new Font("Segoe UI", 13f, FontStyle.Bold), Margin = new Padding(16, 4, 0, 0) };
            var tabla = Tabla("Moneda", "Saldo convertido", "Tasa");
            var estado = Estado();
            convertir.Click += async (o, e) => await Fondo_(estado, () =>
            {
                var s = _s.Saldo(cuenta.Text.Trim());
                var filas = new List<object[]>();
                bool respaldo = false;
                foreach (var d in MashupApis.Monedas)
                {
                    try
                    {
                        var t = MashupApis.ObtenerTasa("USD", d);
                        respaldo |= t.DeRespaldo;
                        filas.Add(new object[] { d, (s * (decimal)t.Valor).ToString("N2"), "1 USD = " + t.Valor.ToString("0.00000", CultureInfo.InvariantCulture) + " " + d });
                    }
                    catch (IOException) { filas.Add(new object[] { d, "—", "Frankfurter no respondió" }); }
                }
                return Tuple.Create(s, filas, respaldo);
            }, r =>
            {
                saldo.Text = "Saldo: " + MashupApis.Formatear(r.Item1, "USD");
                tabla.Rows.Clear();
                foreach (var f in r.Item2) tabla.Rows.Add(f);
                if (r.Item3) Mensaje(estado, false, "Algunas tasas son las últimas conocidas: Frankfurter no respondió.");
                else Mensaje(estado, true, "Tasas de referencia de Frankfurter (BCE).");
            });
            p.Controls.Add(tabla);
            p.Controls.Add(Fila(Etiqueta("Saldo de la cuenta:"), cuenta, convertir, saldo));

            var monto = Caja(100);
            ComboBox de = Monedas(0), a = Monedas(1);
            var convertirMonto = Boton("Convertir");
            var invertir = Boton("⇄ Invertir");
            var resultado = new Label { ForeColor = Turquesa, AutoSize = true, Font = new Font("Segoe UI", 13f, FontStyle.Bold), Margin = new Padding(6, 4, 0, 8), Text = " " };
            convertirMonto.Click += async (o, e) =>
            {
                string v = monto.Text, desde = de.Text, hacia = a.Text;
                resultado.Text = " ";
                await Fondo_(estado, () => MashupApis.Convertir(v, desde, hacia), r => resultado.Text = r.Replace("\n", "     "));
            };
            invertir.Click += (o, e) =>
            {
                int i = de.SelectedIndex;
                de.SelectedIndex = a.SelectedIndex;
                a.SelectedIndex = i;
                resultado.Text = " ";
                if (monto.Text.Trim().Length > 0) convertirMonto.PerformClick();
            };
            p.Controls.Add(Fila(resultado));
            p.Controls.Add(Fila(Etiqueta("Monto:"), monto, Etiqueta("De:"), de, Etiqueta("A:"), a, convertirMonto, invertir));
            p.Controls.Add(estado);
            return p;
        }

        // ── Pagar con QR ─────────────────────────────────────────────────────────
        public static string LeerQr(string archivo)
        {
            using (var img = new Bitmap(archivo))
            {
                var r = new BarcodeReader().Decode(img);
                if (r == null) throw new InvalidOperationException("No se encontró un código QR en la imagen.");
                return r.Text;
            }
        }

        static Bitmap ImagenQr(string contenido, int lado) =>
            new BarcodeWriter { Format = BarcodeFormat.QR_CODE, Options = new QrCodeEncodingOptions { Width = lado, Height = lado, Margin = 2 } }.Write(contenido);

        TabPage PagarQr()
        {
            var p = Pagina("Pagar QR");
            var qr = Caja(520);
            var abrir = Boton("Abrir imagen del QR…");
            var consultar = Boton("Consultar comercio");
            var nombre = new Label { ForeColor = Amarillo, AutoSize = true, Text = "Comercio: —", Margin = new Padding(6, 8, 0, 0) };
            var cuenta = Caja(100);
            var importe = Caja(100);
            var pagar = Boton("Pagar");
            var comprobante = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, BackColor = Campo, ForeColor = Texto, Font = new Font("Consolas", 11f), BorderStyle = BorderStyle.None };
            var estado = Estado();
            Comercio elegido = null;
            abrir.Click += (o, e) =>
            {
                using (var d = new OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif" })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    try { qr.Text = LeerQr(d.FileName); consultar.PerformClick(); }
                    catch (Exception x) { Mensaje(estado, false, x.Message); }
                }
            };
            consultar.Click += async (o, e) => await Fondo_(estado, () => _s.ConsultarQR(qr.Text), c =>
            {
                elegido = c.Exito ? c : null;
                nombre.Text = c.Exito ? $"Comercio: {c.Nombre}  (RUC {c.Ruc}, cuenta {c.Cuenta})" : "Comercio: —";
                Mensaje(estado, c.Exito, c.Exito ? "Comercio verificado." : c.Mensaje);
            });
            pagar.Click += async (o, e) =>
            {
                if (elegido == null) { Mensaje(estado, false, "Primero consulte un QR válido."); return; }
                decimal imp;
                try { imp = MashupApis.LeerImporte(importe.Text); }
                catch (ArgumentException x) { Mensaje(estado, false, x.Message); return; }
                var origen = cuenta.Text.Trim();
                var com = elegido;
                if (MessageBox.Show(this, $"¿Pagar {MashupApis.Formatear(imp, "USD")} a {com.Nombre} desde la cuenta {origen}?", "Confirmar pago", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                var clave = MashupApis.NuevaClave();
                pagar.Enabled = false;
                while (true)
                {
                    try
                    {
                        Mensaje(estado, true, "Procesando el pago…");
                        var r = await Task.Run(() => _s.Pagar(origen, com.ContenidoQr, imp, clave));
                        Mensaje(estado, r.Exito, r.Mensaje);
                        if (r.Exito)
                            comprobante.Text = string.Join(Environment.NewLine, "COMPROBANTE DE PAGO QR", "", "Referencia : " + r.Referencia, "Comercio   : " + com.Nombre,
                                "Cuenta     : " + origen, "Importe    : " + MashupApis.Formatear(imp, "USD"), "Saldo nuevo: " + MashupApis.Formatear(r.Saldo, "USD"));
                        break;
                    }
                    catch (Exception)
                    {
                        // La misma clave en el reintento: el servidor no cobra dos veces
                        if (MessageBox.Show(this, "Sin respuesta del servidor. ¿Reintentar el mismo pago?\nNo se cobrará dos veces.", "Reintentar", MessageBoxButtons.YesNo) != DialogResult.Yes)
                        {
                            Mensaje(estado, false, "Pago no confirmado: revise el historial antes de volver a pagar.");
                            break;
                        }
                    }
                }
                pagar.Enabled = true;
            };
            p.Controls.Add(comprobante);
            p.Controls.Add(Fila(Etiqueta("Cuenta de origen:"), cuenta, Etiqueta("Importe USD (ej. 10,50):"), importe, pagar));
            p.Controls.Add(Fila(nombre));
            p.Controls.Add(Fila(Etiqueta("Contenido del QR:"), qr, abrir, consultar));
            p.Controls.Add(estado);
            return p;
        }

        // ── Historial y reverso ──────────────────────────────────────────────────
        TabPage Historial()
        {
            var p = Pagina("Historial");
            var cuenta = Caja(100);
            var buscar = Boton("Buscar");
            var reversar = Boton("Reversar el seleccionado");
            var tabla = Tabla("Referencia", "Fecha", "Cuenta origen", "Comercio", "Importe", "Estado");
            var estado = Estado();
            Func<Task> cargar = () => Fondo_(estado, () => _s.Historial(cuenta.Text.Trim()), lista =>
            {
                tabla.Rows.Clear();
                foreach (var x in lista) tabla.Rows.Add(x.Referencia, x.Fecha.Replace('T', ' ').Split('.')[0], x.CuentaOrigen, x.Comercio, x.Importe.ToString("N2"), x.Estado);
                if (lista.Count == 0) Mensaje(estado, false, "No hay pagos QR de esa cuenta.");
            });
            buscar.Click += async (o, e) => await cargar();
            reversar.Click += async (o, e) =>
            {
                if (tabla.CurrentRow == null) { Mensaje(estado, false, "Seleccione un pago."); return; }
                var refe = (string)tabla.CurrentRow.Cells[0].Value;
                string usuario, clave;
                if (!PedirEmpleado(refe, out usuario, out clave)) return;
                Resultado r = null;
                await Fondo_(estado, () => _s.Reversar(refe, usuario, clave), x => r = x);
                if (r == null) return;
                if (r.Exito) await cargar();
                Mensaje(estado, r.Exito, r.Mensaje);
            };
            p.Controls.Add(tabla);
            p.Controls.Add(Fila(Etiqueta("Cuenta (cliente o comercio):"), cuenta, buscar, reversar));
            p.Controls.Add(estado);
            return p;
        }

        bool PedirEmpleado(string referencia, out string usuario, out string clave)
        {
            using (var d = new Form { Text = "Autorizar reverso", ClientSize = new Size(340, 170), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, BackColor = Panel_ })
            {
                var u = Caja(180); u.Text = _usuario;
                var k = Caja(180); k.UseSystemPasswordChar = true;
                var ok = Boton("Reversar"); ok.DialogResult = DialogResult.OK;
                var no = Boton("Cancelar"); no.DialogResult = DialogResult.Cancel;
                var f = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8) };
                f.Controls.AddRange(new Control[] { Etiqueta("Reversar " + referencia), Etiqueta("Empleado:"), u, Etiqueta("Clave:"), k, ok, no });
                f.SetFlowBreak(f.Controls[0], true); f.SetFlowBreak(u, true); f.SetFlowBreak(k, true);
                d.Controls.Add(f);
                d.AcceptButton = ok; d.CancelButton = no;
                var res = d.ShowDialog(this) == DialogResult.OK;
                usuario = u.Text.Trim(); clave = k.Text;
                return res;
            }
        }

        // ── Comercios ────────────────────────────────────────────────────────────
        TabPage Comercios()
        {
            var p = Pagina("Comercios");
            var tabla = Tabla("Comercio", "RUC", "Cuenta", "Contenido del QR");
            var imagen = new PictureBox { Dock = DockStyle.Right, Width = 260, SizeMode = PictureBoxSizeMode.CenterImage };
            var actualizar = Boton("Actualizar");
            var guardar = Boton("Guardar QR como PNG…");
            var nombre = Caja(160); var ruc = Caja(120); var cuenta = Caja(90);
            var registrar = Boton("Registrar comercio");
            var estado = Estado();
            Func<Task> cargar = () => Fondo_(estado, () => _s.Comercios(), lista =>
            {
                tabla.Rows.Clear();
                foreach (var c in lista) tabla.Rows.Add(c.Nombre, c.Ruc, c.Cuenta, c.ContenidoQr);
            });
            tabla.SelectionChanged += (o, e) =>
            {
                if (tabla.CurrentRow == null || tabla.CurrentRow.Cells[3].Value == null) return;
                imagen.Image?.Dispose();
                imagen.Image = ImagenQr((string)tabla.CurrentRow.Cells[3].Value, 240);
            };
            actualizar.Click += async (o, e) => await cargar();
            guardar.Click += (o, e) =>
            {
                if (tabla.CurrentRow == null) { Mensaje(estado, false, "Seleccione un comercio."); return; }
                using (var d = new SaveFileDialog { Filter = "PNG|*.png", FileName = "qr-" + tabla.CurrentRow.Cells[2].Value + ".png" })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    try
                    {
                        using (var img = ImagenQr((string)tabla.CurrentRow.Cells[3].Value, 400)) img.Save(d.FileName);
                        Mensaje(estado, true, "QR guardado en " + d.FileName);
                    }
                    catch (Exception x) { Mensaje(estado, false, "No se pudo guardar: " + x.Message); }
                }
            };
            registrar.Click += async (o, e) =>
            {
                Comercio r = null;
                await Fondo_(estado, () => _s.RegistrarComercio(nombre.Text, ruc.Text, cuenta.Text.Trim()), x => r = x);
                if (r == null) return;
                if (r.Exito) await cargar();
                Mensaje(estado, r.Exito, r.Exito ? "Comercio registrado." : r.Mensaje);
            };
            p.Controls.Add(tabla);
            p.Controls.Add(imagen);
            p.Controls.Add(Fila(Etiqueta("Nuevo: nombre"), nombre, Etiqueta("RUC"), ruc, Etiqueta("Cuenta"), cuenta, registrar));
            p.Controls.Add(Fila(actualizar, guardar));
            p.Controls.Add(estado);
            Load += async (o, e) => await cargar();
            return p;
        }

        // ── Agencias y mapa ──────────────────────────────────────────────────────
        TabPage Agencias()
        {
            var p = Pagina("Agencias");
            var lat = Caja(90); lat.Text = "-0,2105";
            var lon = Caja(90); lon.Text = "-78,4910";
            var mostrar = Boton("Mostrar mapa y rutas");
            var web = new WebView2 { Dock = DockStyle.Fill };
            var estado = Estado();
            mostrar.Click += async (o, e) =>
            {
                double la, lo;
                if (!double.TryParse(lat.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out la)
                    || !double.TryParse(lon.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out lo))
                { Mensaje(estado, false, "Coordenadas inválidas."); return; }
                List<Agencia> lista = null;
                await Fondo_(estado, () => _s.Agencias(), x => lista = x);
                if (lista == null) return;
                try
                {
                    if (web.CoreWebView2 == null)
                    {
                        var datos = Path.Combine(Path.GetTempPath(), "eurekabank-webview2");
                        await web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, datos));
                    }
                    var carpeta = Path.Combine(Path.GetTempPath(), "eurekabank-mapa-" + System.Diagnostics.Process.GetCurrentProcess().Id);
                    Directory.CreateDirectory(carpeta);
                    // OpenStreetMap bloquea las teselas sin Referer: la pagina se sirve desde un nombre virtual, no como texto suelto
                    web.CoreWebView2.SetVirtualHostNameToFolderMapping("eurekabank.example", carpeta, CoreWebView2HostResourceAccessKind.Allow);
                    var html = File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Mashup", "mapa.html"));
                    var script = string.Format(CultureInfo.InvariantCulture, "<script>window.NODO='{0}';window.AGENCIAS={1};window.ORIGEN=[{2},{3}];</script>\n", _s.Nodo, Mashups.Json(lista), la, lo);
                    File.WriteAllText(Path.Combine(carpeta, "mapa.html"), html.Replace("<script src=\"https://unpkg.com/leaflet", script + "<script src=\"https://unpkg.com/leaflet"));
                    web.CoreWebView2.Navigate("https://eurekabank.example/mapa.html?v=" + DateTime.Now.Ticks);
                    Mensaje(estado, true, "Pulse una agencia para ver la ruta.");
                }
                catch (Exception x) { Mensaje(estado, false, "No se pudo mostrar el mapa (¿falta WebView2 Runtime?): " + x.Message); }
            };
            p.Controls.Add(web);
            p.Controls.Add(Fila(Etiqueta("Mi ubicación  lat:"), lat, Etiqueta("lon:"), lon, mostrar));
            p.Controls.Add(estado);
            return p;
        }
    }
}
