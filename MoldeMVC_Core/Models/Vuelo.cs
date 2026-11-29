using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // Entidad: vuelo con ruta, frecuencia y aeronave embebidos
    [BsonIgnoreExtraElements]
    public partial class Vuelo
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string _id { get; set; } = default!;
        public int idSql { get; set; } = default!;
        public DateTime fechaOperacion { get; set; } = default!;
        public string estado { get; set; } = "PROGRAMADO";
        public RutaVuelo ruta { get; set; } = default!;
        public FrecuenciaVuelo frecuencia { get; set; } = new();
        public AeronaveVuelo? aeronave { get; set; }
    }

    // Embebido en vuelos.ruta (objeto): copia de la ruta con origen y destino (AeropuertoResumen, en Ruta.cs)
    [BsonIgnoreExtraElements]
    public partial class RutaVuelo
    {
        [BsonRepresentation(BsonType.ObjectId)]
        public string rutaId { get; set; } = default!;
        public decimal tarifaReferencial { get; set; } = default!;
        public AeropuertoResumen origen { get; set; } = default!;
        public AeropuertoResumen destino { get; set; } = default!;
    }

    // Embebido en vuelos.frecuencia (objeto): copia de la frecuencia de la ruta
    [BsonIgnoreExtraElements]
    public partial class FrecuenciaVuelo
    {
        public int idSql { get; set; } = default!;
        public int diaSemana { get; set; } = default!;
        public string horaSalida { get; set; } = default!;
        public string horaLlegada { get; set; } = default!;
    }

    // Embebido en vuelos.aeronave (objeto o null si aun no tiene aeronave)
    [BsonIgnoreExtraElements]
    public partial class AeronaveVuelo
    {
        [BsonRepresentation(BsonType.ObjectId)]
        public string aeronaveId { get; set; } = default!;
        public string matricula { get; set; } = default!;
        public string modelo { get; set; } = default!;
        public string fabricante { get; set; } = default!;
        public int capacidadAsientos { get; set; } = default!;
    }
}
