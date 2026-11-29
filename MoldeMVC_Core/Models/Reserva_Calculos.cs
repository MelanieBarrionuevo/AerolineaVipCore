using System.Globalization;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Reserva: CALCULOS de la logica de negocio
    // Propiedades calculadas ([BsonIgnore], no se guardan en MongoDB) y metodos
    // con las reglas que usan los controladores.
    // ======================================================================
    public partial class Reserva
    {
        // Nombre del titular en Identity (lo pone el controlador)
        [BsonIgnore]
        public string UsuarioTexto { get; set; } = "";

        [BsonIgnore]
        public List<Asignacion> Asignaciones { get; set; } = new();

        [BsonIgnore]
        public Compra? CompraDatos { get; set; }

        [BsonIgnore]
        public string Texto => (codigoReserva ?? "RV" + idSql) + " (" + estado + ")";

        [BsonIgnore]
        public string FechaCreacionTexto => fechaCreacion.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        [BsonIgnore]
        public string ExpiraTexto => fechaExpiracion == null ? "—" : fechaExpiracion.Value.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        // RF-023: transiciones de estado aprobadas
        public static string[] EstadosPermitidos(string estadoActual)
        {
            return estadoActual switch
            {
                "PENDIENTE" => new[] { "PENDIENTE", "CONFIRMADA", "CANCELADA", "EXPIRADA" },
                "CONFIRMADA" => new[] { "CONFIRMADA", "CANCELADA" },
                _ => new[] { estadoActual }
            };
        }

        // 18.1: estado que toman sus asientos cuando la reserva cambia
        public static string? EstadoAsignaciones(string estadoReserva)
        {
            return estadoReserva switch
            {
                "CANCELADA" => "CANCELADA",
                "EXPIRADA" => "LIBERADA",
                "CONFIRMADA" => "CONFIRMADA",
                _ => null
            };
        }

        public static string Codigo(int idSql)
        {
            return "RV" + idSql.ToString("D8");
        }
    }
}
