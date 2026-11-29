using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // Entidad: ruta con origen, destino y frecuencias embebidos
    [BsonIgnoreExtraElements]
    public partial class Ruta
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string _id { get; set; } = default!;
        public int idSql { get; set; } = default!;
        public AeropuertoResumen origen { get; set; } = new();
        public AeropuertoResumen destino { get; set; } = new();
        public decimal tarifaReferencial { get; set; } = default!;
        public bool activa { get; set; } = true;
        public List<FrecuenciaRuta> frecuencias { get; set; } = new();
    }

    // Embebido en rutas (origen y destino) y en vuelos.ruta: el aeropuerto resumido
    // (tAeropuertoEmb del script de la base: aeropuertoId, codigoIATA, nombre, localidad)
    [BsonIgnoreExtraElements]
    public partial class AeropuertoResumen
    {
        [BsonRepresentation(BsonType.ObjectId)]
        public string aeropuertoId { get; set; } = default!;
        public string codigoIATA { get; set; } = default!;
        public string nombre { get; set; } = default!;
        public string localidad { get; set; } = default!;
    }

    // Embebido en rutas.frecuencias (arreglo)
    [BsonIgnoreExtraElements]
    public partial class FrecuenciaRuta
    {
        public int idSql { get; set; } = default!;
        public int diaSemana { get; set; } = 1;
        public string horaSalida { get; set; } = default!;
        public string horaLlegada { get; set; } = default!;
        public bool activa { get; set; } = true;
    }
}
