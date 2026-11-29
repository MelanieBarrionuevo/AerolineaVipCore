using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    [BsonIgnoreExtraElements]
    public partial class Pasajero
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string _id { get; set; } = default!;
        public int idSql { get; set; } = default!;
        public TipoDocumento tipoDocumento { get; set; } = new();
        public string numeroDocumento { get; set; } = default!;
        public string nombres { get; set; } = default!;
        public string apellidos { get; set; } = default!;
        public DateTime? fechaNacimiento { get; set; }
        public string? correo { get; set; }
        public string? telefono { get; set; }
        public DateTime fechaRegistro { get; set; } = default!;
    }

    // Embebido en pasajeros.tipoDocumento (objeto)
    [BsonIgnoreExtraElements]
    public partial class TipoDocumento
    {
        public string codigo { get; set; } = "CEDULA";
        public string descripcion { get; set; } = default!;
    }
}
