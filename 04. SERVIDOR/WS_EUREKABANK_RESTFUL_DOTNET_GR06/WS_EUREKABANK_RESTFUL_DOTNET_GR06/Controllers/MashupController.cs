using System;
using System.Net;
using System.Web.Http;
using WS_EUREKABANK_RESTFUL_DOTNET_GR06.Data;
using WS_EUREKABANK_RESTFUL_DOTNET_GR06.Logging;
using WS_EUREKABANK_RESTFUL_DOTNET_GR06.Models;

namespace WS_EUREKABANK_RESTFUL_DOTNET_GR06.Controllers
{
    // Datos del mashup. La conversion de monedas, el mapa y las rutas los resuelve cada cliente con APIs externas.
    [RoutePrefix("api/mashup")]
    public class MashupController : ApiController
    {
        private readonly DatabaseService _db = new DatabaseService();

        private IHttpActionResult Ejecutar(string ruta, Func<IHttpActionResult> accion)
        {
            LogService.Info(ruta);
            try { return accion(); }
            catch (Exception ex)
            {
                LogService.Error($"{ruta} EXCEPCION", ex);
                return Content(HttpStatusCode.InternalServerError, new { exito = false, mensaje = "Error interno del servidor" });
            }
        }

        private IHttpActionResult Resultado(bool exito, object cuerpo, HttpStatusCode siFalla = HttpStatusCode.BadRequest)
            => exito ? Ok(cuerpo) : (IHttpActionResult)Content(siFalla, cuerpo);

        [HttpGet, Route("agencias")]
        public IHttpActionResult Agencias() => Ejecutar("GET api/mashup/agencias", () => Ok(_db.ListarAgencias()));

        [HttpGet, Route("qr")]
        public IHttpActionResult ConsultarQR(string contenido = "") => Ejecutar("GET api/mashup/qr", () =>
        {
            var c = _db.ConsultarQR(contenido);
            return Resultado(c.Exito, c, HttpStatusCode.NotFound);
        });

        [HttpPost, Route("pagos")]
        public IHttpActionResult Pagar([FromBody] PagoQRRequest req) => Ejecutar("POST api/mashup/pagos", () =>
        {
            if (req == null) return Content(HttpStatusCode.BadRequest, new ResultadoPagoDto { Mensaje = "Solicitud inválida" });
            var r = _db.PagarQR(req);
            return Resultado(r.Exito, r);
        });

        [HttpGet, Route("pagos/{numeroCuenta}")]
        public IHttpActionResult Historial(string numeroCuenta) => Ejecutar($"GET api/mashup/pagos/{numeroCuenta}", () => Ok(_db.HistorialPagos(numeroCuenta)));

        [HttpPost, Route("pagos/{referencia}/reverso")]
        public IHttpActionResult Reversar(string referencia, [FromBody] ReversoRequest req) => Ejecutar($"POST api/mashup/pagos/{referencia}/reverso", () =>
        {
            var r = _db.ReversarPago(referencia, req ?? new ReversoRequest());
            return Resultado(r.Exito, r);
        });

        [HttpGet, Route("comercios")]
        public IHttpActionResult Comercios() => Ejecutar("GET api/mashup/comercios", () => Ok(_db.ListarComercios()));

        [HttpPost, Route("comercios")]
        public IHttpActionResult RegistrarComercio([FromBody] ComercioRequest req) => Ejecutar("POST api/mashup/comercios", () =>
        {
            if (req == null) return Content(HttpStatusCode.BadRequest, new ComercioDto { Mensaje = "Solicitud inválida" });
            var c = _db.RegistrarComercio(req);
            return Resultado(c.Exito, c);
        });
    }
}
