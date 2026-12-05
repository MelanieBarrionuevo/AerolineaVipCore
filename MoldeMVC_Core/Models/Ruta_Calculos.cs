using System.Globalization;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Ruta: CALCULOS de la logica de negocio
    // Propiedades calculadas ([BsonIgnore], no se guardan en MongoDB) y metodos
    // con las reglas que usan los controladores.
    // ======================================================================
    public partial class Ruta
    {
        [BsonIgnore]
        public string Codigo => origen.codigoIATA + "-" + destino.codigoIATA;

        [BsonIgnore]
        public string Nombre => origen.localidad + " – " + destino.localidad;

        [BsonIgnore]
        public string Texto => Codigo + " (" + Nombre + ")";

        // "UIO → GYE" (filtro de reportes)
        [BsonIgnore]
        public string FlechaTexto => origen.codigoIATA + " → " + destino.codigoIATA;

        [BsonIgnore]
        public string TarifaTexto => Catalogo.Dinero(tarifaReferencial);

        [BsonIgnore]
        public string EstadoTexto => activa ? "Activa" : "Inactiva";

        // Color del estado en la lista
        [BsonIgnore]
        public string EstadoClase => activa ? "text-bg-success" : "text-bg-secondary";

        // Frecuencias por dia y hora de salida (detalle de la ruta)
        [BsonIgnore]
        public List<FrecuenciaRuta> FrecuenciasOrdenadas => frecuencias.OrderBy(f => f.diaSemana).ThenBy(f => f.horaSalida).ToList();

        // Dias que se ofrecen en el formulario (1 = lunes ... 7 = domingo)
        public static readonly int[] DiasSemana = { 1, 2, 3, 4, 5, 6, 7 };

        [BsonIgnore]
        public string DiasTexto => string.Join(", ", frecuencias.Where(f => f.activa).Select(f => f.diaSemana).Distinct().OrderBy(d => d).Select(d => Vuelo.NombreDia(d)));

        // Dias de la semana (1 = lunes ... 7 = domingo) en que la ruta opera
        public List<int> DiasActivos()
        {
            return frecuencias.Where(f => f.activa).Select(f => f.diaSemana).Distinct().OrderBy(d => d).ToList();
        }

        public static string DiasTextoDe(IEnumerable<int> dias)
        {
            return string.Join(" · ", dias.Select(Vuelo.NombreDia));
        }

        // La espera en la escala es de 60 a 240 minutos
        public const int MinutosMinimosConexion = 60;
        public const int MinutosMaximosConexion = 240;

        public static bool Conecta(string? llegada, string? salida)
        {
            return TimeSpan.TryParse(llegada, out var l) && TimeSpan.TryParse(salida, out var s)
                && s - l >= TimeSpan.FromMinutes(MinutosMinimosConexion)
                && s - l <= TimeSpan.FromMinutes(MinutosMaximosConexion);
        }

        // Dias en que el tramo 1 (origen -> escala) conecta con el tramo 2 (escala -> destino) el mismo dia
        public static List<int> DiasConConexion(Ruta tramo1, Ruta tramo2)
        {
            return tramo1.frecuencias.Where(a => a.activa)
                .SelectMany(a => tramo2.frecuencias
                    .Where(b => b.activa && b.diaSemana == a.diaSemana && Conecta(a.horaLlegada, b.horaSalida))
                    .Select(b => a.diaSemana))
                .Distinct().OrderBy(d => d).ToList();
        }

        // Destinos que se pueden buscar desde un origen.
        // Directos, y con UNA escala solo cuando no hay ruta directa (ej.: Quito -> Galapagos por Guayaquil).
        public static List<(AeropuertoResumen Destino, AeropuertoResumen? Escala, List<int> Dias)> DestinosDesde(IEnumerable<Ruta> rutas, string? origen)
        {
            var activas = rutas.Where(r => r.activa).ToList();
            var destinos = activas
                .Where(r => r.origen.codigoIATA == origen)
                .Select(r => (r.destino, (AeropuertoResumen?)null, r.DiasActivos()))
                .ToList();

            foreach (var tramo1 in activas.Where(r => r.origen.codigoIATA == origen))
            {
                foreach (var tramo2 in activas.Where(r => r.origen.codigoIATA == tramo1.destino.codigoIATA && r.destino.codigoIATA != origen))
                {
                    if (destinos.Any(d => d.Item1.codigoIATA == tramo2.destino.codigoIATA)) continue;
                    var dias = DiasConConexion(tramo1, tramo2);
                    if (dias.Count > 0)
                    {
                        destinos.Add((tramo2.destino, tramo1.destino, dias));
                    }
                }
            }
            return destinos
                .Select(d => (Destino: d.Item1, Escala: d.Item2, Dias: d.Item3))
                .Where(d => d.Dias.Count > 0)
                .OrderBy(d => d.Escala != null).ThenBy(d => d.Destino.localidad)
                .ToList();
        }

        // Reglas al editar una ruta con vuelos: una frecuencia usada no se quita ni cambia de dia u horario,
        // y no cambian el origen ni el destino. Devuelve los mensajes de error (vacio si todo esta bien)
        public static List<string> ErroresCambioConVuelos(Ruta original, Ruta nueva, List<Vuelo> vuelos)
        {
            var errores = new List<string>();
            var usadas = vuelos.Select(v => v.frecuencia.idSql).ToHashSet();
            foreach (var f in original.frecuencias.Where(f => usadas.Contains(f.idSql)))
            {
                var cambiada = nueva.frecuencias.FirstOrDefault(x => x.idSql == f.idSql);
                if (cambiada == null || !cambiada.MismoHorario(f))
                {
                    errores.Add("La frecuencia del " + f.DiaTexto.ToLower() + " " + f.HorarioTexto + " tiene vuelos programados: no se puede quitar ni cambiar su horario (puede desactivarla).");
                }
            }
            if (usadas.Count > 0 && (original.origen.aeropuertoId != nueva.origen.aeropuertoId || original.destino.aeropuertoId != nueva.destino.aeropuertoId))
            {
                errores.Add("La ruta tiene vuelos: no se puede cambiar su origen ni su destino.");
            }
            return errores;
        }

        // Las frecuencias nuevas (idSql = 0) reciben su idSql desde "siguiente"; luego se normalizan las horas
        public void NumerarFrecuencias(int siguiente)
        {
            foreach (var f in frecuencias.Where(f => f.idSql == 0))
            {
                f.idSql = siguiente++;
            }
            NormalizarFrecuencias();
        }

        // Horas como en los datos del grupo ("09:00:00") y frecuencias ordenadas
        public void NormalizarFrecuencias()
        {
            foreach (var f in frecuencias)
            {
                f.horaSalida = Vuelo.Hora(f.horaSalida) + ":00";
                f.horaLlegada = Vuelo.Hora(f.horaLlegada) + ":00";
            }
            frecuencias = frecuencias.OrderBy(f => f.diaSemana).ThenBy(f => f.horaSalida).ToList();
        }
    }

    public partial class FrecuenciaRuta
    {
        [BsonIgnore]
        public string DiaTexto => Vuelo.NombreDia(diaSemana);

        [BsonIgnore]
        public string HorarioTexto => Vuelo.Hora(horaSalida) + " - " + Vuelo.Hora(horaLlegada);

        [BsonIgnore]
        public string ActivaTexto => activa ? "Sí" : "No";

        // Misma frecuencia (dia y horario) que otra
        public bool MismoHorario(FrecuenciaRuta otra)
        {
            return diaSemana == otra.diaSemana && Vuelo.Hora(horaSalida) == Vuelo.Hora(otra.horaSalida) && Vuelo.Hora(horaLlegada) == Vuelo.Hora(otra.horaLlegada);
        }
    }
}
