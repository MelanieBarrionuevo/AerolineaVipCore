using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // Entidad: aeronave con su modelo y su plano de asientos embebidos
    [BsonIgnoreExtraElements]
    public partial class Aeronave
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string _id { get; set; } = default!;
        public int idSql { get; set; } = default!;
        public string matricula { get; set; } = default!;
        public string estado { get; set; } = "DISPONIBLE";
        public ModeloAeronave modelo { get; set; } = new();
        public List<AsientoAeronave> asientos { get; set; } = new();
    }

    [BsonIgnoreExtraElements]
    public partial class ModeloAeronave
    {
        public int idSql { get; set; } = default!;
        public string fabricante { get; set; } = default!;
        public string nombre { get; set; } = default!;
        public int capacidadAsientos { get; set; } = default!;
    }

    [BsonIgnoreExtraElements]
    public partial class AsientoAeronave
    {
        public int numeroAsiento { get; set; } = default!;
        public string codigo { get; set; } = default!;
        public int fila { get; set; } = default!;
        public string lado { get; set; } = default!;
        public string ubicacion { get; set; } = default!;
    }
}
