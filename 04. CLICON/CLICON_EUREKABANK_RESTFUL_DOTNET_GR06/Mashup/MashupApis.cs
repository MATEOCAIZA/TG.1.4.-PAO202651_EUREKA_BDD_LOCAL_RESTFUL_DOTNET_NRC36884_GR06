using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace EurekaBank.Mashup
{
    /// <summary>
    /// APIs externas del mashup para los clientes .NET (consola, WinForms, MVC y MAUI): tasas de Frankfurter, rutas de
    /// OSRM, distancia y lectura de importes. Sin paquetes NuGet y en C# 7.3, para compilar en .NET Framework 4.8 y en .NET 10.
    /// Copia única en _MASHUP_COMUN/dotnet; cada cliente lleva una copia. En MAUI y WinForms llamar con Task.Run.
    /// </summary>
    public static class MashupApis
    {
        public static readonly string[] Monedas = { "EUR", "PEN", "COP", "MXN", "GBP", "JPY" };
        /// <summary>Para convertir un monto: las tres primeras letras son el código.</summary>
        public static readonly string[] Divisas = { "USD · Dólar", "EUR · Euro", "PEN · Sol peruano", "COP · Peso colombiano",
            "MXN · Peso mexicano", "GBP · Libra esterlina", "JPY · Yen" };
        const string Frankfurter = "https://api.frankfurter.dev/v2/rate/";
        const string Osrm = "https://router.project-osrm.org/route/v1/driving/";
        const string Valhalla = "https://valhalla1.openstreetmap.de/route?json=";
        static readonly TimeSpan Vigencia = TimeSpan.FromMinutes(10);
        static readonly Dictionary<string, Tasa> Cache = new Dictionary<string, Tasa>();
        static readonly object Candado = new object();

        /// <summary>Tasa de cambio. DeRespaldo indica que Frankfurter falló y se usa la última conocida.</summary>
        public sealed class Tasa
        {
            public string Origen, Destino, Fecha;
            public double Valor;
            public bool DeRespaldo;
            internal DateTime Obtenida;
        }

        /// <summary>Ruta en auto. Exacta es false si OSRM no respondió y la distancia es en línea recta.</summary>
        public sealed class Ruta
        {
            public double DistanciaKm, Minutos;
            public List<string> Pasos = new List<string>();
            public bool Exacta;
        }

        /// <summary>Cuánto vale 1 unidad de origen en destino. Caché de 10 minutos; si falla, la última tasa o IOException.</summary>
        public static Tasa ObtenerTasa(string origen, string destino)
        {
            if (origen == destino) return new Tasa { Origen = origen, Destino = destino, Valor = 1, Fecha = "", Obtenida = DateTime.UtcNow };
            string clave = origen + "/" + destino;
            Tasa previa;
            lock (Candado) Cache.TryGetValue(clave, out previa);
            if (previa != null && DateTime.UtcNow - previa.Obtenida < Vigencia) return previa;
            try
            {
                var r = (Dictionary<string, object>)Json(Get(Frankfurter + origen + "/" + destino));
                var t = new Tasa { Origen = origen, Destino = destino, Valor = (double)r["rate"], Fecha = Convert.ToString(r["date"]), Obtenida = DateTime.UtcNow };
                lock (Candado) Cache[clave] = t;
                return t;
            }
            catch (Exception e) when (e is IOException || e is WebException || e is InvalidCastException || e is KeyNotFoundException || e is FormatException)
            {
                if (previa != null)
                    return new Tasa { Origen = origen, Destino = destino, Valor = previa.Valor, Fecha = previa.Fecha, DeRespaldo = true, Obtenida = previa.Obtenida };
                throw new IOException("No se pudo obtener la tasa " + clave + " de Frankfurter", e);
            }
        }

        /// <summary>Código de una moneda escrita por el usuario o elegida de Divisas ("eur", "EUR · Euro").</summary>
        static string Divisa(string texto)
        {
            string t = (texto ?? "").Trim();
            foreach (var d in Divisas)
                if (string.Equals(t, d.Substring(0, 3), StringComparison.OrdinalIgnoreCase) || string.Equals(t, d, StringComparison.OrdinalIgnoreCase)) return d.Substring(0, 3);
            throw new ArgumentException("Moneda no disponible. Use USD, EUR, PEN, COP, MXN, GBP o JPY.");
        }

        /// <summary>Convierte un monto sin cuenta: "50,00 USD = 46,51 EUR" y, en la segunda línea, la tasa con su fecha.</summary>
        public static string Convertir(string monto, string origen, string destino)
        {
            decimal m = LeerImporte(monto);
            string o = Divisa(origen), d = Divisa(destino);
            var t = ObtenerTasa(o, d);
            return Formatear(m, o) + " = " + Formatear(m * (decimal)t.Valor, d)
                + "\n1 " + o + " = " + t.Valor.ToString(t.Valor < 0.01 ? "0.00000000" : "0.00000", CultureInfo.InvariantCulture) + " " + d
                + (t.Fecha.Length == 0 ? "" : "  (" + t.Fecha + ")") + (t.DeRespaldo ? "  última tasa conocida" : "");
        }

        static bool EsFalloDeRed(Exception e)
        {
            return e is IOException || e is WebException || e is InvalidCastException || e is KeyNotFoundException || e is ArgumentException || e is NullReferenceException;
        }

        /// <summary>
        /// Rutas en auto por tipo, en este orden: "Más rápida", "Normal" y "Más corta". Valhalla calcula la normal (la
        /// recomendada), sus alternativas y la más corta; la más rápida es la de menor tiempo de todas. Si no responde queda
        /// OSRM, que solo da la más rápida. No se devuelve un tipo que no se pudo calcular.
        /// </summary>
        public static List<KeyValuePair<string, Ruta>> ObtenerRutas(double lat1, double lon1, double lat2, double lon2)
        {
            var res = new List<KeyValuePair<string, Ruta>>();
            List<Ruta> todas;
            try { todas = PedirValhalla(lat1, lon1, lat2, lon2, false); }
            catch (Exception e) when (EsFalloDeRed(e))
            {
                res.Add(new KeyValuePair<string, Ruta>("Más rápida", ObtenerRuta(lat1, lon1, lat2, lon2)));
                return res;
            }
            Ruta normal = todas[0], rapida = normal, corta = normal;
            bool hayCorta = true;
            try { todas.AddRange(PedirValhalla(lat1, lon1, lat2, lon2, true)); }
            catch (Exception e) when (EsFalloDeRed(e)) { hayCorta = false; }
            foreach (var x in todas)
            {
                if (x.Minutos < rapida.Minutos) rapida = x;
                if (x.DistanciaKm < corta.DistanciaKm) corta = x;
            }
            res.Add(new KeyValuePair<string, Ruta>("Más rápida", rapida));
            res.Add(new KeyValuePair<string, Ruta>("Normal", normal));
            if (hayCorta) res.Add(new KeyValuePair<string, Ruta>("Más corta", corta));
            return res;
        }

        static List<Ruta> PedirValhalla(double lat1, double lon1, double lat2, double lon2, bool corta)
        {
            // Sin string.Format: en .NET Framework "{1:F6}}}" no se interpreta como número y llave
            Func<double, double, string> punto = (la, lo) => "{\"lat\":" + la.ToString("F6", CultureInfo.InvariantCulture) + ",\"lon\":" + lo.ToString("F6", CultureInfo.InvariantCulture) + "}";
            string pedido = "{\"locations\":[" + punto(lat1, lon1) + "," + punto(lat2, lon2) + "],\"costing\":\"auto\",\"language\":\"es-ES\",\"units\":\"kilometers\","
                + (corta ? "\"costing_options\":{\"auto\":{\"shortest\":true}}" : "\"alternates\":2") + "}";
            var d = (Dictionary<string, object>)Json(Get(Valhalla + Uri.EscapeDataString(pedido)));
            var l = new List<Ruta> { Viaje(d["trip"]) };
            object otras;
            if (d.TryGetValue("alternates", out otras) && otras != null)
                foreach (Dictionary<string, object> a in (List<object>)otras) l.Add(Viaje(a["trip"]));
            return l;
        }

        static Ruta Viaje(object viaje)
        {
            var v = (Dictionary<string, object>)viaje;
            var total = (Dictionary<string, object>)v["summary"];
            var r = new Ruta { DistanciaKm = (double)total["length"], Minutos = (double)total["time"] / 60, Exacta = true };
            foreach (Dictionary<string, object> m in (List<object>)((Dictionary<string, object>)((List<object>)v["legs"])[0])["maneuvers"])
            {
                double km = (double)m["length"];
                string dist = km >= 1 ? " (" + km.ToString("0.0", CultureInfo.InvariantCulture) + " km)" : km > 0 ? " (" + Math.Round(km * 1000) + " m)" : "";
                r.Pasos.Add(Texto(m, "instruction").TrimEnd('.') + dist);
            }
            return r;
        }

        /// <summary>Ruta de OSRM con indicaciones en español; si OSRM falla, distancia en línea recta y sin pasos.</summary>
        public static Ruta ObtenerRuta(double lat1, double lon1, double lat2, double lon2)
        {
            try
            {
                string url = string.Format(CultureInfo.InvariantCulture, "{0}{1:F6},{2:F6};{3:F6},{4:F6}?overview=false&steps=true", Osrm, lon1, lat1, lon2, lat2);
                var r = (Dictionary<string, object>)Json(Get(url));
                if ((string)r["code"] != "Ok") throw new IOException((string)r["code"]);
                var ruta = (Dictionary<string, object>)((List<object>)r["routes"])[0];
                var res = new Ruta { DistanciaKm = (double)ruta["distance"] / 1000, Minutos = (double)ruta["duration"] / 60, Exacta = true };
                foreach (Dictionary<string, object> pierna in (List<object>)ruta["legs"])
                    foreach (Dictionary<string, object> paso in (List<object>)pierna["steps"])
                    {
                        var m = (Dictionary<string, object>)paso["maneuver"];
                        res.Pasos.Add(Paso(Texto(m, "type"), Texto(m, "modifier"), Texto(paso, "name"), (double)paso["distance"]));
                    }
                return res;
            }
            catch (Exception e) when (e is IOException || e is WebException || e is InvalidCastException || e is KeyNotFoundException || e is ArgumentException)
            {
                return new Ruta { DistanciaKm = HaversineKm(lat1, lon1, lat2, lon2), Exacta = false };
            }
        }

        static string Texto(Dictionary<string, object> o, string k) { object v; return o.TryGetValue(k, out v) && v != null ? v.ToString() : ""; }

        /// <summary>Indicación en español a partir de la maniobra de OSRM.</summary>
        public static string Paso(string tipo, string giro, string via, double metros)
        {
            string g;
            switch (giro)
            {
                case "left": g = "a la izquierda"; break;
                case "right": g = "a la derecha"; break;
                case "slight left": g = "ligeramente a la izquierda"; break;
                case "slight right": g = "ligeramente a la derecha"; break;
                case "sharp left": g = "cerrado a la izquierda"; break;
                case "sharp right": g = "cerrado a la derecha"; break;
                case "straight": g = "recto"; break;
                case "uturn": g = "en U"; break;
                default: g = ""; break;
            }
            string por = string.IsNullOrEmpty(via) ? "" : " por " + via, t;
            switch (tipo)
            {
                case "depart": t = "Salga" + por; break;
                case "arrive": return "Llegó a la agencia";
                case "turn": case "end of road": t = "Gire " + g + por; break;
                case "roundabout": case "rotary": t = "En el redondel, tome la salida indicada" + por; break;
                case "fork": t = "En la bifurcación, manténgase " + g + por; break;
                case "merge": t = "Incorpórese" + por; break;
                default: t = "Continúe " + g + por; break;
            }
            string dist = metros >= 1000 ? (metros / 1000).ToString("0.0", CultureInfo.InvariantCulture) + " km" : Math.Round(metros) + " m";
            return Regex.Replace(t, @"\s+", " ").Trim() + " (" + dist + ")";
        }

        public static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
        {
            double r = Math.PI / 180, x = Math.Sin((lat2 - lat1) * r / 2), y = Math.Sin((lon2 - lon1) * r / 2);
            return 12742 * Math.Asin(Math.Sqrt(x * x + Math.Cos(lat1 * r) * Math.Cos(lat2 * r) * y * y));
        }

        /// <summary>
        /// Importe escrito por el usuario: coma o punto decimal (esta PC está en es-ES), mayor que 0 y hasta 2 decimales.
        /// Rechaza separadores de miles ("1.234,5") para no adivinar.
        /// </summary>
        public static decimal LeerImporte(string texto)
        {
            string t = (texto ?? "").Trim().Replace(',', '.');
            if (!Regex.IsMatch(t, @"^\d+(\.\d{1,2})?$"))
                throw new ArgumentException("Importe inválido: use números con hasta 2 decimales (ej. 10,50).");
            decimal v = decimal.Parse(t, CultureInfo.InvariantCulture);
            if (v <= 0) throw new ArgumentException("El importe debe ser mayor que cero.");
            return v;
        }

        /// <summary>Clave para que un reintento del mismo pago no cobre dos veces.</summary>
        public static string NuevaClave() { return Guid.NewGuid().ToString(); }

        /// <summary>Saldo convertido con formato local, por ejemplo "5.480,76 EUR".</summary>
        public static string Formatear(decimal importe, string moneda) { return importe.ToString("N2", CultureInfo.CurrentCulture) + " " + moneda; }

#pragma warning disable SYSLIB0014 // HttpWebRequest: el mismo código compila en .NET Framework 4.8 sin referencias extra
        public static string Get(string url)
        {
            var pedido = (HttpWebRequest)WebRequest.Create(url);
            pedido.UserAgent = "EurekaBank-Mashup/1.0 (proyecto academico)";
            pedido.Accept = "application/json";
            pedido.Timeout = 10000;
            using (var resp = (HttpWebResponse)pedido.GetResponse())
            using (var lector = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return lector.ReadToEnd();
        }
#pragma warning restore SYSLIB0014

        // ── JSON mínimo: objeto → Dictionary, arreglo → List, número → double, true/false, null, texto ──
        public static object Json(string s)
        {
            int i = 0;
            object v = Valor(s, ref i);
            Espacios(s, ref i);
            if (i != s.Length) throw new ArgumentException("JSON inválido en la posición " + i);
            return v;
        }

        static void Espacios(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static object Valor(string s, ref int i)
        {
            Espacios(s, ref i);
            if (i >= s.Length) throw new ArgumentException("JSON incompleto");
            char c = s[i];
            if (c == '{')
            {
                var m = new Dictionary<string, object>();
                i++; Espacios(s, ref i);
                if (s[i] == '}') { i++; return m; }
                while (true)
                {
                    Espacios(s, ref i);
                    string k = Cadena(s, ref i);
                    Espacios(s, ref i);
                    if (s[i++] != ':') throw new ArgumentException("Se esperaba ':'");
                    m[k] = Valor(s, ref i);
                    Espacios(s, ref i);
                    char sep = s[i++];
                    if (sep == '}') return m;
                    if (sep != ',') throw new ArgumentException("Se esperaba ',' o '}'");
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++; Espacios(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Valor(s, ref i));
                    Espacios(s, ref i);
                    char sep = s[i++];
                    if (sep == ']') return l;
                    if (sep != ',') throw new ArgumentException("Se esperaba ',' o ']'");
                }
            }
            if (c == '"') return Cadena(s, ref i);
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int ini = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (ini == i) throw new ArgumentException("Valor JSON inesperado en la posición " + ini);
            return double.Parse(s.Substring(ini, i - ini), CultureInfo.InvariantCulture);
        }

        static string Cadena(string s, ref int i)
        {
            if (s[i++] != '"') throw new ArgumentException("Se esperaba texto");
            var b = new StringBuilder();
            while (true)
            {
                char c = s[i++];
                if (c == '"') return b.ToString();
                if (c != '\\') { b.Append(c); continue; }
                char e = s[i++];
                switch (e)
                {
                    case 'n': b.Append('\n'); break;
                    case 't': b.Append('\t'); break;
                    case 'r': b.Append('\r'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u': b.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                    default: b.Append(e); break;
                }
            }
        }
    }
}
