using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Bson;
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

        // Codigo del asiento (1D, 2I...) segun el plano de la aeronave del vuelo
        [BsonIgnore]
        public string AsientoTexto => Vuelo?.Asientos.FirstOrDefault(s => s.Numero == numeroAsiento)?.Codigo ?? numeroAsiento.ToString();

        [BsonIgnore]
        public string FechaTexto => fechaAsignacion.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        [BsonIgnore]
        public bool TieneCheckIn => checkIn != null && checkIn.estado == "COMPLETADO";

        [BsonIgnore]
        public string CheckInTexto => checkIn == null ? "Sin check-in" : checkIn.estado + " · " + checkIn.fechaRegistro.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        // Asiento existente y libre, vuelo con cupo, pasajero sin repetir.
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
                errores.Add("El vuelo está lleno (" + ocupados.Count + " de " + vuelo.aeronave.capacidadAsientos + " asientos).");
            }
            if (ocupados.Any(a => a.numeroAsiento == numeroAsiento))
            {
                errores.Add("El asiento ya no está disponible en ese vuelo.");
            }
            if (ocupados.Any(a => a.pasajeroId == pasajeroId))
            {
                errores.Add("Ese pasajero ya tiene un asiento en ese vuelo.");
            }
            return errores;
        }

        // El check-in abre 24 horas antes de la salida y cierra 1 hora antes
        public const int HorasAperturaCheckIn = 24;
        public const int HorasCierreCheckIn = 1;

        // El check-in solo es para asientos confirmados de reservas pagadas,
        // dentro de la ventana permitida y uno vigente por pasajero y vuelo
        public string? MotivoNoCheckIn(Reserva? reserva, Vuelo? vuelo, DateTime? ahora = null)
        {
            var momento = ahora ?? DateTime.Now;
            if (estado != "CONFIRMADA" || reserva?.estado != "CONFIRMADA")
            {
                return "El check-in solo puede completarse para reservas pagadas.";
            }
            if (vuelo == null || vuelo.estado == "CANCELADO" || vuelo.estado == "COMPLETADO")
            {
                return "El vuelo ya no admite check-in.";
            }
            if (TieneCheckIn)
            {
                return "El pasajero ya tiene el check-in completado.";
            }
            if (momento < vuelo.Salida.AddHours(-HorasAperturaCheckIn))
            {
                return "El check-in para este vuelo aún no está habilitado.";
            }
            if (momento > vuelo.Salida.AddHours(-HorasCierreCheckIn))
            {
                return "El check-in para este vuelo ya está cerrado.";
            }
            return null;
        }

        // Color del texto de elegibilidad (verde si puede o ya hizo el check-in)
        public static string ClaseElegibilidad(string texto)
        {
            return texto == "Elegible" || texto == "Check-in completado" ? "text-bg-success" : "text-bg-secondary";
        }

        // Mensaje de los check-in registrados: "Check-in completado para X en VIP00001."
        public static string MensajeCheckIn(List<Asignacion> registrados)
        {
            return string.Join(" ", registrados.Select(a => "Check-in completado para " + a.PasajeroTexto + " en " + a.Vuelo?.Codigo + "."));
        }

        // Texto corto de la columna "Elegibilidad"
        public string ElegibilidadTexto(Reserva? reserva, Vuelo? vuelo, DateTime ahora)
        {
            if (TieneCheckIn) return "Check-in completado";
            var motivo = MotivoNoCheckIn(reserva, vuelo, ahora);
            if (motivo == null) return "Elegible";
            if (motivo.Contains("aún no")) return "Aún no habilitado";
            if (motivo.Contains("cerrado")) return "Cerrado";
            if (motivo.Contains("pagadas")) return "Reserva sin pagar";
            return "No admite check-in";
        }

        // Asignacion que aun no se guarda (formulario de creacion)
        [BsonIgnore]
        public bool EsNuevo => string.IsNullOrEmpty(_id);

        // Ids de los vuelos de unas asignaciones, sin repetir (para consultarlos de una vez)
        public static List<string> VuelosIdsDe(List<Asignacion> asignaciones)
        {
            return asignaciones.Select(a => a.vueloId).Distinct().ToList();
        }

        // Un texto vacio no se puede convertir a ObjectId: se usa uno que no existe
        public static string ObjectIdSeguro(string? id)
        {
            return ObjectId.TryParse(id, out _) ? id! : ObjectId.Empty.ToString();
        }

        // Cambio de estado permitido: un asiento cancelado o liberado no se reactiva
        // y uno confirmado no vuelve a pendiente
        public static string? MotivoNoCambiarEstado(string estadoOriginal, string estadoNuevo, List<string> estadosQueOcupan)
        {
            if (!estadosQueOcupan.Contains(estadoOriginal) && estadoNuevo != estadoOriginal)
            {
                return "Un asiento cancelado o liberado no se reactiva: agregue el pasajero de nuevo.";
            }
            if (estadoOriginal == "CONFIRMADA" && estadoNuevo == "PENDIENTE")
            {
                return "Un asiento confirmado no vuelve a pendiente.";
            }
            return null;
        }

        // Opciones del select de asientos: "numero · codigo (libre)" y deshabilitados los ocupados
        public static List<SelectListItem> OpcionesAsientos(Aeronave? aeronave, HashSet<int> ocupados, int seleccionado)
        {
            return (aeronave?.asientos ?? new List<AsientoAeronave>())
                .OrderBy(a => a.numeroAsiento)
                .Select(a => new SelectListItem(
                    a.numeroAsiento + " · " + a.codigo + (ocupados.Contains(a.numeroAsiento) ? " (ocupado)" : " (libre)"),
                    a.numeroAsiento.ToString(), a.numeroAsiento == seleccionado, ocupados.Contains(a.numeroAsiento)))
                .ToList();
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
