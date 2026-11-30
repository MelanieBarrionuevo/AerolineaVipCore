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

        // ---------- Datos del viaje ----------
        // Vuelos de la reserva en orden (cada asiento trae su Vuelo)
        [BsonIgnore]
        public List<Vuelo> VuelosReserva => Asignaciones.Where(a => a.Vuelo != null).Select(a => a.Vuelo!)
            .GroupBy(v => v._id).Select(g => g.First())
            .OrderBy(v => v.fechaOperacion).ThenBy(v => v.frecuencia.horaSalida).ToList();

        [BsonIgnore]
        public string RutaViajeTexto => VuelosReserva.Count == 0 ? "—"
            : VuelosReserva.First().ruta.origen.localidad + " → " + VuelosReserva.Last().ruta.destino.localidad;

        [BsonIgnore]
        public string FechaViajeTexto => VuelosReserva.FirstOrDefault()?.FechaTexto ?? "—";

        [BsonIgnore]
        public int CantidadPasajeros => Asignaciones.Select(a => a.pasajeroId).Distinct().Count();

        [BsonIgnore]
        public string AsientosTexto => string.Join(", ", Asignaciones.Select(a => a.AsientoTexto));

        // Total de los asientos vigentes (pendientes o confirmados)
        [BsonIgnore]
        public decimal Total => Asignaciones.Where(a => a.estado == "PENDIENTE" || a.estado == "CONFIRMADA").Sum(a => a.importeTramo);

        [BsonIgnore]
        public string TotalTexto => Catalogo.Dinero(Total) + " USD";

        // Transiciones de estado aprobadas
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

        // Una reserva pendiente se conserva 24 horas o hasta 2 horas antes
        // de la primera salida, lo que ocurra primero; la venta de un vuelo se cierra 2 horas antes
        public const int HorasRetencion = 24;
        public const int HorasCierreVenta = 2;

        public static DateTime Expiracion(DateTime ahora, DateTime primeraSalida)
        {
            var porRetencion = ahora.AddHours(HorasRetencion);
            var porSalida = primeraSalida.AddHours(-HorasCierreVenta);
            return porRetencion < porSalida ? porRetencion : porSalida;
        }

        // Una reserva pagada se cancela hasta 48 horas antes de la primera salida
        public const int HorasMinimasCancelacionPagada = 48;

        // Pendiente con la fecha de expiracion ya cumplida
        public bool Vencida(DateTime ahora)
        {
            return estado == "PENDIENTE" && fechaExpiracion != null && fechaExpiracion.Value <= ahora;
        }

        // No se cancela una reserva cancelada o expirada, ni con un vuelo que ya salio
        public string? MotivoNoCancelar(IEnumerable<Vuelo> vuelos, DateTime ahora)
        {
            if (estado != "PENDIENTE" && estado != "CONFIRMADA")
            {
                return "La reserva ya está " + estado.ToLower() + ".";
            }
            if (vuelos.Any(v => v.Salida <= ahora || v.estado == "COMPLETADO"))
            {
                return "La reserva tiene un vuelo que ya se realizó.";
            }
            if (estado == "CONFIRMADA" && vuelos.Any(v => v.Salida.AddHours(-HorasMinimasCancelacionPagada) < ahora))
            {
                return "Una reserva pagada se cancela hasta " + HorasMinimasCancelacionPagada + " horas antes de la salida. Acérquese a la administración.";
            }
            if (Asignaciones.Any(a => a.TieneCheckIn))
            {
                return "Un pasajero ya hizo el check-in.";
            }
            return null;
        }

        public static string Codigo(int idSql)
        {
            return "RV" + idSql.ToString("D8");
        }

        // «Reservas por estado»: cuantas reservas, asientos e importe hay en cada estado
        // (las reservas deben venir con sus Asignaciones)
        public static List<(string Estado, int Reservas, int Asientos, decimal Importe)> ResumenPorEstado(IEnumerable<Reserva> reservas)
        {
            return reservas
                .GroupBy(r => r.estado)
                .OrderBy(g => g.Key)
                .Select(g => (g.Key, g.Count(), g.Sum(r => r.Asignaciones.Count), g.Sum(r => r.Asignaciones.Sum(a => a.importeTramo))))
                .ToList();
        }
    }
}
