using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Web.Mvc;
using EurekaBank.Mashup;
using Newtonsoft.Json.Linq;

namespace EurekaBank.Mashup.Web
{
    /// <summary>Datos que muestra la vista Servicios/Index.</summary>
    public class ServiciosModelo
    {
        public string P, Nodo = "", Ok, Error, Saldo, Cuenta, Clave, AgenciasJson, Usuario, Importe, Monto, De = "USD", A = "EUR";
        public string[] Convertido;
        public List<string[]> Filas, Comprobante;
        public Comercio Comercio;
        public List<Pago> Pagos;
        public List<Comercio> Comercios;
    }
}

// El espacio de nombres termina en .Controllers solo por convención; MVC encuentra el controlador por su nombre.
namespace EurekaBank.Mashup.Web.Controllers
{
    /// <summary>
    /// Pantallas mashup de las webs .NET: conversión, pago QR, historial y reverso, comercios y agencias.
    /// Copia única en _MASHUP_COMUN/web-dotnet.
    /// </summary>
    public class ServiciosController : Controller
    {
        public ActionResult Index(string p = "conversion", string cuenta = null)
        {
            return Atender(p, cuenta, null, null);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Index(FormCollection form, string p, string cuenta = null)
        {
            return Atender(p, cuenta, form["accion"], form);
        }

        ActionResult Atender(string p, string cuenta, string accion, FormCollection f)
        {
            var json = Session["Empleado"] as string;
            if (json == null) return RedirectToAction("Login", "Auth");
            var empleado = JObject.Parse(json);
            if (p != "conversion" && p != "pagar" && p != "historial" && p != "comercios" && p != "agencias") p = "conversion";
            var m = new ServiciosModelo { P = p, Cuenta = (cuenta ?? (f == null ? null : f["cuenta"]) ?? "").Trim(), Usuario = (string)empleado["Username"] };
            try
            {
                var s = ServicioWeb.Crear((int)empleado["EmpleadoID"]);
                m.Nodo = s.Nodo;
                if (p == "conversion") Conversion(m, s, Request.QueryString);
                else if (p == "pagar") Pagar(m, s, accion, f);
                else if (p == "historial")
                {
                    if (accion == "reversar")
                    {
                        var r = s.Reversar(f["referencia"], f["usuarioEmpleado"], f["claveEmpleado"]);
                        if (r.Exito) m.Ok = r.Mensaje; else m.Error = r.Mensaje;
                    }
                    if (m.Cuenta.Length > 0) m.Pagos = s.Historial(m.Cuenta);
                }
                else if (p == "comercios")
                {
                    if (accion == "registrar")
                    {
                        var c = s.RegistrarComercio(f["nombre"], f["ruc"], f["cuentaReceptora"]);
                        if (c.Exito) m.Ok = "Comercio registrado."; else m.Error = c.Mensaje;
                    }
                    m.Comercios = s.Comercios();
                }
                else m.AgenciasJson = Mashups.Json(s.Agencias());
            }
            catch (Exception e)
            {
                System.Diagnostics.Trace.TraceError("mashup " + p + ": " + e);
                m.Error = "No se pudo completar: " + e.Message;
            }
            return View("Index", m);
        }

        static void Conversion(ServiciosModelo m, IServicioMashup s, System.Collections.Specialized.NameValueCollection q)
        {
            if (!string.IsNullOrWhiteSpace(q["monto"]))
            {
                m.Monto = q["monto"]; m.De = q["de"]; m.A = q["a"];
                m.Convertido = MashupApis.Convertir(m.Monto, m.De, m.A).Split('\n');
                return;
            }
            if (m.Cuenta.Length == 0) return;
            decimal saldo = s.Saldo(m.Cuenta);
            m.Saldo = MashupApis.Formatear(saldo, "USD");
            m.Filas = new List<string[]>();
            foreach (var d in MashupApis.Monedas)
            {
                try
                {
                    var t = MashupApis.ObtenerTasa("USD", d);
                    if (t.DeRespaldo) m.Error = "Algunas tasas son las últimas conocidas: Frankfurter no respondió.";
                    m.Filas.Add(new[] { d, (saldo * (decimal)t.Valor).ToString("N2"), "1 USD = " + t.Valor.ToString("0.00000", CultureInfo.InvariantCulture) + " " + d });
                }
                catch (IOException) { m.Filas.Add(new[] { d, "—", "Frankfurter no respondió" }); }
            }
        }

        static void Pagar(ServiciosModelo m, IServicioMashup s, string accion, FormCollection f)
        {
            if (accion == null) return;
            var comercio = s.ConsultarQR(f["contenido"]);
            if (!comercio.Exito) { m.Error = comercio.Mensaje; return; }
            m.Comercio = comercio;
            m.Clave = MashupApis.NuevaClave();
            if (accion != "pagar") return;
            m.Clave = f["clave"];          // un reintento usa la misma clave: no cobra dos veces
            m.Importe = f["importe"];
            decimal importe;
            try { importe = MashupApis.LeerImporte(f["importe"]); }
            catch (ArgumentException e) { m.Error = e.Message; return; }
            var r = s.Pagar(m.Cuenta, comercio.ContenidoQr, importe, m.Clave);
            if (!r.Exito) { m.Error = r.Mensaje; m.Clave = MashupApis.NuevaClave(); return; }
            m.Ok = r.Mensaje;
            m.Comprobante = new List<string[]>
            {
                new[] { "Referencia", r.Referencia }, new[] { "Comercio", comercio.Nombre }, new[] { "Cuenta de origen", m.Cuenta },
                new[] { "Importe", MashupApis.Formatear(importe, "USD") }, new[] { "Saldo nuevo", MashupApis.Formatear(r.Saldo, "USD") }
            };
        }
    }
}
