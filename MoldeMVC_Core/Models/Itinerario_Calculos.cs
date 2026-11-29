using System.Globalization;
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
