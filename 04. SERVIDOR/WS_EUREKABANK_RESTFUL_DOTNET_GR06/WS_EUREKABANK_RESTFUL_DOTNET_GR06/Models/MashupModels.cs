using System;

namespace WS_EUREKABANK_RESTFUL_DOTNET_GR06.Models
{
    // DTO del mashup: mismos nombres de campo que las versiones Java y SOAP .NET
    public class AgenciaDto
    {
        public string Codigo { get; set; }
        public string Nombre { get; set; }
        public string Direccion { get; set; }
        public string Ciudad { get; set; }
        public string Telefono { get; set; }
        public string Horario { get; set; }
        public string Servicios { get; set; }
        public double Latitud { get; set; }
        public double Longitud { get; set; }
    }

    public class ComercioDto
    {
        public bool Exito { get; set; }
        public string Mensaje { get; set; } = "";
        public int Id { get; set; }
        public string Nombre { get; set; }
        public string Ruc { get; set; }
        public string CuentaReceptora { get; set; }
        public string ContenidoQr { get; set; }
    }

    public class ResultadoPagoDto
    {
        public bool Exito { get; set; }
        public string Mensaje { get; set; } = "";
        public string Referencia { get; set; } = "";
        public decimal Saldo { get; set; }
    }

    public class PagoDto
    {
        public string Referencia { get; set; }
        public DateTime Fecha { get; set; }
        public string CuentaOrigen { get; set; }
        public string Comercio { get; set; }
        public decimal Importe { get; set; }
        public string Estado { get; set; }
    }

    public class PagoQRRequest
    {
        public string NumeroCuenta { get; set; } = "";
        public string Contenido { get; set; } = "";
        public decimal Importe { get; set; }
        public string ClaveIdempotencia { get; set; } = "";
        public int EmpleadoId { get; set; }
    }

    public class ReversoRequest
    {
        public string Username { get; set; } = "";
        public string Password { get; set; } = "";
    }

    public class ComercioRequest
    {
        public string Nombre { get; set; } = "";
        public string Ruc { get; set; } = "";
        public string NumeroCuenta { get; set; } = "";
    }
}
