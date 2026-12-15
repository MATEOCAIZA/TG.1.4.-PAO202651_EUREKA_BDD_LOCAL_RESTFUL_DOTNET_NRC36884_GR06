using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EurekaBank.Mashup
{
    // Modelos y contrato del mashup para los clientes .NET. Copia única en _MASHUP_COMUN/dotnet (C# 7.3).
    public sealed class Agencia
    {
        public string Codigo, Nombre, Direccion, Ciudad, Telefono, Horario, Servicios;
        public double Latitud, Longitud;
    }

    public sealed class Comercio
    {
        public bool Exito;
        public string Mensaje, Nombre, Ruc, Cuenta, ContenidoQr;
    }

    public sealed class Resultado
    {
        public bool Exito;
        public string Mensaje, Referencia;
        public decimal Saldo;
    }

    public sealed class Pago
    {
        public string Referencia, Fecha, CuentaOrigen, Comercio, Estado;
        public decimal Importe;
    }

    /// <summary>Lo que el mashup necesita del servidor. Implementado por ServicioMashupSoap y ServicioMashupRest.</summary>
    public interface IServicioMashup
    {
        /// <summary>"SOAP · .NET" o "REST · .NET": se muestra en todas las pantallas.</summary>
        string Nodo { get; }
        List<Agencia> Agencias();
        Comercio ConsultarQR(string contenido);
        /// <summary>clave: la misma en cada reintento del mismo pago, así nunca se cobra dos veces.</summary>
        Resultado Pagar(string cuenta, string contenido, decimal importe, string clave);
        List<Pago> Historial(string cuenta);
        Resultado Reversar(string referencia, string usuario, string clave);
        List<Comercio> Comercios();
        Comercio RegistrarComercio(string nombre, string ruc, string cuenta);
        /// <summary>Saldo en USD; lanza excepción si la cuenta no existe.</summary>
        decimal Saldo(string cuenta);
    }

    public static class Mashups
    {
        /// <summary>Color propio de cada tipo de servidor (el mismo en los clientes Java).</summary>
        public static string Color(string nodo)
        {
            bool soap = nodo.StartsWith("SOAP");
            if (nodo.EndsWith("JAVA")) return soap ? "#f2c230" : "#71d8e7";
            return soap ? "#ff9f5a" : "#c79bff";
        }

        /// <summary>Agencias como arreglo JSON para mapa.html. Escapa '&lt;' para poder ir dentro de un script.</summary>
        public static string Json(List<Agencia> agencias)
        {
            var b = new StringBuilder("[");
            foreach (var a in agencias)
            {
                if (b.Length > 1) b.Append(',');
                b.AppendFormat(CultureInfo.InvariantCulture,
                    "{{\"codigo\":{0},\"nombre\":{1},\"direccion\":{2},\"ciudad\":{3},\"telefono\":{4},\"horario\":{5},\"latitud\":{6},\"longitud\":{7}}}",
                    Q(a.Codigo), Q(a.Nombre), Q(a.Direccion), Q(a.Ciudad), Q(a.Telefono), Q(a.Horario), a.Latitud, a.Longitud);
            }
            return b.Append(']').ToString();
        }

        static string Q(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 0x20 || c == '<') b.AppendFormat("\\u{0:x4}", (int)c);
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }
    }
}
