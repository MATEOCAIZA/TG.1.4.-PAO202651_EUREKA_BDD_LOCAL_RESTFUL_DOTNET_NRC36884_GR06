using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace EurekaBank.Mashup
{
    /// <summary>
    /// Opciones mashup de las consolas .NET: conversión (Frankfurter), pago QR, historial con reverso y agencias
    /// con la ruta de OSRM. Copia única en _MASHUP_COMUN/console-dotnet.
    /// </summary>
    public sealed class ConsolaMashup
    {
        readonly IServicioMashup _s;
        readonly string _usuario;

        public ConsolaMashup(IServicioMashup servicio, string usuario) { _s = servicio; _usuario = usuario; }

        static void Color(ConsoleColor c, string t)
        {
            Console.ForegroundColor = c;
            Console.WriteLine(t);
            Console.ResetColor();
        }
        static void Ok(string m) => Color(ConsoleColor.Cyan, "  ■ " + m);
        static void Error(string m) => Color(ConsoleColor.Red, "  ■ " + m);
        static void Aviso(string m) => Color(ConsoleColor.Yellow, "  ■ " + m);
        static void Linea(string t) => Console.WriteLine("  " + t);

        void Titulo(string t)
        {
            Console.WriteLine();
            Color(ConsoleColor.Cyan, $"  ▌ {t.ToUpper()}   [{_s.Nodo}]");
            Color(ConsoleColor.DarkMagenta, "  ──────────────────────────────────────────────────");
        }

        static string Pedir(string p)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.Write("  » ");
            Console.ResetColor();
            Console.Write(p + ": ");
            return (Console.ReadLine() ?? "").Trim();
        }

        static string PedirClave()
        {
            if (Console.IsInputRedirected) return Pedir("Clave");
            Console.Write("  » Clave: ");
            var b = new StringBuilder();
            ConsoleKeyInfo k;
            while ((k = Console.ReadKey(true)).Key != ConsoleKey.Enter)
            {
                if (k.Key == ConsoleKey.Backspace) { if (b.Length > 0) b.Length--; }
                else if (!char.IsControl(k.KeyChar)) b.Append(k.KeyChar);
            }
            Console.WriteLine();
            return b.ToString();
        }

        /// <summary>Opciones que el menú principal agrega a las suyas.</summary>
        public void ImprimirOpciones(int primera)
        {
            var textos = new[] { "Conversión de monedas (Frankfurter)", "Pagar con código QR", "Historial y reverso de pagos QR", "Agencias cercanas y ruta (OSRM)" };
            for (int i = 0; i < textos.Length; i++) Linea($"[{primera + i}] {textos[i]}");
            Color(ConsoleColor.Yellow, "  Servidor: " + _s.Nodo);
        }

        /// <summary>Ejecuta la opción n (0 = conversión ... 3 = agencias). No deja escapar excepciones al menú.</summary>
        public void Ejecutar(int n)
        {
            try
            {
                if (n == 0) Convertir();
                else if (n == 1) Pagar();
                else if (n == 2) Historial();
                else if (n == 3) Agencias();
            }
            catch (Exception e) { Error("No se pudo completar: " + e.Message); }
        }

        void Convertir()
        {
            Titulo("Conversión de monedas");
            Linea("[1] Convertir un monto   [2] Convertir el saldo de una cuenta");
            var op = Pedir("Opción");
            if (op == "1") ConvertirMonto();
            else if (op == "2") ConvertirSaldo();
            else Error("Opción inválida.");
        }

        void ConvertirMonto()
        {
            Linea(string.Join(", ", MashupApis.Divisas));
            var monto = Pedir("Monto (ej. 10,50)");
            var origen = Pedir("De (ej. USD)");
            var destino = Pedir("A (ej. EUR)");
            Ok(MashupApis.Convertir(monto, origen, destino).Replace("\n", "\n    "));
        }

        void ConvertirSaldo()
        {
            var cuenta = Pedir("Número de cuenta (ej. 00100001)");
            decimal saldo = _s.Saldo(cuenta);
            Ok("Saldo: " + MashupApis.Formatear(saldo, "USD"));
            bool respaldo = false;
            foreach (var d in MashupApis.Monedas)
            {
                try
                {
                    var t = MashupApis.ObtenerTasa("USD", d);
                    respaldo |= t.DeRespaldo;
                    Linea($"{d}  {saldo * (decimal)t.Valor,18:N2}   (1 USD = {t.Valor.ToString("0.00000", CultureInfo.InvariantCulture)} {d})");
                }
                catch (IOException) { Error(d + ": Frankfurter no respondió; intente más tarde."); }
            }
            if (respaldo) Aviso("Algunas tasas son las últimas conocidas: Frankfurter no respondió.");
            Linea("Tasas de referencia de Frankfurter (BCE); no son una cotización de compra o venta.");
        }

        void Pagar()
        {
            Titulo("Pagar con QR");
            Comercio comercio;
            while (true)
            {
                var contenido = Pedir("Contenido del QR (Enter para ver los comercios, 0 para volver)");
                if (contenido == "0") return;
                if (contenido.Length == 0)
                {
                    foreach (var c in _s.Comercios()) Linea($"{c.Nombre}  →  {c.ContenidoQr}");
                    continue;
                }
                comercio = _s.ConsultarQR(contenido);
                if (comercio.Exito) break;
                Error(comercio.Mensaje);
            }
            Ok($"Comercio: {comercio.Nombre}  (RUC {comercio.Ruc}, cuenta {comercio.Cuenta})");
            var cuenta = Pedir("Cuenta de origen");
            decimal importe;
            while (true)
            {
                var texto = Pedir("Importe en USD (ej. 10,50; 0 para volver)");
                if (texto == "0") return;
                try { importe = MashupApis.LeerImporte(texto); break; }
                catch (ArgumentException e) { Error(e.Message); }
            }
            if (!Pedir($"¿Pagar {MashupApis.Formatear(importe, "USD")} a {comercio.Nombre} desde {cuenta}? (S/N)").Equals("S", StringComparison.OrdinalIgnoreCase))
            {
                Aviso("Pago cancelado.");
                return;
            }
            var clave = MashupApis.NuevaClave();
            while (true)
            {
                try
                {
                    var r = _s.Pagar(cuenta, comercio.ContenidoQr, importe, clave);
                    if (!r.Exito) { Error(r.Mensaje); return; }
                    Titulo("Comprobante");
                    Linea("Referencia : " + r.Referencia);
                    Linea("Comercio   : " + comercio.Nombre);
                    Linea("Importe    : " + MashupApis.Formatear(importe, "USD"));
                    Linea("Saldo nuevo: " + MashupApis.Formatear(r.Saldo, "USD"));
                    Ok(r.Mensaje);
                    return;
                }
                catch (Exception e)
                {
                    // Reintentar con la misma clave nunca cobra dos veces
                    Error("Sin respuesta del servidor: " + e.Message);
                    if (!Pedir("¿Reintentar el mismo pago? No se cobrará dos veces (S/N)").Equals("S", StringComparison.OrdinalIgnoreCase)) return;
                }
            }
        }

        void Historial()
        {
            Titulo("Historial de pagos QR");
            var cuenta = Pedir("Cuenta (del cliente o del comercio)");
            var pagos = _s.Historial(cuenta);
            if (pagos.Count == 0) { Aviso("No hay pagos QR de esa cuenta."); return; }
            foreach (var p in pagos)
                Linea($"{p.Referencia,-22} {p.Fecha.Replace('T', ' ').Split('.')[0],-19} {p.CuentaOrigen,-9} {p.Comercio,-24} {p.Importe,10:N2}  {p.Estado}");
            var refe = Pedir("Referencia a reversar (Enter para volver)");
            if (refe.Length == 0) return;
            var empleado = Pedir($"Usuario del empleado que autoriza [{_usuario}]");
            if (empleado.Length == 0) empleado = _usuario;
            var r = _s.Reversar(refe, empleado, PedirClave());
            if (r.Exito) Ok(r.Mensaje); else Error(r.Mensaje);
        }

        void Agencias()
        {
            Titulo("Agencias cercanas");
            var lista = _s.Agencias();
            if (lista.Count == 0) { Aviso("No hay agencias activas."); return; }
            double lat, lon;
            var t = Pedir("Su latitud (ej. -0,2105; Enter para partir desde una agencia)");
            if (t.Length == 0)
            {
                for (int i = 0; i < lista.Count; i++) Linea($"[{i + 1}] {lista[i].Nombre}");
                var a = Elegir(lista, "Agencia de partida");
                if (a == null) return;
                lat = a.Latitud; lon = a.Longitud;
            }
            else if (!Coordenada(t, out lat) || !Coordenada(Pedir("Su longitud (ej. -78,4910)"), out lon)) { Error("Coordenada inválida."); return; }

            var orden = lista.OrderBy(a => MashupApis.HaversineKm(lat, lon, a.Latitud, a.Longitud)).ToList();
            for (int i = 0; i < orden.Count; i++)
                Linea($"[{i + 1}] {orden[i].Nombre,-30} {MashupApis.HaversineKm(lat, lon, orden[i].Latitud, orden[i].Longitud),6:0.0} km  {orden[i].Direccion} · {orden[i].Horario}");
            var destino = Elegir(orden, "Agencia para ver la ruta (Enter para volver)");
            if (destino == null) return;
            var rutas = MashupApis.ObtenerRutas(lat, lon, destino.Latitud, destino.Longitud);
            Titulo("Rutas a " + destino.Nombre);
            if (!rutas[0].Value.Exacta) { Aviso($"El servicio de rutas no respondió. Distancia en línea recta: {rutas[0].Value.DistanciaKm:0.0} km"); return; }
            for (int i = 0; i < rutas.Count; i++)
                Linea($"[{i + 1}] {rutas[i].Key,-11} {rutas[i].Value.DistanciaKm,6:0.0} km · {rutas[i].Value.Minutos:0} min en auto");
            if (rutas.Count < 3) Aviso("No se pudieron calcular los otros tipos de ruta.");
            while (true)
            {
                var elegida = Pedir("Ruta para ver las indicaciones (Enter para volver)");
                if (elegida.Length == 0) return;
                int n;
                if (!int.TryParse(elegida, out n) || n < 1 || n > rutas.Count) { Error("Número fuera de la lista."); continue; }
                var r = rutas[n - 1].Value;
                Ok($"{rutas[n - 1].Key}: {r.DistanciaKm:0.0} km · {r.Minutos:0} min");
                for (int i = 0; i < r.Pasos.Count; i++) Linea($"{i + 1}. {r.Pasos[i]}");
            }
        }

        static bool Coordenada(string t, out double v) => double.TryParse(t.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);

        static Agencia Elegir(List<Agencia> lista, string p)
        {
            var t = Pedir(p);
            int n;
            if (int.TryParse(t, out n) && n >= 1 && n <= lista.Count) return lista[n - 1];
            if (t.Length > 0) Error("Número fuera de la lista.");
            return null;
        }
    }
}
