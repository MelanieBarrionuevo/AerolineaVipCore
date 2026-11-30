using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // Entidad: itinerario con sus tramos embebidos (cada tramo referencia a un vuelo)
    [BsonIgnoreExtraElements]
    public partial class Itinerario
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string _id { get; set; } = default!;
        public int idSql { get; set; } = default!;
        public string referencia { get; set; } = default!;
        public string nombre { get; set; } = default!;
        public string estado { get; set; } = "ACTIVO";
        public List<TramoItinerario> tramos { get; set; } = new();
    }

    [BsonIgnoreExtraElements]
    public partial class TramoItinerario
    {
        public int idSql { get; set; } = default!;
        public int orden { get; set; } = 1;

        [BsonRepresentation(BsonType.ObjectId)]
        public string vueloId { get; set; } = default!;
    }
}
