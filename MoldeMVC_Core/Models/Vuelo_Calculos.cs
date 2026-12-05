using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Bson;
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

        // Fecha para los enlaces y formularios ("2026-12-15")
        [BsonIgnore]
        public string FechaIso => fechaOperacion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        [BsonIgnore]
        public int CapacidadMaxima => Capacidad ?? 0;

        // Aviso de la disponibilidad para los pasajeros buscados (null si no hace falta)
        public string? AvisoDisponibilidad(int pasajeros)
        {
            var disponibles = AsientosDisponibles ?? 0;
            if (disponibles == 0) return "No quedan asientos disponibles en este vuelo.";
            if (disponibles < pasajeros) return Itinerario.QuedanTexto(disponibles, "Solo") + " para " + pasajeros + " pasajeros.";
            if (disponibles <= 2) return Itinerario.QuedanTexto(disponibles) + ".";
            return null;
        }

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

        // ---------- Dashboard (MOD-12) ----------

        // Dias hacia adelante que muestra el dashboard
        public const int DiasDashboard = 7;

        // Porcentaje de asientos ocupados del vuelo
        [BsonIgnore]
        public int PorcentajeOcupacion => CapacidadMaxima == 0 ? 0 : (int)Math.Round(AsientosOcupados * 100.0 / CapacidadMaxima);

        // Porcentaje de asientos ocupados de un grupo de vuelos (ocupados / capacidad total)
        public static int OcupacionTotal(IEnumerable<Vuelo> vuelos)
        {
            var capacidad = vuelos.Sum(v => v.CapacidadMaxima);
            return capacidad == 0 ? 0 : (int)Math.Round(vuelos.Sum(v => v.AsientosOcupados) * 100.0 / capacidad);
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

        // ---------- Programacion de vuelos (formulario) ----------

        // Frecuencias de todas las rutas: "UIO → GYE · Lunes · 09:00 - 10:00", marcando las inactivas
        public static SelectList OpcionesFrecuencias(List<Ruta> rutas, int? seleccion)
        {
            var frecuencias = rutas
                .SelectMany(r => r.frecuencias.Select(f => new { r, f }))
                .OrderBy(x => x.f.diaSemana).ThenBy(x => x.f.horaSalida)
                .Select(x => new
                {
                    Id = x.f.idSql,
                    Texto = x.r.origen.codigoIATA + " → " + x.r.destino.codigoIATA + " · " + x.f.DiaTexto
                            + " · " + x.f.HorarioTexto
                            + (x.f.activa && x.r.activa ? "" : " (inactiva)")
                });
            return new SelectList(frecuencias, "Id", "Texto", seleccion);
        }

        // Aeronaves marcando las que no estan disponibles
        public static SelectList OpcionesAeronaves(List<Aeronave> aeronaves, string? seleccion)
        {
            return new SelectList(
                aeronaves.Select(a => new { Id = a._id, Texto = a.Texto + (a.estado == "DISPONIBLE" ? "" : " (no disponible)") }),
                "Id", "Texto", seleccion);
        }

        // Arma el documento: se COPIAN (embeben) los datos de la ruta, la frecuencia y la aeronave
        public static Vuelo Armar(Vuelo form, Vuelo? original, Ruta ruta, Aeronave? aeronave)
        {
            var frecuencia = ruta.frecuencias.First(f => f.idSql == form.frecuencia.idSql);
            return new Vuelo
            {
                _id = original?._id ?? ObjectId.GenerateNewId().ToString(),
                idSql = original?.idSql ?? 0, // en Create se asigna antes de insertar
                fechaOperacion = MoldeMVC_Core.Data.AerolineaMongoContext.SoloFecha(form.fechaOperacion),
                estado = form.estado,
                ruta = new RutaVuelo
                {
                    rutaId = ruta._id,
                    tarifaReferencial = ruta.tarifaReferencial,
                    origen = ruta.origen,
                    destino = ruta.destino
                },
                frecuencia = new FrecuenciaVuelo
                {
                    idSql = frecuencia.idSql,
                    diaSemana = frecuencia.diaSemana,
                    horaSalida = frecuencia.horaSalida,
                    horaLlegada = frecuencia.horaLlegada
                },
                aeronave = aeronave?.Resumen()
            };
        }

        // Reglas del vuelo armado que no necesitan la base. Devuelve (campo, mensaje) de cada error.
        // original = null en Create; tieneAsignaciones = el vuelo ya tiene asientos asignados
        public List<(string Campo, string Mensaje)> ErroresProgramacion(Vuelo? original, Ruta ruta, Aeronave? aeronave, bool tieneAsignaciones)
        {
            var errores = new List<(string Campo, string Mensaje)>();

            // La fecha debe caer en el dia de la frecuencia
            var errorDia = ValidarDiaFrecuencia();
            if (errorDia != null)
            {
                errores.Add(("fechaOperacion", errorDia));
            }

            // Los vuelos nuevos solo sobre rutas y frecuencias activas
            var frecuenciaRuta = ruta.frecuencias.First(f => f.idSql == frecuencia.idSql);
            if (original == null && (!frecuenciaRuta.activa || !ruta.activa))
            {
                errores.Add(("frecuencia.idSql", "La ruta o la frecuencia está inactiva."));
            }

            // La aeronave nueva debe estar disponible
            if (aeronave != null && original?.aeronave?.aeronaveId != aeronave._id && aeronave.estado != "DISPONIBLE")
            {
                errores.Add(("aeronave.aeronaveId", "La aeronave seleccionada no está disponible."));
            }

            // Un vuelo con asientos asignados no cambia su programacion ni pierde la aeronave
            if (original != null && tieneAsignaciones)
            {
                var cambiaProgramacion = original.frecuencia.idSql != frecuencia.idSql || original.fechaOperacion != fechaOperacion;
                var quitaAeronave = original.aeronave != null && aeronave == null;
                if (cambiaProgramacion || quitaAeronave)
                {
                    errores.Add(("", "El vuelo tiene asientos asignados: no se puede cambiar su frecuencia o fecha, ni quitarle la aeronave."));
                }
            }
            return errores;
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

        // Lados (D arriba, I abajo) y filas del plano del Phenom 300E
        public static readonly string[] Lados = { "D", "I" };
        public static readonly int[] FilasCabina = { 1, 2, 3, 4 };

        // Asiento de la fila n y el lado indicado (null si no existe)
        public static AsientoVuelo? Buscar(List<AsientoVuelo> asientos, int n, string lado)
        {
            return PorCodigo(asientos).GetValueOrDefault(n + lado);
        }

        // La puerta de acceso ocupa el lugar del asiento 1I
        public static bool EsPuerta(int n, string lado)
        {
            return n + lado == "1I";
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
