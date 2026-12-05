using System.Globalization;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Pasajero: CALCULOS de la logica de negocio
    // Propiedades calculadas ([BsonIgnore], no se guardan en MongoDB) y metodos
    // con las reglas que usan los controladores.
    // ======================================================================
    public partial class Pasajero
    {
        [BsonIgnore]
        public List<ViajePasajero> Viajes { get; set; } = new();

        [BsonIgnore]
        public string NombreCompleto => nombres + " " + apellidos;

        [BsonIgnore]
        public string DocumentoTexto => tipoDocumento.descripcion + ": " + numeroDocumento;

        [BsonIgnore]
        public string Texto => apellidos + " " + nombres + " (" + numeroDocumento + ")";

        [BsonIgnore]
        public string FechaNacimientoTexto => fechaNacimiento == null ? "No registrada" : fechaNacimiento.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        [BsonIgnore]
        public string EdadTexto => CalcularEdad() == null ? "—" : CalcularEdad() + " años";

        [BsonIgnore]
        public string CorreoTexto => string.IsNullOrWhiteSpace(correo) ? "—" : correo;

        [BsonIgnore]
        public string TelefonoTexto => string.IsNullOrWhiteSpace(telefono) ? "—" : telefono;

        [BsonIgnore]
        public string RegistroTexto => fechaRegistro.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        public void Normalizar()
        {
            numeroDocumento = numeroDocumento.Trim().ToUpper();
            nombres = nombres.Trim();
            apellidos = apellidos.Trim();
            correo = string.IsNullOrWhiteSpace(correo) ? null : correo.Trim();
            telefono = string.IsNullOrWhiteSpace(telefono) ? null : telefono.Trim();
            if (fechaNacimiento != null)
            {
                fechaNacimiento = DateTime.SpecifyKind(fechaNacimiento.Value.Date, DateTimeKind.Utc);
            }
        }

        private int? CalcularEdad()
        {
            if (fechaNacimiento == null)
            {
                return null;
            }
            var hoy = DateTime.Today;
            var edad = hoy.Year - fechaNacimiento.Value.Year;
            if (fechaNacimiento.Value.Date > hoy.AddYears(-edad))
            {
                edad--;
            }
            return edad;
        }

        // Posiciones de los pasajeros que repiten el documento de otro de la misma reserva
        // (el primero se acepta; los siguientes se marcan)
        public static List<int> DocumentosRepetidos(List<Pasajero> pasajeros)
        {
            return pasajeros.Select((p, i) => (p, i))
                .GroupBy(x => x.p.tipoDocumento.codigo + x.p.numeroDocumento)
                .Where(g => g.Count() > 1)
                .SelectMany(g => g.Skip(1).Select(x => x.i))
                .ToList();
        }

        // Une las asignaciones del pasajero con los datos del vuelo (referencia vueloId)
        public void CalcularViajes(IEnumerable<Asignacion> asignaciones, IEnumerable<Vuelo> vuelos)
        {
            var vuelosPorId = vuelos.ToDictionary(v => v._id);

            Viajes = asignaciones
                .Where(a => vuelosPorId.ContainsKey(a.vueloId))
                .Select(a => new ViajePasajero
                {
                    VueloId = a.vueloId,
                    Fecha = vuelosPorId[a.vueloId].fechaOperacion,
                    FechaTexto = vuelosPorId[a.vueloId].FechaTexto,
                    Ruta = vuelosPorId[a.vueloId].RutaTexto,
                    Asiento = a.numeroAsiento,
                    ImporteTexto = "$ " + a.importeTramo.ToString("N2", CultureInfo.InvariantCulture),
                    Estado = a.estado
                })
                .OrderBy(v => v.Fecha)
                .ToList();
        }
    }

    public class ViajePasajero
    {
        public string VueloId { get; set; } = "";
        public DateTime Fecha { get; set; }
        public string FechaTexto { get; set; } = "";
        public string Ruta { get; set; } = "";
        public int Asiento { get; set; }
        public string ImporteTexto { get; set; } = "";
        public string Estado { get; set; } = "";
    }
}
