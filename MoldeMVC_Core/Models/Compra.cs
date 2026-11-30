using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // Entidad: compra con sus pagos y comprobantes embebidos
    [BsonIgnoreExtraElements]
    public partial class Compra
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string _id { get; set; } = default!;
        public int idSql { get; set; } = default!;

        [BsonRepresentation(BsonType.ObjectId)]
        public string reservaId { get; set; } = default!;

        public DateTime fechaCompra { get; set; } = default!;
        public decimal importe { get; set; } = default!;
        public string moneda { get; set; } = "USD";
        public string estado { get; set; } = "PENDIENTE";
        public string claveIdempotencia { get; set; } = default!;
        public List<PagoCompra> pagos { get; set; } = new();
        public List<ComprobanteCompra> comprobantes { get; set; } = new();
    }

    // Embebido en compras.pagos (arreglo)
    [BsonIgnoreExtraElements]
    public partial class PagoCompra
    {
        public int idSql { get; set; } = default!;
        public DateTime fechaPago { get; set; } = default!;
        public decimal importe { get; set; } = default!;
        public string estado { get; set; } = "APROBADO";
        public string metodoPago { get; set; } = "TARJETA_CREDITO";
        public string marcaTarjeta { get; set; } = "VISA";
        public string ultimosCuatroDigitos { get; set; } = default!;
        public string? nombreTitular { get; set; }
        public string codigoOperacion { get; set; } = default!;
        public bool esSimulado { get; set; } = true;
        public string? mensajeResultado { get; set; }
    }

    // Embebido en compras.comprobantes (arreglo)
    [BsonIgnoreExtraElements]
    public partial class ComprobanteCompra
    {
        public int idSql { get; set; } = default!;
        public string tipo { get; set; } = "CONFIRMACION";
        public string numero { get; set; } = default!;
        public DateTime fechaEmision { get; set; } = default!;
        public string estado { get; set; } = "EMITIDO";
    }
}
