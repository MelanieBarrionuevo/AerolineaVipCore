using System.Globalization;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Asignacion: CALCULOS de la logica de negocio
    // Propiedades calculadas ([BsonIgnore], no se guardan en MongoDB) y metodos
    // con las reglas que usan los controladores.
    // ======================================================================
    public partial class Asignacion
    {
        // Datos de las referencias (los pone el controlador)
        [BsonIgnore]
        public Reserva? Reserva { get; set; }

        [BsonIgnore]
        public Pasajero? Pasajero { get; set; }

        [BsonIgnore]
        public Vuelo? Vuelo { get; set; }

        [BsonIgnore]
        public string ReservaTexto => Reserva?.codigoReserva ?? "?";

        [BsonIgnore]
        public string PasajeroTexto => Pasajero?.NombreCompleto ?? "?";

        [BsonIgnore]
        public string VueloTexto => Vuelo?.Texto ?? "?";

        [BsonIgnore]
        public string ImporteTexto => Catalogo.Dinero(importeTramo);

        [BsonIgnore]
        public string FechaTexto => fechaAsignacion.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        [BsonIgnore]
        public bool TieneCheckIn => checkIn != null && checkIn.estado == "COMPLETADO";

        [BsonIgnore]
        public string CheckInTexto => checkIn == null ? "Sin check-in" : checkIn.estado + " · " + checkIn.fechaRegistro.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        // RF-013 / RF-015 / RF-017: asiento existente y libre, vuelo con cupo, pasajero sin repetir.
        // ocupados = asignaciones que ocupan asiento en el vuelo (sin contar esta misma).
        public List<string> ValidarAsiento(Vuelo vuelo, Aeronave? aeronave, List<Asignacion> ocupados)
        {
            var errores = new List<string>();
            if (vuelo.aeronave == null)
            {
                errores.Add("El vuelo aún no tiene aeronave asignada.");
                return errores;
            }
            if (aeronave == null || !aeronave.asientos.Any(a => a.numeroAsiento == numeroAsiento))
            {
                errores.Add("Ese asiento no existe en la aeronave del vuelo.");
                return errores;
            }
            if (ocupados.Count >= vuelo.aeronave.capacidadAsientos)
            {
                errores.Add("El vuelo está lleno (" + ocupados.Count + " de " + vuelo.aeronave.capacidadAsientos + " asientos). RF-015.");
            }
            if (ocupados.Any(a => a.numeroAsiento == numeroAsiento))
            {
                errores.Add("El asiento ya no está disponible en ese vuelo.");
            }
            if (ocupados.Any(a => a.pasajeroId == pasajeroId))
            {
                errores.Add("Ese pasajero ya tiene un asiento en ese vuelo (RF-017).");
            }
            return errores;
        }

        // RF-035 / RT-05: el check-in solo es para asientos confirmados de reservas pagadas
        public string? MotivoNoCheckIn(Reserva? reserva, Vuelo? vuelo)
        {
            if (estado != "CONFIRMADA" || reserva?.estado != "CONFIRMADA")
            {
                return "Solo se hace check-in de asientos confirmados (reserva pagada).";
            }
            if (vuelo == null || vuelo.estado == "CANCELADO" || vuelo.estado == "COMPLETADO")
            {
                return "El vuelo ya no admite check-in.";
            }
            if (TieneCheckIn)
            {
                return "El pasajero ya tiene el check-in completado.";
            }
            // PENDIENTE (DP del grupo): ventana de check-in antes del vuelo (RT-05)
            return null;
        }

        // Pone en cada asignacion los datos de su reserva, pasajero y vuelo
        public static void CalcularReferencias(IEnumerable<Asignacion> asignaciones, IEnumerable<Reserva> reservas, IEnumerable<Pasajero> pasajeros, IEnumerable<Vuelo> vuelos)
        {
            var r = reservas.ToDictionary(x => x._id);
            var p = pasajeros.ToDictionary(x => x._id);
            var v = vuelos.ToDictionary(x => x._id);
            foreach (var a in asignaciones)
            {
                a.Reserva = r.GetValueOrDefault(a.reservaId);
                a.Pasajero = p.GetValueOrDefault(a.pasajeroId);
                a.Vuelo = v.GetValueOrDefault(a.vueloId);
            }
        }
    }
}
