using System.Configuration;

namespace EurekaBank.Mashup
{
    /// <summary>Servicio del mashup para la web REST .NET.</summary>
    public static class ServicioWeb
    {
        public static IServicioMashup Crear(int empleadoId)
        {
            return new ServicioMashupRest(ConfigurationManager.AppSettings["ApiBaseUrl"] ?? "http://localhost:8085", empleadoId);
        }
    }
}
