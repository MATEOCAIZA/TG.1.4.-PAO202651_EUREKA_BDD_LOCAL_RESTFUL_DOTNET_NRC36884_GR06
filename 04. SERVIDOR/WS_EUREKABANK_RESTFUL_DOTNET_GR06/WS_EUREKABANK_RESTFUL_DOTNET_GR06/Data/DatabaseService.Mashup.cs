using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using WS_EUREKABANK_RESTFUL_DOTNET_GR06.Logging;
using WS_EUREKABANK_RESTFUL_DOTNET_GR06.Models;

namespace WS_EUREKABANK_RESTFUL_DOTNET_GR06.Data
{
    // Las reglas del pago (bloqueos, idempotencia, saldo) viven en los procedimientos de BD_SQLSERVER_Mashup.sql,
    // compartidos con la version SOAP .NET.
    public partial class DatabaseService
    {
        private List<T> Consultar<T>(string sp, Func<SqlDataReader, T> mapear, params (string, object)[] parametros)
        {
            var lista = new List<T>();
            using (var conn = new SqlConnection(_connectionString))
            using (var cmd = new SqlCommand(sp, conn) { CommandType = CommandType.StoredProcedure })
            {
                foreach (var (nombre, valor) in parametros) cmd.Parameters.AddWithValue(nombre, valor ?? DBNull.Value);
                conn.Open();
                using (var rdr = cmd.ExecuteReader())
                    while (rdr.Read()) lista.Add(mapear(rdr));
            }
            return lista;
        }

        private static ComercioDto AComercio(SqlDataReader r) => new ComercioDto
        {
            Exito = true, Id = (int)r["IdEstablecimiento"], Nombre = r["Nombre"].ToString(), Ruc = r["Ruc"].ToString(),
            CuentaReceptora = r["NumeroCuenta"].ToString(), ContenidoQr = r["ContenidoQr"].ToString()
        };

        public List<AgenciaDto> ListarAgencias() => Consultar("sp_ListarAgencias", r => new AgenciaDto
        {
            Codigo = r["Codigo"].ToString(), Nombre = r["Nombre"].ToString(), Direccion = r["Direccion"].ToString(),
            Ciudad = r["Ciudad"].ToString(), Telefono = r["Telefono"].ToString(), Horario = r["Horario"].ToString(),
            Servicios = r["Servicios"].ToString(), Latitud = (double)(decimal)r["Latitud"], Longitud = (double)(decimal)r["Longitud"]
        });

        public ComercioDto ConsultarQR(string contenido)
        {
            var r = Consultar("sp_ConsultarQR", AComercio, ("@Contenido", contenido));
            return r.Count > 0 ? r[0] : new ComercioDto { Exito = false, Mensaje = "Código QR no válido o inactivo" };
        }

        public ResultadoPagoDto PagarQR(PagoQRRequest p)
        {
            var r = Consultar("sp_PagarQR", x => new ResultadoPagoDto
            {
                Exito = Convert.ToInt32(x["Resultado"]) == 1, Mensaje = x["Mensaje"].ToString(),
                Referencia = x["Referencia"].ToString(), Saldo = x["SaldoNuevo"] is DBNull ? 0 : (decimal)x["SaldoNuevo"]
            }, ("@NumeroCuenta", p.NumeroCuenta), ("@Contenido", p.Contenido), ("@Importe", p.Importe),
               ("@Clave", p.ClaveIdempotencia), ("@EmpleadoID", p.EmpleadoId))[0];
            LogService.Info($"sp_PagarQR -> cuenta={p.NumeroCuenta}, importe={p.Importe}, exito={r.Exito}, {r.Mensaje}");
            return r;
        }

        public List<PagoDto> HistorialPagos(string numeroCuenta) => Consultar("sp_HistorialPagos", r => new PagoDto
        {
            Referencia = r["Referencia"].ToString(), Fecha = (DateTime)r["Fecha"], CuentaOrigen = r["CuentaOrigen"].ToString(),
            Comercio = r["Comercio"].ToString(), Importe = (decimal)r["Importe"], Estado = r["Estado"].ToString()
        }, ("@NumeroCuenta", numeroCuenta));

        public ResultadoPagoDto ReversarPago(string referencia, ReversoRequest req)
        {
            var r = Consultar("sp_ReversarPago", x => new ResultadoPagoDto
            {
                Exito = Convert.ToInt32(x["Resultado"]) == 1, Mensaje = x["Mensaje"].ToString(), Referencia = referencia
            }, ("@Referencia", referencia), ("@Username", req.Username ?? ""), ("@Password", req.Password ?? ""))[0];
            LogService.Info($"sp_ReversarPago -> ref={referencia}, user={req.Username}, exito={r.Exito}");
            return r;
        }

        public List<ComercioDto> ListarComercios() => Consultar("sp_ListarComercios", AComercio);

        public ComercioDto RegistrarComercio(ComercioRequest c) => Consultar("sp_RegistrarComercio", x => new ComercioDto
        {
            Exito = Convert.ToInt32(x["Resultado"]) == 1, Mensaje = x["Mensaje"].ToString(),
            Nombre = c.Nombre, Ruc = c.Ruc, CuentaReceptora = c.NumeroCuenta, ContenidoQr = x["ContenidoQr"].ToString()
        }, ("@Nombre", c.Nombre), ("@Ruc", c.Ruc), ("@NumeroCuenta", c.NumeroCuenta))[0];
    }
}
