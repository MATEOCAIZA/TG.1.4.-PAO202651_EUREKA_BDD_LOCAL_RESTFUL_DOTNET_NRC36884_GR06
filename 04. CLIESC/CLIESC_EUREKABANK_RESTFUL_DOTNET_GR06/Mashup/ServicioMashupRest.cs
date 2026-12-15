using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace EurekaBank.Mashup
{
    /// <summary>IServicioMashup sobre la API REST .NET (api/mashup). Usa el lector JSON de MashupApis, sin NuGet.</summary>
    public sealed class ServicioMashupRest : IServicioMashup
    {
        readonly string _base;
        readonly int _empleadoId;

        /// <param name="urlBase">http://host:8085</param>
        public ServicioMashupRest(string urlBase, int empleadoId) { _base = urlBase.TrimEnd('/') + "/api/"; _empleadoId = empleadoId; }

        public string Nodo { get { return "REST · .NET"; } }

        object Pedir(string metodo, string ruta, Dictionary<string, object> cuerpo)
        {
#pragma warning disable SYSLIB0014
            var pedido = (HttpWebRequest)WebRequest.Create(_base + ruta);
#pragma warning restore SYSLIB0014
            pedido.Method = metodo;
            pedido.Accept = "application/json";
            pedido.Timeout = 15000;
            if (cuerpo != null)
            {
                pedido.ContentType = "application/json; charset=utf-8";
                var datos = Encoding.UTF8.GetBytes(Json(cuerpo));
                using (var s = pedido.GetRequestStream()) s.Write(datos, 0, datos.Length);
            }
            HttpWebResponse resp;
            try { resp = (HttpWebResponse)pedido.GetResponse(); }
            catch (WebException e) when (e.Response is HttpWebResponse && (int)((HttpWebResponse)e.Response).StatusCode < 500)
            { resp = (HttpWebResponse)e.Response; }   // 400 y 404 traen {"exito":false,"mensaje":...}
            using (resp)
            using (var lector = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return MashupApis.Json(lector.ReadToEnd());
        }

        static string Json(Dictionary<string, object> o)
        {
            return "{" + string.Join(",", o.Select(p => Cadena(p.Key) + ":" + (p.Value is decimal || p.Value is int
                ? Convert.ToString(p.Value, CultureInfo.InvariantCulture) : Cadena(Convert.ToString(p.Value))))) + "}";
        }
        static string Cadena(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 0x20) b.AppendFormat("\\u{0:x4}", (int)c);
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }

        static object O(object o, string n) { object v; return ((Dictionary<string, object>)o).TryGetValue(n, out v) ? v : null; }
        static string S(object o, string n) { var v = O(o, n); return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture); }
        static decimal D(object o, string n) { var v = O(o, n); return v is double ? Math.Round((decimal)(double)v, 7) : 0; }
        static bool B(object o, string n) { return O(o, n) is bool && (bool)O(o, n); }
        static string U(string s) { return Uri.EscapeDataString(s ?? ""); }

        static Comercio AComercio(object o)
        {
            return new Comercio { Exito = B(o, "exito"), Mensaje = S(o, "mensaje"), Nombre = S(o, "nombre"), Ruc = S(o, "ruc"), Cuenta = S(o, "cuentaReceptora"), ContenidoQr = S(o, "contenidoQr") };
        }
        static Resultado AResultado(object o)
        {
            return new Resultado { Exito = B(o, "exito"), Mensaje = S(o, "mensaje"), Referencia = S(o, "referencia"), Saldo = D(o, "saldo") };
        }

        public List<Agencia> Agencias()
        {
            return ((List<object>)Pedir("GET", "mashup/agencias", null)).Select(o => new Agencia
            {
                Codigo = S(o, "codigo"), Nombre = S(o, "nombre"), Direccion = S(o, "direccion"), Ciudad = S(o, "ciudad"), Telefono = S(o, "telefono"),
                Horario = S(o, "horario"), Servicios = S(o, "servicios"), Latitud = (double)D(o, "latitud"), Longitud = (double)D(o, "longitud")
            }).ToList();
        }

        public Comercio ConsultarQR(string contenido) { return AComercio(Pedir("GET", "mashup/qr?contenido=" + U(contenido), null)); }

        public Resultado Pagar(string cuenta, string contenido, decimal importe, string clave)
        {
            return AResultado(Pedir("POST", "mashup/pagos", new Dictionary<string, object>
            { { "numeroCuenta", cuenta }, { "contenido", contenido }, { "importe", importe }, { "claveIdempotencia", clave }, { "empleadoId", _empleadoId } }));
        }

        public List<Pago> Historial(string cuenta)
        {
            return ((List<object>)Pedir("GET", "mashup/pagos/" + U(cuenta), null)).Select(o => new Pago
            {
                Referencia = S(o, "referencia"), Fecha = S(o, "fecha"), CuentaOrigen = S(o, "cuentaOrigen"), Comercio = S(o, "comercio"), Estado = S(o, "estado"), Importe = D(o, "importe")
            }).ToList();
        }

        public Resultado Reversar(string referencia, string usuario, string clave)
        {
            return AResultado(Pedir("POST", "mashup/pagos/" + U(referencia) + "/reverso", new Dictionary<string, object> { { "username", usuario }, { "password", clave } }));
        }

        public List<Comercio> Comercios() { return ((List<object>)Pedir("GET", "mashup/comercios", null)).Select(AComercio).ToList(); }

        public Comercio RegistrarComercio(string nombre, string ruc, string cuenta)
        {
            return AComercio(Pedir("POST", "mashup/comercios", new Dictionary<string, object> { { "nombre", nombre }, { "ruc", ruc }, { "numeroCuenta", cuenta } }));
        }

        public decimal Saldo(string cuenta)
        {
            var c = ((List<object>)Pedir("GET", "cuentas/estado", null)).FirstOrDefault(o => S(o, "numeroCuenta") == cuenta);
            if (c == null) throw new InvalidOperationException("La cuenta no existe.");
            return D(c, "saldo");
        }
    }
}
