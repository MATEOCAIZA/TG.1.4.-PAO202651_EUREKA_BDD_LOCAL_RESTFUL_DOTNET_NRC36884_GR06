using EurekaBank.Mashup;

namespace EurekaMovil;

/// <summary>Servicio del mashup para el móvil REST .NET: el mismo servidor que se escribió al iniciar sesión.</summary>
static class ServicioMovil
{
    public static IServicioMashup Crear(int empleadoId) => new ServicioMashupRest($"http://{Servicio.Host}", empleadoId);
}
