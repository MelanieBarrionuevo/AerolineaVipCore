using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // Entidad: reserva + pasajero + vuelo (referencias), con el check-in (1:1) embebido
    [BsonIgnoreExtraElements]
    public partial class Asignacion
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string _id { get; set; } = default!;
        public int idSql { get; set; } = default!;

        [BsonRepresentation(BsonType.ObjectId)]
        public string reservaId { get; set; } = default!;

        [BsonRepresentation(BsonType.ObjectId)]
        public string pasajeroId { get; set; } = default!;

        [BsonRepresentation(BsonType.ObjectId)]
        public string vueloId { get; set; } = default!;

        public int numeroAsiento { get; set; } = 1;
        public decimal importeTramo { get; set; } = default!;
        public string estado { get; set; } = "PENDIENTE";
        public DateTime fechaAsignacion { get; set; } = default!;

        // null = sin check-in (el validador exige el campo, con objeto o null)
        public CheckInAsignacion? checkIn { get; set; }
    }

    // Embebido en asignaciones.checkIn (objeto o null): check-in 1:1
    [BsonIgnoreExtraElements]
    public partial class CheckInAsignacion
    {
        public int idSql { get; set; } = default!;
        public DateTime fechaRegistro { get; set; } = default!;
        public string estado { get; set; } = default!;
    }
}
