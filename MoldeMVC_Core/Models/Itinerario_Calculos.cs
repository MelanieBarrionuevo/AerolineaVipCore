using System.Globalization;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Itinerario: CALCULOS de la logica de negocio
    // Propiedades calculadas ([BsonIgnore], no se guardan en MongoDB) y metodos
    // con las reglas que usan los controladores.
    // ======================================================================
    public partial class Itinerario
    {
        [BsonIgnore]
        public string TramosTexto => tramos.Count + " tramo(s)";

        public void Normalizar()
        {
            referencia = referencia.Trim().ToUpper();
            nombre = nombre.Trim();
            tramos = tramos.OrderBy(t => t.orden).ToList();
        }

        // Tramos en su orden (formulario de edicion)
        public void OrdenarTramos()
        {
            tramos = tramos.OrderBy(t => t.orden).ToList();
        }

        // Ids de los vuelos de los tramos, sin repetir (para consultarlos de una vez)
        [BsonIgnore]
        public List<string> VuelosIds => tramos.Select(t => t.vueloId).Distinct().ToList();

        // Ids con formato valido de ObjectId (los demas no existen en la base)
        [BsonIgnore]
        public List<string> VuelosIdsValidos => VuelosIds.Where(v => ObjectId.TryParse(v, out _)).ToList();

        // Todos los tramos apuntan a un vuelo que existe
        public bool TodosLosVuelosExisten(List<Vuelo> existentes)
        {
            return existentes.Count >= VuelosIds.Count;
        }

        // Los tramos nuevos (idSql = 0) reciben su idSql desde "siguiente"; luego se normaliza
        public void NumerarTramos(int siguiente)
        {
            foreach (var t in tramos.Where(t => t.idSql == 0))
            {
                t.idSql = siguiente++;
            }
            Normalizar();
        }

        // ---------- Resultado de busqueda ----------
        // Vuelos de los tramos, en orden
        [BsonIgnore]
        public List<Vuelo> Vuelos => tramos.OrderBy(t => t.orden).Where(t => t.Vuelo != null).Select(t => t.Vuelo!).ToList();

        [BsonIgnore]
        public string HorarioTexto => Vuelos.Count == 0 ? ""
            : Vuelo.Hora(Vuelos.First().frecuencia.horaSalida) + " – " + Vuelo.Hora(Vuelos.Last().frecuencia.horaLlegada);

        [BsonIgnore]
        public string Franja => Vuelos.Count == 0 ? "" : Vuelo.Franja(Vuelos.First().frecuencia.horaSalida);

        [BsonIgnore]
        public string FranjaTexto => Franja == "" ? "" : "Vuelo de " + (Franja == "Noche" ? "noche" : Franja == "Tarde" ? "tarde" : "mañana");

        [BsonIgnore]
        public string EscalasTexto => Vuelos.Count <= 1 ? "Directo"
            : (Vuelos.Count - 1) + " escala en " + string.Join(", ", Vuelos.Skip(1).Select(v => v.ruta.origen.localidad));

        // Asientos que se pueden vender en todo el viaje (el tramo con menos disponibles)
        [BsonIgnore]
        public int Disponibles => Vuelos.Count == 0 ? 0 : Vuelos.Min(v => v.AsientosDisponibles ?? 0);

        [BsonIgnore]
        public decimal Precio => Vuelos.Sum(v => v.Precio);

        [BsonIgnore]
        public string PrecioTexto => Catalogo.Dinero(Precio);

        [BsonIgnore]
        public bool Cancelado => Vuelos.Any(v => v.estado == "CANCELADO");

        // ---------- Tarjeta de resultados ----------

        // "VIP00012 + VIP00013"
        [BsonIgnore]
        public string CodigosTexto => string.Join(" + ", Vuelos.Select(v => v.Codigo));

        // Id del bloque «Ver detalles» (unico por opcion)
        [BsonIgnore]
        public string IdDetalle => "detalle-" + string.Join("-", Vuelos.Select(v => v._id));

        // Parametros para elegir los asientos: "vuelos=..&vuelos=.."
        [BsonIgnore]
        public string ConsultaVuelos => string.Join("&", Vuelos.Select(v => "vuelos=" + v._id));

        [BsonIgnore]
        public string ClaseTarjeta => Cancelado ? "tarjeta-cancelada" : "";

        // Motivo por el que no se puede seleccionar (lo calcula PrepararTarjetas con los pasajeros)
        [BsonIgnore]
        public string? Motivo { get; set; }

        // El motivo se muestra solo si el vuelo no esta cancelado ni lleno (esos tienen su propio aviso)
        [BsonIgnore]
        public bool MuestraMotivo => Motivo != null && !Cancelado && Disponibles > 0;

        // Numero del tramo (1, 2...) de un vuelo dentro de la opcion
        public int NumeroTramo(Vuelo vuelo)
        {
            return Vuelos.IndexOf(vuelo) + 1;
        }

        // " · tramo 2" solo cuando la opcion tiene escala
        public string TramoTexto(Vuelo vuelo)
        {
            return Vuelos.Count > 1 ? " · tramo " + NumeroTramo(vuelo) : "";
        }

        // ---------- Busqueda de vuelos ----------

        public static readonly string[] Horarios = { "Todos", "Mañana", "Tarde", "Noche" };

        // Pasajeros fuera de 1..7 se toman como 1
        public static int PasajerosValidos(int pasajeros)
        {
            return pasajeros is >= 1 and <= 7 ? pasajeros : 1;
        }

        // Validaciones del servidor de la busqueda (no se confia en el navegador)
        public static List<string> ValidarBusqueda(string? origen, string? destino, DateTime? fecha, int pasajeros, DateTime hoy)
        {
            var errores = new List<string>();
            if (string.IsNullOrEmpty(origen)) errores.Add("Seleccione el origen.");
            if (string.IsNullOrEmpty(destino)) errores.Add("Seleccione el destino.");
            if (!string.IsNullOrEmpty(origen) && origen == destino) errores.Add("El destino debe ser distinto del origen.");
            if (fecha == null) errores.Add("Indique la fecha de salida.");
            else if (fecha.Value.Date < hoy.Date) errores.Add("La fecha de salida no puede ser anterior a hoy.");
            if (pasajeros < 1 || pasajeros > 7) errores.Add("La cantidad de pasajeros debe estar entre 1 y 7.");
            return errores;
        }

        // Localidad de un aeropuerto de origen a partir de las rutas (o el codigo si no se encuentra)
        public static string LocalidadDe(List<Ruta> rutas, string? codigo)
        {
            return rutas.Select(r => r.origen).FirstOrDefault(a => a.codigoIATA == codigo)?.localidad ?? codigo ?? "";
        }

        // "Quito → Guayaquil · Martes 15/12/2026 · 2 pasajeros"
        public static string ResumenBusqueda(string origen, string destino, DateTime dia, int pasajeros)
        {
            return origen + " → " + destino + " · " + Vuelo.NombreDia(Vuelo.DiaSemana(dia)) + " " +
                dia.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + " · " + pasajeros + (pasajeros == 1 ? " pasajero" : " pasajeros");
        }

        // Filtro de horario (Mañana, Tarde o Noche); "Todos" deja todas las opciones
        public static List<Itinerario> FiltrarPorHorario(List<Itinerario> opciones, string horario)
        {
            return horario is "Mañana" or "Tarde" or "Noche" ? opciones.Where(o => o.Franja == horario).ToList() : opciones;
        }

        // Calcula en cada opcion el motivo por el que no se puede seleccionar
        public static void PrepararTarjetas(List<Itinerario> opciones, int pasajeros)
        {
            foreach (var opcion in opciones)
            {
                opcion.Motivo = opcion.MotivoNoSeleccionable(pasajeros);
            }
        }

        // null = se puede seleccionar; si no, el motivo para el cliente
        public string? MotivoNoSeleccionable(int pasajeros)
        {
            if (Cancelado) return "Vuelo cancelado.";
            if (Vuelos.Any(v => !v.Comercializable)) return "Vuelo aún sin aeronave asignada.";
            if (Disponibles == 0) return "Vuelo sin asientos disponibles.";
            if (Disponibles < pasajeros) return QuedanTexto(Disponibles, "Solo") + " para " + pasajeros + " pasajeros.";
            return null;
        }

        // «Queda 1 asiento disponible» / «Quedan 2 asientos disponibles»
        public static string QuedanTexto(int disponibles, string? prefijo = null)
        {
            var texto = disponibles == 1 ? "queda 1 asiento disponible" : "quedan " + disponibles + " asientos disponibles";
            return prefijo == null ? char.ToUpper(texto[0]) + texto.Substring(1) : prefijo + " " + texto;
        }

        // Arma las opciones de viaje de un dia: vuelos directos o, si no hay ruta directa, conexiones con una escala
        public static List<Itinerario> ArmarOpciones(IEnumerable<Vuelo> vuelosDelDia, string origen, string destino, bool conEscala)
        {
            var vuelos = vuelosDelDia.Where(v => v.ruta != null && v.frecuencia != null).ToList();
            var opciones = new List<Itinerario>();

            if (!conEscala)
            {
                foreach (var v in vuelos.Where(v => v.ruta.origen.codigoIATA == origen && v.ruta.destino.codigoIATA == destino))
                {
                    opciones.Add(Nueva(v));
                }
            }
            else
            {
                foreach (var v1 in vuelos.Where(v => v.ruta.origen.codigoIATA == origen))
                {
                    foreach (var v2 in vuelos.Where(v => v.ruta.origen.codigoIATA == v1.ruta.destino.codigoIATA
                                                     && v.ruta.destino.codigoIATA == destino
                                                     && Ruta.Conecta(v1.frecuencia.horaLlegada, v.frecuencia.horaSalida)))
                    {
                        opciones.Add(Nueva(v1, v2));
                    }
                }
            }
            return opciones.OrderBy(o => o.Vuelos.First().frecuencia.horaSalida).ToList();
        }

        private static Itinerario Nueva(params Vuelo[] vuelos)
        {
            return new Itinerario
            {
                nombre = vuelos.First().ruta.origen.localidad + " → " + vuelos.Last().ruta.destino.localidad,
                tramos = vuelos.Select((v, i) => new TramoItinerario { orden = i + 1, vueloId = v._id, Vuelo = v }).ToList()
            };
        }

        // Pone en cada tramo los datos de su vuelo (referencia vueloId)
        public void CalcularTramos(IEnumerable<Vuelo> vuelos)
        {
            var vuelosPorId = vuelos.ToDictionary(v => v._id);
            foreach (var tramo in tramos)
            {
                tramo.Vuelo = vuelosPorId.GetValueOrDefault(tramo.vueloId);
            }
            tramos = tramos.OrderBy(t => t.orden).ToList();
        }
    }

    public partial class TramoItinerario
    {
        [BsonIgnore]
        public Vuelo? Vuelo { get; set; }

        [BsonIgnore]
        public string VueloTexto => Vuelo == null ? "Vuelo no encontrado" : Vuelo.Texto + " · " + Vuelo.estado;
    }
}
