using System.Globalization;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Vuelo: CALCULOS de la logica de negocio
    // Propiedades calculadas ([BsonIgnore], no se guardan en MongoDB) y metodos
    // con las reglas que usan los controladores.
    // ======================================================================
    public partial class Vuelo
    {
        private static readonly string[] Dias = { "", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado", "Domingo" };

        [BsonIgnore]
        public int AsientosOcupados { get; set; }

        [BsonIgnore]
        public List<AsientoVuelo> Asientos { get; set; } = new();

        [BsonIgnore]
        public decimal Precio => ruta?.tarifaReferencial ?? 0;

        [BsonIgnore]
        public string PrecioTexto => "$ " + Precio.ToString("N2", CultureInfo.InvariantCulture);

        [BsonIgnore]
        public string RutaTexto => ruta == null ? "" : ruta.origen.codigoIATA + " → " + ruta.destino.codigoIATA;

        [BsonIgnore]
        public string OrigenTexto => ruta == null ? "" : ruta.origen.nombre + " (" + ruta.origen.localidad + ")";

        [BsonIgnore]
        public string DestinoTexto => ruta == null ? "" : ruta.destino.nombre + " (" + ruta.destino.localidad + ")";

        [BsonIgnore]
        public string FechaTexto => fechaOperacion.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        [BsonIgnore]
        public string DiaTexto => NombreDia(frecuencia?.diaSemana ?? 0);

        [BsonIgnore]
        public string SalidaTexto => Salida.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        [BsonIgnore]
        public string HorarioTexto => frecuencia == null ? "" : Hora(frecuencia.horaSalida) + " - " + Hora(frecuencia.horaLlegada);

        // Texto corto para listas desplegables: "15/12/2026 09:00 UIO → GYE"
        [BsonIgnore]
        public string Texto => FechaTexto + " " + Hora(frecuencia?.horaSalida) + " " + RutaTexto;

        [BsonIgnore]
        public bool TieneAeronave => aeronave != null;

        [BsonIgnore]
        public string AeronaveTexto => aeronave == null ? "Sin aeronave asignada" : aeronave.matricula + " · " + aeronave.fabricante + " " + aeronave.modelo;

        [BsonIgnore]
        public int? Capacidad => aeronave?.capacidadAsientos;

        [BsonIgnore]
        public int? AsientosDisponibles => aeronave == null ? null : Math.Max(0, aeronave.capacidadAsientos - AsientosOcupados);

        [BsonIgnore]
        public string DisponibilidadTexto => AsientosDisponibles == null ? "Sin aeronave" : AsientosDisponibles + " de " + Capacidad;

        [BsonIgnore]
        public string ClaseDisponibilidad => AsientosDisponibles == null ? "text-bg-secondary" : AsientosDisponibles == 0 ? "text-bg-danger" : "text-bg-success";

        // Codigo comercial del vuelo (formato VIP00000)
        [BsonIgnore]
        public string Codigo => "VIP" + idSql.ToString("D5");

        // Fecha y hora de salida (fechaOperacion + frecuencia.horaSalida), para la ventana de check-in
        [BsonIgnore]
        public DateTime Salida => fechaOperacion.Date + (TimeSpan.TryParse(frecuencia?.horaSalida, out var h) ? h : TimeSpan.Zero);

        // Se puede vender: programado o confirmado, con aeronave asignada
        [BsonIgnore]
        public bool Comercializable => (estado == "PROGRAMADO" || estado == "CONFIRMADO") && aeronave != null;

        // Franja del horario para el filtro de resultados
        public static string Franja(string? hora)
        {
            if (!TimeSpan.TryParse(hora, out var h)) return "";
            return h.Hours < 12 ? "Mañana" : h.Hours < 18 ? "Tarde" : "Noche";
        }

        // "09:00:00" -> "09:00"
        public static string Hora(string? hora)
        {
            hora ??= "";
            return hora.Length >= 5 ? hora.Substring(0, 5) : hora;
        }

        // 1 = lunes ... 7 = domingo (igual que diaSemana en la base)
        public static int DiaSemana(DateTime fecha)
        {
            return ((int)fecha.DayOfWeek + 6) % 7 + 1;
        }

        public static string NombreDia(int diaSemana)
        {
            return diaSemana >= 1 && diaSemana <= 7 ? Dias[diaSemana] : "";
        }

        // La fecha debe caer en el dia de la frecuencia. Devuelve el error o null.
        public string? ValidarDiaFrecuencia()
        {
            var dia = DiaSemana(fechaOperacion);
            return dia == frecuencia.diaSemana ? null
                : "La fecha cae " + Dias[dia] + ", pero esta frecuencia opera los " + Dias[frecuencia.diaSemana] + ".";
        }

        // Busca un vuelo del mismo dia y aeronave cuyo horario se cruce con este
        public Vuelo? BuscarCruce(IEnumerable<Vuelo> mismoDia)
        {
            var salida = TimeSpan.Parse(frecuencia.horaSalida);
            var llegada = TimeSpan.Parse(frecuencia.horaLlegada);
            return mismoDia.FirstOrDefault(o =>
                o._id != _id && o.estado != "CANCELADO" &&
                salida < TimeSpan.Parse(o.frecuencia.horaLlegada) &&
                TimeSpan.Parse(o.frecuencia.horaSalida) < llegada);
        }

        // Cuenta cuantos asientos ocupa cada vuelo y lo asigna a cada vuelo de la lista
        public static void CalcularOcupacion(IEnumerable<Vuelo> vuelos, IEnumerable<Asignacion> asignacionesQueOcupan)
        {
            var ocupadosPorVuelo = asignacionesQueOcupan
                .GroupBy(a => a.vueloId)
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var vuelo in vuelos)
            {
                vuelo.AsientosOcupados = ocupadosPorVuelo.GetValueOrDefault(vuelo._id, 0);
            }
        }

        // Un vuelo cancelado, completado o de una fecha pasada ya no admite reservas
        public bool AdmiteReservas(DateTime hoy)
        {
            return estado != "CANCELADO" && estado != "COMPLETADO" && fechaOperacion.Date >= hoy.Date;
        }

        // Indica si algun vuelo no tiene asientos para todos los pasajeros
        public static bool FaltanAsientos(List<Vuelo> vuelos, int pasajeros)
        {
            return vuelos.Any(v => (v.AsientosDisponibles ?? 0) < pasajeros);
        }

        // Arma el listado de asientos de la aeronave marcando los ocupados
        // (PENDIENTE = reservado en morado, CONFIRMADA = ocupado en rojo)
        public void CalcularAsientos(Aeronave? aeronaveCompleta, IEnumerable<Asignacion> asignacionesQueOcupan)
        {
            var ocupados = asignacionesQueOcupan
                .Where(a => a.vueloId == _id)
                .GroupBy(a => a.numeroAsiento)
                .ToDictionary(g => g.Key, g => g.First().estado);

            AsientosOcupados = ocupados.Count;
            Asientos = aeronaveCompleta == null
                ? new List<AsientoVuelo>()
                : aeronaveCompleta.asientos
                    .OrderBy(a => a.numeroAsiento)
                    .Select(a => new AsientoVuelo
                    {
                        Numero = a.numeroAsiento,
                        Codigo = a.codigo,
                        Ubicacion = a.ubicacion,
                        Estado = !ocupados.TryGetValue(a.numeroAsiento, out var estado) ? "DISPONIBLE"
                            : estado == "PENDIENTE" ? "RESERVADO" : "OCUPADO"
                    })
                    .ToList();
        }
    }

    public class AsientoVuelo
    {
        public int Numero { get; set; }
        public string Codigo { get; set; } = "";
        public string Ubicacion { get; set; } = "";
        public string Estado { get; set; } = "DISPONIBLE";
        public bool Ocupado => Estado != "DISPONIBLE";
        public string EstadoTexto => Estado == "OCUPADO" ? "Ocupado" : Estado == "RESERVADO" ? "Reservado" : "Disponible";
        // Colores de los asientos: verde disponible, morado reservado, rojo ocupado (aerolinea.css)
        public string ClaseEstado => Estado == "OCUPADO" ? "asiento-ocupado" : Estado == "RESERVADO" ? "asiento-reservado" : "asiento-disponible";

        // Asientos por su codigo (1D, 2I...) para dibujar el plano
        public static Dictionary<string, AsientoVuelo> PorCodigo(List<AsientoVuelo> asientos)
        {
            return asientos.GroupBy(a => a.Codigo).ToDictionary(g => g.Key, g => g.First());
        }

        // Posicion en la grilla del plano: columna segun la fila del asiento (1 a 4) y fila segun el lado (D o I)
        public static string ClaseColumna(int n)
        {
            return n switch { 1 => "pos-c2", 2 => "pos-c3", 3 => "pos-c5", _ => "pos-c6" };
        }

        public static string ClaseFila(string lado)
        {
            return lado == "D" ? "pos-f1" : "pos-f3";
        }
    }
}
