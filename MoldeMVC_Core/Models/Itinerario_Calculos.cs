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
